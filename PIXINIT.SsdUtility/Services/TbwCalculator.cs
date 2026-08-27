using System.Numerics;
using PIXINIT.SsdUtility.Models;

namespace PIXINIT.SsdUtility.Services
{
    public sealed class TbwCalculator : ITbwCalculator
    {
        public TbwCalculation Calculate(BigInteger? actualHostWritesBytes, ProductProfile? productProfile)
        {
            if (!actualHostWritesBytes.HasValue || productProfile?.RatedTBWBytes == null || productProfile.RatedTBWBytes.Value == 0)
            {
                return new TbwCalculation
                {
                    IsAvailable = false,
                    ActualHostWritesBytes = actualHostWritesBytes,
                    Status = "Unavailable"
                };
            }

            BigInteger rated = productProfile.RatedTBWBytes.Value;
            BigInteger used = actualHostWritesBytes.Value;
            BigInteger remaining = rated - used;
            if (remaining < BigInteger.Zero)
            {
                remaining = BigInteger.Zero;
            }

            double usedPercent = (double)used / (double)rated * 100d;

            // Rated TBW comes from ProductProfile manufacturer data; Host Writes comes
            // from NVMe SMART/Health. Both stay as raw bytes until final display.
            return new TbwCalculation
            {
                IsAvailable = true,
                RatedTbwBytes = rated,
                ActualHostWritesBytes = actualHostWritesBytes,
                TbwUsedBytes = used,
                TbwRemainingBytes = remaining,
                TbwUsedPercent = usedPercent,
                TbwRemainingPercent = Math.Max(0d, 100d - usedPercent),
                Status = used > rated ? "Exceeded Rated Endurance" : "Available"
            };
        }

        public double? CalculateUsedPercent(BigInteger? hostWritesBytes, ProductProfile? productProfile)
        {
            return Calculate(hostWritesBytes, productProfile).TbwUsedPercent;
        }

        public BigInteger? CalculateRemainingBytes(BigInteger? hostWritesBytes, ProductProfile? productProfile)
        {
            return Calculate(hostWritesBytes, productProfile).TbwRemainingBytes;
        }
    }
}
