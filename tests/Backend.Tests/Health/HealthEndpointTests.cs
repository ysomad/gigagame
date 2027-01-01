using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using Backend.Health;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Moq;

using NUnit.Framework;

namespace Backend.Tests.Health;

public class HealthEndpointTests
{
    [Test]
    public async Task ReturnsOkWhenDatabaseIsReachable()
    {
        using var response = await GetHealthAsync(databaseReachable: true);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task ReturnsServiceUnavailableWhenDatabaseIsDown()
    {
        using var response = await GetHealthAsync(databaseReachable: false);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
    }

    private static async Task<HttpResponseMessage> GetHealthAsync(bool databaseReachable)
    {
        var probe = new Mock<IDatabaseProbe>();
        probe.Setup(p => p.IsReachableAsync(It.IsAny<CancellationToken>())).ReturnsAsync(databaseReachable);

        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Database", "Host=unused");
            builder.ConfigureServices(services => services.Replace(ServiceDescriptor.Singleton(probe.Object)));
        });
        using var client = factory.CreateClient();
        return await client.GetAsync(HealthEndpoint.Path);
    }
}
