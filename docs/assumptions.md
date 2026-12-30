# Assumptions about the bank's side

| Mark | Meaning |
| --- | --- |
| **GIVEN** | Stated or shown in the brief |
| **REASONABLE** | Not in the brief; our assumption, stated here, with limited damage or a clear fix if wrong |
| **CONTRACT CHANGE** | Requires the bank to send something other than what the brief describes. Not allowed |

The bank controls the request body. We adapt to it; it does not adapt to us.

> **Status:** the current implementation does not yet follow this document. It depends on the contract changes listed below, and it cannot parse the brief's PayTech or Acme samples.

## Contract changes in the current implementation

We invented these. The bank never agreed to them, and real PayTech or Acme webhooks would be rejected.

| # | What the code expects | Mark | Why it is wrong | Replacement |
| --- | --- | --- | --- | --- |
| C1 | A JSON envelope around the transactions | **CONTRACT CHANGE** | The bank sends plain text lines. JSON binding fails on them | Accept the raw body, one transaction per line |
| C2 | A `TransactionId` GUID per transaction | **CONTRACT CHANGE** | The bank sends no such ID. Deduplicating on `(TransactionId, Reference)` imports a resent line twice if it gets a new ID | Deduplicate on `(BankId, Reference)` |
| C3 | An `x-Idempotency-key` header | **CONTRACT CHANGE** | The bank has no reason to send it, so duplicate protection cannot depend on it | Remove the requirement; rely on the database unique constraint |
| C4 | A `WebhookDeliveryId` in the body | **CONTRACT CHANGE** | Not part of the bank's body | Generate our own ID on receipt, for tracing only |
| C5 | `Source`, `Destination` and `Currency` as JSON fields | **CONTRACT CHANGE** | These belong to the invented envelope | Take the bank from the route, the client from the route or account mapping, and other values from the line if it has them |

## What the brief gives

| # | Statement | Mark |
| --- | --- | --- |
| G1 | The bank controls the webhook body | **GIVEN** |
| G2 | The body is plain text lines | **GIVEN** |
| G3 | There are two bank formats, PayTech and Acme | **GIVEN** |
| G4 | PayTech lines use a `yyyyMMdd` date followed directly by a comma-decimal amount, as in `20250615156,50#…` | **GIVEN** |
| G5 | Acme lines use a `yyyyMMdd` date and a comma-decimal amount | **GIVEN** |
| G6 | A resent transaction must have no effect | **GIVEN** |
| G7 | One webhook can carry 1,000 transactions | **GIVEN** |

## What we assume

| # | Assumption | Mark | If it is wrong |
| --- | --- | --- | --- |
| A1 | Each webhook is signed with HMAC-SHA256 and a timestamp, using a shared secret | **REASONABLE** (conditional) | Every webhook is rejected. Header names, signed content and time window must be agreed with each bank before go-live |
| A2 | The URL identifies the bank, for example one route per bank | **REASONABLE** | We need another way to choose the parser |
| A3 | The client can be identified from the route or an account mapping, and must exist | **REASONABLE** | Transactions cannot be credited; hold them for review |
| A4 | Every line has a reference that is unique within its bank and unchanged on resend | **REASONABLE** (highest risk) | A reused reference drops a real payment; a changed one credits it twice |
| A5 | The same `(BankId, Reference)` with different content is a conflict: keep the first, log and flag the second | **REASONABLE** | A legitimate correction waits for manual handling |
| A6 | The body is UTF-8, one transaction per line, ending in LF or CRLF | **REASONABLE** | Parsing fails; the stored raw body can be replayed after a fix |
| A7 | Amounts use a comma for decimals, no thousands separator, and at most 2 decimal places. Reject anything else | **REASONABLE** | Valid lines are rejected, which is safer than recording a wrong amount |
| A8 | Dates are calendar dates with no time or time zone | **REASONABLE** | Day-boundary reporting could be off by one day |
| A9 | The bank may resend at any time, so duplicate protection never expires | **REASONABLE** | No harm |
| A10 | A success response means we have stored the webhook, not processed it | **REASONABLE** | If the bank reads it as "processed", later parse failures need a separate alert |

A1 asks something of the bank too. It is acceptable only as a stated, agreed security assumption. It does not change the body.

## To confirm against the brief or with the bank

- The full field layout of both sample lines, including where the reference is and whether a currency is present.
- Whether incoming amounts can be negative (reversals).
- Whether the bank signs webhooks at all, and how.