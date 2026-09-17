using System;
using System.Numerics;

namespace PIXINIT.SsdUtility.Models
{
    /// <summary>
    /// Strongly-typed representation of NVMe SMART/Health information.
    /// All fields are nullable to represent unavailability on some devices.
    /// This snapshot preserves parsed values. Raw data should be stored
    /// separately by providers for future parsing.
    /// </summary>
    public sealed class NvmeHealthSnapshot
    {
        // Basic availability / status
        public bool IsAvailable { get; set; }
        public bool IsComplete { get; set; }
        public string? ErrorMessage { get; set; }
        public string HealthSource { get; set; } = "NVMe";
        public NvmeHealthStatus HealthStatus { get; set; } = NvmeHealthStatus.NotScanned;

        // NVMe SMART / Health fields
        public byte? CriticalWarning { get; set; }
        public uint? CriticalWarnings
        {
            get => CriticalWarning;
            set => CriticalWarning = value.HasValue ? checked((byte)value.Value) : null;
        }
        public double? TemperatureCelsius { get; set; }
        public byte? AvailableSparePercent { get; set; }
        public byte? AvailableSpareThresholdPercent { get; set; }
        public byte? PercentageUsed { get; set; }

        // NVMe lifetime counters are 128-bit little-endian integers. Keep them wide so
        // real devices with large counters are never silently truncated.
        public UInt128? DataUnitsReadRaw { get; set; }
        public UInt128? DataUnitsWrittenRaw { get; set; }
        public UInt128? HostReadCommands { get; set; }
        public UInt128? HostWriteCommands { get; set; }
        public UInt128? ControllerBusyTime { get; set; }

        // Converted host metrics (in bytes)
        public BigInteger? HostReadsBytes { get; set; }
        public BigInteger? HostWritesBytes { get; set; }

        public UInt128? PowerCycles { get; set; }
        public UInt128? PowerOnHours { get; set; }
        public UInt128? UnsafeShutdowns { get; set; }

        public UInt128? MediaAndDataIntegrityErrors { get; set; }
        public UInt128? ErrorInformationLogEntries { get; set; }

        // Optional thermal runtime fields (in minutes per NVMe spec)
        public uint? WarningCompositeTemperatureTime { get; set; }
        public uint? CriticalCompositeTemperatureTime { get; set; }
        public double?[] TemperatureSensorsCelsius { get; set; } = new double?[8];

        // Raw response preserved for debugging / future parsing
        public byte[]? RawLog { get; set; }
    }

    public enum NvmeHealthStatus
    {
        NotScanned,
        Unavailable,
        Healthy,
        Warning,
        Critical
    }
}
