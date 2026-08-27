using System;

namespace PIXINIT.SsdUtility.Data
{
    public sealed class TestSessionRecord
    {
        public long Id { get; set; }
        public string SessionId { get; set; } = string.Empty;
        public long DeviceId { get; set; }
        public long? TestStationId { get; set; }
        public DateTimeOffset StartedAt { get; set; }
        public DateTimeOffset? CompletedAt { get; set; }
        public string ApplicationVersion { get; set; } = string.Empty;
        public string StorageEngineVersion { get; set; } = string.Empty;
        public string HealthEngineVersion { get; set; } = string.Empty;
        public string ProfileVersion { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string FinalResult { get; set; } = string.Empty;
    }

    public sealed class SessionHistoryItem
    {
        public long Id { get; set; }
        public string SessionId { get; set; } = string.Empty;
        public string Date { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string SerialNumber { get; set; } = string.Empty;
        public string Firmware { get; set; } = string.Empty;
        public ulong CapacityBytes { get; set; }
        public double? TemperatureCelsius { get; set; }
        public string Temperature { get; set; } = string.Empty;
        public string HostWritesBytes { get; set; } = string.Empty;
        public string PowerOnHours { get; set; } = string.Empty;
        public string NvmeHealth { get; set; } = string.Empty;
        public string Result { get; set; } = string.Empty;
    }

    public sealed class SessionDetails
    {
        public SessionHistoryItem History { get; set; } = new();
        public string InterfaceType { get; set; } = string.Empty;
        public string Vendor { get; set; } = string.Empty;
        public string ControllerId { get; set; } = string.Empty;
        public string NvmeVersion { get; set; } = string.Empty;
        public string NamespaceCount { get; set; } = string.Empty;
        public string NamespaceId { get; set; } = string.Empty;
        public string NamespaceSize { get; set; } = string.Empty;
        public string NamespaceCapacity { get; set; } = string.Empty;
        public string NamespaceUtilization { get; set; } = string.Empty;
        public string LbaFormat { get; set; } = string.Empty;
        public string AvailableSpare { get; set; } = string.Empty;
        public string PercentageUsed { get; set; } = string.Empty;
        public string HostReadsBytes { get; set; } = string.Empty;
        public string PowerCycles { get; set; } = string.Empty;
        public string UnsafeShutdowns { get; set; } = string.Empty;
        public string MediaErrors { get; set; } = string.Empty;
        public string CriticalWarning { get; set; } = string.Empty;
        public string CompletedAt { get; set; } = string.Empty;
        public string ApplicationVersion { get; set; } = string.Empty;
        public string ProfileVersion { get; set; } = string.Empty;
        public string ProductProfileId { get; set; } = string.Empty;
        public string RatedTbw { get; set; } = string.Empty;
        public string TbwUsed { get; set; } = string.Empty;
        public string TbwRemaining { get; set; } = string.Empty;
        public string TbwUsedPercent { get; set; } = string.Empty;
        public string TbwRemainingPercent { get; set; } = string.Empty;
        public string TbwStatus { get; set; } = string.Empty;
    }
}
