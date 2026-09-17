using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Management;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using PIXINIT.SsdUtility.Models;

namespace PIXINIT.SsdUtility.Storage
{
    public sealed class SmartHealthProvider
    {
        public Task<NvmeHealthSnapshot?> GetHealthAsync(SsdDevice device, CancellationToken cancellationToken)
        {
            return Task.Run<NvmeHealthSnapshot?>(() =>
            {
                var snapshot = new NvmeHealthSnapshot
                {
                    IsAvailable = false,
                    IsComplete = false,
                    HealthStatus = NvmeHealthStatus.Unavailable,
                    HealthSource = GetHealthSource(device)
                };

                try
                {
                    NvmeHealthSnapshot? reliabilitySnapshot = TryGetReliabilityCounterSnapshot(device);
                    if (reliabilitySnapshot != null)
                    {
                        return reliabilitySnapshot;
                    }

                    SmartStatus? status = FindStatus(device);
                    SmartData? data = FindData(device);

                    if (status == null && data == null)
                    {
                        snapshot.ErrorMessage = "SMART data is not exposed by this Windows storage driver.";
                        return snapshot;
                    }

                    IReadOnlyDictionary<byte, SmartAttribute> attributes = data == null
                        ? new Dictionary<byte, SmartAttribute>()
                        : ParseAttributes(data.VendorSpecific);

                    snapshot.IsAvailable = true;
                    snapshot.IsComplete = data != null;
                    snapshot.HealthStatus = status?.PredictFailure == true ? NvmeHealthStatus.Critical : NvmeHealthStatus.Healthy;
                    snapshot.CriticalWarning = status?.PredictFailure == true ? (byte)1 : (byte)0;
                    snapshot.TemperatureCelsius = FirstRawByteValue(attributes, 194, 190);
                    snapshot.PowerOnHours = FirstRawValue(attributes, 9);
                    snapshot.PowerCycles = FirstRawValue(attributes, 12);
                    snapshot.UnsafeShutdowns = FirstRawValue(attributes, 192);
                    snapshot.MediaAndDataIntegrityErrors = FirstRawValue(attributes, 187, 198, 197);
                    snapshot.HostWritesBytes = SectorsToBytes(FirstRawValue(attributes, 241));
                    snapshot.HostReadsBytes = SectorsToBytes(FirstRawValue(attributes, 242));
                    snapshot.PercentageUsed = EstimatePercentageUsed(attributes);
                    snapshot.RawLog = data?.VendorSpecific;

                    return snapshot;
                }
                catch (Exception ex)
                {
                    snapshot.ErrorMessage = $"SMART retrieval failed: {ex.Message}";
                    return snapshot;
                }
            }, cancellationToken);
        }

        private static NvmeHealthSnapshot? TryGetReliabilityCounterSnapshot(SsdDevice device)
        {
            ReliabilityCounter? counter = FindReliabilityCounter(device);
            if (counter == null)
            {
                return null;
            }

            UInt128? totalErrors = Add(counter.ReadErrorsTotal, counter.WriteErrorsTotal);
            UInt128? uncorrectedErrors = Add(counter.ReadErrorsUncorrected, counter.WriteErrorsUncorrected);
            return new NvmeHealthSnapshot
            {
                IsAvailable = true,
                IsComplete = true,
                HealthSource = GetHealthSource(device),
                HealthStatus = EvaluateReliabilityHealth(device, uncorrectedErrors),
                CriticalWarning = uncorrectedErrors.HasValue && uncorrectedErrors.Value > 0 ? (byte)1 : (byte)0,
                TemperatureCelsius = counter.Temperature,
                PercentageUsed = counter.Wear,
                PowerOnHours = counter.PowerOnHours,
                PowerCycles = counter.StartStopCycleCount,
                MediaAndDataIntegrityErrors = totalErrors
            };
        }

        private static ReliabilityCounter? FindReliabilityCounter(SsdDevice device)
        {
            var counters = QueryReliabilityCounters();
            if (counters.Count == 0)
            {
                return null;
            }

            if (device.PhysicalDriveNumber.HasValue)
            {
                string driveNumber = device.PhysicalDriveNumber.Value.ToString(CultureInfo.InvariantCulture);
                ReliabilityCounter? match = counters.FirstOrDefault(c => c.DeviceId.Equals(driveNumber, StringComparison.OrdinalIgnoreCase));
                if (match != null)
                {
                    return match;
                }
            }

            string deviceId = device.DeviceId.Trim();
            if (!string.IsNullOrWhiteSpace(deviceId))
            {
                ReliabilityCounter? match = counters.FirstOrDefault(c => c.DeviceId.Equals(deviceId, StringComparison.OrdinalIgnoreCase));
                if (match != null)
                {
                    return match;
                }
            }

            return counters.Count == 1 ? counters[0] : null;
        }

        private static IReadOnlyList<ReliabilityCounter> QueryReliabilityCounters()
        {
            try
            {
                var counters = new List<ReliabilityCounter>();
                var scope = new ManagementScope(@"\\.\ROOT\Microsoft\Windows\Storage");
                scope.Connect();

                using var searcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT * FROM MSFT_StorageReliabilityCounter"));
                using var results = searcher.Get();

                foreach (ManagementObject item in results)
                {
                    counters.Add(new ReliabilityCounter
                    {
                        DeviceId = GetText(item, "DeviceId"),
                        Temperature = GetNullableNumber<byte>(item, "Temperature"),
                        Wear = GetNullableNumber<byte>(item, "Wear"),
                        PowerOnHours = ToUInt128(GetNullableNumber<ushort>(item, "PowerOnHours")),
                        StartStopCycleCount = ToUInt128(GetNullableNumber<uint>(item, "StartStopCycleCount")),
                        ReadErrorsTotal = ToUInt128(GetNullableNumber<ulong>(item, "ReadErrorsTotal")),
                        WriteErrorsTotal = ToUInt128(GetNullableNumber<ulong>(item, "WriteErrorsTotal")),
                        ReadErrorsUncorrected = ToUInt128(GetNullableNumber<ulong>(item, "ReadErrorsUncorrected")),
                        WriteErrorsUncorrected = ToUInt128(GetNullableNumber<ulong>(item, "WriteErrorsUncorrected"))
                    });
                }

                return counters;
            }
            catch
            {
                return Array.Empty<ReliabilityCounter>();
            }
        }

        private static NvmeHealthStatus EvaluateReliabilityHealth(SsdDevice device, UInt128? uncorrectedErrors)
        {
            if (device.HealthStatus == 2)
            {
                return NvmeHealthStatus.Critical;
            }

            if (device.HealthStatus == 1 || (uncorrectedErrors.HasValue && uncorrectedErrors.Value > 0))
            {
                return NvmeHealthStatus.Warning;
            }

            return NvmeHealthStatus.Healthy;
        }

        private static string GetHealthSource(SsdDevice device)
        {
            if (device.InterfaceName == "Unknown")
            {
                return "SMART";
            }

            return $"{device.InterfaceName} SMART";
        }

        private static SmartStatus? FindStatus(SsdDevice device)
        {
            var statuses = QuerySmartStatuses();
            return FindBestMatch(statuses, device);
        }

        private static SmartData? FindData(SsdDevice device)
        {
            var data = QuerySmartData();
            return FindBestMatch(data, device);
        }

        private static T? FindBestMatch<T>(IReadOnlyList<T> items, SsdDevice device)
            where T : SmartRecord
        {
            if (items.Count == 0)
            {
                return null;
            }

            string pnp = NormalizeInstance(device.PnpDeviceId);
            if (!string.IsNullOrWhiteSpace(pnp))
            {
                T? pnpMatch = items.FirstOrDefault(i => NormalizeInstance(i.InstanceName).Contains(pnp, StringComparison.OrdinalIgnoreCase));
                if (pnpMatch != null)
                {
                    return pnpMatch;
                }
            }

            string model = NormalizeText(device.Model);
            if (!string.IsNullOrWhiteSpace(model))
            {
                T? modelMatch = items.FirstOrDefault(i => NormalizeText(i.InstanceName).Contains(model, StringComparison.OrdinalIgnoreCase));
                if (modelMatch != null)
                {
                    return modelMatch;
                }
            }

            return items.Count == 1 ? items[0] : null;
        }

        private static IReadOnlyList<SmartStatus> QuerySmartStatuses()
        {
            var records = new List<SmartStatus>();
            var scope = new ManagementScope(@"\\.\root\wmi");
            scope.Connect();

            using var searcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT InstanceName, PredictFailure, Reason FROM MSStorageDriver_FailurePredictStatus"));
            using var results = searcher.Get();

            foreach (ManagementObject item in results)
            {
                records.Add(new SmartStatus
                {
                    InstanceName = Convert.ToString(item["InstanceName"], CultureInfo.InvariantCulture) ?? string.Empty,
                    PredictFailure = Convert.ToBoolean(item["PredictFailure"], CultureInfo.InvariantCulture),
                    Reason = item["Reason"] == null ? null : Convert.ToUInt32(item["Reason"], CultureInfo.InvariantCulture)
                });
            }

            return records;
        }

        private static string GetText(ManagementObject item, string propertyName)
        {
            object? value = item[propertyName];
            string? text = value?.ToString()?.Trim();
            return string.IsNullOrWhiteSpace(text) ? string.Empty : text;
        }

        private static T? GetNullableNumber<T>(ManagementObject item, string propertyName)
            where T : struct
        {
            object? value = item[propertyName];
            if (value == null)
            {
                return null;
            }

            return (T)Convert.ChangeType(value, typeof(T), CultureInfo.InvariantCulture);
        }

        private static UInt128? ToUInt128<T>(T? value)
            where T : struct, IConvertible
        {
            return value.HasValue
                ? Convert.ToUInt64(value.Value, CultureInfo.InvariantCulture)
                : null;
        }

        private static UInt128? Add(UInt128? left, UInt128? right)
        {
            if (!left.HasValue && !right.HasValue)
            {
                return null;
            }

            return left.GetValueOrDefault() + right.GetValueOrDefault();
        }

        private static IReadOnlyList<SmartData> QuerySmartData()
        {
            var records = new List<SmartData>();
            var scope = new ManagementScope(@"\\.\root\wmi");
            scope.Connect();

            using var searcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT InstanceName, VendorSpecific FROM MSStorageDriver_FailurePredictData"));
            using var results = searcher.Get();

            foreach (ManagementObject item in results)
            {
                records.Add(new SmartData
                {
                    InstanceName = Convert.ToString(item["InstanceName"], CultureInfo.InvariantCulture) ?? string.Empty,
                    VendorSpecific = item["VendorSpecific"] as byte[] ?? Array.Empty<byte>()
                });
            }

            return records;
        }

        private static IReadOnlyDictionary<byte, SmartAttribute> ParseAttributes(byte[] vendorSpecific)
        {
            var attributes = new Dictionary<byte, SmartAttribute>();
            const int firstAttributeOffset = 2;
            const int attributeLength = 12;

            for (int offset = firstAttributeOffset; offset + attributeLength <= vendorSpecific.Length; offset += attributeLength)
            {
                byte id = vendorSpecific[offset];
                if (id == 0)
                {
                    continue;
                }

                ulong raw = 0;
                for (int i = 0; i < 6; i++)
                {
                    raw |= (ulong)vendorSpecific[offset + 5 + i] << (8 * i);
                }

                attributes[id] = new SmartAttribute(id, vendorSpecific[offset + 3], vendorSpecific[offset + 4], raw);
            }

            return attributes;
        }

        private static UInt128? FirstRawValue(IReadOnlyDictionary<byte, SmartAttribute> attributes, params byte[] attributeIds)
        {
            foreach (byte id in attributeIds)
            {
                if (attributes.TryGetValue(id, out SmartAttribute attribute))
                {
                    return attribute.RawValue;
                }
            }

            return null;
        }

        private static double? FirstRawByteValue(IReadOnlyDictionary<byte, SmartAttribute> attributes, params byte[] attributeIds)
        {
            foreach (byte id in attributeIds)
            {
                if (attributes.TryGetValue(id, out SmartAttribute attribute))
                {
                    return attribute.RawValue & 0xFF;
                }
            }

            return null;
        }

        private static byte? EstimatePercentageUsed(IReadOnlyDictionary<byte, SmartAttribute> attributes)
        {
            if (attributes.TryGetValue(231, out SmartAttribute lifeLeft) && lifeLeft.CurrentValue <= 100)
            {
                return checked((byte)Math.Clamp(100 - lifeLeft.CurrentValue, 0, 100));
            }

            if (attributes.TryGetValue(233, out SmartAttribute mediaWearout) && mediaWearout.CurrentValue <= 100)
            {
                return checked((byte)Math.Clamp(100 - mediaWearout.CurrentValue, 0, 100));
            }

            return null;
        }

        private static BigInteger? SectorsToBytes(UInt128? sectors)
        {
            if (!sectors.HasValue)
            {
                return null;
            }

            return BigInteger.Parse(sectors.Value.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture) * 512;
        }

        private static string NormalizeInstance(string value) =>
            value.Replace("\\", string.Empty, StringComparison.Ordinal)
                .Replace("_", string.Empty, StringComparison.Ordinal)
                .Replace("&", string.Empty, StringComparison.Ordinal)
                .Trim();

        private static string NormalizeText(string value) =>
            value.Replace(" ", string.Empty, StringComparison.Ordinal)
                .Replace("-", string.Empty, StringComparison.Ordinal)
                .Trim();

        private abstract class SmartRecord
        {
            public string InstanceName { get; init; } = string.Empty;
        }

        private sealed class SmartStatus : SmartRecord
        {
            public bool PredictFailure { get; init; }
            public uint? Reason { get; init; }
        }

        private sealed class SmartData : SmartRecord
        {
            public byte[] VendorSpecific { get; init; } = Array.Empty<byte>();
        }

        private sealed class ReliabilityCounter
        {
            public string DeviceId { get; init; } = string.Empty;
            public byte? Temperature { get; init; }
            public byte? Wear { get; init; }
            public UInt128? PowerOnHours { get; init; }
            public UInt128? StartStopCycleCount { get; init; }
            public UInt128? ReadErrorsTotal { get; init; }
            public UInt128? WriteErrorsTotal { get; init; }
            public UInt128? ReadErrorsUncorrected { get; init; }
            public UInt128? WriteErrorsUncorrected { get; init; }
        }

        private readonly record struct SmartAttribute(byte Id, byte CurrentValue, byte WorstValue, ulong RawValue);
    }
}
