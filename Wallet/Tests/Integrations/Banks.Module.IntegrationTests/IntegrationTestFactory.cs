using System.Security.Cryptography;
using System.Text;
using System.Data.Common;
using Banks.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;
using StackExchange.Redis;
using Microsoft.Extensions.Configuration;

namespace Banks.Module.IntegrationTests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class BankWebhookCollection : ICollectionFixture<BankWebhookFixture>
{
    public const string Name = "Bank webhook integration tests";
}

/// <summary>One real PostgreSQL and Redis instance shared by every webhook test class.</summary>
public sealed class BankWebhookFixture : IAsyncLifetime
{
    private const string Secret = "RWh1OTUwek00Z0hRQ3ZiX1VfcVRs";
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RedisContainer _redis = new RedisBuilder("redis:7.4.11-alpine").Build();

    public object Factory { get; private set; } = null!;
    private Type _factoryType = null!;
    private IServiceProvider Services => (IServiceProvider)_factoryType.GetProperty("Services")!.GetValue(Factory)!;
    public HttpClient Client { get; private set; } = null!;
    public string PostgresConnectionString => _postgres.GetConnectionString();

    public async Task ResetAsync()
    {
        using (var scope = Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BanksDbContext>();
            await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE banks.\"InboundWebhookMessages\"");
        }
        var redisOptions = ConfigurationOptions.Parse(_redis.GetConnectionString());
        redisOptions.AllowAdmin = true;
        using var redis = await ConnectionMultiplexer.ConnectAsync(redisOptions);
        await redis.GetDatabase().ExecuteAsync("FLUSHDB");
    }

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync());
        var apiAssembly = System.Reflection.Assembly.Load("Finova.API");
        var entryPoint = apiAssembly.GetType("Program", throwOnError: true)!;
        _factoryType = typeof(WebApplicationFactory<>).MakeGenericType(entryPoint);
        var initialFactory = Activator.CreateInstance(_factoryType)!;
        Action<IWebHostBuilder> configure = builder =>
        {
            builder.UseSetting("ConnectionStrings:finovaWalletDb", _postgres.GetConnectionString());
            builder.UseSetting("ConnectionStrings:Redis", _redis.GetConnectionString());
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Redis"] = _redis.GetConnectionString(),
                ["ConnectionStrings:finovaWalletDb"] = _postgres.GetConnectionString(),
                ["WebhooksHeaders:PayTech:Signature"] = "x-PayTech-Webhook-Signature",
                ["WebhooksHeaders:PayTech:Timestamp"] = "x-PayTech-Webhook-Timestamp",
                ["WebhooksHeaders:PayTech:SecretKey"] = Secret,
                ["WebhooksHeaders:Acme:Signature"] = "x-Acme-Webhook-Signature",
                ["WebhooksHeaders:Acme:Timestamp"] = "x-Acme-Webhook-Timestamp",
                ["WebhooksHeaders:Acme:SecretKey"] = Secret,
            }));
            builder.ConfigureServices(services =>
            {
                var db = services.SingleOrDefault(d => d.ServiceType == typeof(IDbContextOptionsConfiguration<BanksDbContext>));
                if (db is not null) services.Remove(db);
                var connection = services.SingleOrDefault(d => d.ServiceType == typeof(DbConnection));
                if (connection is not null) services.Remove(connection);
                services.AddDbContext<BanksDbContext>((_, options) => options.UseNpgsql(_postgres.GetConnectionString()));
            });
        };
        Factory = _factoryType.GetMethod("WithWebHostBuilder")!.Invoke(initialFactory, [configure])!;

        Client = (HttpClient)_factoryType.GetMethod("CreateClient", Type.EmptyTypes)!.Invoke(Factory, null)!;
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<BanksDbContext>().Database.MigrateAsync();
    }

    public HttpRequestMessage CreateRequest(string body, string? timestampOverride = null, string bankCode = "PayTech")
    {
        var timestamp = timestampOverride ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(Secret));
        var signature = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(timestamp + "." + body)));
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/bank-webhook/{bankCode}/transaction")
        {
            Content = new StringContent(body, Encoding.UTF8, "text/plain")
        };
        var signatureHeader = bankCode == "Acme"
            ? "x-Acme-Webhook-Signature"
            : "x-PayTech-Webhook-Signature";
        var timestampHeader = bankCode == "Acme"
            ? "x-Acme-Webhook-Timestamp"
            : "x-PayTech-Webhook-Timestamp";
        request.Headers.TryAddWithoutValidation(timestampHeader, timestamp);
        request.Headers.TryAddWithoutValidation(signatureHeader, signature);
        // Assumption: IdempotencyAttribute currently reads the PayTech signature header for every bank.
        if (bankCode != "PayTech")
            request.Headers.TryAddWithoutValidation("x-PayTech-Webhook-Signature", signature);
        return request;
    }

    public async Task<int> OutboxCountAsync()
    {
        using var scope = Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<BanksDbContext>().InboundWebhookMessages.CountAsync();
    }

    public async Task ExpireIdempotencyEntryAsync(string signature, TimeSpan ttl, string bankCode = "PayTech")
    {
        using var redis = await ConnectionMultiplexer.ConnectAsync(_redis.GetConnectionString());
        await redis.GetDatabase().KeyExpireAsync($"idempotency:{bankCode}:{signature}", ttl);
    }

    public async Task RenameOutboxTableAsync(string tableName)
    {
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<BanksDbContext>().Database
            .ExecuteSqlRawAsync($"ALTER TABLE banks.\"InboundWebhookMessages\" RENAME TO \"{tableName}\"");
    }

    public async Task RestoreOutboxTableAsync(string tableName)
    {
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<BanksDbContext>().Database
            .ExecuteSqlRawAsync($"ALTER TABLE banks.\"{tableName}\" RENAME TO \"InboundWebhookMessages\"");
    }

    public Task StopPostgresAsync() => _postgres.StopAsync();

    public Task StartPostgresAsync() => _postgres.StartAsync();

    public async Task DisposeAsync()
    {
        Client.Dispose();
        await ((IAsyncDisposable)Factory).DisposeAsync();
        await Task.WhenAll(_postgres.DisposeAsync().AsTask(), _redis.DisposeAsync().AsTask());
    }
}
