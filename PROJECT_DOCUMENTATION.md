# PIXINIT SSD Utility - Project Documentation

## 1. Project Overview

PIXINIT SSD Utility is a native Windows desktop application built with WPF and .NET. It is designed for drive health inspection, SSD/HDD device information, endurance estimation, QC review, and local diagnostic history.

The application is read-only for drive diagnostics. It does not format, erase, repair, benchmark, update firmware, or write test data to the drive.

## 2. Product Name

- Product: PIXINIT SSD Utility
- Company: PIXINIT
- Version: 1.0.0
- Platform: Windows desktop
- Installer type: Inno Setup EXE installer
- Main installer output: `artifacts\installer\PIXINIT-SSD-Utility-Setup-1.0.0-win-x64.exe`

## 3. Main Purpose

The application helps users and technicians inspect storage drives in a clear, professional way:

- Detect physical drives installed or connected to the PC.
- Show drive model, serial number, firmware, capacity, media type, and interface.
- Show Windows health status.
- Read NVMe health, identify, and namespace data for NVMe drives.
- Read SMART/reliability health data for SATA, ATA, HDD, USB, SCSI, SAS, and RAID-style drives where Windows exposes those counters.
- Estimate TBW usage and remaining endurance when product profile data is available.
- Save diagnostic sessions locally.
- Automatically remove test history older than 2 days.

## 4. Supported Drive Types

The app is configured to detect and classify common Windows storage buses:

- NVMe SSD
- SATA SSD
- SATA HDD
- ATA / ATAPI drives
- USB storage
- SCSI storage
- SAS storage
- RAID presented disks
- iSCSI disks
- Fibre Channel disks
- SD / MMC storage
- Storage Spaces virtual disks
- Windows virtual disks

Important: Windows and the drive/controller driver decide which health counters are available. Some USB enclosures, RAID controllers, laptop chipset drivers, and vendor-specific SATA drivers hide SMART data from normal Windows APIs. In that case, the app still shows identity and Windows device status, but some SMART values may correctly show as `N/A` or `Unavailable`.

## 5. Health Data Sources

### NVMe Drives

NVMe drives use direct Windows storage IOCTL calls:

- NVMe SMART / Health Information Log
- NVMe Identify Controller
- NVMe Identify Namespace

Expected NVMe fields:

- Health status
- Temperature
- Available spare
- Percentage used
- Host reads
- Host writes
- Power-on hours
- Power cycles
- Unsafe shutdowns
- Media/data integrity errors
- Raw health log size
- Controller identity
- Namespace capacity details

### SATA / ATA / HDD / USB / SCSI / SAS / RAID Drives

Non-NVMe drives use SMART-style Windows health sources:

- `MSFT_StorageReliabilityCounter` from `ROOT\Microsoft\Windows\Storage`
- Older WMI SMART classes from `root\wmi`

Expected fields when exposed by Windows:

- SMART health
- Temperature
- Wear / percentage used
- Power-on hours
- Power cycles or start-stop count
- Read/write error counts
- Media errors
- Raw SMART payload when available

Some drives expose only partial values. This is normal for many laptop SATA controllers and USB adapters.

## 6. User Interface

The UI is built for both laptop and desktop screen sizes.

Main screens:

- First-run welcome screen
- Main dashboard
- Physical drive selector
- Health metric cards
- Live Scan tab
- Test History tab
- About dialog

Main UI behavior:

- Detects all available physical drives.
- Lets the user select a drive from a dropdown.
- Shows drive-specific labels, such as NVMe Health or SMART Health.
- Uses scrollable content so smaller laptop screens do not cut off information.
- Uses a responsive health-card layout that wraps on smaller widths.
- Keeps read-only diagnostic information visible without destructive actions.

## 7. Test History

The application stores test sessions in a local SQLite database.

Auto-clean rule:

- Test sessions older than 2 days are automatically deleted during application startup.
- Related health, identify, namespace, and session records are removed together.

User data location:

- Database: `%LocalAppData%\PIXINIT\SsdUtility\data\pixinit.db`
- Logs: `%LocalAppData%\PIXINIT\SsdUtility\logs\`
- Settings: `%LocalAppData%\PIXINIT\SsdUtility\settings\settings.json`

## 8. Installation

The client should install using the generated setup file:

```text
C:\Users\ADMIN\source\repos\PIXINIT.SsdUtility\artifacts\installer\PIXINIT-SSD-Utility-Setup-1.0.0-win-x64.exe
```

Normal install location:

```text
C:\Program Files\PIXINIT\SSD Utility\
```

Recommended client instructions:

1. Download the installer EXE.
2. Right-click the installer and choose `Run as administrator`.
3. Complete setup.
4. Start `PIXINIT SSD Utility`.
5. Click `Scan Drives`.
6. Select the required drive.

Running as Administrator is recommended because Windows may restrict low-level drive health access.

## 9. Sharing With Client

For normal client use, share only this installer file:

```text
artifacts\installer\PIXINIT-SSD-Utility-Setup-1.0.0-win-x64.exe
```

Do not share the full source project unless the client is a developer or needs the code.

If sharing through Google Drive:

- Upload `PIXINIT-SSD-Utility-Setup-1.0.0-win-x64.exe`.
- Share the Google Drive file link.
- Tell the client to download it before running, not run it inside browser preview.
- Tell the client to run it as Administrator.

For developer handoff, share the full project folder:

```text
C:\Users\ADMIN\source\repos\PIXINIT.SsdUtility\
```

Exclude generated folders if sending source only:

- `bin`
- `obj`
- `artifacts`
- `.vs`

## 10. Build Requirements

Required tools:

- Windows PC
- .NET SDK 10
- Inno Setup 6
- PowerShell

NuGet packages:

- `Microsoft.Data.Sqlite`
- `System.Management`

## 11. Build Commands

Build the solution:

```powershell
dotnet build .\PIXINIT.SsdUtility.slnx -c Release
```

Run tests:

```powershell
dotnet run --project .\PIXINIT.SsdUtility.Tests\PIXINIT.SsdUtility.Tests.csproj -c Release
```

Build installer:

```powershell
powershell -ExecutionPolicy Bypass -File .\build\Build-Installer.ps1
```

Installer output:

```text
artifacts\installer\PIXINIT-SSD-Utility-Setup-1.0.0-win-x64.exe
```

Publish output:

```text
artifacts\publish\PIXINIT.SsdUtility\win-x64\
```

## 12. Hardware Diagnostic Commands

The test project includes command-line probes for developer or support diagnosis.

NVMe health probe:

```powershell
dotnet run --project .\PIXINIT.SsdUtility.Tests\PIXINIT.SsdUtility.Tests.csproj -c Release -- --hardware 0
```

NVMe identify controller probe:

```powershell
dotnet run --project .\PIXINIT.SsdUtility.Tests\PIXINIT.SsdUtility.Tests.csproj -c Release -- --identify 0
```

NVMe namespace probe:

```powershell
dotnet run --project .\PIXINIT.SsdUtility.Tests\PIXINIT.SsdUtility.Tests.csproj -c Release -- --namespace 0
```

SMART/SATA/HDD probe:

```powershell
dotnet run --project .\PIXINIT.SsdUtility.Tests\PIXINIT.SsdUtility.Tests.csproj -c Release -- --smart 0
```

Windows native reliability check:

```powershell
Get-PhysicalDisk | Get-StorageReliabilityCounter | Format-List
```

## 13. Project Structure

```text
PIXINIT.SsdUtility/
  App.xaml
  MainWindow.xaml
  FirstRunWindow.xaml
  AboutWindow.xaml
  Data/
  Interfaces/
  Legal/
  Models/
  Services/
  Settings/
  Storage/

PIXINIT.SsdUtility.Tests/
  Program.cs
  PIXINIT.SsdUtility.Tests.csproj

Installer/
  PIXINIT.SsdUtility.iss

build/
  Build-Installer.ps1

README.md
PROJECT_DOCUMENTATION.md
PIXINIT.SsdUtility.slnx
```

## 14. Main Code Areas

### Storage Detection

File:

```text
PIXINIT.SsdUtility\Storage\WindowsDeviceProvider.cs
```

Responsibilities:

- Reads Windows physical disk information.
- Normalizes physical drive numbers.
- Detects bus type, media type, model, serial, firmware, capacity, and health.
- Falls back to `Win32_DiskDrive` when modern storage fields are incomplete.

### NVMe Health

Files:

```text
PIXINIT.SsdUtility\Storage\NvmeHealthProvider.cs
PIXINIT.SsdUtility\Storage\NvmeHealthParser.cs
PIXINIT.SsdUtility\Storage\NvmeHealthEvaluator.cs
```

Responsibilities:

- Sends NVMe health requests.
- Parses raw 512-byte NVMe health logs.
- Converts NVMe counters into readable values.

### NVMe Identify

Files:

```text
PIXINIT.SsdUtility\Storage\NvmeIdentifyProvider.cs
PIXINIT.SsdUtility\Storage\NvmeIdentifyParser.cs
PIXINIT.SsdUtility\Storage\NvmeNamespaceProvider.cs
PIXINIT.SsdUtility\Storage\NvmeNamespaceParser.cs
```

Responsibilities:

- Reads controller identity.
- Reads namespace information.
- Preserves raw identify payloads.
- Calculates namespace capacity consistency.

### SMART / SATA / HDD Health

File:

```text
PIXINIT.SsdUtility\Storage\SmartHealthProvider.cs
```

Responsibilities:

- Reads Windows storage reliability counters.
- Reads older SMART WMI classes.
- Parses SMART vendor attributes where available.
- Maps exposed SMART values into the shared health snapshot model.

### UI

Files:

```text
PIXINIT.SsdUtility\MainWindow.xaml
PIXINIT.SsdUtility\MainWindow.xaml.cs
PIXINIT.SsdUtility\FirstRunWindow.xaml
PIXINIT.SsdUtility\AboutWindow.xaml
```

Responsibilities:

- Presents drive list and health cards.
- Shows live scan details.
- Shows local test history.
- Adapts labels and fields depending on selected drive type.

### Database and History

Files:

```text
PIXINIT.SsdUtility\Data\PixinitDb.cs
PIXINIT.SsdUtility\Data\TestSessionRecords.cs
PIXINIT.SsdUtility\Services\TestSessionService.cs
```

Responsibilities:

- Creates and maintains SQLite schema.
- Saves diagnostic sessions.
- Reads historical session details.
- Deletes sessions older than 2 days.

### TBW and Product Profiles

Files:

```text
PIXINIT.SsdUtility\Services\TbwCalculator.cs
PIXINIT.SsdUtility\Storage\ProductProfileResolver.cs
PIXINIT.SsdUtility\Storage\ProductProfileCatalog.cs
```

Responsibilities:

- Resolves known drive profile information.
- Calculates used and remaining TBW when rated TBW is known.
- Avoids inventing product endurance values when no known profile exists.

## 15. Data Safety

The application is designed as a read-only diagnostic tool.

It does not:

- Delete drive data
- Format drives
- Modify partitions
- Run destructive write tests
- Update firmware
- Change SMART attributes
- Repair bad sectors

The only data the application writes is its own local SQLite diagnostic history and user settings.

## 16. Known Limitations

- SMART availability depends on Windows, the storage controller, and the device driver.
- USB storage adapters often hide SMART values.
- RAID controllers may expose only virtual disk health, not individual physical disk SMART.
- Some SATA laptops expose Windows health but not temperature or lifetime counters.
- TBW remaining requires a known product profile or reliable host-write information.
- This is not a replacement for manufacturer-specific firmware tools.

## 17. Current Verification

The project was verified with:

```powershell
dotnet build .\PIXINIT.SsdUtility.slnx -c Release
dotnet run --project .\PIXINIT.SsdUtility.Tests\PIXINIT.SsdUtility.Tests.csproj -c Release
powershell -ExecutionPolicy Bypass -File .\build\Build-Installer.ps1
```

All commands completed successfully.

Generated installer:

```text
C:\Users\ADMIN\source\repos\PIXINIT.SsdUtility\artifacts\installer\PIXINIT-SSD-Utility-Setup-1.0.0-win-x64.exe
```

## 18. Recommended Release Checklist

Before sharing with a client:

1. Build installer.
2. Install on one clean Windows PC.
3. Run as Administrator.
4. Test one NVMe drive if available.
5. Test one SATA/HDD drive if available.
6. Confirm test history is saving.
7. Confirm old test history clears after the retention period.
8. Upload only the setup EXE to Google Drive.
9. Send client the install instructions.

## 19. Client Support Notes

If the client reports missing SMART values:

1. Confirm they are using the latest installer.
2. Confirm they ran the app as Administrator.
3. Ask whether the drive is internal SATA/NVMe or connected by USB/RAID adapter.
4. Run this command on the client PC:

```powershell
Get-PhysicalDisk | Get-StorageReliabilityCounter | Format-List
```

If Windows itself does not show the values, the app cannot reliably show them through standard Windows APIs.

