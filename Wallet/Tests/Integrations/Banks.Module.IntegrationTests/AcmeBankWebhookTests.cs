using System.Net;

namespace Banks.Module.IntegrationTests;

internal static class AcmeWebhookPayloads
{
    // Acme format: amount (two decimals)//reference//date (yyyyMMddHHmm).
    public const string Valid = "156.50//202506159000001//202506151230";
    public const string Multiple = Valid + "\n12.75//202506169000002//202506161045";

    public static string Invalid(string variant) => variant switch
    {
        "wrong-separator" => "156.50#202506159000001#202506151230",
        "missing-decimals" => "156//202506159000001//202506151230",
        "missing-reference-date-delimiter" => "156.50//202506159000001/202506151230",
        _ => throw new ArgumentOutOfRangeException(nameof(variant))
    };
}

[Collection(BankWebhookCollection.Name)]
public sealed class AcmeSuccessfulProcessingTests(BankWebhookFixture fixture)
{
    [Fact]
    public async Task ValidAcmeWebhook_IsAcceptedAndPersisted()
    {
        await fixture.ResetAsync();
        using var request = fixture.CreateRequest(AcmeWebhookPayloads.Valid, bankCode: "Acme");
        var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, await fixture.OutboxCountAsync());
    }

    [Fact]
    public async Task AcmeWebhookWithMultipleTransactions_IsAcceptedAndPersisted()
    {
        await fixture.ResetAsync();
        using var request = fixture.CreateRequest(AcmeWebhookPayloads.Multiple, bankCode: "Acme");
        var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, await fixture.OutboxCountAsync());
    }
}

[Collection(BankWebhookCollection.Name)]
public sealed class AcmeAuthorizationTests(BankWebhookFixture fixture)
{
    [Fact]
    public async Task UnknownBank_IsRejectedAsUnauthorized()
    {
        await fixture.ResetAsync();
        // Assumption: unknown bank codes are treated as a failed webhook authorization.
        using var request = fixture.CreateRequest(AcmeWebhookPayloads.Valid, bankCode: "UnknownBank");
        var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task MissingAcmeSignature_IsRejected()
    {
        await fixture.ResetAsync();
        using var request = fixture.CreateRequest(AcmeWebhookPayloads.Valid, bankCode: "Acme");
        request.Headers.Remove("x-Acme-Webhook-Signature");
        var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task MissingAcmeTimestamp_IsRejected()
    {
        await fixture.ResetAsync();
        using var request = fixture.CreateRequest(AcmeWebhookPayloads.Valid, bankCode: "Acme");
        request.Headers.Remove("x-Acme-Webhook-Timestamp");
        var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task InvalidAcmeSignature_IsRejectedAsUnauthorized()
    {
        await fixture.ResetAsync();
        using var request = fixture.CreateRequest(AcmeWebhookPayloads.Valid, bankCode: "Acme");
        request.Headers.Remove("x-Acme-Webhook-Signature");
        request.Headers.TryAddWithoutValidation("x-Acme-Webhook-Signature", new string('0', 64));
        var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}

[Collection(BankWebhookCollection.Name)]
public sealed class AcmePayloadValidationTests(BankWebhookFixture fixture)
{
    [Fact]
    public async Task MalformedBody_IsRejected()
    {
        await fixture.ResetAsync();
        // Assumption: malformed transaction request bodies are rejected during endpoint validation.
        using var request = fixture.CreateRequest("{broken json", bankCode: "Acme");
        var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("wrong-separator")]
    [InlineData("missing-decimals")]
    [InlineData("missing-reference-date-delimiter")]
    public async Task InvalidAcmeTransactionFormat_IsRejected(string malformedVariant)
    {
        await fixture.ResetAsync();
        using var request = fixture.CreateRequest(AcmeWebhookPayloads.Invalid(malformedVariant), bankCode: "Acme");
        var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task MissingAcmeTransactionBody_IsRejected()
    {
        await fixture.ResetAsync();
        using var request = fixture.CreateRequest(string.Empty, bankCode: "Acme");
        var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task OversizedAcmeRequest_IsRejected()
    {
        await fixture.ResetAsync();
        using var request = fixture.CreateRequest(new string('x', 2 * 1024 * 1024 + 1), bankCode: "Acme");
        var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }
}

[Collection(BankWebhookCollection.Name)]
public sealed class AcmeIdempotencyTests(BankWebhookFixture fixture)
{
    [Fact]
    public async Task RepeatedAcmeRequestWithSameSignature_IsNotPersistedAgain()
    {
        await fixture.ResetAsync();
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        using var first = fixture.CreateRequest(AcmeWebhookPayloads.Valid, timestamp, "Acme");
        using var second = fixture.CreateRequest(AcmeWebhookPayloads.Valid, timestamp, "Acme");
        await fixture.Client.SendAsync(first);
        await fixture.Client.SendAsync(second);
        Assert.Equal(1, await fixture.OutboxCountAsync());
    }

    [Fact]
    public async Task IdenticalAcmeBodyWithDifferentValidSignature_IsProcessedAsNewRequest()
    {
        await fixture.ResetAsync();
        using var first = fixture.CreateRequest(AcmeWebhookPayloads.Valid,
            DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(), "Acme");
        using var second = fixture.CreateRequest(AcmeWebhookPayloads.Valid,
            DateTimeOffset.UtcNow.AddSeconds(1).ToUnixTimeSeconds().ToString(), "Acme");
        await fixture.Client.SendAsync(first);
        await fixture.Client.SendAsync(second);
        Assert.Equal(2, await fixture.OutboxCountAsync());
    }

    [Fact]
    public async Task ConcurrentDuplicateAcmeRequests_ArePersistedAtMostOnce()
    {
        await fixture.ResetAsync();
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        using var first = fixture.CreateRequest(AcmeWebhookPayloads.Valid, timestamp, "Acme");
        using var second = fixture.CreateRequest(AcmeWebhookPayloads.Valid, timestamp, "Acme");
        await Task.WhenAll(fixture.Client.SendAsync(first), fixture.Client.SendAsync(second));
        Assert.Equal(1, await fixture.OutboxCountAsync());
    }

    [Fact]
    public async Task ExpiredAcmeIdempotencyEntry_AllowsRequestToBeProcessedAgain()
    {
        await fixture.ResetAsync();
        using var request = fixture.CreateRequest(AcmeWebhookPayloads.Valid, bankCode: "Acme");
        var signature = request.Headers.GetValues("x-Acme-Webhook-Signature").Single();
        var timestamp = request.Headers.GetValues("x-Acme-Webhook-Timestamp").Single();
        var first = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        // Assumption from IdempotencyAttribute: a Redis entry is evicted when its TTL elapses.
        await fixture.ExpireIdempotencyEntryAsync(signature, TimeSpan.FromMilliseconds(150), "Acme");
        await Task.Delay(300);
        using var replay = fixture.CreateRequest(AcmeWebhookPayloads.Valid, timestamp, "Acme");
        var second = await fixture.Client.SendAsync(replay);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(2, await fixture.OutboxCountAsync());
    }
}

[Collection(BankWebhookCollection.Name)]
public sealed class AcmeResilienceTests(BankWebhookFixture fixture)
{
    [Fact]
    public async Task AcmeClientCancellation_AbortsTheRequest()
    {
        await fixture.ResetAsync();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        using var request = fixture.CreateRequest(AcmeWebhookPayloads.Valid, bankCode: "Acme");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Client.SendAsync(request, cancellation.Token));
    }

    [Fact]
    public async Task AcmeOutboxPersistenceFailure_DoesNotReturnSuccess()
    {
        await fixture.ResetAsync();
        const string renamed = "InboundWebhookMessages_acme_unavailable";
        await fixture.RenameOutboxTableAsync(renamed);
        try
        {
            using var request = fixture.CreateRequest(AcmeWebhookPayloads.Valid, bankCode: "Acme");
            var response = await fixture.Client.SendAsync(request);
            Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        }
        finally
        {
            await fixture.RestoreOutboxTableAsync(renamed);
        }
    }

    [Fact]
    public async Task AcmeDatabaseUnavailable_ReturnsAnError()
    {
        await fixture.ResetAsync();
        // Assumption: PostgreSQL being unavailable prevents durable webhook acceptance.
        await fixture.StopPostgresAsync();
        try
        {
            using var request = fixture.CreateRequest(AcmeWebhookPayloads.Valid, bankCode: "Acme");
            var response = await fixture.Client.SendAsync(request);
            Assert.True((int)response.StatusCode >= 500);
        }
        finally
        {
            await fixture.StartPostgresAsync();
        }
    }

    [Fact]
    public async Task AcmeRateLimitExceeded_ReturnsTooManyRequests()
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
