using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PIXINIT.SsdUtility.Data;
using PIXINIT.SsdUtility.Models;
using PIXINIT.SsdUtility.Services;

namespace PIXINIT.SsdUtility
{
    public partial class MainWindow : Window
    {
        // Storage provider used for device enumeration and later health calls.
        // Using the abstraction allows swapping in SATA/NVMe specific providers
        // in the future without changing UI logic.
        private readonly Interfaces.IStorageDeviceProvider _deviceProvider =
            new Storage.WindowsDeviceProvider();
        // NVMe health provider (isolated storage layer). Implementations
        // will query the controller for the SMART/Health Information Log.
        private readonly Interfaces.INvmeHealthProvider _nvmeHealthProvider =
            new Storage.NvmeHealthProvider();
        private readonly Interfaces.INvmeIdentifyProvider _nvmeIdentifyProvider =
            new Storage.NvmeIdentifyProvider();
        private readonly Interfaces.INvmeNamespaceProvider _nvmeNamespaceProvider =
            new Storage.NvmeNamespaceProvider();
        private readonly Storage.SmartHealthProvider _smartHealthProvider =
            new Storage.SmartHealthProvider();
        private readonly ITestSessionService _testSessionService =
            new TestSessionService();
        private readonly ITestStationService _testStationService =
            new TestStationService();
        private readonly ITbwCalculator _tbwCalculator =
            new TbwCalculator();
        private bool _databaseAvailable;
        private bool _syncingProtocolSelection;

        public MainWindow()
        {
            InitializeComponent();
            _ = InitializeDatabaseAndHistoryAsync();
        }

        private async Task InitializeDatabaseAndHistoryAsync()
        {
            try
            {
                await _testSessionService.InitializeAsync();
                _databaseAvailable = true;
                int deletedSessions = await _testSessionService.DeleteHistoryOlderThanAsync(TestSessionService.DefaultHistoryRetention);
                if (deletedSessions > 0)
                {
                    SessionDetailsText.Text = $"{deletedSessions} test history item(s) older than 2 days were automatically cleared.";
                }

                await RefreshHistoryAsync();
            }
            catch (Exception ex)
            {
                _databaseAvailable = false;
                SessionDetailsText.Text = $"Database unavailable.{Environment.NewLine}{ex.Message}";
            }
        }

        private async void ScanButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            await LoadPhysicalDisksAsync();
        }

        private void AboutButton_Click(object sender, RoutedEventArgs e)
        {
            var aboutWindow = new AboutWindow
            {
                Owner = this
            };
            aboutWindow.ShowDialog();
        }

        private async Task LoadPhysicalDisksAsync()
        {
            try
            {
                SetScanningState(true);

                // Use the provider abstraction to enumerate devices.
                List<SsdDevice> disks =
                    await _deviceProvider.GetDevicesAsync();

                DriveSelector.ItemsSource = disks;
                PopulateProtocolDriveTabs(disks);

                if (disks.Count == 0)
                {
                    OverallStatusValue.Text =
                        "No physical drive detected";

                    OverallStatusValue.Foreground =
                        Brushes.OrangeRed;

                    SystemStatusText.Text = "No Drive";
                    SystemStatusText.Foreground =
                        Brushes.OrangeRed;
                    DriveSelector.SelectedItem = null;

                    return;
                }

                DriveSelector.SelectedIndex = 0;

                SystemStatusText.Text =
                    $"{disks.Count} Drive(s) Found";

                SystemStatusText.Foreground =
                    Brushes.LightGreen;
            }
            catch (ManagementException exception)
            {
                ShowDetectionError(
                    $"Windows storage query failed:\n\n{exception.Message}");
            }
            catch (UnauthorizedAccessException)
            {
                ShowDetectionError(
                    "Administrator permission is required.\n\n" +
                    "Close the application and run it as Administrator.");
            }
            catch (Exception exception)
            {
                ShowDetectionError(
                    $"SSD detection failed:\n\n{exception.Message}");
            }
            finally
            {
                SetScanningState(false);
            }
        }

        private void SetScanningState(bool isScanning)
        {
            ScanButton.IsEnabled = !isScanning;

            ScanButton.Content =
                isScanning ? "Scanning..." : "Scan Drives";

            if (isScanning)
            {
                SystemStatusText.Text = "Scanning";
                SystemStatusText.Foreground =
                    Brushes.Orange;

                OverallStatusValue.Text =
                    "Reading physical drives...";

                OverallStatusValue.Foreground =
                    Brushes.DarkOrange;
            }
        }

        private void ShowDetectionError(string message)
        {
            OverallStatusValue.Text = "Scan failed";
            OverallStatusValue.Foreground =
                Brushes.OrangeRed;

            SystemStatusText.Text = "Error";
            SystemStatusText.Foreground =
                Brushes.OrangeRed;

            MessageBox.Show(
                message,
                "PIXINIT SSD Detection Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }

        // Storage enumeration logic moved to WindowsDeviceProvider to
        // keep UI code focused on presentation and interaction.

        private void PopulateProtocolDriveTabs(IReadOnlyList<SsdDevice> disks)
        {
            List<SsdDevice> nvmeDrives = disks.Where(d => d.IsNvme).ToList();
            List<SsdDevice> smartDrives = disks.Where(d => !d.IsNvme).ToList();

            _syncingProtocolSelection = true;
            try
            {
                NvmeDriveList.ItemsSource = nvmeDrives;
                SmartDriveList.ItemsSource = smartDrives;
                NvmeDriveList.SelectedItem = null;
                SmartDriveList.SelectedItem = null;
            }
            finally
            {
                _syncingProtocolSelection = false;
            }

            NvmeTabHeader.Text = $"NVMe ({nvmeDrives.Count})";
            SmartTabHeader.Text = $"SATA / SMART ({smartDrives.Count})";
            NoNvmeText.Visibility = nvmeDrives.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            NoSmartText.Visibility = smartDrives.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            if (nvmeDrives.Count == 0 && smartDrives.Count > 0)
            {
                DriveCategoryTabs.SelectedIndex = 1;
            }
            else
            {
                DriveCategoryTabs.SelectedIndex = 0;
            }
        }

        private void ProtocolDriveList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_syncingProtocolSelection)
            {
                return;
            }

            if (sender is not ListBox list || list.SelectedItem is not SsdDevice disk)
            {
                return;
            }

            _syncingProtocolSelection = true;
            try
            {
                if (!ReferenceEquals(list, NvmeDriveList))
                {
                    NvmeDriveList.SelectedItem = null;
                }

                if (!ReferenceEquals(list, SmartDriveList))
                {
                    SmartDriveList.SelectedItem = null;
                }
            }
            finally
            {
                _syncingProtocolSelection = false;
            }

            DriveSelector.SelectedItem = disk;
        }

        private async void DriveSelector_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (DriveSelector.SelectedItem is not SsdDevice disk)
            {
                return;
            }

            SyncProtocolSelection(disk);
            ShowSelectedDisk(disk);

            int? physicalDriveNumber = disk.PhysicalDriveNumber;
            if (!physicalDriveNumber.HasValue)
            {
                SetNvmeHealthUnavailable("Physical drive number is unavailable for this Windows storage device.");
                return;
            }

            int physicalIndex = physicalDriveNumber.Value;
            NvmeIdentifyController? identify = null;
            NvmeIdentifyNamespace? ns = null;
            NvmeHealthSnapshot? snapshot;

            if (!disk.UsesSmartTelemetry)
            {
                identify = await _nvmeIdentifyProvider.GetIdentifyControllerAsync(physicalIndex, System.Threading.CancellationToken.None);
                uint namespaceId = 1;
                ns = await _nvmeNamespaceProvider.GetIdentifyNamespaceAsync(physicalIndex, namespaceId, System.Threading.CancellationToken.None);
                snapshot = await _nvmeHealthProvider.GetHealthAsync(physicalIndex, System.Threading.CancellationToken.None);
            }
            else
            {
                snapshot = await _smartHealthProvider.GetHealthAsync(disk, System.Threading.CancellationToken.None);
            }

            if (snapshot == null || !snapshot.IsAvailable)
            {
                SetNvmeHealthUnavailable(snapshot?.ErrorMessage);
            }
            else
            {
                ShowNvmeHealth(snapshot);
            }

            if (!disk.UsesSmartTelemetry)
            {
                ShowNvmeIdentify(identify, disk);
                ShowNvmeNamespace(ns, disk);
            }
            else
            {
                ShowNonNvmeProtocolDetails();
            }

            await SaveSessionAsync(disk, physicalIndex, identify, ns, snapshot);
        }

        private void SyncProtocolSelection(SsdDevice disk)
        {
            _syncingProtocolSelection = true;
            try
            {
                NvmeDriveList.SelectedItem = disk.IsNvme ? disk : null;
                SmartDriveList.SelectedItem = disk.IsNvme ? null : disk;
                DriveCategoryTabs.SelectedIndex = disk.IsNvme ? 0 : 1;
            }
            finally
            {
                _syncingProtocolSelection = false;
            }
        }

        private void ShowSelectedDisk(SsdDevice disk)
        {
            ModelValue.Text = disk.Model;
            SerialValue.Text = disk.SerialNumber;
            FirmwareValue.Text = disk.Firmware;

            InterfaceValue.Text =
                $"{disk.InterfaceName} / {disk.MediaTypeName}";

            CapacityValue.Text = disk.Capacity;
            DeviceIdValue.Text = disk.DevicePath;
            ProtocolHealthTitle.Text = $"{disk.TelemetryModeName} Health";
            ProtocolTemperatureTitle.Text = $"{disk.TelemetryModeName} temperature";

            HealthValue.Text = disk.HealthStatusName;
            OverallStatusValue.Text =
                disk.HealthStatusName;

            Brush statusColor =
                disk.HealthStatusName switch
                {
                    "Healthy" => Brushes.SeaGreen,
                    "Warning" => Brushes.DarkOrange,
                    "Unhealthy" => Brushes.OrangeRed,
                    _ => Brushes.Gray
                };

            HealthValue.Foreground = statusColor;
            OverallStatusValue.Foreground = statusColor;

            TemperatureValue.Text = "N/A";
            HostWritesValue.Text = "N/A";
            TbwRemainingValue.Text = "N/A";
            PowerOnHoursValue.Text = "N/A";
            ResetNvmeDetails();
            ResetIdentifyDetails();
        }

        private void ShowNvmeHealth(NvmeHealthSnapshot snapshot)
        {
            ProtocolHealthTitle.Text = string.IsNullOrWhiteSpace(snapshot.HealthSource) ? "Drive Health" : $"{snapshot.HealthSource} Health";
            ProtocolTemperatureTitle.Text = string.IsNullOrWhiteSpace(snapshot.HealthSource) ? "Drive temperature" : $"{snapshot.HealthSource} temperature";
            NvmeHealthStatus.Text = snapshot.HealthStatus.ToString();
            NvmeHealthStatus.Foreground = GetNvmeStatusBrush(snapshot.HealthStatus);

            string temperature = DisplayFormatters.FormatTemperature(snapshot.TemperatureCelsius);
            string hostWrites = DisplayFormatters.FormatDecimalBytes(snapshot.HostWritesBytes);

            NvmeTemperatureValue.Text = temperature;
            NvmeHostWritesValue.Text = hostWrites;
            TemperatureValue.Text = temperature;
            HostWritesValue.Text = hostWrites;
            PowerOnHoursValue.Text = DisplayFormatters.FormatHours(snapshot.PowerOnHours);

            AvailableSpareValue.Text = DisplayFormatters.FormatPercent(snapshot.AvailableSparePercent);
            PercentageUsedValue.Text = DisplayFormatters.FormatPercent(snapshot.PercentageUsed);
            PowerCyclesValue.Text = DisplayFormatters.FormatCounter(snapshot.PowerCycles);
            UnsafeShutdownsValue.Text = DisplayFormatters.FormatCounter(snapshot.UnsafeShutdowns);
            MediaErrorsValue.Text = DisplayFormatters.FormatCounter(snapshot.MediaAndDataIntegrityErrors);
            CriticalWarningValue.Text = snapshot.CriticalWarning.HasValue ? $"0x{snapshot.CriticalWarning.Value:X2}" : "N/A";
            RawPayloadValue.Text = snapshot.RawLog == null ? "N/A" : $"{snapshot.RawLog.Length} bytes";
        }

        private void ShowNvmeIdentify(NvmeIdentifyController? identify, SsdDevice disk)
        {
            if (identify == null || !identify.IsAvailable)
            {
                ResetIdentifyDetails();
                RawIdentifyPayloadValue.ToolTip = identify?.ErrorMessage;
                return;
            }

            ProductProfile profile = Storage.ProductProfileResolver.Resolve(identify, disk);

            if (!string.IsNullOrWhiteSpace(identify.ModelNumber))
            {
                ModelValue.Text = identify.ModelNumber;
            }

            if (!string.IsNullOrWhiteSpace(identify.SerialNumber))
            {
                SerialValue.Text = identify.SerialNumber;
            }

            if (!string.IsNullOrWhiteSpace(identify.FirmwareRevision))
            {
                FirmwareValue.Text = identify.FirmwareRevision;
            }

            NvmeVersionValue.Text = identify.NvmeVersion?.ToString() ?? "N/A";
            ControllerIdValue.Text = identify.ControllerId.HasValue ? identify.ControllerId.Value.ToString() : "N/A";
            VendorValue.Text = profile.Manufacturer;
            ProductFamilyValue.Text = profile.ProductFamily;
            RawIdentifyPayloadValue.Text = identify.RawIdentifyPayload == null ? "N/A" : $"{identify.RawIdentifyPayload.Length} bytes";
        }

        private void ShowNvmeNamespace(NvmeIdentifyNamespace? ns, SsdDevice disk)
        {
            if (ns == null || !ns.IsAvailable)
            {
                NamespaceIdValue.Text = "N/A";
                NamespaceSizeValue.Text = "N/A";
                NamespaceCapacityValue.Text = "N/A";
                NamespaceUtilizationValue.Text = "N/A";
                LbaFormatValue.Text = "N/A";
                RawNamespacePayloadValue.Text = "N/A";
                RawNamespacePayloadValue.ToolTip = ns?.ErrorMessage;
                CapacityCheckValue.Text = "N/A";
                return;
            }

            ulong? difference = ns.NamespaceSizeBytes.HasValue
                ? (disk.SizeBytes >= ns.NamespaceSizeBytes.Value ? disk.SizeBytes - ns.NamespaceSizeBytes.Value : ns.NamespaceSizeBytes.Value - disk.SizeBytes)
                : null;
            string consistency = difference.HasValue && difference.Value <= disk.SizeBytes / 50 ? "Consistent" : "Review";

            NamespaceIdValue.Text = ns.NamespaceId.ToString();
            NamespaceSizeValue.Text = DisplayFormatters.FormatDecimalBytes(ns.NamespaceSizeBytes);
            NamespaceCapacityValue.Text = DisplayFormatters.FormatDecimalBytes(ns.NamespaceCapacityBytes);
            NamespaceUtilizationValue.Text = DisplayFormatters.FormatDecimalBytes(ns.NamespaceUtilizationBytes);
            LbaFormatValue.Text = DisplayFormatters.FormatLba(ns.LbaFormat, ns.LbaDataSize);
            CapacityCheckValue.Text = difference.HasValue
                ? $"{consistency} ({DisplayFormatters.FormatDecimalBytes(difference.Value)} difference)"
                : "N/A";
            RawNamespacePayloadValue.Text = ns.RawIdentifyNamespace == null ? "N/A" : $"{ns.RawIdentifyNamespace.Length} bytes";
            RawNamespacePayloadValue.ToolTip = null;
        }

        private void ShowNonNvmeProtocolDetails()
        {
            SsdDevice? disk = DriveSelector.SelectedItem as SsdDevice;
            string deviceClass = disk?.DeviceClassName ?? "this drive";
            string family = disk?.IsRotational == true ? "Hard Disk Drive" :
                disk?.IsSolidState == true ? "Solid State Drive" : "Storage Device";

            NvmeVersionValue.Text = $"Not applicable ({deviceClass})";
            ControllerIdValue.Text = "Not applicable";
            VendorValue.Text = "From Windows";
            ProductFamilyValue.Text = family;
            RawIdentifyPayloadValue.Text = "NVMe only";
            RawIdentifyPayloadValue.ToolTip = $"NVMe Identify Controller data is not available on {deviceClass} drives.";
            NamespaceIdValue.Text = "Not applicable";
            NamespaceSizeValue.Text = "Not applicable";
            NamespaceCapacityValue.Text = "Not applicable";
            NamespaceUtilizationValue.Text = "Not applicable";
            LbaFormatValue.Text = "Not applicable";
            RawNamespacePayloadValue.Text = "NVMe only";
            RawNamespacePayloadValue.ToolTip = $"NVMe Identify Namespace data is not available on {deviceClass} drives.";
            CapacityCheckValue.Text = "Windows capacity";
        }

        private async Task SaveSessionAsync(SsdDevice disk, int physicalIndex,
            NvmeIdentifyController? identify, NvmeIdentifyNamespace? ns, NvmeHealthSnapshot? health)
        {
            ProductProfile productProfile = Storage.ProductProfileResolver.Resolve(identify, disk);
            StorageDeviceProfile deviceProfile = StorageDeviceProfileBuilder.Build(disk, physicalIndex, identify, ns, health);
            TbwCalculation tbw = _tbwCalculator.Calculate(health?.HostWritesBytes, productProfile);
            ShowTbw(productProfile, tbw);

            if (!_databaseAvailable)
            {
                SystemStatusText.Text = "Database unavailable";
                SystemStatusText.Foreground = Brushes.DarkOrange;
                return;
            }

            try
            {
                long? stationId = await _testStationService.SaveCurrentStationAsync();
                await _testSessionService.SaveCompletedDiagnosticSessionAsync(deviceProfile, stationId, productProfile, tbw, identify, ns, health);
                await RefreshHistoryAsync();
            }
            catch (Exception ex)
            {
                SystemStatusText.Text = "Database unavailable";
                SystemStatusText.Foreground = Brushes.DarkOrange;
                SessionDetailsText.Text = $"Database unavailable.{Environment.NewLine}Live hardware information is still available, but this test session could not be saved.{Environment.NewLine}{ex.Message}";
            }
        }

        private void ShowTbw(ProductProfile productProfile, TbwCalculation tbw)
        {
            ProductProfileValue.Text = productProfile.IsKnownProfile ? $"{productProfile.ProductId} ({productProfile.ProfileStatus})" : "Not Configured";
            ProfileSourceValue.Text = string.IsNullOrWhiteSpace(productProfile.SourceName) ? "N/A" : productProfile.SourceName;
            RatedTbwValue.Text = DisplayFormatters.FormatDecimalBytes(tbw.RatedTbwBytes);
            TbwUsedValue.Text = DisplayFormatters.FormatDecimalBytes(tbw.TbwUsedBytes);
            TbwRemainingDetailValue.Text = DisplayFormatters.FormatDecimalBytes(tbw.TbwRemainingBytes);
            EnduranceUsedValue.Text = tbw.TbwUsedPercent.HasValue ? $"{tbw.TbwUsedPercent.Value:0.##} %" : "N/A";
            EnduranceRemainingValue.Text = tbw.TbwRemainingPercent.HasValue ? $"{tbw.TbwRemainingPercent.Value:0.##} %" : "N/A";
            TbwRemainingValue.Text = DisplayFormatters.FormatDecimalBytes(tbw.TbwRemainingBytes);
        }

        private async Task RefreshHistoryAsync()
        {
            if (!_databaseAvailable)
            {
                return;
            }

            HistoryGrid.ItemsSource = await _testSessionService.GetSessionHistoryAsync();
        }

        private async void HistoryGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (HistoryGrid.SelectedItem is not SessionHistoryItem item)
            {
                return;
            }

            SessionDetails? details = await _testSessionService.GetSessionByIdAsync(item.Id);
            SessionDetailsText.Text = details == null ? "Session not found" : FormatSessionDetails(details);
        }

        private static string FormatSessionDetails(SessionDetails details)
        {
            var sb = new StringBuilder();
            sb.AppendLine("DEVICE");
            sb.AppendLine($"Model: {details.History.Model}");
            sb.AppendLine($"Serial: {details.History.SerialNumber}");
            sb.AppendLine($"Firmware: {details.History.Firmware}");
            sb.AppendLine($"Capacity: {details.History.CapacityBytes}");
            sb.AppendLine($"Interface: {details.InterfaceType}");
            sb.AppendLine();
            sb.AppendLine("NVMe CONTROLLER");
            sb.AppendLine($"Vendor: {details.Vendor}");
            sb.AppendLine($"Controller ID: {details.ControllerId}");
            sb.AppendLine($"NVMe Version: {details.NvmeVersion}");
            sb.AppendLine($"Namespace Count: {details.NamespaceCount}");
            sb.AppendLine();
            sb.AppendLine("NAMESPACE");
            sb.AppendLine($"Namespace ID: {details.NamespaceId}");
            sb.AppendLine($"Size: {details.NamespaceSize}");
            sb.AppendLine($"Capacity: {details.NamespaceCapacity}");
            sb.AppendLine($"Utilization: {details.NamespaceUtilization}");
            sb.AppendLine($"LBA Format: {details.LbaFormat}");
            sb.AppendLine();
            sb.AppendLine("HEALTH");
            sb.AppendLine($"Temperature: {details.History.Temperature}");
            sb.AppendLine($"Available Spare: {details.AvailableSpare}");
            sb.AppendLine($"Percentage Used: {details.PercentageUsed}");
            sb.AppendLine($"Host Writes: {details.History.HostWritesBytes}");
            sb.AppendLine($"Host Reads: {details.HostReadsBytes}");
            sb.AppendLine($"Power Cycles: {details.PowerCycles}");
            sb.AppendLine($"Power-On Hours: {details.History.PowerOnHours}");
            sb.AppendLine($"Unsafe Shutdowns: {details.UnsafeShutdowns}");
            sb.AppendLine($"Media Errors: {details.MediaErrors}");
            sb.AppendLine($"Critical Warning: {details.CriticalWarning}");
            sb.AppendLine();
            sb.AppendLine("ENDURANCE");
            sb.AppendLine($"Product Profile: {details.ProductProfileId}");
            sb.AppendLine($"Rated TBW: {details.RatedTbw}");
            sb.AppendLine($"TBW Used: {details.TbwUsed}");
            sb.AppendLine($"TBW Remaining: {details.TbwRemaining}");
            sb.AppendLine($"Endurance Used: {details.TbwUsedPercent}");
            sb.AppendLine($"Endurance Remaining: {details.TbwRemainingPercent}");
            sb.AppendLine($"TBW Status: {details.TbwStatus}");
            sb.AppendLine();
            sb.AppendLine("SESSION");
            sb.AppendLine($"Session ID: {details.History.SessionId}");
            sb.AppendLine($"Started: {details.History.Date}");
            sb.AppendLine($"Completed: {details.CompletedAt}");
            sb.AppendLine($"Application Version: {details.ApplicationVersion}");
            sb.AppendLine($"Profile Version: {details.ProfileVersion}");
            sb.AppendLine($"Result: {details.History.Result}");
            return sb.ToString();
        }

        private void SetNvmeHealthUnavailable(string? reason)
        {
            NvmeHealthStatus.Text = "Unavailable";
            NvmeHealthStatus.Foreground = Brushes.Gray;
            NvmeHealthStatus.ToolTip = string.IsNullOrWhiteSpace(reason) ? null : reason;

            NvmeTemperatureValue.Text = "N/A";
            NvmeHostWritesValue.Text = "N/A";
            TemperatureValue.Text = "N/A";
            HostWritesValue.Text = "N/A";
            PowerOnHoursValue.Text = "N/A";
            ResetNvmeDetails();
            ResetIdentifyDetails();
        }

        private void ResetNvmeDetails()
        {
            AvailableSpareValue.Text = "N/A";
            PercentageUsedValue.Text = "N/A";
            PowerCyclesValue.Text = "N/A";
            UnsafeShutdownsValue.Text = "N/A";
            MediaErrorsValue.Text = "N/A";
            CriticalWarningValue.Text = "N/A";
            RawPayloadValue.Text = "N/A";
            ProductProfileValue.Text = "N/A";
            ProfileSourceValue.Text = "N/A";
            RatedTbwValue.Text = "N/A";
            TbwUsedValue.Text = "N/A";
            TbwRemainingDetailValue.Text = "N/A";
            EnduranceUsedValue.Text = "N/A";
            EnduranceRemainingValue.Text = "N/A";
        }

        private void ResetIdentifyDetails()
        {
            NvmeVersionValue.Text = "N/A";
            ControllerIdValue.Text = "N/A";
            VendorValue.Text = "N/A";
            ProductFamilyValue.Text = "N/A";
            RawIdentifyPayloadValue.Text = "N/A";
            RawIdentifyPayloadValue.ToolTip = null;
            NamespaceIdValue.Text = "N/A";
            NamespaceSizeValue.Text = "N/A";
            NamespaceCapacityValue.Text = "N/A";
            NamespaceUtilizationValue.Text = "N/A";
            LbaFormatValue.Text = "N/A";
            RawNamespacePayloadValue.Text = "N/A";
            RawNamespacePayloadValue.ToolTip = null;
            CapacityCheckValue.Text = "N/A";
        }

        private static Brush GetNvmeStatusBrush(NvmeHealthStatus status) =>
            status switch
            {
                Models.NvmeHealthStatus.Healthy => Brushes.SeaGreen,
                Models.NvmeHealthStatus.Warning => Brushes.DarkOrange,
                Models.NvmeHealthStatus.Critical => Brushes.OrangeRed,
                _ => Brushes.Gray
            };

    }
}
