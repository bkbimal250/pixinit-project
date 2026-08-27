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
    public sealed class NvmeIdentifyProvider : INvmeIdentifyProvider
    {
        private const uint IOCTL_STORAGE_QUERY_PROPERTY = 0x002D1400;
        private const uint StorageAdapterProtocolSpecificProperty = 49;
        private const uint PropertyStandardQuery = 0;
        private const uint ProtocolTypeNvme = 3;
        private const uint NVMeDataTypeIdentify = 1;
        private const uint NVME_IDENTIFY_CNS_CONTROLLER = 0x01;

        private const int StoragePropertyQueryHeaderLength = 8;
        private const int StorageProtocolSpecificDataLength = 40;
        private const int StorageProtocolDataDescriptorHeaderLength = 8;

        public Task<NvmeIdentifyController?> GetIdentifyControllerAsync(int physicalDriveIndex, CancellationToken cancellationToken)
        {
            return Task.Run<NvmeIdentifyController?>(() =>
            {
                var identify = new NvmeIdentifyController
                {
                    IsAvailable = false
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
                        identify.ErrorMessage = $"Unable to open {devicePath}. Win32Error={win32}. Administrator privileges or a storage driver that exposes the physical drive may be required.";
                        WriteDiagnosticLog(devicePath, false, win32, 0, 0, 0, 0);
                        return identify;
                    }

                    byte[] buffer = BuildIdentifyControllerQueryBuffer();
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

                    WriteDiagnosticLog(devicePath, ok, win32Error, bytesReturned, descriptorVersion, descriptorSize, returnedProtocolDataLength);

                    if (!ok)
                    {
                        identify.ErrorMessage = $"IOCTL_STORAGE_QUERY_PROPERTY for NVMe Identify Controller failed. Win32Error={win32Error}, BytesReturned={bytesReturned}.";
                        return identify;
                    }

                    int payloadOffset = StorageProtocolDataDescriptorHeaderLength + checked((int)returnedProtocolDataOffset);
                    int payloadLength = checked((int)returnedProtocolDataLength);

                    if (payloadLength < NvmeIdentifyParser.IdentifyControllerLength ||
                        payloadOffset < 0 ||
                        payloadOffset + NvmeIdentifyParser.IdentifyControllerLength > buffer.Length)
                    {
                        identify.ErrorMessage = $"NVMe Identify descriptor did not contain a complete 4096-byte controller payload. DescriptorVersion={descriptorVersion}, DescriptorSize={descriptorSize}, ProtocolDataOffset={returnedProtocolDataOffset}, ProtocolDataLength={returnedProtocolDataLength}, BytesReturned={bytesReturned}.";
                        return identify;
                    }

                    return NvmeIdentifyParser.ParseController(buffer.AsSpan(payloadOffset, NvmeIdentifyParser.IdentifyControllerLength));
                }
                catch (Exception ex)
                {
                    identify.ErrorMessage = $"NVMe Identify retrieval failed: {ex.Message}";
                    return identify;
                }
            }, cancellationToken);
        }

        private static byte[] BuildIdentifyControllerQueryBuffer()
        {
            int bufferLength = StoragePropertyQueryHeaderLength + StorageProtocolSpecificDataLength + NvmeIdentifyParser.IdentifyControllerLength;
            byte[] buffer = new byte[bufferLength];

            // Identify Controller is controller-scoped, so Windows routes it through
            // StorageAdapterProtocolSpecificProperty. ProtocolDataOffset remains relative
            // to STORAGE_PROTOCOL_SPECIFIC_DATA, matching the health log query shape.
            WriteUInt32(buffer, 0, StorageAdapterProtocolSpecificProperty);
            WriteUInt32(buffer, 4, PropertyStandardQuery);

            int protocolOffset = StoragePropertyQueryHeaderLength;
            WriteUInt32(buffer, protocolOffset + 0, ProtocolTypeNvme);
            WriteUInt32(buffer, protocolOffset + 4, NVMeDataTypeIdentify);
            WriteUInt32(buffer, protocolOffset + 8, NVME_IDENTIFY_CNS_CONTROLLER);
            WriteUInt32(buffer, protocolOffset + 12, 0);
            WriteUInt32(buffer, protocolOffset + 16, StorageProtocolSpecificDataLength);
            WriteUInt32(buffer, protocolOffset + 20, NvmeIdentifyParser.IdentifyControllerLength);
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

        private static void WriteDiagnosticLog(string devicePath, bool success, int win32Error, uint bytesReturned,
            uint descriptorVersion, uint descriptorSize, uint returnedProtocolDataLength)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PIXINIT", "SsdUtility", "logs");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "nvme_io.log");
                using var sw = new StreamWriter(path, true);
                sw.WriteLine($"[{DateTime.UtcNow:O}] Device: {devicePath}");
                sw.WriteLine($" Operation: NVMe Identify Controller");
                sw.WriteLine($" IOCTL: 0x{IOCTL_STORAGE_QUERY_PROPERTY:X}");
                sw.WriteLine($" PropertyId: {StorageAdapterProtocolSpecificProperty} QueryType: {PropertyStandardQuery}");
                sw.WriteLine($" ProtocolType: {ProtocolTypeNvme} DataType: {NVMeDataTypeIdentify} RequestValue: {NVME_IDENTIFY_CNS_CONTROLLER}");
                sw.WriteLine($" ProtocolDataRequestSubValue: 0 ProtocolDataRequestSubValue2: 0 ProtocolDataRequestSubValue3: 0 ProtocolDataRequestSubValue4: 0");
                sw.WriteLine($" ProtocolDataOffset: {StorageProtocolSpecificDataLength} ProtocolDataLength: {NvmeIdentifyParser.IdentifyControllerLength}");
                sw.WriteLine($" DescriptorVersion: {descriptorVersion} DescriptorSize: {descriptorSize} ReturnedProtocolDataLength: {returnedProtocolDataLength}");
                sw.WriteLine($" InBufferSize: {StoragePropertyQueryHeaderLength + StorageProtocolSpecificDataLength + NvmeIdentifyParser.IdentifyControllerLength} OutBufferSize: {StoragePropertyQueryHeaderLength + StorageProtocolSpecificDataLength + NvmeIdentifyParser.IdentifyControllerLength}");
                sw.WriteLine($" Result: Success={success} Win32Error={win32Error} BytesReturned={bytesReturned}");
                sw.WriteLine(new string('-', 80));
            }
            catch
            {
                // Logging is diagnostic only; storage query errors must remain the reported failure.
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
