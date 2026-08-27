using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;
using PIXINIT.SsdUtility.Interfaces;
using PIXINIT.SsdUtility.Models;

namespace PIXINIT.SsdUtility.Storage
{
    public sealed class NvmeHealthProvider : INvmeHealthProvider
    {
        private const uint IOCTL_STORAGE_QUERY_PROPERTY = 0x002D1400;
        private const uint StorageDeviceProtocolSpecificProperty = 50;
        private const uint PropertyStandardQuery = 0;
        private const uint ProtocolTypeNvme = 3;
        private const uint NVMeDataTypeLogPage = 2;
        private const uint NVME_LOG_PAGE_HEALTH_INFO = 0x02;

        private const int StoragePropertyQueryHeaderLength = 8;
        private const int StorageProtocolSpecificDataLength = 40;
        private const int StorageProtocolDataDescriptorHeaderLength = 8;

        public Task<NvmeHealthSnapshot?> GetHealthAsync(int physicalDriveIndex, CancellationToken cancellationToken)
        {
            return Task.Run<NvmeHealthSnapshot?>(() =>
            {
                var snapshot = new NvmeHealthSnapshot
                {
                    IsAvailable = false,
                    IsComplete = false,
                    HealthStatus = NvmeHealthStatus.Unavailable
                };

                string devicePath = $"\\\\.\\PhysicalDrive{physicalDriveIndex}";

                try
                {
                    using SafeFileHandle handle = CreateFile(
                        devicePath,
                        0,
                        FileShare.Read | FileShare.Write | FileShare.Delete,
                        IntPtr.Zero,
                        FileMode.Open,
                        FileAttributes.Normal,
                        IntPtr.Zero);

                    if (handle.IsInvalid)
                    {
                        int win32 = Marshal.GetLastWin32Error();
                        snapshot.ErrorMessage = $"Unable to open {devicePath}. Win32Error={win32}. Administrator privileges or a storage driver that exposes the physical drive may be required.";
                        WriteDiagnosticLog(devicePath, IOCTL_STORAGE_QUERY_PROPERTY, StorageDeviceProtocolSpecificProperty, PropertyStandardQuery,
                            ProtocolTypeNvme, NVMeDataTypeLogPage, NVME_LOG_PAGE_HEALTH_INFO, 0, 0, 0, 0,
                            false, win32, 0, 0, 0, 0);
                        return snapshot;
                    }

                    byte[] buffer = BuildHealthLogQueryBuffer();
                    bool ok = DeviceIoControl(
                        handle,
                        IOCTL_STORAGE_QUERY_PROPERTY,
                        buffer,
                        (uint)buffer.Length,
                        buffer,
                        (uint)buffer.Length,
                        out uint bytesReturned,
                        IntPtr.Zero);

                    int win32Error = ok ? 0 : Marshal.GetLastWin32Error();
                    uint descriptorVersion = ReadUInt32(buffer, 0);
                    uint descriptorSize = ReadUInt32(buffer, 4);
                    uint returnedProtocolDataOffset = ReadUInt32(buffer, StorageProtocolDataDescriptorHeaderLength + 16);
                    uint returnedProtocolDataLength = ReadUInt32(buffer, StorageProtocolDataDescriptorHeaderLength + 20);

                    WriteDiagnosticLog(devicePath, IOCTL_STORAGE_QUERY_PROPERTY, StorageDeviceProtocolSpecificProperty, PropertyStandardQuery,
                        ProtocolTypeNvme, NVMeDataTypeLogPage, NVME_LOG_PAGE_HEALTH_INFO, StorageProtocolSpecificDataLength,
                        NvmeHealthParser.HealthLogLength, buffer.Length, buffer.Length, ok, win32Error, bytesReturned,
                        descriptorVersion, descriptorSize, returnedProtocolDataLength);

                    if (!ok)
                    {
                        snapshot.ErrorMessage = $"IOCTL_STORAGE_QUERY_PROPERTY for NVMe SMART/Health failed. Win32Error={win32Error}, BytesReturned={bytesReturned}.";
                        return snapshot;
                    }

                    int payloadOffset = StorageProtocolDataDescriptorHeaderLength + checked((int)returnedProtocolDataOffset);
                    int payloadLength = checked((int)returnedProtocolDataLength);

                    if (payloadLength < NvmeHealthParser.HealthLogLength ||
                        payloadOffset < 0 ||
                        payloadOffset + NvmeHealthParser.HealthLogLength > buffer.Length)
                    {
                        snapshot.ErrorMessage = $"NVMe SMART/Health descriptor did not contain a complete 512-byte payload. DescriptorVersion={descriptorVersion}, DescriptorSize={descriptorSize}, ProtocolDataOffset={returnedProtocolDataOffset}, ProtocolDataLength={returnedProtocolDataLength}, BytesReturned={bytesReturned}.";
                        return snapshot;
                    }

                    return NvmeHealthParser.Parse(buffer.AsSpan(payloadOffset, NvmeHealthParser.HealthLogLength));
                }
                catch (Exception ex)
                {
                    snapshot.ErrorMessage = $"NVMe health retrieval failed: {ex.Message}";
                    return snapshot;
                }
            }, cancellationToken);
        }

        private static byte[] BuildHealthLogQueryBuffer()
        {
            int bufferLength = StoragePropertyQueryHeaderLength + StorageProtocolSpecificDataLength + NvmeHealthParser.HealthLogLength;
            byte[] buffer = new byte[bufferLength];

            // Windows expects STORAGE_PROTOCOL_SPECIFIC_DATA to begin at
            // STORAGE_PROPERTY_QUERY.AdditionalParameters. The protocol data offset is
            // relative to that protocol-specific structure, not to the whole buffer.
            WriteUInt32(buffer, 0, StorageDeviceProtocolSpecificProperty);
            WriteUInt32(buffer, 4, PropertyStandardQuery);

            int protocolOffset = StoragePropertyQueryHeaderLength;
            WriteUInt32(buffer, protocolOffset + 0, ProtocolTypeNvme);
            WriteUInt32(buffer, protocolOffset + 4, NVMeDataTypeLogPage);
            WriteUInt32(buffer, protocolOffset + 8, NVME_LOG_PAGE_HEALTH_INFO);
            WriteUInt32(buffer, protocolOffset + 12, 0);
            WriteUInt32(buffer, protocolOffset + 16, StorageProtocolSpecificDataLength);
            WriteUInt32(buffer, protocolOffset + 20, NvmeHealthParser.HealthLogLength);
            WriteUInt32(buffer, protocolOffset + 24, 0);
            WriteUInt32(buffer, protocolOffset + 28, 0);
            WriteUInt32(buffer, protocolOffset + 32, 0);
            WriteUInt32(buffer, protocolOffset + 36, 0);

            return buffer;
        }

        private static uint ReadUInt32(byte[] buffer, int offset) =>
            BitConverter.ToUInt32(buffer, offset);

        private static void WriteUInt32(byte[] buffer, int offset, uint value)
        {
            buffer[offset + 0] = (byte)(value & 0xFF);
            buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
            buffer[offset + 2] = (byte)((value >> 16) & 0xFF);
            buffer[offset + 3] = (byte)((value >> 24) & 0xFF);
        }

        private static void WriteDiagnosticLog(string devicePath, uint ioctl, uint propertyId, uint queryType,
            uint protocolType, uint dataType, uint requestValue, uint protocolDataOffset, uint protocolDataLength,
            int inBufferSize, int outBufferSize, bool success, int win32Error, uint bytesReturned,
            uint descriptorVersion, uint descriptorSize, uint returnedProtocolDataLength)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PIXINIT", "SsdUtility", "logs");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "nvme_io.log");
                using var sw = new StreamWriter(path, true);
                sw.WriteLine($"[{DateTime.UtcNow:O}] Device: {devicePath}");
                sw.WriteLine($" IOCTL: 0x{ioctl:X}");
                sw.WriteLine($" PropertyId: {propertyId} QueryType: {queryType}");
                sw.WriteLine($" ProtocolType: {protocolType} DataType: {dataType} RequestValue: {requestValue}");
                sw.WriteLine($" ProtocolDataRequestSubValue: 0 ProtocolDataRequestSubValue2: 0 ProtocolDataRequestSubValue3: 0 ProtocolDataRequestSubValue4: 0");
                sw.WriteLine($" ProtocolDataOffset: {protocolDataOffset} ProtocolDataLength: {protocolDataLength}");
                sw.WriteLine($" DescriptorVersion: {descriptorVersion} DescriptorSize: {descriptorSize} ReturnedProtocolDataLength: {returnedProtocolDataLength}");
                sw.WriteLine($" InBufferSize: {inBufferSize} OutBufferSize: {outBufferSize}");
                sw.WriteLine($" Result: Success={success} Win32Error={win32Error} BytesReturned={bytesReturned}");
                sw.WriteLine(new string('-', 80));
            }
            catch
            {
                // Diagnostics must never turn a storage read failure into a UI crash.
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(
            string lpFileName,
            uint dwDesiredAccess,
            FileShare dwShareMode,
            IntPtr lpSecurityAttributes,
            FileMode dwCreationDisposition,
            FileAttributes dwFlagsAndAttributes,
            IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool DeviceIoControl(
            SafeFileHandle hDevice,
            uint dwIoControlCode,
            byte[] lpInBuffer,
            uint nInBufferSize,
            byte[] lpOutBuffer,
            uint nOutBufferSize,
            out uint lpBytesReturned,
            IntPtr lpOverlapped);
    }
}
