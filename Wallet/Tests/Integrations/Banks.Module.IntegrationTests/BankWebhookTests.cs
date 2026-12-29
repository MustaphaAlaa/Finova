using System.Net;
using System.Text;
using Banks.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Banks.Module.IntegrationTests;

internal static class WebhookPayloads
{
    // Format used by PayTech: date, amount with two decimals, '#', reference, '#', key/value pairs.
    public const string Valid = "202506151230,156.50#202506159000001#note/debt payment march/internal_reference/A462JE81";
    public const string Multiple = Valid + "\n202506161045,12.75#202506169000002#note/second payment";
    public static string Invalid(string variant) => variant switch
    {
        "wrong-separator" => "202506151230,156.50|202506159000001#note/payment",
        "missing-decimals" => "202506151230,156#202506159000001#note/payment",
        "missing-key-value-delimiter" => "202506151230,156.50#202506159000001#notedelayed payment",
        _ => throw new ArgumentOutOfRangeException(nameof(variant))
    };
}

[Collection(BankWebhookCollection.Name)]
public sealed class SuccessfulProcessingTests(BankWebhookFixture fixture)
{
    [Fact]
    public async Task ValidPayTechWebhook_IsAcceptedAndPersisted()
    {
        await fixture.ResetAsync();
        using var request = fixture.CreateRequest(WebhookPayloads.Valid);
        var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, await fixture.OutboxCountAsync());
    }

    [Fact]
    public async Task WebhookWithMultipleTransactions_IsAcceptedAndPersisted()
    {
        await fixture.ResetAsync();
        using var request = fixture.CreateRequest(WebhookPayloads.Multiple);
        var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, await fixture.OutboxCountAsync());
    }
}

[Collection(BankWebhookCollection.Name)]
public sealed class AuthorizationTests(BankWebhookFixture fixture)
{
    [Fact]
    public async Task UnknownBank_IsRejectedAsUnauthorized()
    {
        await fixture.ResetAsync();
        // Assumption: unknown bank codes are treated as a failed webhook authorization.
        using var request = fixture.CreateRequest(WebhookPayloads.Valid, bankCode: "UnknownBank");
        var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task MissingSignature_IsRejected()
    {
        await fixture.ResetAsync();
        using var request = fixture.CreateRequest(WebhookPayloads.Valid);
        request.Headers.Remove("x-PayTech-Webhook-Signature");
        var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task MissingTimestamp_IsRejected()
    {
        await fixture.ResetAsync();
        using var request = fixture.CreateRequest(WebhookPayloads.Valid);
        request.Headers.Remove("x-PayTech-Webhook-Timestamp");
        var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task InvalidSignature_IsRejectedAsUnauthorized()
    {
        await fixture.ResetAsync();
        using var request = fixture.CreateRequest(WebhookPayloads.Valid);
        request.Headers.Remove("x-PayTech-Webhook-Signature");
        request.Headers.TryAddWithoutValidation("x-PayTech-Webhook-Signature", new string('0', 64));
        var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}

[Collection(BankWebhookCollection.Name)]
public sealed class PayloadValidationTests(BankWebhookFixture fixture)
{
    [Fact]
    public async Task MalformedBody_IsRejected()
    {
        await fixture.ResetAsync();
        // Assumption: malformed transaction request bodies are rejected during endpoint validation.
        using var request = fixture.CreateRequest("{broken json");
        var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("wrong-separator")]
    [InlineData("missing-decimals")]
    [InlineData("missing-key-value-delimiter")]
    public async Task InvalidTransactionFormat_IsRejected(string malformedVariant)
    {
        await fixture.ResetAsync();
        using var request = fixture.CreateRequest(WebhookPayloads.Invalid(malformedVariant));
        var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task MissingTransactionBody_IsRejected()
    {
        await fixture.ResetAsync();
        using var request = fixture.CreateRequest(string.Empty);
        var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task OversizedBody_IsRejected()
    {
        await fixture.ResetAsync();
        using var request = fixture.CreateRequest(new string('x', 2 * 1024 * 1024 + 1));
        var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }
}

[Collection(BankWebhookCollection.Name)]
public sealed class IdempotencyTests(BankWebhookFixture fixture)
{
    [Fact]
    public async Task RepeatedRequestWithSameSignature_IsNotPersistedAgain()
    {
        await fixture.ResetAsync();
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        using var first = fixture.CreateRequest(WebhookPayloads.Valid, timestamp);
        using var second = fixture.CreateRequest(WebhookPayloads.Valid, timestamp);
        await fixture.Client.SendAsync(first);
        await fixture.Client.SendAsync(second);
        Assert.Equal(1, await fixture.OutboxCountAsync());
    }

    [Fact]
    public async Task IdenticalBodyWithDifferentValidSignature_IsProcessedAsNewRequest()
    {
        await fixture.ResetAsync();
        using var first = fixture.CreateRequest(WebhookPayloads.Valid, DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString());
        using var second = fixture.CreateRequest(WebhookPayloads.Valid, DateTimeOffset.UtcNow.AddSeconds(1).ToUnixTimeSeconds().ToString());
        await fixture.Client.SendAsync(first);
        await fixture.Client.SendAsync(second);
        Assert.Equal(2, await fixture.OutboxCountAsync());
    }

    [Fact]
    public async Task ConcurrentDuplicateRequests_ArePersistedAtMostOnce()
    {
        await fixture.ResetAsync();
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        using var first = fixture.CreateRequest(WebhookPayloads.Valid, timestamp);
        using var second = fixture.CreateRequest(WebhookPayloads.Valid, timestamp);
        await Task.WhenAll(fixture.Client.SendAsync(first), fixture.Client.SendAsync(second));
        Assert.Equal(1, await fixture.OutboxCountAsync());
    }

    [Fact]
    public async Task ExpiredIdempotencyEntry_AllowsARequestToBeProcessedAgain()
    {
        await fixture.ResetAsync();
        using var request = fixture.CreateRequest(WebhookPayloads.Valid);
        var signature = request.Headers.GetValues("x-PayTech-Webhook-Signature").Single();
        var first = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        // Assumption from IdempotencyAttribute: an entry is evicted when its TTL elapses.
        await fixture.ExpireIdempotencyEntryAsync(signature, TimeSpan.FromMilliseconds(150));
        await Task.Delay(300);
        using var replay = fixture.CreateRequest(WebhookPayloads.Valid,
            request.Headers.GetValues("x-PayTech-Webhook-Timestamp").Single());
        var second = await fixture.Client.SendAsync(replay);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(2, await fixture.OutboxCountAsync());
    }
}

[Collection(BankWebhookCollection.Name)]
public sealed class ResilienceTests(BankWebhookFixture fixture)
{
    [Fact]
    public async Task ClientCancellation_AbortsTheRequest()
    {
        await fixture.ResetAsync();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        using var request = fixture.CreateRequest(WebhookPayloads.Valid);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Client.SendAsync(request, cancellation.Token));
    }

    [Fact]
    public async Task OutboxDatabaseFailure_DoesNotReturnSuccess()
    {
        await fixture.ResetAsync();
        const string renamed = "InboundWebhookMessages_unavailable";
        await fixture.RenameOutboxTableAsync(renamed);
        try
        {
            using var request = fixture.CreateRequest(WebhookPayloads.Valid);
            var response = await fixture.Client.SendAsync(request);
            Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        }
        finally
        {
            await fixture.RestoreOutboxTableAsync(renamed);
        }
    }

    [Fact]
    public async Task DatabaseUnavailable_ReturnsAnError()
    {
        await fixture.ResetAsync();
        // Assumption: PostgreSQL being unavailable prevents durable webhook acceptance.
        await fixture.StopPostgresAsync();
        try
        {
            using var request = fixture.CreateRequest(WebhookPayloads.Valid);
            var response = await fixture.Client.SendAsync(request);
            Assert.True((int)response.StatusCode >= 500);
        }
        finally
        {
            await fixture.StartPostgresAsync();
        }
    }

    [Fact]
    public async Task RateLimitExceeded_ReturnsTooManyRequests()
    {
        await fixture.ResetAsync();
        // Assumption from FinovaPolicies: the global fixed window permits 30,000 requests per minute.
        var responses = new List<HttpResponseMessage>();
        try
        {
            for (var i = 0; i <= 30_000; i++)
                responses.Add(await fixture.Client.GetAsync("/health"));
            Assert.Contains(responses, response => response.StatusCode == (HttpStatusCode)429);
        }
        finally
        {
            foreach (var response in responses) response.Dispose();
        }
    }
}
