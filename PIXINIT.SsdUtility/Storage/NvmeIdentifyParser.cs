using System;
using System.Buffers.Binary;
using System.Text;
using PIXINIT.SsdUtility.Models;

namespace PIXINIT.SsdUtility.Storage
{
    public static class NvmeIdentifyParser
    {
        public const int IdentifyControllerLength = 4096;

        public static NvmeIdentifyController ParseController(ReadOnlySpan<byte> payload)
        {
            if (payload.Length < IdentifyControllerLength)
            {
                throw new ArgumentException("NVMe Identify Controller payload must be at least 4096 bytes.", nameof(payload));
            }

            return new NvmeIdentifyController
            {
                IsAvailable = true,
                VendorId = ReadUInt16(payload, 0),
                SubsystemVendorId = ReadUInt16(payload, 2),
                SerialNumber = ReadAscii(payload, 4, 20),
                ModelNumber = ReadAscii(payload, 24, 40),
                FirmwareRevision = ReadAscii(payload, 64, 8),
                RecommendedArbitrationBurst = payload[72],
                IeeeOuiIdentifier = $"{payload[75]:X2}-{payload[74]:X2}-{payload[73]:X2}",
                ControllerMultiPathIoAndNamespaceSharing = payload[76],
                MaximumDataTransferSize = payload[77],
                ControllerId = ReadUInt16(payload, 78),
                NvmeVersion = ParseVersion(ReadUInt32(payload, 80)),
                OptionalAdminCommandSupport = ReadUInt16(payload, 256),
                FirmwareUpdates = payload[260],
                LogPageAttributes = payload[261],
                ErrorLogPageEntries = payload[262],
                NumberOfPowerStatesSupport = payload[263],
                WarningCompositeTemperatureThresholdKelvin = ReadUInt16(payload, 266),
                CriticalCompositeTemperatureThresholdKelvin = ReadUInt16(payload, 268),
                TotalNvmCapacityBytesLow = ReadUInt32(payload, 280),
                UnallocatedNvmCapacityBytesLow = ReadUInt32(payload, 296),
                SubmissionQueueEntrySize = payload[512],
                CompletionQueueEntrySize = payload[513],
                NumberOfNamespaces = ReadUInt32(payload, 516),
                OptionalNvmCommandSupport = ReadUInt16(payload, 520),
                VolatileWriteCache = payload[525],
                RawIdentifyPayload = payload.Slice(0, IdentifyControllerLength).ToArray()
            };
        }

        private static string ReadAscii(ReadOnlySpan<byte> payload, int offset, int length) =>
            Encoding.ASCII.GetString(payload.Slice(offset, length)).Trim();

        private static ushort ReadUInt16(ReadOnlySpan<byte> payload, int offset) =>
            BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(offset, 2));

        private static uint ReadUInt32(ReadOnlySpan<byte> payload, int offset) =>
            BinaryPrimitives.ReadUInt32LittleEndian(payload.Slice(offset, 4));

        private static Version ParseVersion(uint value)
        {
            int major = (int)((value >> 16) & 0xFFFF);
            int minor = (int)((value >> 8) & 0xFF);
            int tertiary = (int)(value & 0xFF);
            return new Version(major, minor, tertiary);
        }
    }
}
