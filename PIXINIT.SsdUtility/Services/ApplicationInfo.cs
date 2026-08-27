using System.Reflection;

namespace PIXINIT.SsdUtility.Services
{
    public static class ApplicationInfo
    {
        public const string ProductName = "PIXINIT SSD Utility";
        public const string ProductTagline = "SSD Health, Performance and QC Platform";
        public const string CompanyName = "PIXINIT";
        public const string TermsVersion = "1.0";

        public static string Version =>
            Assembly.GetExecutingAssembly()
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
                ?.InformationalVersion
                ?? Assembly.GetExecutingAssembly().GetName().Version?.ToString()
                ?? "0.0.0";

        public const string StorageEngineVersion = "1";
        public const string HealthEngineVersion = "1";
    }
}
