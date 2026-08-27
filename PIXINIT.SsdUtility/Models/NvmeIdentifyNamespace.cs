using System;

namespace PIXINIT.SsdUtility.Models
{
    public sealed class NvmeIdentifyNamespace
    {
        public bool IsAvailable { get; set; }
        public string? ErrorMessage { get; set; }

        public uint NamespaceId { get; set; }
        public ulong? NamespaceSize { get; set; }
        public ulong? NamespaceCapacity { get; set; }
        public ulong? NamespaceUtilization { get; set; }
        public ulong? NamespaceSizeBytes { get; set; }
        public ulong? NamespaceCapacityBytes { get; set; }
        public ulong? NamespaceUtilizationBytes { get; set; }
        public byte? NamespaceFeatures { get; set; }
        public byte? NumberOfLbaFormats { get; set; }
        public byte? FormattedLbaSize { get; set; }
        public ushort? MetadataSize { get; set; }
        public byte? ProtectionInformation { get; set; }
        public uint? LbaDataSize { get; set; }
        public byte? LbaFormat { get; set; }
        public ulong? CapacityDifferenceBytes { get; set; }
        public string CapacityConsistencyStatus { get; set; } = "Not Checked";

        public byte[]? RawIdentifyNamespace { get; set; }
    }
}
