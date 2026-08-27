using System.Numerics;
using PIXINIT.SsdUtility.Models;

namespace PIXINIT.SsdUtility.Services
{
    public interface ITbwCalculator
    {
        TbwCalculation Calculate(BigInteger? actualHostWritesBytes, ProductProfile? productProfile);
        double? CalculateUsedPercent(BigInteger? hostWritesBytes, ProductProfile? productProfile);
        BigInteger? CalculateRemainingBytes(BigInteger? hostWritesBytes, ProductProfile? productProfile);
    }
}
