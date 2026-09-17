using System.Collections.Generic;
using System.Threading.Tasks;
using PIXINIT.SsdUtility.Data;
using PIXINIT.SsdUtility.Models;

namespace PIXINIT.SsdUtility.Services
{
    public interface ITestSessionService
    {
        Task InitializeAsync();
        Task<long> SaveDeviceAsync(StorageDeviceProfile profile);
        Task<TestSessionRecord> CreateSessionAsync(long deviceId, long? testStationId, ProductProfile? productProfile);
        Task SaveHealthSnapshotAsync(long testSessionId, NvmeHealthSnapshot? snapshot);
        Task SaveIdentifySnapshotAsync(long testSessionId, NvmeIdentifyController? controller, NvmeIdentifyNamespace? ns);
        Task SaveNamespaceSnapshotAsync(long testSessionId, NvmeIdentifyNamespace? ns);
        Task CompleteSessionAsync(long testSessionId, string status, string finalResult);
        Task<int> DeleteHistoryOlderThanAsync(System.TimeSpan retentionPeriod);
        Task<TestSessionRecord> SaveCompletedDiagnosticSessionAsync(StorageDeviceProfile profile, long? testStationId,
            ProductProfile? productProfile, TbwCalculation? tbw, NvmeIdentifyController? controller, NvmeIdentifyNamespace? ns, NvmeHealthSnapshot? health);
        Task<IReadOnlyList<SessionHistoryItem>> GetSessionHistoryAsync();
        Task<SessionDetails?> GetSessionByIdAsync(long testSessionId);
    }
}
