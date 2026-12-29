using System.Threading;
using System.Threading.Tasks;

namespace Backend.Health;

/// <summary>Checks that the database answers.</summary>
public interface IDatabaseProbe
{
    Task<bool> IsReachableAsync(CancellationToken cancellationToken);
}
