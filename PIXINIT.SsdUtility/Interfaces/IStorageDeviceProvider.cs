using System.Collections.Generic;
using System.Threading.Tasks;

namespace PIXINIT.SsdUtility.Interfaces
{
    /// <summary>
    /// Abstraction for storage device providers (SATA, NVMe, etc.).
    /// Implementations should enumerate attached devices and return a
    /// list of SsdDevice objects representing identity information.
    /// Exposing an async Task-based API keeps callers responsive.
    /// </summary>
    public interface IStorageDeviceProvider
    {
        /// <summary>
        /// Enumerate physical storage devices available to this provider.
        /// Returns an empty list if none detected or enumeration is unsupported.
        /// </summary>
        Task<List<SsdDevice>> GetDevicesAsync();
    }
}
