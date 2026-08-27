namespace PIXINIT.SsdUtility.Models
{
    public sealed class ProductProfile
    {
        public string ProductId { get; set; } = string.Empty;
        public string Manufacturer { get; set; } = "Unknown";
        public string ModelPattern { get; set; } = string.Empty;
        public ulong? CapacityBytes { get; set; }
        public string InterfaceType { get; set; } = string.Empty;
        public ulong? RatedTBWBytes { get; set; }
        public int? WarrantyMonths { get; set; }
        public string ApprovedFirmware { get; set; } = string.Empty;
        public string ProfileVersion { get; set; } = string.Empty;
        public string PerformanceProfileId { get; set; } = string.Empty;
        public string ThermalProfileId { get; set; } = string.Empty;
        public string QcProfileId { get; set; } = string.Empty;
        public string SourceName { get; set; } = string.Empty;
        public string SourceReference { get; set; } = string.Empty;
        public string VerifiedAt { get; set; } = string.Empty;
        public string ProfileStatus { get; set; } = "Incomplete";
        public bool IsActive { get; set; }
        public bool IsKnownProfile { get; set; }
        public ProductProfileResolutionStatus ResolutionStatus { get; set; } = ProductProfileResolutionStatus.ProfileNotFound;
        public string ProductFamily { get; set; } = "Unknown";
    }

    public enum ProductProfileResolutionStatus
    {
        ProfileFound,
        ProfileNotFound,
        ProfileIncomplete
    }
}
