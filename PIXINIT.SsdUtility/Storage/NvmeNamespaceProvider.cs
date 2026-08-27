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
    public sealed class NvmeNamespaceProvider : INvmeNamespaceProvider
    {
        private const uint IOCTL_STORAGE_QUERY_PROPERTY = 0x002D1400;
        private const uint StorageDeviceProtocolSpecificProperty = 50;
        private const uint PropertyStandardQuery = 0;
        private const uint ProtocolTypeNvme = 3;
        private const uint NVMeDataTypeIdentify = 1;
        private const uint NVME_IDENTIFY_CNS_SPECIFIC_NAMESPACE = 0x00;

        private const int StoragePropertyQueryHeaderLength = 8;
        private const int StorageProtocolSpecificDataLength = 40;
        private const int StorageProtocolDataDescriptorHeaderLength = 8;

        public Task<NvmeIdentifyNamespace?> GetIdentifyNamespaceAsync(int physicalDriveIndex, uint namespaceId, CancellationToken cancellationToken)
        {
            return Task.Run<NvmeIdentifyNamespace?>(() =>
            {
                var ns = new NvmeIdentifyNamespace { IsAvailable = false, NamespaceId = namespaceId };
                string devicePath = $"\\\\.\\PhysicalDrive{physicalDriveIndex}";

                try
                {
                    using SafeFileHandle handle = CreateFile(devicePath, 0, FileShare.Read | FileShare.Write | FileShare.Delete,
                        IntPtr.Zero, FileMode.Open, FileAttributes.Normal, IntPtr.Zero);

                    if (handle.IsInvalid)
                    {
                        int win32 = Marshal.GetLastWin32Error();
                        ns.ErrorMessage = $"Unable to open {devicePath}. Win32Error={win32}.";
                        WriteDiagnosticLog(devicePath, namespaceId, false, win32, 0, 0, 0, 0);
                        return ns;
                    }

                    byte[] buffer = BuildIdentifyNamespaceQueryBuffer(namespaceId);
                    bool ok = DeviceIoControl(handle, IOCTL_STORAGE_QUERY_PROPERTY, buffer, (uint)buffer.Length,
                        buffer, (uint)buffer.Length, out uint bytesReturned, IntPtr.Zero);

                    int win32Error = ok ? 0 : Marshal.GetLastWin32Error();
                    uint descriptorVersion = ReadUInt32(buffer, 0);
                    uint descriptorSize = ReadUInt32(buffer, 4);
                    uint returnedProtocolDataOffset = ReadUInt32(buffer, StorageProtocolDataDescriptorHeaderLength + 16);
                    uint returnedProtocolDataLength = ReadUInt32(buffer, StorageProtocolDataDescriptorHeaderLength + 20);

                    WriteDiagnosticLog(devicePath, namespaceId, ok, win32Error, bytesReturned, descriptorVersion, descriptorSize, returnedProtocolDataLength);

                    if (!ok)
                    {
                        ns.ErrorMessage = $"IOCTL_STORAGE_QUERY_PROPERTY for NVMe Identify Namespace failed. Win32Error={win32Error}, BytesReturned={bytesReturned}.";
                        return ns;
                    }

                    int payloadOffset = StorageProtocolDataDescriptorHeaderLength + checked((int)returnedProtocolDataOffset);
                    if (returnedProtocolDataLength < NvmeNamespaceParser.IdentifyNamespaceLength ||
                        payloadOffset + NvmeNamespaceParser.IdentifyNamespaceLength > buffer.Length)
                    {
                        ns.ErrorMessage = $"NVMe Identify Namespace descriptor did not contain a complete 4096-byte payload. ProtocolDataOffset={returnedProtocolDataOffset}, ProtocolDataLength={returnedProtocolDataLength}, BytesReturned={bytesReturned}.";
                        return ns;
                    }

                    return NvmeNamespaceParser.Parse(buffer.AsSpan(payloadOffset, NvmeNamespaceParser.IdentifyNamespaceLength), namespaceId);
                }
                catch (Exception ex)
                {
                    ns.ErrorMessage = $"NVMe Identify Namespace retrieval failed: {ex.Message}";
                    return ns;
                }
            }, cancellationToken);
        }

        private static byte[] BuildIdentifyNamespaceQueryBuffer(uint namespaceId)
        {
            int bufferLength = StoragePropertyQueryHeaderLength + StorageProtocolSpecificDataLength + NvmeNamespaceParser.IdentifyNamespaceLength;
            byte[] buffer = new byte[bufferLength];

            // Identify Namespace is namespace-scoped. Windows maps ProtocolDataRequestSubValue
            // to the namespace identifier for this CNS value.
            WriteUInt32(buffer, 0, StorageDeviceProtocolSpecificProperty);
            WriteUInt32(buffer, 4, PropertyStandardQuery);

            int protocolOffset = StoragePropertyQueryHeaderLength;
            WriteUInt32(buffer, protocolOffset + 0, ProtocolTypeNvme);
            WriteUInt32(buffer, protocolOffset + 4, NVMeDataTypeIdentify);
            WriteUInt32(buffer, protocolOffset + 8, NVME_IDENTIFY_CNS_SPECIFIC_NAMESPACE);
            WriteUInt32(buffer, protocolOffset + 12, namespaceId);
            WriteUInt32(buffer, protocolOffset + 16, StorageProtocolSpecificDataLength);
            WriteUInt32(buffer, protocolOffset + 20, NvmeNamespaceParser.IdentifyNamespaceLength);
            WriteUInt32(buffer, protocolOffset + 24, 0);
            WriteUInt32(buffer, protocolOffset + 28, 0);
            WriteUInt32(buffer, protocolOffset + 32, 0);
            WriteUInt32(buffer, protocolOffset + 36, 0);

            return buffer;
        }

        private static uint ReadUInt32(byte[] buffer, int offset) => BitConverter.ToUInt32(buffer, offset);

        private static void WriteUInt32(byte[] buffer, int offset, uint value)
        {
            buffer[offset] = (byte)(value & 0xFF);
            buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
            buffer[offset + 2] = (byte)((value >> 16) & 0xFF);
            buffer[offset + 3] = (byte)((value >> 24) & 0xFF);
        }

        private static void WriteDiagnosticLog(string devicePath, uint namespaceId, bool success, int win32Error, uint bytesReturned,
            uint descriptorVersion, uint descriptorSize, uint returnedProtocolDataLength)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PIXINIT", "SsdUtility", "logs");
                Directory.CreateDirectory(dir);
                using var sw = new StreamWriter(Path.Combine(dir, "nvme_io.log"), true);
                sw.WriteLine($"[{DateTime.UtcNow:O}] Device: {devicePath}");
                sw.WriteLine(" Operation: NVMe Identify Namespace");
                sw.WriteLine($" IOCTL: 0x{IOCTL_STORAGE_QUERY_PROPERTY:X}");
                sw.WriteLine($" PropertyId: {StorageDeviceProtocolSpecificProperty} QueryType: {PropertyStandardQuery}");
                sw.WriteLine($" ProtocolType: {ProtocolTypeNvme} DataType: {NVMeDataTypeIdentify} RequestValue: {NVME_IDENTIFY_CNS_SPECIFIC_NAMESPACE}");
                sw.WriteLine($" ProtocolDataRequestSubValue: {namespaceId} ProtocolDataRequestSubValue2: 0 ProtocolDataRequestSubValue3: 0 ProtocolDataRequestSubValue4: 0");
                sw.WriteLine($" ProtocolDataOffset: {StorageProtocolSpecificDataLength} ProtocolDataLength: {NvmeNamespaceParser.IdentifyNamespaceLength}");
                sw.WriteLine($" DescriptorVersion: {descriptorVersion} DescriptorSize: {descriptorSize} ReturnedProtocolDataLength: {returnedProtocolDataLength}");
                sw.WriteLine($" InBufferSize: {StoragePropertyQueryHeaderLength + StorageProtocolSpecificDataLength + NvmeNamespaceParser.IdentifyNamespaceLength} OutBufferSize: {StoragePropertyQueryHeaderLength + StorageProtocolSpecificDataLength + NvmeNamespaceParser.IdentifyNamespaceLength}");
                sw.WriteLine($" Result: Success={success} Win32Error={win32Error} BytesReturned={bytesReturned}");
                sw.WriteLine(new string('-', 80));
            }
            catch
            {
                // Keep low-level diagnostics best-effort so live hardware reads are not blocked.
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(string lpFileName, uint dwDesiredAccess, FileShare dwShareMode,
            IntPtr lpSecurityAttributes, FileMode dwCreationDisposition, FileAttributes dwFlagsAndAttributes, IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool DeviceIoControl(SafeFileHandle hDevice, uint dwIoControlCode, byte[] lpInBuffer,
            uint nInBufferSize, byte[] lpOutBuffer, uint nOutBufferSize, out uint lpBytesReturned, IntPtr lpOverlapped);
    }
}
