using System.Threading;
using System.Threading.Tasks;
using PIXINIT.SsdUtility.Models;

namespace PIXINIT.SsdUtility.Interfaces
{
    public interface INvmeNamespaceProvider
    {
        Task<NvmeIdentifyNamespace?> GetIdentifyNamespaceAsync(int physicalDriveIndex, uint namespaceId, CancellationToken cancellationToken);
    }
}
