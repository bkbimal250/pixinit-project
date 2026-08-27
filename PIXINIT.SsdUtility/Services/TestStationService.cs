using System;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using PIXINIT.SsdUtility.Data;

namespace PIXINIT.SsdUtility.Services
{
    public sealed class TestStationService : ITestStationService
    {
        private readonly PixinitDb _db;

        public TestStationService(PixinitDb? db = null)
        {
            _db = db ?? new PixinitDb();
        }

        public async Task<long?> SaveCurrentStationAsync()
        {
            try
            {
                await _db.InitializeAsync();
                await using var connection = _db.CreateConnection();
                await connection.OpenAsync();

                string computerName = Environment.MachineName;
                string stationId = $"{computerName}-{RuntimeInformation.OSArchitecture}";
                string now = DateTimeOffset.UtcNow.ToString("O");

                await using var find = connection.CreateCommand();
                find.CommandText = "SELECT Id FROM TestStations WHERE StationId = $stationId;";
                find.Parameters.AddWithValue("$stationId", stationId);
                object? found = await find.ExecuteScalarAsync();

                if (found is long id)
                {
                    await using var update = connection.CreateCommand();
                    update.CommandText = """
UPDATE TestStations SET ComputerName=$computer, Cpu=$cpu, RamBytes=$ram, WindowsVersion=$windowsVersion,
WindowsBuild=$windowsBuild, Motherboard=$motherboard, BiosVersion=$bios, PixinitVersion=$pixinit, UpdatedAt=$updatedAt
WHERE Id=$id;
""";
                    AddStationParameters(update, computerName, now);
                    update.Parameters.AddWithValue("$id", id);
                    await update.ExecuteNonQueryAsync();
                    return id;
                }

                await using var insert = connection.CreateCommand();
                insert.CommandText = """
INSERT INTO TestStations (StationId, ComputerName, Cpu, RamBytes, WindowsVersion, WindowsBuild, Motherboard, BiosVersion, PixinitVersion, CreatedAt, UpdatedAt)
VALUES ($stationId, $computer, $cpu, $ram, $windowsVersion, $windowsBuild, $motherboard, $bios, $pixinit, $createdAt, $updatedAt);
SELECT last_insert_rowid();
""";
                insert.Parameters.AddWithValue("$stationId", stationId);
                AddStationParameters(insert, computerName, now);
                insert.Parameters.AddWithValue("$createdAt", now);
                return (long)(await insert.ExecuteScalarAsync() ?? 0L);
            }
            catch
            {
                return null;
            }
        }

        private static void AddStationParameters(SqliteCommand command, string computerName, string now)
        {
            command.Parameters.AddWithValue("$computer", computerName);
            command.Parameters.AddWithValue("$cpu", ReadWmiValue(@"\\.\root\cimv2", "SELECT Name FROM Win32_Processor", "Name"));
            command.Parameters.AddWithValue("$ram", GetRamBytes());
            command.Parameters.AddWithValue("$windowsVersion", RuntimeInformation.OSDescription);
            command.Parameters.AddWithValue("$windowsBuild", Environment.OSVersion.Version.ToString());
            command.Parameters.AddWithValue("$motherboard", ReadWmiValue(@"\\.\root\cimv2", "SELECT Product FROM Win32_BaseBoard", "Product"));
            command.Parameters.AddWithValue("$bios", ReadWmiValue(@"\\.\root\cimv2", "SELECT SMBIOSBIOSVersion FROM Win32_BIOS", "SMBIOSBIOSVersion"));
            command.Parameters.AddWithValue("$pixinit", ApplicationInfo.Version);
            command.Parameters.AddWithValue("$updatedAt", now);
        }

        private static long? GetRamBytes()
        {
            try
            {
                string value = ReadWmiValue(@"\\.\root\cimv2", "SELECT TotalPhysicalMemory FROM Win32_ComputerSystem", "TotalPhysicalMemory");
                return long.TryParse(value, out long bytes) ? bytes : null;
            }
            catch
            {
                return null;
            }
        }

        private static string ReadWmiValue(string scopePath, string query, string property)
        {
            try
            {
                using var searcher = new ManagementObjectSearcher(new ManagementScope(scopePath), new ObjectQuery(query));
                using ManagementObjectCollection results = searcher.Get();
                foreach (ManagementObject item in results)
                {
                    return item[property]?.ToString()?.Trim() ?? "Unavailable";
                }
            }
            catch
            {
                return "Unavailable";
            }

            return "Unavailable";
        }
    }
}
