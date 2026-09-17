namespace PIXINIT.SsdUtility
{
    public sealed class SsdDevice
    {
        public string DeviceId { get; set; } = string.Empty;
        public int? PhysicalDriveNumber { get; set; }
        public string PnpDeviceId { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string SerialNumber { get; set; } = string.Empty;
        public string Firmware { get; set; } = string.Empty;
        public ulong SizeBytes { get; set; }
        public ushort BusType { get; set; }
        public ushort MediaType { get; set; }
        public ushort HealthStatus { get; set; }

        public string Capacity => $"{SizeBytes / 1_000_000_000d:0.##} GB";

        public string InterfaceName =>
            BusType switch
            {
                1 => "SCSI",
                2 => "ATAPI",
                3 => "ATA",
                4 => "IEEE 1394",
                6 => "Fibre Channel",
                7 => "USB",
                8 => "RAID",
                9 => "iSCSI",
                10 => "SAS",
                11 => "SATA",
                12 => "SD",
                13 => "MMC",
                15 => "Virtual",
                16 => "Storage Spaces",
                17 => "NVMe",
                _ => "Unknown"
            };

        public bool IsNvme => BusType == 17;

        public bool UsesSmartTelemetry => !IsNvme;

        public bool IsRotational => MediaType == 3;

        public bool IsSolidState => MediaType is 4 or 5;

        public string MediaTypeName =>
            MediaType switch
            {
                3 => "HDD",
                4 => "SSD",
                5 => "Storage Class Memory",
                _ => "Unspecified"
            };

        public string HealthStatusName =>
            HealthStatus switch
            {
                0 => "Healthy",
                1 => "Warning",
                2 => "Unhealthy",
                5 => "Unknown",
                _ => "Unknown"
            };

        public string DeviceClassName =>
            MediaTypeName == "Unspecified"
                ? InterfaceName
                : $"{InterfaceName} {MediaTypeName}";

        public string TelemetryModeName => IsNvme ? "NVMe" : "SMART";

        public string DevicePath =>
            PhysicalDriveNumber.HasValue
                ? $@"\\.\PhysicalDrive{PhysicalDriveNumber.Value}"
                : DeviceId;

        public string DisplayName => $"{Model} - {Capacity} - {InterfaceName}";
    }
}
