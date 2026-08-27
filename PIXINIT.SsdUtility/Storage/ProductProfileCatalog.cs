using System;
using System.Collections.Generic;
using PIXINIT.SsdUtility.Models;

namespace PIXINIT.SsdUtility.Storage
{
    public static class ProductProfileCatalog
    {
        public const long DecimalTbBytes = 1_000_000_000_000L;
        private const string SourceName = "Intel SSD 660p Series Product Brief";
        private const string SourceReference = "Intel SSD 660p Series Product Brief";
        private const string VerifiedAt = "2026-08-27";

        public static IReadOnlyList<ProductProfile> VerifiedProfiles { get; } =
        [
            Create("INTEL-660P-512GB", "SSDPEKNW512G8", 512_110_190_592UL, 100),
            Create("INTEL-660P-1TB", "SSDPEKNW010T8", 1_024_209_543_168UL, 200),
            Create("INTEL-660P-2TB", "SSDPEKNW020T8", 2_048_408_248_320UL, 400)
        ];

        private static ProductProfile Create(string productId, string modelPattern, ulong capacityBytes, ulong ratedTbwTb) =>
            new()
            {
                ProductId = productId,
                Manufacturer = "Intel",
                ModelPattern = modelPattern,
                ProductFamily = "Intel 660p",
                CapacityBytes = capacityBytes,
                InterfaceType = "NVMe",
                RatedTBWBytes = ratedTbwTb * (ulong)DecimalTbBytes,
                WarrantyMonths = null,
                ApprovedFirmware = string.Empty,
                ProfileVersion = "1.0",
                PerformanceProfileId = string.Empty,
                ThermalProfileId = string.Empty,
                QcProfileId = string.Empty,
                SourceName = SourceName,
                SourceReference = SourceReference,
                VerifiedAt = VerifiedAt,
                ProfileStatus = "Verified",
                IsActive = true,
                IsKnownProfile = true,
                ResolutionStatus = ProductProfileResolutionStatus.ProfileFound
            };

        public static ProductProfile? FindVerified(string model, ulong capacityBytes, string interfaceType)
        {
            string normalizedModel = model.Trim().ToUpperInvariant();
            string normalizedInterface = interfaceType.Trim().ToUpperInvariant();

            foreach (ProductProfile profile in VerifiedProfiles)
            {
                bool modelMatches = normalizedModel.Equals(profile.ModelPattern.ToUpperInvariant(), StringComparison.Ordinal) ||
                    normalizedModel.Contains(profile.ModelPattern.ToUpperInvariant(), StringComparison.Ordinal);
                bool capacityMatches = profile.CapacityBytes == capacityBytes;
                bool interfaceMatches = normalizedInterface.Contains(profile.InterfaceType.ToUpperInvariant(), StringComparison.Ordinal);

                if (modelMatches && capacityMatches && interfaceMatches)
                {
                    return Clone(profile);
                }
            }

            return null;
        }

        private static ProductProfile Clone(ProductProfile profile) =>
            new()
            {
                ProductId = profile.ProductId,
                Manufacturer = profile.Manufacturer,
                ModelPattern = profile.ModelPattern,
                ProductFamily = profile.ProductFamily,
                CapacityBytes = profile.CapacityBytes,
                InterfaceType = profile.InterfaceType,
                RatedTBWBytes = profile.RatedTBWBytes,
                WarrantyMonths = profile.WarrantyMonths,
                ApprovedFirmware = profile.ApprovedFirmware,
                ProfileVersion = profile.ProfileVersion,
                PerformanceProfileId = profile.PerformanceProfileId,
                ThermalProfileId = profile.ThermalProfileId,
                QcProfileId = profile.QcProfileId,
                SourceName = profile.SourceName,
                SourceReference = profile.SourceReference,
                VerifiedAt = profile.VerifiedAt,
                ProfileStatus = profile.ProfileStatus,
                IsActive = profile.IsActive,
                IsKnownProfile = profile.IsKnownProfile,
                ResolutionStatus = profile.ResolutionStatus
            };
    }
}
