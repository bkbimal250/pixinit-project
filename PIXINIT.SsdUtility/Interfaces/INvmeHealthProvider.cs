using System.Threading;
using System.Threading.Tasks;
using PIXINIT.SsdUtility.Models;

namespace PIXINIT.SsdUtility.Interfaces
{
    /// <summary>
    /// Abstraction for NVMe health providers. Implementations should
    /// attempt to retrieve the NVMe SMART/Health Information Log and
    /// return a parsed NvmeHealthSnapshot or null if unavailable.
    /// </summary>
    public interface INvmeHealthProvider
    {
        /// <summary>
        /// Retrieve NVMe health information for the specified physical drive index.
        /// The provider should open the physical device safely and attempt to
        /// query the NVMe SMART/Health Information Log.
        /// </summary>
        Task<NvmeHealthSnapshot?> GetHealthAsync(int physicalDriveIndex, CancellationToken cancellationToken);
    }
}
