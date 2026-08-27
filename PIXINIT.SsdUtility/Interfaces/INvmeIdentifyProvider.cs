using System.Threading;
using System.Threading.Tasks;
using PIXINIT.SsdUtility.Models;

namespace PIXINIT.SsdUtility.Interfaces
{
    public interface INvmeIdentifyProvider
    {
        Task<NvmeIdentifyController?> GetIdentifyControllerAsync(int physicalDriveIndex, CancellationToken cancellationToken);
    }
}
