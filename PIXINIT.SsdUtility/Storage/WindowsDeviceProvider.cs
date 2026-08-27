using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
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
                var device = new SsdDevice
                {
                    DeviceId = GetText(disk, "DeviceId"),
                    Model = GetText(disk, "FriendlyName"),
                    SerialNumber = GetText(disk, "SerialNumber"),
                    Firmware = GetText(disk, "FirmwareVersion"),
                    SizeBytes = GetNumber<ulong>(disk, "Size"),
                    BusType = GetNumber<ushort>(disk, "BusType"),
                    MediaType = GetNumber<ushort>(disk, "MediaType"),
                    HealthStatus = GetNumber<ushort>(disk, "HealthStatus")
                };

                disks.Add(device);
            }

            return disks
                .OrderByDescending(d => d.MediaType == 4)
                .ThenBy(d => d.Model)
                .ToList();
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
    }
}
