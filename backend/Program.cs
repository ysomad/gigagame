using Backend.Health;

using System;

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

// Composition root of the backend process.
var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Database")
    ?? throw new InvalidOperationException("ConnectionStrings:Database is not set.");
builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
builder.Services.AddSingleton<IDatabaseProbe, NpgsqlDatabaseProbe>();

var app = builder.Build();
HealthEndpoint.Map(app);
app.Run();

/// <summary>Entry type, visible to <c>WebApplicationFactory</c> in tests.</summary>
public partial class Program
{
}
