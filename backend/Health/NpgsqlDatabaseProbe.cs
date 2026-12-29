using System.Threading;
using System.Threading.Tasks;

using Npgsql;

namespace Backend.Health;

public sealed class NpgsqlDatabaseProbe : IDatabaseProbe
{
    private readonly NpgsqlDataSource _dataSource;

    public NpgsqlDatabaseProbe(NpgsqlDataSource dataSource)
    {
        _dataSource = dataSource;
    }

    public async Task<bool> IsReachableAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var command = _dataSource.CreateCommand("SELECT 1");
            await command.ExecuteScalarAsync(cancellationToken);
            return true;
        }
        catch (NpgsqlException)
        {
            return false;
        }
    }
}
