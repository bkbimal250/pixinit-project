using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using PIXINIT.SsdUtility.Data;
using PIXINIT.SsdUtility.Models;
using PIXINIT.SsdUtility.Storage;

namespace PIXINIT.SsdUtility.Services
{
    public sealed class TestSessionService : ITestSessionService
    {
        private readonly PixinitDb _db;
        public static readonly TimeSpan DefaultHistoryRetention = TimeSpan.FromDays(2);

        public TestSessionService(PixinitDb? db = null)
        {
            _db = db ?? new PixinitDb();
        }

        public Task InitializeAsync() => _db.InitializeAsync();

        public async Task<TestSessionRecord> SaveCompletedDiagnosticSessionAsync(StorageDeviceProfile profile, long? testStationId,
            ProductProfile? productProfile, TbwCalculation? tbw, NvmeIdentifyController? controller, NvmeIdentifyNamespace? ns, NvmeHealthSnapshot? health)
        {
            await using var connection = await OpenConnectionAsync();
            await using var transaction = await connection.BeginTransactionAsync();

            try
            {
                long deviceId = await SaveDeviceAsync(connection, (SqliteTransaction)transaction, profile);
                string sessionId = await GenerateSessionIdAsync(connection, (SqliteTransaction)transaction);
                string startedAt = Now();
                long sessionRowId = await InsertSessionAsync(connection, (SqliteTransaction)transaction, sessionId, deviceId, testStationId, productProfile, tbw, startedAt);
                await InsertIdentifySnapshotAsync(connection, (SqliteTransaction)transaction, sessionRowId, controller, ns);
                await InsertNamespaceSnapshotAsync(connection, (SqliteTransaction)transaction, sessionRowId, ns);
                await InsertHealthSnapshotAsync(connection, (SqliteTransaction)transaction, sessionRowId, health);
                await CompleteSessionAsync(connection, (SqliteTransaction)transaction, sessionRowId, "Completed", "Diagnostic Only");
                await transaction.CommitAsync();

                return new TestSessionRecord
                {
                    Id = sessionRowId,
                    SessionId = sessionId,
                    DeviceId = deviceId,
                    TestStationId = testStationId,
                    StartedAt = DateTimeOffset.Parse(startedAt),
                    CompletedAt = DateTimeOffset.UtcNow,
                    ApplicationVersion = ApplicationInfo.Version,
                    StorageEngineVersion = ApplicationInfo.StorageEngineVersion,
                    HealthEngineVersion = ApplicationInfo.HealthEngineVersion,
                    ProfileVersion = productProfile?.ProfileVersion ?? string.Empty,
                    Status = "Completed",
                    FinalResult = "Diagnostic Only"
                };
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        public async Task<long> SaveDeviceAsync(StorageDeviceProfile profile)
        {
            await using var connection = await OpenConnectionAsync();
            return await SaveDeviceAsync(connection, null, profile);
        }

        public async Task<TestSessionRecord> CreateSessionAsync(long deviceId, long? testStationId, ProductProfile? productProfile)
        {
            await using var connection = await OpenConnectionAsync();
            string sessionId = await GenerateSessionIdAsync(connection, null);
            string startedAt = Now();
            long id = await InsertSessionAsync(connection, null, sessionId, deviceId, testStationId, productProfile, null, startedAt);
            return new TestSessionRecord
            {
                Id = id,
                SessionId = sessionId,
                DeviceId = deviceId,
                TestStationId = testStationId,
                StartedAt = DateTimeOffset.Parse(startedAt),
                ApplicationVersion = ApplicationInfo.Version,
                StorageEngineVersion = ApplicationInfo.StorageEngineVersion,
                HealthEngineVersion = ApplicationInfo.HealthEngineVersion,
                ProfileVersion = productProfile?.ProfileVersion ?? string.Empty,
                Status = "Running",
                FinalResult = "Pending"
            };
        }

        public async Task SaveHealthSnapshotAsync(long testSessionId, NvmeHealthSnapshot? snapshot)
        {
            if (snapshot == null || !snapshot.IsAvailable)
            {
                return;
            }

            await using var connection = await OpenConnectionAsync();
            await using var command = BuildHealthInsertCommand(connection, testSessionId, snapshot);
            await command.ExecuteNonQueryAsync();
        }

        public async Task SaveIdentifySnapshotAsync(long testSessionId, NvmeIdentifyController? controller, NvmeIdentifyNamespace? ns)
        {
            if (controller == null || !controller.IsAvailable)
            {
                return;
            }

            await using var connection = await OpenConnectionAsync();
            await using var command = BuildIdentifyInsertCommand(connection, testSessionId, controller, ns);
            await command.ExecuteNonQueryAsync();
        }

        public async Task SaveNamespaceSnapshotAsync(long testSessionId, NvmeIdentifyNamespace? ns)
        {
            if (ns == null || !ns.IsAvailable)
            {
                return;
            }

            await using var connection = await OpenConnectionAsync();
            await using var command = BuildNamespaceInsertCommand(connection, testSessionId, ns);
            await command.ExecuteNonQueryAsync();
        }

        public async Task CompleteSessionAsync(long testSessionId, string status, string finalResult)
        {
            await using var connection = await OpenConnectionAsync();
            await CompleteSessionAsync(connection, null, testSessionId, status, finalResult);
        }

        public async Task<int> DeleteHistoryOlderThanAsync(TimeSpan retentionPeriod)
        {
            string cutoff = DateTimeOffset.UtcNow.Subtract(retentionPeriod).ToString("O");
            await using var connection = await OpenConnectionAsync();
            await using var transaction = await connection.BeginTransactionAsync();

            try
            {
                var sqliteTransaction = (SqliteTransaction)transaction;
                await ExecuteAsync(connection, sqliteTransaction, "DELETE FROM HealthSnapshots WHERE TestSessionId IN (SELECT Id FROM TestSessions WHERE StartedAt < $cutoff);", cutoff);
                await ExecuteAsync(connection, sqliteTransaction, "DELETE FROM IdentifySnapshots WHERE TestSessionId IN (SELECT Id FROM TestSessions WHERE StartedAt < $cutoff);", cutoff);
                await ExecuteAsync(connection, sqliteTransaction, "DELETE FROM NamespaceSnapshots WHERE TestSessionId IN (SELECT Id FROM TestSessions WHERE StartedAt < $cutoff);", cutoff);
                int deletedSessions = await ExecuteAsync(connection, sqliteTransaction, "DELETE FROM TestSessions WHERE StartedAt < $cutoff;", cutoff);
                await transaction.CommitAsync();
                return deletedSessions;
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        public async Task<IReadOnlyList<SessionHistoryItem>> GetSessionHistoryAsync()
        {
            var items = new List<SessionHistoryItem>();
            await using var connection = await OpenConnectionAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = """
SELECT ts.Id, ts.SessionId, ts.StartedAt, d.Model, d.SerialNumber, d.Firmware, d.CapacityBytes,
       h.TemperatureCelsius, h.DataUnitsWritten, h.PowerOnHours, h.CriticalWarning, ts.FinalResult
FROM TestSessions ts
JOIN Devices d ON d.Id = ts.DeviceId
LEFT JOIN HealthSnapshots h ON h.TestSessionId = ts.Id
ORDER BY ts.StartedAt DESC
LIMIT 200;
""";
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                double? temperature = reader.IsDBNull(7) ? null : reader.GetDouble(7);
                items.Add(new SessionHistoryItem
                {
                    Id = reader.GetInt64(0),
                    SessionId = reader.GetString(1),
                    Date = DisplayFormatters.FormatDateTime(reader.GetString(2)),
                    Model = reader.GetString(3),
                    SerialNumber = reader.GetString(4),
                    Firmware = reader.GetString(5),
                    CapacityBytes = checked((ulong)reader.GetInt64(6)),
                    TemperatureCelsius = temperature,
                    Temperature = DisplayFormatters.FormatTemperature(temperature),
                    HostWritesBytes = reader.IsDBNull(8) ? "N/A" : DisplayFormatters.FormatDecimalBytes(NvmeHealthParser.ConvertDataUnitsToBytes(UInt128.Parse(reader.GetString(8)))),
                    PowerOnHours = reader.IsDBNull(9) ? "N/A" : DisplayFormatters.FormatHours(UInt128.Parse(reader.GetString(9))),
                    NvmeHealth = reader.IsDBNull(10) ? "Unavailable" : (reader.GetInt32(10) == 0 ? "Healthy" : "Warning"),
                    Result = reader.GetString(11)
                });
            }

            return items;
        }

        public async Task<SessionDetails?> GetSessionByIdAsync(long testSessionId)
        {
            await using var connection = await OpenConnectionAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = """
SELECT ts.Id, ts.SessionId, ts.StartedAt, ts.CompletedAt, ts.ApplicationVersion, ts.ProfileVersion, ts.FinalResult,
       d.Model, d.SerialNumber, d.Firmware, d.CapacityBytes, d.InterfaceType,
       i.VendorId, i.ControllerId, i.NVMeVersion, i.NamespaceCount,
       n.NamespaceId, n.NamespaceSize, n.NamespaceCapacity, n.NamespaceUtilization, n.LbaFormat, n.LbaDataSize,
       h.TemperatureCelsius, h.AvailableSparePercent, h.PercentageUsed, h.DataUnitsWritten, h.DataUnitsRead,
       h.PowerCycles, h.PowerOnHours, h.UnsafeShutdowns, h.MediaAndDataIntegrityErrors, h.CriticalWarning,
       ts.ProductProfileIdAtTest, ts.RatedTBWBytesAtTest, ts.TBWUsedBytes, ts.TBWRemainingBytes,
       ts.TBWUsedPercent, ts.TBWRemainingPercent, ts.TbwStatus
FROM TestSessions ts
JOIN Devices d ON d.Id = ts.DeviceId
LEFT JOIN IdentifySnapshots i ON i.TestSessionId = ts.Id
LEFT JOIN NamespaceSnapshots n ON n.TestSessionId = ts.Id
LEFT JOIN HealthSnapshots h ON h.TestSessionId = ts.Id
WHERE ts.Id = $id
LIMIT 1;
""";
            command.Parameters.AddWithValue("$id", testSessionId);
            await using var reader = await command.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                return null;
            }

            double? temperature = reader.IsDBNull(22) ? null : reader.GetDouble(22);
            return new SessionDetails
            {
                History = new SessionHistoryItem
                {
                    Id = reader.GetInt64(0),
                    SessionId = reader.GetString(1),
                    Date = DisplayFormatters.FormatDateTime(reader.GetString(2)),
                    Model = reader.GetString(7),
                    SerialNumber = reader.GetString(8),
                    Firmware = reader.GetString(9),
                    CapacityBytes = checked((ulong)reader.GetInt64(10)),
                    TemperatureCelsius = temperature,
                    Temperature = DisplayFormatters.FormatTemperature(temperature),
                    HostWritesBytes = DataUnitsToBytesText(reader, 25),
                    PowerOnHours = reader.IsDBNull(28) ? "N/A" : DisplayFormatters.FormatHours(UInt128.Parse(reader.GetString(28))),
                    NvmeHealth = reader.IsDBNull(31) ? "Unavailable" : (reader.GetInt32(31) == 0 ? "Healthy" : "Warning"),
                    Result = reader.GetString(6)
                },
                CompletedAt = DisplayFormatters.FormatDateTime(Text(reader, 3)),
                ApplicationVersion = reader.GetString(4),
                ProfileVersion = string.IsNullOrWhiteSpace(reader.GetString(5)) ? "N/A" : reader.GetString(5),
                InterfaceType = reader.GetString(11),
                Vendor = reader.IsDBNull(12) ? "N/A" : $"0x{reader.GetInt32(12):X4}",
                ControllerId = Text(reader, 13),
                NvmeVersion = Text(reader, 14),
                NamespaceCount = Text(reader, 15),
                NamespaceId = Text(reader, 16),
                NamespaceSize = NamespaceBytesText(reader, 17, 21),
                NamespaceCapacity = NamespaceBytesText(reader, 18, 21),
                NamespaceUtilization = NamespaceBytesText(reader, 19, 21),
                LbaFormat = reader.IsDBNull(20) ? "N/A" : DisplayFormatters.FormatLba((byte)reader.GetInt32(20), reader.IsDBNull(21) ? null : (uint)reader.GetInt32(21)),
                AvailableSpare = reader.IsDBNull(23) ? "N/A" : $"{reader.GetInt32(23)} %",
                PercentageUsed = reader.IsDBNull(24) ? "N/A" : $"{reader.GetInt32(24)} %",
                HostReadsBytes = DataUnitsToBytesText(reader, 26),
                PowerCycles = reader.IsDBNull(27) ? "N/A" : DisplayFormatters.FormatCounter(UInt128.Parse(reader.GetString(27))),
                UnsafeShutdowns = reader.IsDBNull(29) ? "N/A" : DisplayFormatters.FormatCounter(UInt128.Parse(reader.GetString(29))),
                MediaErrors = reader.IsDBNull(30) ? "N/A" : DisplayFormatters.FormatCounter(UInt128.Parse(reader.GetString(30))),
                CriticalWarning = reader.IsDBNull(31) ? "N/A" : $"0x{reader.GetInt32(31):X2}",
                ProductProfileId = Text(reader, 32),
                RatedTbw = BytesText(reader, 33),
                TbwUsed = BytesText(reader, 34),
                TbwRemaining = BytesText(reader, 35),
                TbwUsedPercent = PercentText(reader, 36),
                TbwRemainingPercent = PercentText(reader, 37),
                TbwStatus = Text(reader, 38)
            };
        }

        private async Task<SqliteConnection> OpenConnectionAsync()
        {
            var connection = _db.CreateConnection();
            await connection.OpenAsync();
            await ExecuteAsync(connection, "PRAGMA foreign_keys = ON;");
            return connection;
        }

        private static async Task<long> SaveDeviceAsync(SqliteConnection connection, SqliteTransaction? transaction, StorageDeviceProfile profile)
        {
            await using var find = connection.CreateCommand();
            find.Transaction = transaction;
            find.CommandText = "SELECT Id FROM Devices WHERE SerialNumber = $serial AND Model = $model AND CapacityBytes = $capacity LIMIT 1;";
            find.Parameters.AddWithValue("$serial", profile.SerialNumber);
            find.Parameters.AddWithValue("$model", profile.Model);
            find.Parameters.AddWithValue("$capacity", checked((long)profile.CapacityBytes));
            object? found = await find.ExecuteScalarAsync();

            if (found is long existingId)
            {
                await using var update = connection.CreateCommand();
                update.Transaction = transaction;
                update.CommandText = "UPDATE Devices SET Firmware=$firmware, InterfaceType=$interface, BusType=$bus, DevicePath=$path, LastSeenAt=$seen WHERE Id=$id;";
                update.Parameters.AddWithValue("$firmware", profile.Firmware);
                update.Parameters.AddWithValue("$interface", profile.InterfaceType);
                update.Parameters.AddWithValue("$bus", profile.BusType);
                update.Parameters.AddWithValue("$path", profile.DevicePath);
                update.Parameters.AddWithValue("$seen", Now());
                update.Parameters.AddWithValue("$id", existingId);
                await update.ExecuteNonQueryAsync();
                return existingId;
            }

            await using var insert = connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = """
INSERT INTO Devices (Model, SerialNumber, Firmware, CapacityBytes, InterfaceType, BusType, DevicePath, FirstSeenAt, LastSeenAt)
VALUES ($model, $serial, $firmware, $capacity, $interface, $bus, $path, $firstSeen, $lastSeen);
SELECT last_insert_rowid();
""";
            insert.Parameters.AddWithValue("$model", profile.Model);
            insert.Parameters.AddWithValue("$serial", profile.SerialNumber);
            insert.Parameters.AddWithValue("$firmware", profile.Firmware);
            insert.Parameters.AddWithValue("$capacity", checked((long)profile.CapacityBytes));
            insert.Parameters.AddWithValue("$interface", profile.InterfaceType);
            insert.Parameters.AddWithValue("$bus", profile.BusType);
            insert.Parameters.AddWithValue("$path", profile.DevicePath);
            insert.Parameters.AddWithValue("$firstSeen", Now());
            insert.Parameters.AddWithValue("$lastSeen", Now());
            return (long)(await insert.ExecuteScalarAsync() ?? 0L);
        }

        private static async Task<long> InsertSessionAsync(SqliteConnection connection, SqliteTransaction? transaction, string sessionId,
            long deviceId, long? testStationId, ProductProfile? productProfile, TbwCalculation? tbw, string startedAt)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
INSERT INTO TestSessions (SessionId, DeviceId, TestStationId, StartedAt, ApplicationVersion, StorageEngineVersion, HealthEngineVersion, ProfileVersion, Status, FinalResult,
ProductProfileIdAtTest, RatedTBWBytesAtTest, TBWUsedBytes, TBWRemainingBytes, TBWUsedPercent, TBWRemainingPercent, TbwStatus)
VALUES ($sessionId, $deviceId, $stationId, $startedAt, $appVersion, $storageVersion, $healthVersion, $profileVersion, 'Running', 'Pending',
$productProfileId, $ratedTbwBytes, $tbwUsedBytes, $tbwRemainingBytes, $tbwUsedPercent, $tbwRemainingPercent, $tbwStatus);
SELECT last_insert_rowid();
""";
            command.Parameters.AddWithValue("$sessionId", sessionId);
            command.Parameters.AddWithValue("$deviceId", deviceId);
            command.Parameters.AddWithValue("$stationId", (object?)testStationId ?? DBNull.Value);
            command.Parameters.AddWithValue("$startedAt", startedAt);
            command.Parameters.AddWithValue("$appVersion", ApplicationInfo.Version);
            command.Parameters.AddWithValue("$storageVersion", ApplicationInfo.StorageEngineVersion);
            command.Parameters.AddWithValue("$healthVersion", ApplicationInfo.HealthEngineVersion);
            command.Parameters.AddWithValue("$profileVersion", productProfile?.ProfileVersion ?? string.Empty);
            Add(command, "$productProfileId", productProfile?.ProductId);
            Add(command, "$ratedTbwBytes", tbw?.RatedTbwBytes?.ToString());
            Add(command, "$tbwUsedBytes", tbw?.TbwUsedBytes?.ToString());
            Add(command, "$tbwRemainingBytes", tbw?.TbwRemainingBytes?.ToString());
            Add(command, "$tbwUsedPercent", tbw?.TbwUsedPercent);
            Add(command, "$tbwRemainingPercent", tbw?.TbwRemainingPercent);
            Add(command, "$tbwStatus", tbw?.Status);
            return (long)(await command.ExecuteScalarAsync() ?? 0L);
        }

        private static async Task InsertHealthSnapshotAsync(SqliteConnection connection, SqliteTransaction transaction, long testSessionId, NvmeHealthSnapshot? snapshot)
        {
            if (snapshot == null || !snapshot.IsAvailable)
            {
                return;
            }

            await using var command = BuildHealthInsertCommand(connection, testSessionId, snapshot);
            command.Transaction = transaction;
            await command.ExecuteNonQueryAsync();
        }

        private static async Task InsertIdentifySnapshotAsync(SqliteConnection connection, SqliteTransaction transaction, long testSessionId, NvmeIdentifyController? controller, NvmeIdentifyNamespace? ns)
        {
            if (controller == null || !controller.IsAvailable)
            {
                return;
            }

            await using var command = BuildIdentifyInsertCommand(connection, testSessionId, controller, ns);
            command.Transaction = transaction;
            await command.ExecuteNonQueryAsync();
        }

        private static async Task InsertNamespaceSnapshotAsync(SqliteConnection connection, SqliteTransaction transaction, long testSessionId, NvmeIdentifyNamespace? ns)
        {
            if (ns == null || !ns.IsAvailable)
            {
                return;
            }

            await using var command = BuildNamespaceInsertCommand(connection, testSessionId, ns);
            command.Transaction = transaction;
            await command.ExecuteNonQueryAsync();
        }

        private static SqliteCommand BuildHealthInsertCommand(SqliteConnection connection, long testSessionId, NvmeHealthSnapshot snapshot)
        {
            var command = connection.CreateCommand();
            command.CommandText = """
INSERT INTO HealthSnapshots (
TestSessionId, CapturedAt, CriticalWarning, TemperatureCelsius, AvailableSparePercent, AvailableSpareThresholdPercent, PercentageUsed,
DataUnitsRead, DataUnitsWritten, HostReadCommands, HostWriteCommands, ControllerBusyTime, PowerCycles, PowerOnHours, UnsafeShutdowns,
MediaAndDataIntegrityErrors, ErrorInformationLogEntries, WarningCompositeTemperatureTime, CriticalCompositeTemperatureTime,
TemperatureSensor1, TemperatureSensor2, TemperatureSensor3, TemperatureSensor4, TemperatureSensor5, TemperatureSensor6, TemperatureSensor7, TemperatureSensor8,
RawHealthLog)
VALUES ($testSessionId, $capturedAt, $criticalWarning, $temperature, $spare, $spareThreshold, $percentageUsed,
$dataRead, $dataWritten, $readCommands, $writeCommands, $busyTime, $powerCycles, $powerOnHours, $unsafeShutdowns,
$mediaErrors, $errorEntries, $warningTime, $criticalTime, $sensor1, $sensor2, $sensor3, $sensor4, $sensor5, $sensor6, $sensor7, $sensor8, $raw);
""";
            command.Parameters.AddWithValue("$testSessionId", testSessionId);
            command.Parameters.AddWithValue("$capturedAt", Now());
            Add(command, "$criticalWarning", snapshot.CriticalWarning);
            Add(command, "$temperature", snapshot.TemperatureCelsius);
            Add(command, "$spare", snapshot.AvailableSparePercent);
            Add(command, "$spareThreshold", snapshot.AvailableSpareThresholdPercent);
            Add(command, "$percentageUsed", snapshot.PercentageUsed);
            Add(command, "$dataRead", snapshot.DataUnitsReadRaw?.ToString());
            Add(command, "$dataWritten", snapshot.DataUnitsWrittenRaw?.ToString());
            Add(command, "$readCommands", snapshot.HostReadCommands?.ToString());
            Add(command, "$writeCommands", snapshot.HostWriteCommands?.ToString());
            Add(command, "$busyTime", snapshot.ControllerBusyTime?.ToString());
            Add(command, "$powerCycles", snapshot.PowerCycles?.ToString());
            Add(command, "$powerOnHours", snapshot.PowerOnHours?.ToString());
            Add(command, "$unsafeShutdowns", snapshot.UnsafeShutdowns?.ToString());
            Add(command, "$mediaErrors", snapshot.MediaAndDataIntegrityErrors?.ToString());
            Add(command, "$errorEntries", snapshot.ErrorInformationLogEntries?.ToString());
            Add(command, "$warningTime", snapshot.WarningCompositeTemperatureTime);
            Add(command, "$criticalTime", snapshot.CriticalCompositeTemperatureTime);
            for (int i = 0; i < 8; i++)
            {
                Add(command, $"$sensor{i + 1}", snapshot.TemperatureSensorsCelsius[i]);
            }
            Add(command, "$raw", snapshot.RawLog);
            return command;
        }

        private static SqliteCommand BuildIdentifyInsertCommand(SqliteConnection connection, long testSessionId, NvmeIdentifyController controller, NvmeIdentifyNamespace? ns)
        {
            var command = connection.CreateCommand();
            command.CommandText = """
INSERT INTO IdentifySnapshots (TestSessionId, CapturedAt, VendorId, SubsystemVendorId, SerialNumber, ModelNumber, FirmwareRevision,
ControllerId, NVMeVersion, NamespaceCount, MaximumDataTransferSize, RawIdentifyController, RawIdentifyNamespace)
VALUES ($testSessionId, $capturedAt, $vendorId, $subsystemVendorId, $serial, $model, $firmware, $controllerId, $version, $namespaceCount, $mdts, $rawController, $rawNamespace);
""";
            command.Parameters.AddWithValue("$testSessionId", testSessionId);
            command.Parameters.AddWithValue("$capturedAt", Now());
            Add(command, "$vendorId", controller.VendorId);
            Add(command, "$subsystemVendorId", controller.SubsystemVendorId);
            command.Parameters.AddWithValue("$serial", controller.SerialNumber);
            command.Parameters.AddWithValue("$model", controller.ModelNumber);
            command.Parameters.AddWithValue("$firmware", controller.FirmwareRevision);
            Add(command, "$controllerId", controller.ControllerId);
            command.Parameters.AddWithValue("$version", controller.NvmeVersion?.ToString() ?? string.Empty);
            Add(command, "$namespaceCount", controller.NumberOfNamespaces);
            Add(command, "$mdts", controller.MaximumDataTransferSize);
            Add(command, "$rawController", controller.RawIdentifyPayload);
            Add(command, "$rawNamespace", ns?.RawIdentifyNamespace);
            return command;
        }

        private static SqliteCommand BuildNamespaceInsertCommand(SqliteConnection connection, long testSessionId, NvmeIdentifyNamespace ns)
        {
            var command = connection.CreateCommand();
            command.CommandText = """
INSERT INTO NamespaceSnapshots (TestSessionId, CapturedAt, NamespaceId, NamespaceSize, NamespaceCapacity, NamespaceUtilization,
LbaDataSize, MetadataSize, LbaFormat, NamespaceFeatures, RawIdentifyNamespace)
VALUES ($testSessionId, $capturedAt, $namespaceId, $namespaceSize, $namespaceCapacity, $namespaceUtilization,
$lbaDataSize, $metadataSize, $lbaFormat, $features, $raw);
""";
            command.Parameters.AddWithValue("$testSessionId", testSessionId);
            command.Parameters.AddWithValue("$capturedAt", Now());
            Add(command, "$namespaceId", ns.NamespaceId);
            Add(command, "$namespaceSize", ns.NamespaceSize?.ToString());
            Add(command, "$namespaceCapacity", ns.NamespaceCapacity?.ToString());
            Add(command, "$namespaceUtilization", ns.NamespaceUtilization?.ToString());
            Add(command, "$lbaDataSize", ns.LbaDataSize);
            Add(command, "$metadataSize", ns.MetadataSize);
            Add(command, "$lbaFormat", ns.LbaFormat);
            Add(command, "$features", ns.NamespaceFeatures);
            Add(command, "$raw", ns.RawIdentifyNamespace);
            return command;
        }

        private static async Task CompleteSessionAsync(SqliteConnection connection, SqliteTransaction? transaction, long testSessionId, string status, string finalResult)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "UPDATE TestSessions SET CompletedAt=$completedAt, Status=$status, FinalResult=$finalResult WHERE Id=$id;";
            command.Parameters.AddWithValue("$completedAt", Now());
            command.Parameters.AddWithValue("$status", status);
            command.Parameters.AddWithValue("$finalResult", finalResult);
            command.Parameters.AddWithValue("$id", testSessionId);
            await command.ExecuteNonQueryAsync();
        }

        private static async Task<string> GenerateSessionIdAsync(SqliteConnection connection, SqliteTransaction? transaction)
        {
            string date = DateTime.UtcNow.ToString("yyyyMMdd");
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "SELECT COUNT(1) FROM TestSessions WHERE SessionId LIKE $prefix;";
            command.Parameters.AddWithValue("$prefix", $"QC-{date}-%");
            long count = (long)(await command.ExecuteScalarAsync() ?? 0L);
            return $"QC-{date}-{count + 1:000000}";
        }

        private static string DataUnitsToBytesText(SqliteDataReader reader, int ordinal)
        {
            if (reader.IsDBNull(ordinal))
            {
                return "N/A";
            }

            return DisplayFormatters.FormatDecimalBytes(NvmeHealthParser.ConvertDataUnitsToBytes(UInt128.Parse(reader.GetString(ordinal))));
        }

        private static string NamespaceBytesText(SqliteDataReader reader, int blockOrdinal, int lbaOrdinal)
        {
            if (reader.IsDBNull(blockOrdinal) || reader.IsDBNull(lbaOrdinal))
            {
                return "N/A";
            }

            if (!ulong.TryParse(Convert.ToString(reader.GetValue(blockOrdinal)), out ulong blocks) ||
                !ulong.TryParse(Convert.ToString(reader.GetValue(lbaOrdinal)), out ulong lbaSize) ||
                lbaSize == 0)
            {
                return "N/A";
            }

            return blocks > ulong.MaxValue / lbaSize ? "N/A" : DisplayFormatters.FormatDecimalBytes(blocks * lbaSize);
        }

        private static string BytesText(SqliteDataReader reader, int ordinal)
        {
            if (reader.IsDBNull(ordinal) || !BigInteger.TryParse(reader.GetString(ordinal), out BigInteger bytes))
            {
                return "N/A";
            }

            return DisplayFormatters.FormatDecimalBytes(bytes);
        }

        private static string PercentText(SqliteDataReader reader, int ordinal) =>
            reader.IsDBNull(ordinal) ? "N/A" : $"{reader.GetDouble(ordinal):0.##} %";

        private static string Text(SqliteDataReader reader, int ordinal) =>
            reader.IsDBNull(ordinal) ? "N/A" : Convert.ToString(reader.GetValue(ordinal)) ?? "N/A";

        private static string Now() => DateTimeOffset.UtcNow.ToString("O");

        private static void Add(SqliteCommand command, string name, object? value) =>
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);

        private static async Task ExecuteAsync(SqliteConnection connection, string sql)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            await command.ExecuteNonQueryAsync();
        }

        private static async Task<int> ExecuteAsync(SqliteConnection connection, SqliteTransaction transaction, string sql, string cutoff)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = sql;
            command.Parameters.AddWithValue("$cutoff", cutoff);
            return await command.ExecuteNonQueryAsync();
        }
    }
}
