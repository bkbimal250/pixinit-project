using System;
using System.Buffers.Binary;
using PIXINIT.SsdUtility.Models;

namespace PIXINIT.SsdUtility.Storage
{
    public static class NvmeNamespaceParser
    {
        public const int IdentifyNamespaceLength = 4096;
        private const int LbaFormatTableOffset = 128;
        private const int LbaFormatEntryLength = 4;

        public static NvmeIdentifyNamespace Parse(ReadOnlySpan<byte> payload, uint namespaceId)
        {
            if (payload.Length < IdentifyNamespaceLength)
            {
                throw new ArgumentException("NVMe Identify Namespace payload must be at least 4096 bytes.", nameof(payload));
            }

            byte nlbafRaw = payload[25];
            byte flbas = payload[26];
            byte selectedFormat = (byte)(flbas & 0x0F);
            int selectedOffset = LbaFormatTableOffset + selectedFormat * LbaFormatEntryLength;

            ushort metadataSize = ReadUInt16(payload, selectedOffset);
            byte lbaDataSizePower = payload[selectedOffset + 2];
            uint? lbaDataSize = lbaDataSizePower < 32 ? 1u << lbaDataSizePower : null;

            ulong rawSize = ReadUInt64(payload, 0);
            ulong rawCapacity = ReadUInt64(payload, 8);
            ulong rawUtilization = ReadUInt64(payload, 16);
            ulong? sizeBytes = MultiplyBlocks(rawSize, lbaDataSize);
            ulong? capacityBytes = MultiplyBlocks(rawCapacity, lbaDataSize);
            ulong? utilizationBytes = MultiplyBlocks(rawUtilization, lbaDataSize);

            return new NvmeIdentifyNamespace
            {
                IsAvailable = true,
                NamespaceId = namespaceId,
                NamespaceSize = rawSize,
                NamespaceCapacity = rawCapacity,
                NamespaceUtilization = rawUtilization,
                NamespaceSizeBytes = sizeBytes,
                NamespaceCapacityBytes = capacityBytes,
                NamespaceUtilizationBytes = utilizationBytes,
                NamespaceFeatures = payload[24],
                NumberOfLbaFormats = (byte)((nlbafRaw & 0x0F) + 1),
                FormattedLbaSize = flbas,
                MetadataSize = metadataSize,
                ProtectionInformation = payload[29],
                LbaDataSize = lbaDataSize,
                LbaFormat = selectedFormat,
                RawIdentifyNamespace = payload.Slice(0, IdentifyNamespaceLength).ToArray()
            };
        }

        private static ulong? MultiplyBlocks(ulong blockCount, uint? lbaDataSize)
        {
            if (!lbaDataSize.HasValue)
            {
                return null;
            }

            ulong blockSize = lbaDataSize.Value;
            return blockSize == 0 || blockCount > ulong.MaxValue / blockSize ? null : blockCount * blockSize;
        }

        private static ushort ReadUInt16(ReadOnlySpan<byte> payload, int offset) =>
            BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(offset, 2));

        private static ulong ReadUInt64(ReadOnlySpan<byte> payload, int offset) =>
            BinaryPrimitives.ReadUInt64LittleEndian(payload.Slice(offset, 8));
    }
}
