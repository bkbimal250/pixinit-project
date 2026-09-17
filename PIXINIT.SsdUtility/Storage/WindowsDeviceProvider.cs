using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using PIXINIT.SsdUtility.Interfaces;

namespace PIXINIT.SsdUtility.Storage
{
    /// <summary>
    /// WMI-based provider that enumerates physical disks using the
    /// Microsoft.Storage WMI provider. This is a direct migration of the
    /// enumeration logic previously embedded in MainWindow.
    /// </summary>
    public sealed class WindowsDeviceProvider : IStorageDeviceProvider
    {
        /// <summary>
        /// Asynchronously enumerates physical disks using WMI and returns
        /// a list of SsdDevice identity objects. Returns an empty list on
        /// error to allow the UI to handle 'No devices'.
        /// </summary>
        public Task<List<SsdDevice>> GetDevicesAsync()
        {
            return Task.Run(() =>
            {
                try
                {
                    return GetPhysicalDisks();
                }
                catch
                {
                    // Swallow WMI exceptions here and return empty list.
                    // The UI will show appropriate messaging.
                    return new List<SsdDevice>();
                }
            });
        }

        // The following methods were moved from MainWindow to centralize
        // storage enumeration logic and keep MainWindow focused on UI.
        private static List<SsdDevice> GetPhysicalDisks()
        {
            var disks = new List<SsdDevice>();

            try
            {
                AddStoragePhysicalDisks(disks);
                EnrichCimDiskDriveDetails(disks);
            }
            catch (ManagementException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }

            if (disks.Count == 0)
            {
                AddCimDiskDrives(disks);
            }

            return disks
                .OrderByDescending(d => d.MediaType == 4)
                .ThenBy(d => d.PhysicalDriveNumber ?? int.MaxValue)
                .ThenBy(d => d.Model)
                .ToList();
        }

        private static void AddStoragePhysicalDisks(List<SsdDevice> disks)
        {
            var scope = new ManagementScope(@"\\.\ROOT\Microsoft\Windows\Storage");
            scope.Connect();

            var query = new ObjectQuery(
                "SELECT DeviceId, FriendlyName, SerialNumber, " +
                "FirmwareVersion, Size, BusType, MediaType, " +
                "HealthStatus FROM MSFT_PhysicalDisk");

            using var searcher = new ManagementObjectSearcher(scope, query);
            using var results = searcher.Get();

            foreach (ManagementObject disk in results)
            {
                string deviceId = GetText(disk, "DeviceId");
                int? driveNumber = TryGetPhysicalDriveNumber(deviceId);

                disks.Add(new SsdDevice
                {
                    DeviceId = deviceId,
                    PhysicalDriveNumber = driveNumber,
                    PnpDeviceId = string.Empty,
                    Model = GetText(disk, "FriendlyName"),
                    SerialNumber = GetText(disk, "SerialNumber"),
                    Firmware = GetText(disk, "FirmwareVersion"),
                    SizeBytes = GetNumber<ulong>(disk, "Size"),
                    BusType = GetNumber<ushort>(disk, "BusType"),
                    MediaType = GetNumber<ushort>(disk, "MediaType"),
                    HealthStatus = GetNumber<ushort>(disk, "HealthStatus")
                });
            }
        }

        private static void AddCimDiskDrives(List<SsdDevice> disks)
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT DeviceID, PNPDeviceID, Model, SerialNumber, FirmwareRevision, Size, InterfaceType, MediaType, Index, Status FROM Win32_DiskDrive");
            using var results = searcher.Get();

            foreach (ManagementObject disk in results)
            {
                string deviceId = GetText(disk, "DeviceID");
                int? driveNumber = GetNullableNumber<int>(disk, "Index") ?? TryGetPhysicalDriveNumber(deviceId);

                disks.Add(new SsdDevice
                {
                    DeviceId = deviceId,
                    PhysicalDriveNumber = driveNumber,
                    PnpDeviceId = GetText(disk, "PNPDeviceID"),
                    Model = GetText(disk, "Model"),
                    SerialNumber = GetText(disk, "SerialNumber"),
                    Firmware = GetText(disk, "FirmwareRevision"),
                    SizeBytes = GetNumber<ulong>(disk, "Size"),
                    BusType = MapInterfaceTypeToBusType(GetText(disk, "InterfaceType")),
                    MediaType = MapMediaType(GetText(disk, "MediaType"), GetText(disk, "Model")),
                    HealthStatus = MapStatusToHealthStatus(GetText(disk, "Status"))
                });
            }
        }

        private static void EnrichCimDiskDriveDetails(List<SsdDevice> disks)
        {
            if (disks.Count == 0)
            {
                return;
            }

            using var searcher = new ManagementObjectSearcher(
                "SELECT PNPDeviceID, Index FROM Win32_DiskDrive");
            using var results = searcher.Get();

            foreach (ManagementObject disk in results)
            {
                int? driveNumber = GetNullableNumber<int>(disk, "Index");
                if (!driveNumber.HasValue)
                {
                    continue;
                }

                SsdDevice? device = disks.FirstOrDefault(d => d.PhysicalDriveNumber == driveNumber.Value);
                if (device == null)
                {
                    continue;
                }

                device.PnpDeviceId = GetText(disk, "PNPDeviceID");
            }
        }

        private static string GetText(ManagementObject disk, string propertyName)
        {
            object? value = disk[propertyName];

            if (value == null)
            {
                return "Not available";
            }

            string? text = value.ToString()?.Trim();

            return string.IsNullOrWhiteSpace(text) ? "Not available" : text;
        }

        private static T GetNumber<T>(ManagementObject disk, string propertyName)
        {
            object? value = disk[propertyName];

            if (value == null)
            {
                return default!;
            }

            return (T)Convert.ChangeType(value, typeof(T));
        }

        private static T? GetNullableNumber<T>(ManagementObject disk, string propertyName)
            where T : struct
        {
            object? value = disk[propertyName];

            if (value == null)
            {
                return null;
            }

            return (T)Convert.ChangeType(value, typeof(T));
        }

        private static int? TryGetPhysicalDriveNumber(string? deviceId)
        {
            if (string.IsNullOrWhiteSpace(deviceId))
            {
                return null;
            }

            Match match = Regex.Match(deviceId, @"(?:PhysicalDrive)?(?<number>\d+)$", RegexOptions.IgnoreCase);
            return match.Success && int.TryParse(match.Groups["number"].Value, out int number)
                ? number
                : null;
        }

        private static ushort MapInterfaceTypeToBusType(string interfaceType)
        {
            return interfaceType.Trim().ToUpperInvariant() switch
            {
                "IDE" => 3,
                "SCSI" => 1,
                "USB" => 7,
                "1394" => 4,
                _ => 0
            };
        }

        private static ushort MapMediaType(string mediaType, string model)
        {
            string text = $"{mediaType} {model}";
            if (text.Contains("SSD", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("NVMe", StringComparison.OrdinalIgnoreCase))
            {
                return 4;
            }

            if (text.Contains("HDD", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("Fixed hard disk", StringComparison.OrdinalIgnoreCase))
            {
                return 3;
            }

            return 0;
        }

        private static ushort MapStatusToHealthStatus(string status)
        {
            return status.Trim().Equals("OK", StringComparison.OrdinalIgnoreCase) ? (ushort)0 : (ushort)5;
        }
    }
}
