using PIXINIT.SsdUtility.Models;

namespace PIXINIT.SsdUtility.Storage
{
    public static class NvmeHealthEvaluator
    {
        public static NvmeHealthStatus Evaluate(NvmeHealthSnapshot snapshot)
        {
            if (!snapshot.IsAvailable)
            {
                return NvmeHealthStatus.Unavailable;
            }

            byte criticalWarning = snapshot.CriticalWarning ?? 0;
            bool hasCriticalWarning = (criticalWarning & 0b0001_1100) != 0;
            bool hasWarningFlag = (criticalWarning & 0b1110_0011) != 0;

            if (hasCriticalWarning)
            {
                return NvmeHealthStatus.Critical;
            }

            if (hasWarningFlag ||
                (snapshot.AvailableSparePercent.HasValue &&
                 snapshot.AvailableSpareThresholdPercent.HasValue &&
                 snapshot.AvailableSparePercent.Value <= snapshot.AvailableSpareThresholdPercent.Value))
            {
                return NvmeHealthStatus.Warning;
            }

            return NvmeHealthStatus.Healthy;
        }
    }
}
