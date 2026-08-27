using System;

namespace PIXINIT.SsdUtility.Models
{
    public sealed class NvmeIdentifyController
    {
        public bool IsAvailable { get; set; }
        public string? ErrorMessage { get; set; }

        public ushort? VendorId { get; set; }
        public ushort? SubsystemVendorId { get; set; }
        public string SerialNumber { get; set; } = string.Empty;
        public string ModelNumber { get; set; } = string.Empty;
        public string FirmwareRevision { get; set; } = string.Empty;
        public byte? RecommendedArbitrationBurst { get; set; }
        public string IeeeOuiIdentifier { get; set; } = string.Empty;
        public byte? ControllerMultiPathIoAndNamespaceSharing { get; set; }
        public byte? MaximumDataTransferSize { get; set; }
        public ushort? ControllerId { get; set; }
        public Version? NvmeVersion { get; set; }
        public ushort? OptionalAdminCommandSupport { get; set; }
        public byte? FirmwareUpdates { get; set; }
        public byte? LogPageAttributes { get; set; }
        public byte? ErrorLogPageEntries { get; set; }
        public byte? NumberOfPowerStatesSupport { get; set; }
        public ushort? WarningCompositeTemperatureThresholdKelvin { get; set; }
        public ushort? CriticalCompositeTemperatureThresholdKelvin { get; set; }
        public uint? TotalNvmCapacityBytesLow { get; set; }
        public uint? UnallocatedNvmCapacityBytesLow { get; set; }
        public byte? SubmissionQueueEntrySize { get; set; }
        public byte? CompletionQueueEntrySize { get; set; }
        public uint? NumberOfNamespaces { get; set; }
        public ushort? OptionalNvmCommandSupport { get; set; }
        public byte? VolatileWriteCache { get; set; }

        public byte[]? RawIdentifyPayload { get; set; }

        public bool SupportsSmartHealthLog => LogPageAttributes.HasValue;
        public bool SupportsNamespaceManagement => (OptionalAdminCommandSupport.GetValueOrDefault() & 0x0008) != 0;
        public bool SupportsFirmwareDownloadCommit => (OptionalAdminCommandSupport.GetValueOrDefault() & 0x0004) != 0;
        public bool HasVolatileWriteCache => (VolatileWriteCache.GetValueOrDefault() & 0x01) != 0;
    }
}
