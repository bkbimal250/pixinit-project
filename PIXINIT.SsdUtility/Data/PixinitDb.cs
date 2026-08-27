using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;

namespace PIXINIT.SsdUtility.Data
{
    public sealed class PixinitDb
    {
        public PixinitDb(string? databasePath = null)
        {
            DatabasePath = databasePath ?? GetDefaultDatabasePath();
            ConnectionString = new SqliteConnectionStringBuilder
            {
                DataSource = DatabasePath,
                Mode = SqliteOpenMode.ReadWriteCreate
            }.ToString();
        }

        public string DatabasePath { get; }
        public string ConnectionString { get; }

        public static string GetDefaultDatabasePath()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PIXINIT", "SsdUtility", "data");
            return Path.Combine(dir, "pixinit.db");
        }

        public async Task InitializeAsync()
        {
            string? dir = Path.GetDirectoryName(DatabasePath);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Directory.CreateDirectory(dir);
            }

            await using var connection = new SqliteConnection(ConnectionString);
            await connection.OpenAsync();
            await ExecuteAsync(connection, "PRAGMA foreign_keys = ON;");
            await ExecuteAsync(connection, "CREATE TABLE IF NOT EXISTS SchemaMigrations (Id INTEGER PRIMARY KEY AUTOINCREMENT, MigrationId TEXT NOT NULL UNIQUE, AppliedAt TEXT NOT NULL);");
            await ApplyMigrationAsync(connection, "001-production-foundation", Migration001);
            await ApplyMigrationAsync(connection, "002-history-indexes", Migration002);
            await ApplyMigrationAsync(connection, "003-verified-tbw-profiles", Migration003);
        }

        public SqliteConnection CreateConnection() => new(ConnectionString);

        private static async Task ApplyMigrationAsync(SqliteConnection connection, string migrationId, string sql)
        {
            await using var exists = connection.CreateCommand();
            exists.CommandText = "SELECT COUNT(1) FROM SchemaMigrations WHERE MigrationId = $migrationId;";
            exists.Parameters.AddWithValue("$migrationId", migrationId);
            long count = (long)(await exists.ExecuteScalarAsync() ?? 0L);
            if (count > 0)
            {
                return;
            }

            await using var transaction = await connection.BeginTransactionAsync();
            await using var command = connection.CreateCommand();
            command.Transaction = (SqliteTransaction)transaction;
            command.CommandText = sql;
            await command.ExecuteNonQueryAsync();

            await using var record = connection.CreateCommand();
            record.Transaction = (SqliteTransaction)transaction;
            record.CommandText = "INSERT INTO SchemaMigrations (MigrationId, AppliedAt) VALUES ($migrationId, $appliedAt);";
            record.Parameters.AddWithValue("$migrationId", migrationId);
            record.Parameters.AddWithValue("$appliedAt", DateTimeOffset.UtcNow.ToString("O"));
            await record.ExecuteNonQueryAsync();
            await transaction.CommitAsync();
        }

        private static async Task ExecuteAsync(SqliteConnection connection, string sql)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            await command.ExecuteNonQueryAsync();
        }

        private const string Migration001 = """
CREATE TABLE IF NOT EXISTS Devices (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Model TEXT NOT NULL,
    SerialNumber TEXT NOT NULL,
    Firmware TEXT NOT NULL,
    CapacityBytes INTEGER NOT NULL,
    InterfaceType TEXT NOT NULL,
    BusType INTEGER NOT NULL,
    DevicePath TEXT NOT NULL,
    FirstSeenAt TEXT NOT NULL,
    LastSeenAt TEXT NOT NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS IX_Devices_Identity ON Devices (SerialNumber, Model, CapacityBytes);

CREATE TABLE IF NOT EXISTS TestStations (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    StationId TEXT NOT NULL UNIQUE,
    ComputerName TEXT NOT NULL,
    Cpu TEXT NOT NULL,
    RamBytes INTEGER,
    WindowsVersion TEXT NOT NULL,
    WindowsBuild TEXT NOT NULL,
    Motherboard TEXT NOT NULL,
    BiosVersion TEXT NOT NULL,
    PixinitVersion TEXT NOT NULL,
    CreatedAt TEXT NOT NULL,
    UpdatedAt TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS ProductProfiles (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ProductId TEXT NOT NULL UNIQUE,
    Manufacturer TEXT NOT NULL,
    ModelPattern TEXT NOT NULL,
    CapacityBytes INTEGER,
    InterfaceType TEXT NOT NULL,
    RatedTBWBytes TEXT,
    WarrantyMonths INTEGER,
    ApprovedFirmware TEXT NOT NULL,
    ProfileVersion TEXT NOT NULL,
    IsActive INTEGER NOT NULL
);

CREATE TABLE IF NOT EXISTS TestSessions (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    SessionId TEXT NOT NULL UNIQUE,
    DeviceId INTEGER NOT NULL,
    TestStationId INTEGER,
    StartedAt TEXT NOT NULL,
    CompletedAt TEXT,
    ApplicationVersion TEXT NOT NULL,
    StorageEngineVersion TEXT NOT NULL,
    HealthEngineVersion TEXT NOT NULL,
    ProfileVersion TEXT NOT NULL,
    Status TEXT NOT NULL,
    FinalResult TEXT NOT NULL,
    FOREIGN KEY (DeviceId) REFERENCES Devices(Id) ON DELETE RESTRICT,
    FOREIGN KEY (TestStationId) REFERENCES TestStations(Id) ON DELETE SET NULL
);

CREATE TABLE IF NOT EXISTS HealthSnapshots (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    TestSessionId INTEGER NOT NULL,
    CapturedAt TEXT NOT NULL,
    CriticalWarning INTEGER,
    TemperatureCelsius REAL,
    AvailableSparePercent INTEGER,
    AvailableSpareThresholdPercent INTEGER,
    PercentageUsed INTEGER,
    DataUnitsRead TEXT,
    DataUnitsWritten TEXT,
    HostReadCommands TEXT,
    HostWriteCommands TEXT,
    ControllerBusyTime TEXT,
    PowerCycles TEXT,
    PowerOnHours TEXT,
    UnsafeShutdowns TEXT,
    MediaAndDataIntegrityErrors TEXT,
    ErrorInformationLogEntries TEXT,
    WarningCompositeTemperatureTime INTEGER,
    CriticalCompositeTemperatureTime INTEGER,
    TemperatureSensor1 REAL,
    TemperatureSensor2 REAL,
    TemperatureSensor3 REAL,
    TemperatureSensor4 REAL,
    TemperatureSensor5 REAL,
    TemperatureSensor6 REAL,
    TemperatureSensor7 REAL,
    TemperatureSensor8 REAL,
    RawHealthLog BLOB,
    FOREIGN KEY (TestSessionId) REFERENCES TestSessions(Id) ON DELETE RESTRICT
);

CREATE TABLE IF NOT EXISTS IdentifySnapshots (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    TestSessionId INTEGER NOT NULL,
    CapturedAt TEXT NOT NULL,
    VendorId INTEGER,
    SubsystemVendorId INTEGER,
    SerialNumber TEXT NOT NULL,
    ModelNumber TEXT NOT NULL,
    FirmwareRevision TEXT NOT NULL,
    ControllerId INTEGER,
    NVMeVersion TEXT NOT NULL,
    NamespaceCount INTEGER,
    MaximumDataTransferSize INTEGER,
    RawIdentifyController BLOB,
    RawIdentifyNamespace BLOB,
    FOREIGN KEY (TestSessionId) REFERENCES TestSessions(Id) ON DELETE RESTRICT
);

CREATE TABLE IF NOT EXISTS NamespaceSnapshots (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    TestSessionId INTEGER NOT NULL,
    CapturedAt TEXT NOT NULL,
    NamespaceId INTEGER,
    NamespaceSize TEXT,
    NamespaceCapacity TEXT,
    NamespaceUtilization TEXT,
    LbaDataSize INTEGER,
    MetadataSize INTEGER,
    LbaFormat INTEGER,
    NamespaceFeatures INTEGER,
    RawIdentifyNamespace BLOB,
    FOREIGN KEY (TestSessionId) REFERENCES TestSessions(Id) ON DELETE RESTRICT
);
""";

        private const string Migration002 = """
CREATE INDEX IF NOT EXISTS IX_TestSessions_StartedAt ON TestSessions (StartedAt);
CREATE INDEX IF NOT EXISTS IX_TestSessions_DeviceId ON TestSessions (DeviceId);
CREATE INDEX IF NOT EXISTS IX_TestSessions_SessionId ON TestSessions (SessionId);
CREATE INDEX IF NOT EXISTS IX_Devices_SerialNumber ON Devices (SerialNumber);
""";

        private const string Migration003 = """
ALTER TABLE ProductProfiles ADD COLUMN ProductFamily TEXT NOT NULL DEFAULT '';
ALTER TABLE ProductProfiles ADD COLUMN SourceName TEXT NOT NULL DEFAULT '';
ALTER TABLE ProductProfiles ADD COLUMN SourceReference TEXT NOT NULL DEFAULT '';
ALTER TABLE ProductProfiles ADD COLUMN VerifiedAt TEXT NOT NULL DEFAULT '';
ALTER TABLE ProductProfiles ADD COLUMN ProfileStatus TEXT NOT NULL DEFAULT 'Incomplete';
ALTER TABLE ProductProfiles ADD COLUMN PerformanceProfileId TEXT NOT NULL DEFAULT '';
ALTER TABLE ProductProfiles ADD COLUMN ThermalProfileId TEXT NOT NULL DEFAULT '';
ALTER TABLE ProductProfiles ADD COLUMN QcProfileId TEXT NOT NULL DEFAULT '';
ALTER TABLE TestSessions ADD COLUMN ProductProfileIdAtTest TEXT;
ALTER TABLE TestSessions ADD COLUMN RatedTBWBytesAtTest TEXT;
ALTER TABLE TestSessions ADD COLUMN TBWUsedBytes TEXT;
ALTER TABLE TestSessions ADD COLUMN TBWRemainingBytes TEXT;
ALTER TABLE TestSessions ADD COLUMN TBWUsedPercent REAL;
ALTER TABLE TestSessions ADD COLUMN TBWRemainingPercent REAL;
ALTER TABLE TestSessions ADD COLUMN TbwStatus TEXT;
INSERT OR REPLACE INTO ProductProfiles
(ProductId, Manufacturer, ModelPattern, CapacityBytes, InterfaceType, RatedTBWBytes, WarrantyMonths, ApprovedFirmware, ProfileVersion, IsActive,
 ProductFamily, SourceName, SourceReference, VerifiedAt, ProfileStatus, PerformanceProfileId, ThermalProfileId, QcProfileId)
VALUES
('INTEL-660P-512GB', 'Intel', 'SSDPEKNW512G8', 512110190592, 'NVMe', '100000000000000', NULL, '', '1.0', 1,
 'Intel 660p', 'Intel SSD 660p Series Product Brief', 'Intel SSD 660p Series Product Brief', '2026-08-27', 'Verified', '', '', ''),
('INTEL-660P-1TB', 'Intel', 'SSDPEKNW010T8', 1024209543168, 'NVMe', '200000000000000', NULL, '', '1.0', 1,
 'Intel 660p', 'Intel SSD 660p Series Product Brief', 'Intel SSD 660p Series Product Brief', '2026-08-27', 'Verified', '', '', ''),
('INTEL-660P-2TB', 'Intel', 'SSDPEKNW020T8', 2048408248320, 'NVMe', '400000000000000', NULL, '', '1.0', 1,
 'Intel 660p', 'Intel SSD 660p Series Product Brief', 'Intel SSD 660p Series Product Brief', '2026-08-27', 'Verified', '', '', '');
""";
    }
}
