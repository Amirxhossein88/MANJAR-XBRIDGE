using System.Threading;
using System.Threading.Tasks;

namespace ManjarXBridge.Core.Hardware
{
    /// <summary>Full hardware detection pass. Implementations must never throw to the caller.</summary>
    public interface IHardwareDetectionService
    {
        Task<HardwareSnapshot> DetectAsync(CancellationToken cancellationToken = default);
    }
}
