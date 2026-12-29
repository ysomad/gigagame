using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Backend.Health;

public static class HealthEndpoint
{
    public const string Path = "/health";

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(Path, HandleAsync);
    }

    private static async Task<IResult> HandleAsync(IDatabaseProbe probe, CancellationToken cancellationToken)
    {
        if (await probe.IsReachableAsync(cancellationToken))
        {
            return Results.Ok(new HealthResponse("ok", "ok"));
        }

        return Results.Json(new HealthResponse("degraded", "unreachable"), statusCode: 503);
    }
}
