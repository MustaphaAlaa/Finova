# Requirement-to-test traceability

Test run used for this review: `dotnet test Finova.sln --no-restore -m:1` (2026-12-30). The run completed with **35 failed, 161 passed, 0 skipped**. The bank integration suite had 34 failures; the transactions unit suite had one. Other test projects passed. A `--no-build --no-restore` detailed rerun of `Banks.Module.IntegrationTests` reproduced the same 34 failures.

A test **passes** when its assertions verify the expected behavior stated below. It **fails** when an assertion is not met or the test cannot complete because its required dependency is unavailable. Where no existing test directly verifies a requirement, that gap is explicit; the named test is a recommended addition, not a claim that the suite currently covers it.

## Functional requirements

| Requirement | Existing test(s) and evidence | PASS condition | FAIL condition / coverage gap |
|---|---|---|---|
| FR-001 — support multiple transactions in a webhook | `Banks.Module.IntegrationTests.SuccessfulProcessingTests.WebhookWithMultipleTransactions_IsAcceptedAndPersisted`; `AcmeSuccessfulProcessingTests.AcmeWebhookWithMultipleTransactions_IsAcceptedAndPersisted` | HTTP success and one inbox record is persisted with all transaction lines in its payload. | Non-success response or missing/altered transaction lines. Both tests currently fail because the endpoint returns `503 ServiceUnavailable` after the PostgreSQL test container restart. |
| FR-002 — parse each incoming transaction line | `Transactions.Module.UnitTests.TransactionParserTests` (Acme and PayTech valid/malformed cases); parser execution in `Transactions.Module.UnitTests.TransactionServicesTests` | Valid formats produce the expected amount, reference, date, and metadata; invalid input throws the expected format/argument exception. | Incorrect fields, silent acceptance of malformed input, or wrong exception. `AcmeParser_WithValidTransaction_ReturnsRoundedAmountReferenceAndUtcDate` currently fails: amount is `12345` instead of `12.34`. |
| FR-003 — import parsed transactions into the database | `Transactions.Module.UnitTests.TransactionServicesTests` (message processing/staging cases) | A valid inbound transaction is parsed and staged/persisted as asserted; invalid messages are not staged and are marked failed. | Valid transaction is not staged/persisted, or invalid data is staged. **Gap:** no integration test verifies the complete parsed transaction path into the final transaction table. Recommended test: `ValidWebhook_IsParsedAndImportedIntoTransactions`. |
| FR-004 — associate each imported transaction with the relevant client | No direct test found. `BankServicesTests.WriteToInboxAsync_WithValidRequest_PersistsPendingNotificationAndSavesChanges` verifies bank association at inbox intake, not client ownership of imported transactions. | A transaction is associated with the correct client/account and not another client. | Missing or incorrect client association. **Gap:** add `ImportedTransaction_IsAssociatedWithOwningClient` once the ownership contract is defined. |
| FR-005 — handle a repeated report of the same transaction | `Transactions.Module.UnitTests.TransactionServicesTests` (duplicate transaction processing); `Banks.Module.IntegrationTests.IdempotencyTests` and `AcmeIdempotencyTests` (duplicate webhook delivery) | A repeated transaction/delivery follows the defined duplicate policy and does not cause duplicate persistence. | Duplicate creates a second transaction/inbox record or is incorrectly rejected. Bank idempotency tests currently fail because requests return `503` after fixture database restart; direct transaction-level duplicate assertions are not clearly present. |
| FR-006 — duplicate report does not change final client transaction list | No direct final-list assertion found. Closest coverage: `IdempotencyTests.RepeatedRequestWithSameSignature_IsNotPersistedAgain`, `ConcurrentDuplicateRequests_ArePersistedAtMostOnce`, and Acme equivalents. | Replaying the same report leaves the final transaction set/count unchanged. | Replay changes final transaction state/list. **Gap:** add a final-state integration assertion after processing repeated transaction reports. |
| FR-007 — support stopping webhook ingestion | No test found. | When ingestion is stopped, new webhook processing is paused according to an explicit operational contract. | Processing continues when the configured stop control is active, or the control cannot be activated. **Gap:** add `IngestionPaused_DoesNotStartTransactionProcessing`. |
| FR-008 — retain incoming webhooks while ingestion is stopped | `Workers.UnitTests.InboundWebhookMessageChannelTests` and `MessagePublisherTests` cover parts of queued message processing, but no test covers intake while ingestion is stopped. | Accepted requests remain durably queued and are processable after resumption. | Incoming requests are dropped or cannot be resumed. **Gap:** add an end-to-end pause, retain, resume test. |
| FR-009 — support the bank-described webhook format | `BankWebhookTests` and `AcmeBankWebhookTests`: valid payload, multiple transactions, malformed body/line, auth, and size cases. | Valid bank-specific wire format is accepted and persisted; invalid forms are rejected with the expected status. | Valid bank format is rejected or malformed format is accepted. The successful and validation cases currently fail in groups because PostgreSQL connection resolution reports `Exposed port 5432/tcp is not mapped` after restart. |
| FR-021 — generate an XML payment request | `Banks.Module.UnitTests.SendMoneyServiceTests.CreatePaymentRequestXmlAsync_WithValidRequest_BuildsExpectedPaymentXml` | Output is valid XML with the expected payment request root and values. | XML is missing, invalid, or has incorrect required content. |
| FR-022 — include TransferInfo, SenderInfo, and ReceiverInfo fields | Same valid XML test as FR-021 | XML contains reference/date/amount/currency, sender account number, and receiver bank code/account number/beneficiary name in the expected structure. | Any required element/value is missing or incorrect. |
| FR-023 — emit Notes with one Note per supplied note and omit when empty | `SendMoneyServiceTests.CreatePaymentRequestXmlAsync_WithValidRequest_BuildsExpectedPaymentXml`; `...WithDefaultOptionalValues_OmitsOptionalElements` | Supplied notes appear one per `Note`; absent notes omit `Notes`. | Notes are lost/merged or `Notes` is emitted with no supplied notes. |
| FR-024 — include PaymentType only when not `99` | `SendMoneyServiceTests.CreatePaymentRequestXmlAsync_WithValidRequest_BuildsExpectedPaymentXml`; `...WithDefaultOptionalValues_OmitsOptionalElements` | Non-default value is emitted; `99` is omitted. | Default is emitted or non-default is omitted. |
| FR-025 — include ChargeDetails only when not `SHA` | `SendMoneyServiceTests.CreatePaymentRequestXmlAsync_WithValidRequest_BuildsExpectedPaymentXml`; `...WithDefaultOptionalValues_OmitsOptionalElements` | Non-default value is emitted; `SHA` is omitted. | Default is emitted or non-default is omitted. |

## Test result summary

| Test project | Result |
|---|---:|
| Banks.Module.IntegrationTests | 34 failed, 6 passed |
| Transactions.Module.UnitTests | 1 failed, 48 passed |
| Banks.Module.UnitTests | 84 passed |
| Shared.UnitTests | 10 passed |
| Workers.UnitTests | 8 passed |
| Finova.API.IntegrationTests | 1 passed |
| Transactions.Module.IntegrationTests | 1 passed |
| Shared.IntegrationTests | 1 passed |
| Workers.IntegrationTests | 1 passed |
| Identity.Module.UnitTests | 1 passed |
