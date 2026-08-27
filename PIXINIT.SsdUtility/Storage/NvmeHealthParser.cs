using System;
using System.Buffers.Binary;
using System.Numerics;
using PIXINIT.SsdUtility.Models;

namespace PIXINIT.SsdUtility.Storage
{
    public static class NvmeHealthParser
    {
        public const int HealthLogLength = 512;
        private const int NvmeDataUnitBytes = 512_000;

        public static NvmeHealthSnapshot Parse(ReadOnlySpan<byte> payload)
        {
            if (payload.Length < HealthLogLength)
            {
                throw new ArgumentException("NVMe SMART/Health log payload must be at least 512 bytes.", nameof(payload));
            }

            var snapshot = new NvmeHealthSnapshot
            {
                IsAvailable = true,
                IsComplete = true,
                CriticalWarning = payload[0],
                TemperatureCelsius = KelvinToCelsius(ReadUInt16(payload, 1)),
                AvailableSparePercent = payload[3],
                AvailableSpareThresholdPercent = payload[4],
                PercentageUsed = payload[5],
                DataUnitsReadRaw = ReadUInt128LittleEndian(payload.Slice(32, 16)),
                DataUnitsWrittenRaw = ReadUInt128LittleEndian(payload.Slice(48, 16)),
                HostReadCommands = ReadUInt128LittleEndian(payload.Slice(64, 16)),
                HostWriteCommands = ReadUInt128LittleEndian(payload.Slice(80, 16)),
                ControllerBusyTime = ReadUInt128LittleEndian(payload.Slice(96, 16)),
                PowerCycles = ReadUInt128LittleEndian(payload.Slice(112, 16)),
                PowerOnHours = ReadUInt128LittleEndian(payload.Slice(128, 16)),
                UnsafeShutdowns = ReadUInt128LittleEndian(payload.Slice(144, 16)),
                MediaAndDataIntegrityErrors = ReadUInt128LittleEndian(payload.Slice(160, 16)),
                ErrorInformationLogEntries = ReadUInt128LittleEndian(payload.Slice(176, 16)),
                WarningCompositeTemperatureTime = ReadUInt32(payload, 192),
                CriticalCompositeTemperatureTime = ReadUInt32(payload, 196),
                RawLog = payload.Slice(0, HealthLogLength).ToArray()
            };

            snapshot.HostReadsBytes = ConvertDataUnitsToBytes(snapshot.DataUnitsReadRaw.Value);
            snapshot.HostWritesBytes = ConvertDataUnitsToBytes(snapshot.DataUnitsWrittenRaw.Value);

            for (int i = 0; i < snapshot.TemperatureSensorsCelsius.Length; i++)
            {
                ushort kelvin = ReadUInt16(payload, 200 + i * 2);
                snapshot.TemperatureSensorsCelsius[i] = kelvin == 0 ? null : KelvinToCelsius(kelvin);
            }

            snapshot.HealthStatus = NvmeHealthEvaluator.Evaluate(snapshot);
            return snapshot;
        }

        public static UInt128 ReadUInt128LittleEndian(ReadOnlySpan<byte> value)
        {
            if (value.Length < 16)
            {
                throw new ArgumentException("A UInt128 value requires 16 bytes.", nameof(value));
            }

            ulong low = BinaryPrimitives.ReadUInt64LittleEndian(value.Slice(0, 8));
            ulong high = BinaryPrimitives.ReadUInt64LittleEndian(value.Slice(8, 8));
            return ((UInt128)high << 64) | low;
        }

        public static BigInteger ConvertDataUnitsToBytes(UInt128 dataUnits)
        {
            // The NVMe SMART/Health log defines data units as thousands of 512-byte units.
            // BigInteger preserves the full 128-bit counter after multiplying by 512,000.
            return BigInteger.CreateChecked(dataUnits) * NvmeDataUnitBytes;
        }

        private static ushort ReadUInt16(ReadOnlySpan<byte> payload, int offset) =>
            BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(offset, 2));

        private static uint ReadUInt32(ReadOnlySpan<byte> payload, int offset) =>
            BinaryPrimitives.ReadUInt32LittleEndian(payload.Slice(offset, 4));

        private static double KelvinToCelsius(ushort kelvin) => kelvin - 273.15d;
    }
}
