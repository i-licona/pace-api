using DotNet.Testcontainers.Images;
using Testcontainers.PostgreSql;
using Xunit;

namespace Pace.IntegrationTests.Infrastructure;

public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder(
        new DockerImage("postgis/postgis:18-3.6", new Platform("linux/amd64")))
    .WithDatabase("pace_test")
    .WithUsername("pace_test")
    .WithPassword("pace_test")
    .Build();

    public string ConnectionString => _container.GetConnectionString();

    public ValueTask InitializeAsync() => new(_container.StartAsync());

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "postgres";
}