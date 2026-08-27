using System;
using PIXINIT.SsdUtility.Models;

namespace PIXINIT.SsdUtility.Storage
{
    public static class ProductProfileResolver
    {
        public static ProductProfile Resolve(NvmeIdentifyController? identify, global::PIXINIT.SsdUtility.SsdDevice? device)
        {
            string model = FirstNonEmpty(identify?.ModelNumber, device?.Model);
            string vendor = ResolveVendor(identify?.VendorId, model);
            ulong capacityBytes = device?.SizeBytes ?? 0;
            string interfaceType = device?.InterfaceName ?? string.Empty;

            ProductProfile? verified = ProductProfileCatalog.FindVerified(model, capacityBytes, interfaceType);
            if (verified != null)
            {
                return verified;
            }

            return new ProductProfile
            {
                ProductId = string.Empty,
                Manufacturer = vendor,
                ModelPattern = model,
                CapacityBytes = device?.SizeBytes,
                InterfaceType = interfaceType,
                ProductFamily = ResolveFamily(model),
                RatedTBWBytes = null,
                WarrantyMonths = null,
                ApprovedFirmware = string.Empty,
                ProfileVersion = string.Empty,
                PerformanceProfileId = string.Empty,
                ThermalProfileId = string.Empty,
                QcProfileId = string.Empty,
                IsActive = false,
                IsKnownProfile = false,
                ResolutionStatus = ProductProfileResolutionStatus.ProfileNotFound
            };
        }

        private static string ResolveVendor(ushort? vendorId, string model)
        {
            if (vendorId == 0x8086 || model.StartsWith("INTEL", StringComparison.OrdinalIgnoreCase))
            {
                return "Intel";
            }

            return string.IsNullOrWhiteSpace(model) ? "Unknown" : model.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
        }

        private static string ResolveFamily(string model)
        {
            if (model.Contains("SSDPEKNW", StringComparison.OrdinalIgnoreCase))
            {
                return "Intel 660p";
            }

            return string.IsNullOrWhiteSpace(model) ? "Unknown" : model;
        }

        private static string FirstNonEmpty(params string?[] values)
        {
            foreach (string? value in values)
            {
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value.Trim();
                }
            }

            return string.Empty;
        }
    }
}
