# Test findings

Evidence is from `dotnet test Finova.sln --no-restore -m:1` and a detailed rerun of `Banks.Module.IntegrationTests` with `--no-build --no-restore`. The complete solution run reported **35 failures**. No application or test code was changed for this review.

## Transaction parser failure

### `Transactions.Module.UnitTests.TransactionParserTests.AcmeParser_WithValidTransaction_ReturnsRoundedAmountReferenceAndUtcDate`

The test supplied `12,345//invoice-42//202610311425` and expected `12.34`, but the parser returned `12345`. `AcmeParser.GetAmount` currently calls `decimal.TryParse` with the ambient culture and treats the comma as a thousands separator on this run, then rounds the resulting integer. The bank format comment and the assertion indicate a comma is the decimal separator. Change amount parsing to an explicit invariant format consistent with the Acme contract (including the comma-decimal convention), and retain the expected two-decimal rounding. This removes machine-culture dependence and makes the parsed amount match the bank wire format.

## Bank integration failures after the PostgreSQL restart

The shared integration fixture runs a `DatabaseUnavailable` test that stops and then starts its Testcontainers PostgreSQL instance. In the detailed rerun, the API subsequently logged `InvalidOperationException: Exposed port 5432/tcp is not mapped` from `PostgreSqlContainer.GetConnectionString()` while the database context options were being constructed. Those requests returned `503 ServiceUnavailable`; tests expecting normal validation/authorization responses or successful persistence then failed as a cascade. The fixture should keep the database container and mapped endpoint stable for the entire collection (for example, simulate database unavailability with a controlled connection/command failure instead of stopping and restarting the container, or rebuild/reconfigure the host with the newly mapped endpoint after restart). This should let each request reach its intended application behavior and isolate the resilience test from the rest of the collection.

The following 32 failures share that observed fixture failure and cascade. For each, the proposed fix is the fixture change above; no evidence in this run establishes an independent application defect for the assertion shown.

- `Banks.Module.IntegrationTests.IdempotencyTests.ConcurrentDuplicateRequests_ArePersistedAtMostOnce` — expected one inbox record; observed zero.
- `Banks.Module.IntegrationTests.IdempotencyTests.IdenticalBodyWithDifferentValidSignature_IsProcessedAsNewRequest` — expected two inbox records; observed zero.
- `Banks.Module.IntegrationTests.IdempotencyTests.RepeatedRequestWithSameSignature_IsNotPersistedAgain` — expected one inbox record; observed zero.
- `Banks.Module.IntegrationTests.IdempotencyTests.ExpiredIdempotencyEntry_AllowsARequestToBeProcessedAgain` — expected `200 OK`; observed `503 ServiceUnavailable`.
- `Banks.Module.IntegrationTests.PayloadValidationTests.MalformedBody_IsRejected` — expected `400 BadRequest`; observed `503 ServiceUnavailable`.
- `Banks.Module.IntegrationTests.PayloadValidationTests.InvalidTransactionFormat_IsRejected(malformedVariant: "missing-decimals")` — expected `400 BadRequest`; observed `503 ServiceUnavailable`.
- `Banks.Module.IntegrationTests.PayloadValidationTests.InvalidTransactionFormat_IsRejected(malformedVariant: "missing-key-value-delimiter")` — expected `400 BadRequest`; observed `503 ServiceUnavailable`.
- `Banks.Module.IntegrationTests.PayloadValidationTests.InvalidTransactionFormat_IsRejected(malformedVariant: "wrong-separator")` — expected `400 BadRequest`; observed `503 ServiceUnavailable`.
- `Banks.Module.IntegrationTests.PayloadValidationTests.MissingTransactionBody_IsRejected` — expected `400 BadRequest`; observed `503 ServiceUnavailable`.
- `Banks.Module.IntegrationTests.PayloadValidationTests.OversizedBody_IsRejected` — expected `413 RequestEntityTooLarge`; observed `503 ServiceUnavailable`.
- `Banks.Module.IntegrationTests.AuthorizationTests.MissingSignature_IsRejected` — expected an authorization/client error; observed `503 ServiceUnavailable`.
- `Banks.Module.IntegrationTests.AuthorizationTests.InvalidSignature_IsRejectedAsUnauthorized` — expected `401 Unauthorized`; observed `503 ServiceUnavailable`.
- `Banks.Module.IntegrationTests.AuthorizationTests.UnknownBank_IsRejectedAsUnauthorized` — expected `401 Unauthorized`; observed `503 ServiceUnavailable`.
- `Banks.Module.IntegrationTests.AuthorizationTests.MissingTimestamp_IsRejected` — expected a client error; observed `503 ServiceUnavailable`.
- `Banks.Module.IntegrationTests.SuccessfulProcessingTests.ValidPayTechWebhook_IsAcceptedAndPersisted` — expected `200 OK` and one inbox record; observed `503 ServiceUnavailable`.
- `Banks.Module.IntegrationTests.SuccessfulProcessingTests.WebhookWithMultipleTransactions_IsAcceptedAndPersisted` — expected `200 OK` and one inbox record; observed `503 ServiceUnavailable`.
- `Banks.Module.IntegrationTests.AcmeIdempotencyTests.ExpiredAcmeIdempotencyEntry_AllowsRequestToBeProcessedAgain` — expected success; observed `503 ServiceUnavailable`.
- `Banks.Module.IntegrationTests.AcmeIdempotencyTests.IdenticalAcmeBodyWithDifferentValidSignature_IsProcessedAsNewRequest` — expected two inbox records; observed zero.
- `Banks.Module.IntegrationTests.AcmeIdempotencyTests.RepeatedAcmeRequestWithSameSignature_IsNotPersistedAgain` — expected one inbox record; observed zero.
- `Banks.Module.IntegrationTests.AcmeIdempotencyTests.ConcurrentDuplicateAcmeRequests_ArePersistedAtMostOnce` — expected one inbox record; observed zero.
- `Banks.Module.IntegrationTests.AcmePayloadValidationTests.InvalidAcmeTransactionFormat_IsRejected(malformedVariant: "missing-reference-date-delimiter")` — expected `400 BadRequest`; observed `503 ServiceUnavailable`.
- `Banks.Module.IntegrationTests.AcmePayloadValidationTests.InvalidAcmeTransactionFormat_IsRejected(malformedVariant: "missing-decimals")` — expected `400 BadRequest`; observed `503 ServiceUnavailable`.
- `Banks.Module.IntegrationTests.AcmePayloadValidationTests.InvalidAcmeTransactionFormat_IsRejected(malformedVariant: "wrong-separator")` — expected `400 BadRequest`; observed `503 ServiceUnavailable`.
- `Banks.Module.IntegrationTests.AcmePayloadValidationTests.MissingAcmeTransactionBody_IsRejected` — expected `400 BadRequest`; observed `503 ServiceUnavailable`.
- `Banks.Module.IntegrationTests.AcmePayloadValidationTests.OversizedAcmeRequest_IsRejected` — expected `413 RequestEntityTooLarge`; observed `503 ServiceUnavailable`.
- `Banks.Module.IntegrationTests.AcmePayloadValidationTests.MalformedBody_IsRejected` — expected `400 BadRequest`; observed `503 ServiceUnavailable`.
- `Banks.Module.IntegrationTests.AcmeAuthorizationTests.MissingAcmeSignature_IsRejected` — expected an authorization/client error; observed `503 ServiceUnavailable`.
- `Banks.Module.IntegrationTests.AcmeAuthorizationTests.UnknownBank_IsRejectedAsUnauthorized` — expected `401 Unauthorized`; observed `503 ServiceUnavailable`.
- `Banks.Module.IntegrationTests.AcmeAuthorizationTests.MissingAcmeTimestamp_IsRejected` — expected a client error; observed `503 ServiceUnavailable`.
- `Banks.Module.IntegrationTests.AcmeAuthorizationTests.InvalidAcmeSignature_IsRejectedAsUnauthorized` — expected `401 Unauthorized`; observed `503 ServiceUnavailable`.
- `Banks.Module.IntegrationTests.AcmeSuccessfulProcessingTests.AcmeWebhookWithMultipleTransactions_IsAcceptedAndPersisted` — expected `200 OK` and one inbox record; observed `503 ServiceUnavailable`.
- `Banks.Module.IntegrationTests.AcmeSuccessfulProcessingTests.ValidAcmeWebhook_IsAcceptedAndPersisted` — expected `200 OK` and one inbox record; observed `503 ServiceUnavailable`.

## Rate-limit integration failures

### `Banks.Module.IntegrationTests.ResilienceTests.RateLimitExceeded_ReturnsTooManyRequests`

The test sent 30,001 sequential requests to `/health` and expected at least one `429`, but every observed response was `200 OK`. The configured global fixed-window limiter has a 30,000-request limit, so this run shows the test host did not enforce the assumed global limit for this sequence (or its request partition/window differs from the test assumption). Make the test deterministic by configuring an injectable low limit and a stable partition in the test host, then assert a `429` after the configured number of permits; alternatively verify endpoint middleware wiring and set the production policy to the intended threshold. This avoids depending on 30,001 real requests and makes the limit behavior directly testable.

### `Banks.Module.IntegrationTests.AcmeResilienceTests.AcmeRateLimitExceeded_ReturnsTooManyRequests`

This Acme test also expected a `429` after 30,001 `/health` requests but observed no rate-limit response; the detailed output showed `ServiceUnavailable` in the result collection after the database fixture failure. Its rate-limit assertion is therefore not cleanly isolated from the fixture state, and the shared test assumes the same 30,000-per-minute global policy. Apply the deterministic low-limit test-host configuration described above and ensure rate-limit tests run independently of database restart state.
