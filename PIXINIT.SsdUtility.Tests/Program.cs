using System;
using System.Buffers.Binary;
using System.Numerics;
using PIXINIT.SsdUtility;
using PIXINIT.SsdUtility.Data;
using PIXINIT.SsdUtility.Models;
using PIXINIT.SsdUtility.Services;
using PIXINIT.SsdUtility.Storage;
using Microsoft.Data.Sqlite;

if (args is ["--hardware", var driveText] && int.TryParse(driveText, out int driveIndex))
{
    await RunHardwareProbe(driveIndex);
    return;
}

if (args is ["--smart", var smartDriveText] && int.TryParse(smartDriveText, out int smartDriveIndex))
{
    await RunSmartProbe(smartDriveIndex);
    return;
}

if (args is ["--identify", var identifyDriveText] && int.TryParse(identifyDriveText, out int identifyDriveIndex))
{
    await RunIdentifyProbe(identifyDriveIndex);
    return;
}

if (args is ["--namespace", var namespaceDriveText] && int.TryParse(namespaceDriveText, out int namespaceDriveIndex))
{
    await RunNamespaceProbe(namespaceDriveIndex);
    return;
}

if (args is ["--persist-hardware", var persistDriveText] && int.TryParse(persistDriveText, out int persistDriveIndex))
{
    await RunHardwarePersistenceProbe(persistDriveIndex);
    return;
}

if (args is ["--db-summary"])
{
    await RunDatabaseSummary();
    return;
}

Run("ReadUInt128LittleEndian preserves all 128 bits", ReadUInt128LittleEndianPreservesAllBits);
Run("Parse converts NVMe data units to bytes", ParseConvertsDataUnitsToBytes);
Run("Parse reads lifetime counters", ParseReadsLifetimeCounters);
Run("Parse reads temperature and spare fields", ParseReadsTemperatureAndSpareFields);
Run("Parse Identify Controller reads identity fields", ParseIdentifyControllerReadsIdentityFields);
Run("Parse Identify Controller preserves raw payload", ParseIdentifyControllerPreservesRawPayload);
Run("Parse Namespace converts blocks to bytes", ParseNamespaceConvertsBlocksToBytes);
Run("Formatters produce readable history values", FormattersProduceReadableHistoryValues);
Run("TBW remains unavailable without rated profile", TbwRemainsUnavailableWithoutRatedProfile);
Run("Product profile does not invent PIXINIT profile data", ProductProfileDoesNotInventPixinitData);
Run("Storage profile marks close capacity reports consistent", StorageProfileMarksCloseCapacityReportsConsistent);
Run("SSD device exposes normalized physical drive path", SsdDeviceExposesNormalizedPhysicalDrivePath);
Run("SSD device describes detected drive class", SsdDeviceDescribesDetectedDriveClass);
Run("SSD device selects telemetry mode by detected bus", SsdDeviceSelectsTelemetryModeByDetectedBus);
await RunAsync("SQLite creates schema and persists immutable sessions", SqlitePersistsImmutableSessions);
await RunAsync("SQLite automatically clears test history older than two days", SqliteClearsHistoryOlderThanTwoDays);

static void ReadUInt128LittleEndianPreservesAllBits()
{
    Span<byte> bytes = stackalloc byte[16];
    BinaryPrimitives.WriteUInt64LittleEndian(bytes[..8], 0x0123_4567_89AB_CDEF);
    BinaryPrimitives.WriteUInt64LittleEndian(bytes[8..], 0xFEDC_BA98_7654_3210);

    UInt128 actual = NvmeHealthParser.ReadUInt128LittleEndian(bytes);
    UInt128 expected = ((UInt128)0xFEDC_BA98_7654_3210UL << 64) | 0x0123_4567_89AB_CDEFUL;

    AssertEqual(expected, actual);
}

static void ParseConvertsDataUnitsToBytes()
{
    byte[] payload = CreatePayload();
    WriteUInt128(payload, 32, 2);
    WriteUInt128(payload, 48, 3);

    var snapshot = NvmeHealthParser.Parse(payload);

    AssertEqual(new BigInteger(1_024_000), snapshot.HostReadsBytes!.Value);
    AssertEqual(new BigInteger(1_536_000), snapshot.HostWritesBytes!.Value);
}

static void ParseReadsLifetimeCounters()
{
    byte[] payload = CreatePayload();
    WriteUInt128(payload, 128, 42);
    WriteUInt128(payload, 112, 7);
    WriteUInt128(payload, 144, 3);
    WriteUInt128(payload, 160, 11);

    var snapshot = NvmeHealthParser.Parse(payload);

    AssertEqual((UInt128)42, snapshot.PowerOnHours!.Value);
    AssertEqual((UInt128)7, snapshot.PowerCycles!.Value);
    AssertEqual((UInt128)3, snapshot.UnsafeShutdowns!.Value);
    AssertEqual((UInt128)11, snapshot.MediaAndDataIntegrityErrors!.Value);
}

static void ParseReadsTemperatureAndSpareFields()
{
    byte[] payload = CreatePayload();
    payload[0] = 0x01;
    WriteUInt16(payload, 1, 300);
    payload[3] = 98;
    payload[4] = 10;
    payload[5] = 4;
    WriteUInt16(payload, 200, 301);

    var snapshot = NvmeHealthParser.Parse(payload);

    AssertEqual((byte)0x01, snapshot.CriticalWarning!.Value);
    AssertNear(26.85, snapshot.TemperatureCelsius!.Value);
    AssertEqual((byte)98, snapshot.AvailableSparePercent!.Value);
    AssertEqual((byte)10, snapshot.AvailableSpareThresholdPercent!.Value);
    AssertEqual((byte)4, snapshot.PercentageUsed!.Value);
    AssertNear(27.85, snapshot.TemperatureSensorsCelsius[0]!.Value);
}

static void ParseIdentifyControllerReadsIdentityFields()
{
    byte[] payload = new byte[NvmeIdentifyParser.IdentifyControllerLength];
    WriteUInt16(payload, 0, 0x8086);
    WriteAscii(payload, 4, 20, "PHBT000000000512");
    WriteAscii(payload, 24, 40, "INTEL SSDPEKNW512G8");
    WriteAscii(payload, 64, 8, "004C");
    payload[73] = 0xAA;
    payload[74] = 0xBB;
    payload[75] = 0xCC;
    WriteUInt16(payload, 78, 17);
    BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(80, 4), 0x0001_0400);
    WriteUInt16(payload, 256, 0x000C);
    payload[261] = 0x1F;
    payload[525] = 0x01;

    var identify = NvmeIdentifyParser.ParseController(payload);

    AssertEqual((ushort)0x8086, identify.VendorId!.Value);
    AssertEqual("PHBT000000000512", identify.SerialNumber);
    AssertEqual("INTEL SSDPEKNW512G8", identify.ModelNumber);
    AssertEqual("004C", identify.FirmwareRevision);
    AssertEqual("CC-BB-AA", identify.IeeeOuiIdentifier);
    AssertEqual((ushort)17, identify.ControllerId!.Value);
    AssertEqual(new Version(1, 4, 0), identify.NvmeVersion!);
    AssertEqual(true, identify.SupportsNamespaceManagement);
    AssertEqual(true, identify.SupportsFirmwareDownloadCommit);
    AssertEqual(true, identify.HasVolatileWriteCache);
}

static void ParseIdentifyControllerPreservesRawPayload()
{
    byte[] payload = new byte[NvmeIdentifyParser.IdentifyControllerLength];
    payload[24] = (byte)'X';

    var identify = NvmeIdentifyParser.ParseController(payload);

    AssertEqual(NvmeIdentifyParser.IdentifyControllerLength, identify.RawIdentifyPayload!.Length);
    AssertEqual((byte)'X', identify.RawIdentifyPayload[24]);
}

static void ParseNamespaceConvertsBlocksToBytes()
{
    byte[] payload = new byte[NvmeNamespaceParser.IdentifyNamespaceLength];
    BinaryPrimitives.WriteUInt64LittleEndian(payload.AsSpan(0, 8), 1000);
    BinaryPrimitives.WriteUInt64LittleEndian(payload.AsSpan(8, 8), 900);
    BinaryPrimitives.WriteUInt64LittleEndian(payload.AsSpan(16, 8), 800);
    payload[25] = 0;
    payload[26] = 0;
    BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(128, 2), 0);
    payload[130] = 9;

    var ns = NvmeNamespaceParser.Parse(payload, 1);

    AssertEqual((ulong)1000, ns.NamespaceSize!.Value);
    AssertEqual((ulong)512000, ns.NamespaceSizeBytes!.Value);
    AssertEqual((ulong)460800, ns.NamespaceCapacityBytes!.Value);
    AssertEqual((ulong)409600, ns.NamespaceUtilizationBytes!.Value);
    AssertEqual((uint)512, ns.LbaDataSize!.Value);
    AssertEqual((byte)0, ns.LbaFormat!.Value);
    AssertEqual("Format 0 - 512 bytes", DisplayFormatters.FormatLba(ns.LbaFormat, ns.LbaDataSize));
}

static void FormattersProduceReadableHistoryValues()
{
    AssertEqual("14.55 TB", DisplayFormatters.FormatDecimalBytes(new BigInteger(14_551_426_048_000)));
    AssertEqual("8,099 h", DisplayFormatters.FormatHours((UInt128)8099));
    AssertEqual("37.85 °C", DisplayFormatters.FormatTemperature(37.85));
}

static void TbwRemainsUnavailableWithoutRatedProfile()
{
    var calculator = new TbwCalculator();
    var profile = new ProductProfile { RatedTBWBytes = null };

    AssertEqual<double?>(null, calculator.CalculateUsedPercent(new BigInteger(10_000), profile));
    AssertEqual<BigInteger?>(null, calculator.CalculateRemainingBytes(new BigInteger(10_000), profile));
}

static void ProductProfileDoesNotInventPixinitData()
{
    var identify = new NvmeIdentifyController { IsAvailable = true, VendorId = 0x8086, ModelNumber = "INTEL SSDPEKNW512G8" };
    var device = new SsdDevice { Model = "INTEL SSDPEKNW512G8", SizeBytes = 512_110_000_000, BusType = 17 };

    ProductProfile profile = ProductProfileResolver.Resolve(identify, device);

    AssertEqual("Intel", profile.Manufacturer);
    AssertEqual("Intel 660p", profile.ProductFamily);
    AssertEqual(false, profile.IsKnownProfile);
    AssertEqual<ProductProfileResolutionStatus>(ProductProfileResolutionStatus.ProfileNotFound, profile.ResolutionStatus);
    AssertEqual<ulong?>(null, profile.RatedTBWBytes);
}

static void StorageProfileMarksCloseCapacityReportsConsistent()
{
    var device = new SsdDevice { Model = "Test", SerialNumber = "S1", Firmware = "1", SizeBytes = 512_110_190_592, BusType = 17 };
    var ns = new NvmeIdentifyNamespace { IsAvailable = true, NamespaceId = 1, NamespaceSizeBytes = 512_110_190_592 };

    StorageDeviceProfile profile = StorageDeviceProfileBuilder.Build(device, 0, null, ns, null);

    AssertEqual<ulong?>((ulong)0, profile.CapacityDifferenceBytes);
    AssertEqual("Consistent", profile.CapacityConsistencyStatus);
}

static void SsdDeviceExposesNormalizedPhysicalDrivePath()
{
    var device = new SsdDevice { DeviceId = @"\\.\PHYSICALDRIVE0", PhysicalDriveNumber = 2 };

    AssertEqual(@"\\.\PhysicalDrive2", device.DevicePath);
}

static void SsdDeviceDescribesDetectedDriveClass()
{
    var sataSsd = new SsdDevice { BusType = 11, MediaType = 4 };
    var sataHdd = new SsdDevice { BusType = 11, MediaType = 3 };
    var nvmeSsd = new SsdDevice { BusType = 17, MediaType = 4 };

    AssertEqual("SATA SSD", sataSsd.DeviceClassName);
    AssertEqual("SATA HDD", sataHdd.DeviceClassName);
    AssertEqual("NVMe SSD", nvmeSsd.DeviceClassName);
}

static void SsdDeviceSelectsTelemetryModeByDetectedBus()
{
    var nvme = new SsdDevice { BusType = 17, MediaType = 4 };
    var sata = new SsdDevice { BusType = 11, MediaType = 4 };
    var ata = new SsdDevice { BusType = 3, MediaType = 4 };
    var hdd = new SsdDevice { BusType = 11, MediaType = 3 };
    var usb = new SsdDevice { BusType = 7, MediaType = 4 };
    var scsi = new SsdDevice { BusType = 1, MediaType = 3 };
    var sas = new SsdDevice { BusType = 10, MediaType = 3 };
    var raid = new SsdDevice { BusType = 8, MediaType = 4 };

    AssertEqual("NVMe", nvme.TelemetryModeName);
    AssertEqual(false, nvme.UsesSmartTelemetry);
    foreach (SsdDevice device in new[] { sata, ata, hdd, usb, scsi, sas, raid })
    {
        AssertEqual("SMART", device.TelemetryModeName);
        AssertEqual(true, device.UsesSmartTelemetry);
    }
}

static async Task SqlitePersistsImmutableSessions()
{
    string dbPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"pixinit-test-{Guid.NewGuid():N}.db");
    try
    {
        var service = new TestSessionService(new PixinitDb(dbPath));
        await service.InitializeAsync();
        var device = new SsdDevice { DeviceId = "0", Model = "INTEL SSDPEKNW512G8", SerialNumber = "TESTSERIAL", Firmware = "004C", SizeBytes = 512_110_000_000, BusType = 17, MediaType = 4 };
        var controller = new NvmeIdentifyController { IsAvailable = true, VendorId = 0x8086, ControllerId = 1, NvmeVersion = new Version(1, 3, 0), NumberOfNamespaces = 1, ModelNumber = device.Model, SerialNumber = device.SerialNumber, FirmwareRevision = device.Firmware, RawIdentifyPayload = new byte[4096] };
        var ns = new NvmeIdentifyNamespace { IsAvailable = true, NamespaceId = 1, NamespaceSize = 1000, NamespaceCapacity = 900, NamespaceUtilization = 800, LbaDataSize = 512, LbaFormat = 0, RawIdentifyNamespace = new byte[4096] };
        var health = new NvmeHealthSnapshot { IsAvailable = true, CriticalWarning = 0, TemperatureCelsius = 37.85, AvailableSparePercent = 100, PercentageUsed = 4, DataUnitsWrittenRaw = 2, DataUnitsReadRaw = 1, PowerOnHours = 8099, PowerCycles = 1275, UnsafeShutdowns = 408, MediaAndDataIntegrityErrors = 0, RawLog = new byte[512] };
        StorageDeviceProfile profile = StorageDeviceProfileBuilder.Build(device, 0, controller, ns, health);

        await service.SaveCompletedDiagnosticSessionAsync(profile, null, new ProductProfile(), null, controller, ns, health);
        await service.SaveCompletedDiagnosticSessionAsync(profile, null, new ProductProfile(), null, controller, ns, health);

        var history = await service.GetSessionHistoryAsync();
        AssertEqual(2, history.Count);
        AssertEqual("Diagnostic Only", history[0].Result);
        AssertEqual("1.02 MB", history[0].HostWritesBytes);

        SessionDetails details = await service.GetSessionByIdAsync(history[1].Id) ?? throw new InvalidOperationException("Missing historical details.");
        AssertEqual("512 KB", details.NamespaceSize);
        AssertEqual("Diagnostic Only", details.History.Result);
        AssertEqual("8,099 h", details.History.PowerOnHours);

        var reopened = new TestSessionService(new PixinitDb(dbPath));
        var reopenedHistory = await reopened.GetSessionHistoryAsync();
        AssertEqual(2, reopenedHistory.Count);
    }
    finally
    {
        try { System.IO.File.Delete(dbPath); } catch { }
    }
}

static async Task SqliteClearsHistoryOlderThanTwoDays()
{
    string dbPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"pixinit-retention-test-{Guid.NewGuid():N}.db");
    try
    {
        var service = new TestSessionService(new PixinitDb(dbPath));
        await service.InitializeAsync();

        var device = new SsdDevice { DeviceId = "0", PhysicalDriveNumber = 0, Model = "INTEL SSDPEKNW512G8", SerialNumber = "TESTSERIAL", Firmware = "004C", SizeBytes = 512_110_000_000, BusType = 17, MediaType = 4 };
        var controller = new NvmeIdentifyController { IsAvailable = true, VendorId = 0x8086, ControllerId = 1, NvmeVersion = new Version(1, 3, 0), NumberOfNamespaces = 1, ModelNumber = device.Model, SerialNumber = device.SerialNumber, FirmwareRevision = device.Firmware, RawIdentifyPayload = new byte[4096] };
        var ns = new NvmeIdentifyNamespace { IsAvailable = true, NamespaceId = 1, NamespaceSize = 1000, NamespaceCapacity = 900, NamespaceUtilization = 800, LbaDataSize = 512, LbaFormat = 0, RawIdentifyNamespace = new byte[4096] };
        var health = new NvmeHealthSnapshot { IsAvailable = true, CriticalWarning = 0, TemperatureCelsius = 37.85, AvailableSparePercent = 100, PercentageUsed = 4, DataUnitsWrittenRaw = 2, DataUnitsReadRaw = 1, PowerOnHours = 8099, PowerCycles = 1275, UnsafeShutdowns = 408, MediaAndDataIntegrityErrors = 0, RawLog = new byte[512] };
        StorageDeviceProfile profile = StorageDeviceProfileBuilder.Build(device, 0, controller, ns, health);

        TestSessionRecord oldSession = await service.SaveCompletedDiagnosticSessionAsync(profile, null, new ProductProfile(), null, controller, ns, health);
        await service.SaveCompletedDiagnosticSessionAsync(profile, null, new ProductProfile(), null, controller, ns, health);
        await AgeSessionAsync(dbPath, oldSession.Id, DateTimeOffset.UtcNow.AddDays(-3));

        int deleted = await service.DeleteHistoryOlderThanAsync(TimeSpan.FromDays(2));
        IReadOnlyList<SessionHistoryItem> history = await service.GetSessionHistoryAsync();

        AssertEqual(1, deleted);
        AssertEqual(1, history.Count);
        AssertEqual(1L, await CountRowsAsync(dbPath, "HealthSnapshots"));
        AssertEqual(1L, await CountRowsAsync(dbPath, "IdentifySnapshots"));
        AssertEqual(1L, await CountRowsAsync(dbPath, "NamespaceSnapshots"));
    }
    finally
    {
        try { System.IO.File.Delete(dbPath); } catch { }
    }
}

static byte[] CreatePayload()
{
    byte[] payload = new byte[NvmeHealthParser.HealthLogLength];
    WriteUInt16(payload, 1, 273);
    return payload;
}

static void WriteUInt16(byte[] payload, int offset, ushort value) =>
    BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(offset, 2), value);

static void WriteAscii(byte[] payload, int offset, int length, string value)
{
    byte[] bytes = System.Text.Encoding.ASCII.GetBytes(value.PadRight(length));
    bytes.AsSpan(0, length).CopyTo(payload.AsSpan(offset, length));
}

static void WriteUInt128(byte[] payload, int offset, UInt128 value)
{
    BinaryPrimitives.WriteUInt64LittleEndian(payload.AsSpan(offset, 8), (ulong)value);
    BinaryPrimitives.WriteUInt64LittleEndian(payload.AsSpan(offset + 8, 8), (ulong)(value >> 64));
}

static void Run(string name, Action test)
{
    try
    {
        test();
        Console.WriteLine($"PASS {name}");
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"FAIL {name}: {ex.Message}");
        Environment.ExitCode = 1;
    }
}

static async Task RunAsync(string name, Func<Task> test)
{
    try
    {
        await test();
        Console.WriteLine($"PASS {name}");
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"FAIL {name}: {ex.Message}");
        Environment.ExitCode = 1;
    }
}

static void AssertEqual<T>(T expected, T actual)
{
    if (!Equals(expected, actual))
    {
        throw new InvalidOperationException($"Expected {expected}, got {actual}.");
    }
}

static void AssertNear(double expected, double actual)
{
    if (Math.Abs(expected - actual) > 0.001)
    {
        throw new InvalidOperationException($"Expected {expected}, got {actual}.");
    }
}

static async Task RunHardwareProbe(int driveIndex)
{
    var provider = new NvmeHealthProvider();
    var snapshot = await provider.GetHealthAsync(driveIndex, CancellationToken.None);

    if (snapshot == null || !snapshot.IsAvailable)
    {
        Console.WriteLine($"UNAVAILABLE PhysicalDrive{driveIndex}: {snapshot?.ErrorMessage ?? "No snapshot returned."}");
        Environment.ExitCode = 2;
        return;
    }

    Console.WriteLine($"AVAILABLE PhysicalDrive{driveIndex}");
    Console.WriteLine($"Status: {snapshot.HealthStatus}");
    Console.WriteLine($"RawLog: {snapshot.RawLog?.Length ?? 0} bytes");
    Console.WriteLine($"Temperature: {(snapshot.TemperatureCelsius.HasValue ? $"{snapshot.TemperatureCelsius.Value:0.##} C" : "N/A")}");
    Console.WriteLine($"HostWritesBytes: {snapshot.HostWritesBytes?.ToString() ?? "N/A"}");
    Console.WriteLine($"PowerOnHours: {snapshot.PowerOnHours?.ToString() ?? "N/A"}");
    Console.WriteLine($"PowerCycles: {snapshot.PowerCycles?.ToString() ?? "N/A"}");
    Console.WriteLine($"UnsafeShutdowns: {snapshot.UnsafeShutdowns?.ToString() ?? "N/A"}");
    Console.WriteLine($"MediaErrors: {snapshot.MediaAndDataIntegrityErrors?.ToString() ?? "N/A"}");
}

static async Task RunSmartProbe(int driveIndex)
{
    var devices = await new WindowsDeviceProvider().GetDevicesAsync();
    SsdDevice? device = devices.FirstOrDefault(d => d.PhysicalDriveNumber == driveIndex)
        ?? devices.FirstOrDefault(d => string.Equals(d.DeviceId, $@"\\.\PHYSICALDRIVE{driveIndex}", StringComparison.OrdinalIgnoreCase))
        ?? devices.FirstOrDefault(d => string.Equals(d.DeviceId, $@"\\.\PhysicalDrive{driveIndex}", StringComparison.OrdinalIgnoreCase));

    if (device == null)
    {
        Console.WriteLine($"UNAVAILABLE PhysicalDrive{driveIndex}: Windows did not enumerate this physical drive.");
        Environment.ExitCode = 2;
        return;
    }

    var snapshot = await new SmartHealthProvider().GetHealthAsync(device, CancellationToken.None);
    Console.WriteLine($"Device: {device.DisplayName}");
    Console.WriteLine($"DeviceId: {device.DeviceId}");
    Console.WriteLine($"DevicePath: {device.DevicePath}");
    Console.WriteLine($"PNP: {device.PnpDeviceId}");
    Console.WriteLine($"Class: {device.DeviceClassName}");
    Console.WriteLine($"WindowsStatus: {device.HealthStatusName}");

    if (snapshot == null || !snapshot.IsAvailable)
    {
        Console.WriteLine($"SMART: UNAVAILABLE - {snapshot?.ErrorMessage ?? "No snapshot returned."}");
        Environment.ExitCode = 2;
        return;
    }

    Console.WriteLine("SMART: AVAILABLE");
    Console.WriteLine($"Source: {snapshot.HealthSource}");
    Console.WriteLine($"Status: {snapshot.HealthStatus}");
    Console.WriteLine($"Temperature: {(snapshot.TemperatureCelsius.HasValue ? $"{snapshot.TemperatureCelsius.Value:0.##} C" : "N/A")}");
    Console.WriteLine($"PercentageUsed: {snapshot.PercentageUsed?.ToString() ?? "N/A"}");
    Console.WriteLine($"HostWritesBytes: {snapshot.HostWritesBytes?.ToString() ?? "N/A"}");
    Console.WriteLine($"PowerOnHours: {snapshot.PowerOnHours?.ToString() ?? "N/A"}");
    Console.WriteLine($"PowerCycles: {snapshot.PowerCycles?.ToString() ?? "N/A"}");
    Console.WriteLine($"UnsafeShutdowns: {snapshot.UnsafeShutdowns?.ToString() ?? "N/A"}");
    Console.WriteLine($"MediaErrors: {snapshot.MediaAndDataIntegrityErrors?.ToString() ?? "N/A"}");
    Console.WriteLine($"CriticalWarning: {snapshot.CriticalWarning?.ToString("X2") ?? "N/A"}");
    Console.WriteLine($"RawLog: {snapshot.RawLog?.Length ?? 0} bytes");
}

static async Task RunIdentifyProbe(int driveIndex)
{
    var provider = new NvmeIdentifyProvider();
    var identify = await provider.GetIdentifyControllerAsync(driveIndex, CancellationToken.None);

    if (identify == null || !identify.IsAvailable)
    {
        Console.WriteLine($"UNAVAILABLE PhysicalDrive{driveIndex}: {identify?.ErrorMessage ?? "No Identify Controller returned."}");
        Environment.ExitCode = 2;
        return;
    }

    Console.WriteLine($"AVAILABLE PhysicalDrive{driveIndex}");
    Console.WriteLine($"RawIdentify: {identify.RawIdentifyPayload?.Length ?? 0} bytes");
    Console.WriteLine($"ModelNumber: {identify.ModelNumber}");
    Console.WriteLine($"SerialNumber: {identify.SerialNumber}");
    Console.WriteLine($"FirmwareRevision: {identify.FirmwareRevision}");
    Console.WriteLine($"VendorId: 0x{identify.VendorId.GetValueOrDefault():X4}");
    Console.WriteLine($"ControllerId: {identify.ControllerId?.ToString() ?? "N/A"}");
    Console.WriteLine($"NVMeVersion: {identify.NvmeVersion?.ToString() ?? "N/A"}");
    Console.WriteLine($"Namespaces: {identify.NumberOfNamespaces?.ToString() ?? "N/A"}");
}

static async Task RunNamespaceProbe(int driveIndex)
{
    var provider = new NvmeNamespaceProvider();
    var ns = await provider.GetIdentifyNamespaceAsync(driveIndex, 1, CancellationToken.None);

    if (ns == null || !ns.IsAvailable)
    {
        Console.WriteLine($"UNAVAILABLE PhysicalDrive{driveIndex}: {ns?.ErrorMessage ?? "No Identify Namespace returned."}");
        Environment.ExitCode = 2;
        return;
    }

    Console.WriteLine($"AVAILABLE PhysicalDrive{driveIndex}");
    Console.WriteLine($"RawNamespace: {ns.RawIdentifyNamespace?.Length ?? 0} bytes");
    Console.WriteLine($"NamespaceId: {ns.NamespaceId}");
    Console.WriteLine($"NamespaceSizeRaw: {ns.NamespaceSize}");
    Console.WriteLine($"NamespaceSize: {DisplayFormatters.FormatDecimalBytes(ns.NamespaceSizeBytes)}");
    Console.WriteLine($"NamespaceCapacityRaw: {ns.NamespaceCapacity}");
    Console.WriteLine($"NamespaceCapacity: {DisplayFormatters.FormatDecimalBytes(ns.NamespaceCapacityBytes)}");
    Console.WriteLine($"NamespaceUtilizationRaw: {ns.NamespaceUtilization}");
    Console.WriteLine($"NamespaceUtilization: {DisplayFormatters.FormatDecimalBytes(ns.NamespaceUtilizationBytes)}");
    Console.WriteLine($"LBA: {DisplayFormatters.FormatLba(ns.LbaFormat, ns.LbaDataSize)}");
}

static async Task RunHardwarePersistenceProbe(int driveIndex)
{
    var health = await new NvmeHealthProvider().GetHealthAsync(driveIndex, CancellationToken.None);
    var identify = await new NvmeIdentifyProvider().GetIdentifyControllerAsync(driveIndex, CancellationToken.None);
    var ns = await new NvmeNamespaceProvider().GetIdentifyNamespaceAsync(driveIndex, 1, CancellationToken.None);

    if (identify == null || !identify.IsAvailable)
    {
        Console.WriteLine("UNAVAILABLE: Identify Controller is required to create a hardware-derived device record.");
        Environment.ExitCode = 2;
        return;
    }

    var device = new SsdDevice
    {
        DeviceId = driveIndex.ToString(),
        Model = identify.ModelNumber,
        SerialNumber = identify.SerialNumber,
        Firmware = identify.FirmwareRevision,
        SizeBytes = ns?.NamespaceSizeBytes ?? 0,
        BusType = 17,
        MediaType = 4,
        HealthStatus = 0
    };

    var productProfile = ProductProfileResolver.Resolve(identify, device);
    StorageDeviceProfile storageProfile = StorageDeviceProfileBuilder.Build(device, driveIndex, identify, ns, health);
    var service = new TestSessionService();
    await service.InitializeAsync();

    TestSessionRecord first = await service.SaveCompletedDiagnosticSessionAsync(storageProfile, null, productProfile, null, identify, ns, health);
    TestSessionRecord second = await service.SaveCompletedDiagnosticSessionAsync(storageProfile, null, productProfile, null, identify, ns, health);

    var reopened = new TestSessionService();
    var history = await reopened.GetSessionHistoryAsync();
    SessionDetails firstDetails = await reopened.GetSessionByIdAsync(first.Id) ?? throw new InvalidOperationException("First session did not survive reopen.");
    SessionDetails secondDetails = await reopened.GetSessionByIdAsync(second.Id) ?? throw new InvalidOperationException("Second session did not survive reopen.");

    Console.WriteLine($"Database: {PixinitDb.GetDefaultDatabasePath()}");
    Console.WriteLine($"CreatedSession1: {first.SessionId}");
    Console.WriteLine($"CreatedSession2: {second.SessionId}");
    Console.WriteLine($"HistoryCount: {history.Count}");
    Console.WriteLine($"Session1Model: {firstDetails.History.Model}");
    Console.WriteLine($"Session1NamespaceSize: {firstDetails.NamespaceSize}");
    Console.WriteLine($"Session1HostWrites: {firstDetails.History.HostWritesBytes}");
    Console.WriteLine($"Session2Model: {secondDetails.History.Model}");
    Console.WriteLine($"Session2NamespaceSize: {secondDetails.NamespaceSize}");
    Console.WriteLine($"RawHealthLog: {health?.RawLog?.Length ?? 0} bytes");
    Console.WriteLine($"RawIdentifyController: {identify.RawIdentifyPayload?.Length ?? 0} bytes");
    Console.WriteLine($"RawIdentifyNamespace: {ns?.RawIdentifyNamespace?.Length ?? 0} bytes");
}

static async Task RunDatabaseSummary()
{
    var db = new PixinitDb();
    await db.InitializeAsync();
    await using var connection = db.CreateConnection();
    await connection.OpenAsync();

    Console.WriteLine($"Database: {db.DatabasePath}");
    foreach (string table in new[] { "Devices", "TestSessions", "HealthSnapshots", "IdentifySnapshots", "NamespaceSnapshots", "ProductProfiles", "TestStations", "SchemaMigrations" })
    {
        Console.WriteLine($"{table}: {await ScalarLong(connection, $"SELECT COUNT(1) FROM {table};")}");
    }

    Console.WriteLine($"LatestRawHealthLog: {await ScalarLong(connection, "SELECT length(RawHealthLog) FROM HealthSnapshots ORDER BY Id DESC LIMIT 1;")} bytes");
    Console.WriteLine($"LatestRawIdentifyController: {await ScalarLong(connection, "SELECT length(RawIdentifyController) FROM IdentifySnapshots ORDER BY Id DESC LIMIT 1;")} bytes");
    Console.WriteLine($"LatestRawIdentifyNamespace: {await ScalarLong(connection, "SELECT length(RawIdentifyNamespace) FROM NamespaceSnapshots ORDER BY Id DESC LIMIT 1;")} bytes");
    Console.WriteLine($"Indexes: {await ScalarLong(connection, "SELECT COUNT(1) FROM sqlite_master WHERE type='index' AND name IN ('IX_TestSessions_StartedAt','IX_TestSessions_DeviceId','IX_TestSessions_SessionId','IX_Devices_SerialNumber');")}");
}

static async Task AgeSessionAsync(string dbPath, long testSessionId, DateTimeOffset startedAt)
{
    await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = dbPath }.ToString());
    await connection.OpenAsync();
    await using var command = connection.CreateCommand();
    command.CommandText = "UPDATE TestSessions SET StartedAt=$startedAt, CompletedAt=$completedAt WHERE Id=$id;";
    command.Parameters.AddWithValue("$startedAt", startedAt.ToString("O"));
    command.Parameters.AddWithValue("$completedAt", startedAt.AddMinutes(1).ToString("O"));
    command.Parameters.AddWithValue("$id", testSessionId);
    await command.ExecuteNonQueryAsync();
}

static async Task<long> CountRowsAsync(string dbPath, string tableName)
{
    await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = dbPath }.ToString());
    await connection.OpenAsync();
    return await ScalarLong(connection, $"SELECT COUNT(1) FROM {tableName};");
}

static async Task<long> ScalarLong(SqliteConnection connection, string sql)
{
    await using var command = connection.CreateCommand();
    command.CommandText = sql;
    object? value = await command.ExecuteScalarAsync();
    return value == null || value is DBNull ? 0 : Convert.ToInt64(value);
}
