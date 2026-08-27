using System.Threading.Tasks;

namespace PIXINIT.SsdUtility.Services
{
    public interface ITestStationService
    {
        Task<long?> SaveCurrentStationAsync();
    }
}
