# Digital Wallet Coding Challenge: Requirements

## 1. Functional requirements

### Receiving money

  FR-001: The application shall support multiple transactions in a single webhook request.
  FR-002: The application shall parse each transaction line in an incoming webhook.
  FR-003: The application shall import each parsed transaction into the database.
  FR-004: The application shall associate each imported transaction with the relevant client.
  FR-005: The application shall handle cases where a bank reports the same transaction more than once.
  FR-006: Processing a duplicate transaction report shall not change the final state of the client's transaction list.
  FR-007: The application shall support stopping webhook processing (ingestion).
  FR-008: The application shall retain incoming webhooks while ingestion is stopped, rather than dropping them.
  FR-009: The application shall support the Bank webhook format as bank described it.

### Sending Money

- **FR-021:** The application shall generate an XML payment request for outgoing transfers.

- **FR-022:** The XML shall follow the specified `PaymentRequestMessage` structure, containing:

  - `TransferInfo`: Reference, Date, Amount, Currency.

  - `SenderInfo`: AccountNumber.

  - `ReceiverInfo`: BankCode, AccountNumber, BeneficiaryName.

- **FR-023:** The XML shall include a `Notes` element containing one `Note` per supplied note. Omit it when no notes are provided.

- **FR-024:** Include `PaymentType` only when its value is not `99`.

- **FR-025:** Include `ChargeDetails` only when its value is not `SHA`.

**Scope:** Only XML generation is required. Actual bank communication and outgoing transfer tracking are excluded.

-------

## 2. Non-functional requirements and delivery constraints

- Transaction identity and duplicate handling: What uniquely identifies a transaction across repeated webhook deliveries? Is the bank-provided reference globally unique, unique only per bank, or should another field or combination of fields be used? What should happen if the same reference arrives with different transaction data?

 Client identification and webhook validation: How should an
    incoming webhook identify the client who owns each transaction? Is
    that mapping supplied in the webhook, derived from the bank/account
    configuration, or maintained separately? What authentication or
    signature-validation requirements apply to each bank's webhook?

 Paused ingestion and delivery guarantees: When ingestion is
    paused, should the system acknowledge and durably queue incoming
    webhooks for later processing? What are the expected retention
    period, retry policy, ordering requirements, and operational signal
    for resuming ingestion?

1. Clarifications and assumptions not specified by the brief

The following details are not defined by the challenge and should not be
silently treated as confirmed requirements:

  The exact webhook endpoint contract, authentication method, and
    response codes.
  Whether a webhook is accepted or rejected as a whole when one
    transaction line is malformed.
  The precise date formats, time zones, amount precision, and currency
    rules for incoming transactions.
  Whether PayTech key-value pairs can contain / characters in
    values, and how empty or repeated keys should be handled.
  The exact uniqueness scope and database constraints for duplicate
    detection.
  How a transaction is mapped to a client.
  How incoming webhooks are durably retained while ingestion is
    paused, and how processing is resumed.
  Whether webhook delivery and transaction processing must preserve
    order.
  The required XML whitespace/formatting, namespace rules, element
    ordering, and handling of XML-special characters in supplied values.
  The source and validation rules for the XML fields, including
    defaults for PaymentType and ChargeDetails.
  The numerical definition of "acceptable performance" for the
    1,000-transaction test.

Resolve these points with the business where possible, or record them as
explicit implementation assumptions before coding.
