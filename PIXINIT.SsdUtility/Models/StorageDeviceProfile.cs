using System.Numerics;

namespace PIXINIT.SsdUtility.Models
{
    public sealed class StorageDeviceProfile
    {
        public string Model { get; set; } = string.Empty;
        public string SerialNumber { get; set; } = string.Empty;
        public string Firmware { get; set; } = string.Empty;
        public ulong CapacityBytes { get; set; }
        public string InterfaceType { get; set; } = string.Empty;
        public ushort BusType { get; set; }
        public string DevicePath { get; set; } = string.Empty;
        public int PhysicalDriveNumber { get; set; }

        public ushort? VendorId { get; set; }
        public ushort? SubsystemVendorId { get; set; }
        public ushort? ControllerId { get; set; }
        public string NvmeVersion { get; set; } = string.Empty;
        public uint? NamespaceCount { get; set; }
        public byte? MaximumDataTransferSize { get; set; }

        public uint? NamespaceId { get; set; }
        public ulong? NamespaceSize { get; set; }
        public ulong? NamespaceCapacity { get; set; }
        public ulong? NamespaceUtilization { get; set; }
        public ulong? NamespaceSizeBytes { get; set; }
        public ulong? NamespaceCapacityBytes { get; set; }
        public ulong? NamespaceUtilizationBytes { get; set; }
        public uint? LbaDataSize { get; set; }
        public ushort? MetadataSize { get; set; }
        public byte? LbaFormat { get; set; }
        public ulong? CapacityDifferenceBytes { get; set; }
        public string CapacityConsistencyStatus { get; set; } = "Not Checked";

        public byte? CriticalWarning { get; set; }
        public double? TemperatureCelsius { get; set; }
        public byte? AvailableSparePercent { get; set; }
        public byte? PercentageUsed { get; set; }
        public BigInteger? HostReadsBytes { get; set; }
        public BigInteger? HostWritesBytes { get; set; }
        public UInt128? PowerCycles { get; set; }
        public UInt128? PowerOnHours { get; set; }
        public UInt128? UnsafeShutdowns { get; set; }
        public UInt128? MediaErrors { get; set; }

        public byte[]? RawHealthLog { get; set; }
        public byte[]? RawIdentifyController { get; set; }
        public byte[]? RawIdentifyNamespace { get; set; }
    }
}
