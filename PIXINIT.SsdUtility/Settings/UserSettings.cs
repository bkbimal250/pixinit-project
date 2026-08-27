using System;

namespace PIXINIT.SsdUtility.Settings
{
    public sealed class UserSettings
    {
        public bool FirstRunCompleted { get; set; }

        public string? TermsVersionAccepted { get; set; }

        public DateTimeOffset? AcceptedAt { get; set; }
    }
}
