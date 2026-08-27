using System.Numerics;

namespace PIXINIT.SsdUtility.Models
{
    public sealed class TbwCalculation
    {
        public bool IsAvailable { get; set; }
        public BigInteger? RatedTbwBytes { get; set; }
        public BigInteger? ActualHostWritesBytes { get; set; }
        public BigInteger? TbwUsedBytes { get; set; }
        public BigInteger? TbwRemainingBytes { get; set; }
        public double? TbwUsedPercent { get; set; }
        public double? TbwRemainingPercent { get; set; }
        public string Status { get; set; } = "Unavailable";
    }
}
