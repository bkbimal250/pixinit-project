using PIXINIT.SsdUtility.Models;

namespace PIXINIT.SsdUtility.Services
{
    public static class StorageDeviceProfileBuilder
    {
        public static StorageDeviceProfile Build(SsdDevice device, int physicalDriveNumber,
            NvmeIdentifyController? controller, NvmeIdentifyNamespace? ns, NvmeHealthSnapshot? health)
        {
            ulong? namespaceBytes = ns?.NamespaceSizeBytes;
            ulong? capacityDifference = CalculateDifference(device.SizeBytes, namespaceBytes);
            return new StorageDeviceProfile
            {
                Model = FirstNonEmpty(controller?.ModelNumber, device.Model),
                SerialNumber = FirstNonEmpty(controller?.SerialNumber, device.SerialNumber),
                Firmware = FirstNonEmpty(controller?.FirmwareRevision, device.Firmware),
                CapacityBytes = device.SizeBytes,
                InterfaceType = device.InterfaceName,
                BusType = device.BusType,
                DevicePath = $"\\\\.\\PhysicalDrive{physicalDriveNumber}",
                PhysicalDriveNumber = physicalDriveNumber,
                VendorId = controller?.VendorId,
                SubsystemVendorId = controller?.SubsystemVendorId,
                ControllerId = controller?.ControllerId,
                NvmeVersion = controller?.NvmeVersion?.ToString() ?? string.Empty,
                NamespaceCount = controller?.NumberOfNamespaces,
                MaximumDataTransferSize = controller?.MaximumDataTransferSize,
                NamespaceId = ns?.NamespaceId,
                NamespaceSize = ns?.NamespaceSize,
                NamespaceCapacity = ns?.NamespaceCapacity,
                NamespaceUtilization = ns?.NamespaceUtilization,
                NamespaceSizeBytes = ns?.NamespaceSizeBytes,
                NamespaceCapacityBytes = ns?.NamespaceCapacityBytes,
                NamespaceUtilizationBytes = ns?.NamespaceUtilizationBytes,
                LbaDataSize = ns?.LbaDataSize,
                MetadataSize = ns?.MetadataSize,
                LbaFormat = ns?.LbaFormat,
                CapacityDifferenceBytes = capacityDifference,
                CapacityConsistencyStatus = EvaluateCapacityConsistency(device.SizeBytes, namespaceBytes, capacityDifference),
                CriticalWarning = health?.CriticalWarning,
                TemperatureCelsius = health?.TemperatureCelsius,
                AvailableSparePercent = health?.AvailableSparePercent,
                PercentageUsed = health?.PercentageUsed,
                HostReadsBytes = health?.HostReadsBytes,
                HostWritesBytes = health?.HostWritesBytes,
                PowerCycles = health?.PowerCycles,
                PowerOnHours = health?.PowerOnHours,
                UnsafeShutdowns = health?.UnsafeShutdowns,
                MediaErrors = health?.MediaAndDataIntegrityErrors,
                RawHealthLog = health?.RawLog,
                RawIdentifyController = controller?.RawIdentifyPayload,
                RawIdentifyNamespace = ns?.RawIdentifyNamespace
            };
        }

        private static ulong? CalculateDifference(ulong windowsCapacityBytes, ulong? namespaceCapacityBytes)
        {
            if (!namespaceCapacityBytes.HasValue)
            {
                return null;
            }

            return windowsCapacityBytes >= namespaceCapacityBytes.Value
                ? windowsCapacityBytes - namespaceCapacityBytes.Value
                : namespaceCapacityBytes.Value - windowsCapacityBytes;
        }

        private static string EvaluateCapacityConsistency(ulong windowsCapacityBytes, ulong? namespaceCapacityBytes, ulong? differenceBytes)
        {
            if (!namespaceCapacityBytes.HasValue || !differenceBytes.HasValue)
            {
                return "Not Checked";
            }

            // Decimal/binary conventions and driver rounding can create small capacity
            // differences. A two percent tolerance flags real mismatches without turning
            // normal reporting differences into failures.
            ulong tolerance = windowsCapacityBytes / 50;
            return differenceBytes.Value <= tolerance ? "Consistent" : "Review";
        }

        private static string FirstNonEmpty(params string?[] values)
        {
            foreach (string? value in values)
            {
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value.Trim();
                }
            }

            return string.Empty;
        }
    }
}
