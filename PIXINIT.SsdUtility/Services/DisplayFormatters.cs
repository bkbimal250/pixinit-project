using System;
using System.Globalization;
using System.Numerics;

namespace PIXINIT.SsdUtility.Services
{
    public static class DisplayFormatters
    {
        public static string FormatDecimalBytes(BigInteger? bytes)
        {
            if (!bytes.HasValue)
            {
                return "N/A";
            }

            BigInteger kb = 1000;
            BigInteger mb = kb * 1000;
            BigInteger gb = mb * 1000;
            BigInteger tb = gb * 1000;

            if (bytes.Value >= tb) return $"{(double)bytes.Value / (double)tb:0.##} TB";
            if (bytes.Value >= gb) return $"{(double)bytes.Value / (double)gb:0.##} GB";
            if (bytes.Value >= mb) return $"{(double)bytes.Value / (double)mb:0.##} MB";
            if (bytes.Value >= kb) return $"{(double)bytes.Value / (double)kb:0.##} KB";
            return $"{bytes.Value} B";
        }

        public static string FormatDecimalBytes(ulong? bytes) =>
            bytes.HasValue ? FormatDecimalBytes(new BigInteger(bytes.Value)) : "N/A";

        public static string FormatDateTime(string? value)
        {
            if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset timestamp))
            {
                return timestamp.ToLocalTime().ToString("dd MMM yyyy HH:mm:ss", CultureInfo.InvariantCulture);
            }

            return "N/A";
        }

        public static string FormatHours(UInt128? hours) =>
            hours.HasValue ? $"{hours.Value:N0} h" : "N/A";

        public static string FormatCounter(UInt128? value) =>
            value.HasValue ? value.Value.ToString("N0", CultureInfo.InvariantCulture) : "N/A";

        public static string FormatTemperature(double? celsius) =>
            celsius.HasValue ? $"{celsius.Value:0.##} °C" : "N/A";

        public static string FormatPercent(byte? value) =>
            value.HasValue ? $"{value.Value} %" : "N/A";

        public static string FormatLba(byte? format, uint? dataSize) =>
            format.HasValue ? $"Format {format.Value} - {dataSize?.ToString(CultureInfo.InvariantCulture) ?? "N/A"} bytes" : "N/A";
    }
}
