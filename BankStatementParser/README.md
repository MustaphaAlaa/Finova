# BankStatementParser

`BankStatementParser` is a .NET 10 library that parses bank statement text into
transactions. It currently supports ACME and PayTech statement formats.

## Usage

Create a `StatementParser` for the bank and pass the statement text and currency
to `Parse`:

```csharp
using BankStatementParser;
using BankStatementParser.Models;

var parser = new StatementParser(Bank.Acme);
TransactionParseResult result = parser.Parse(
    "1250,75//salary-2026//20260131",
    Currency.EGP);

foreach (var transaction in result.Succeeded)
{
    Console.WriteLine(
        $"{transaction.Date:yyyy-MM-dd}: {transaction.TransactionAmount} " +
        $"reference={transaction.Reference}");
}

foreach (var failure in result.Failed)
{
    Console.WriteLine($"Line {failure.LineNumber}: {failure.Reason}");
}
```

`Parse` returns a `TransactionParseResult` with `Succeeded` transactions and
`Failed` lines. A malformed line does not stop parsing other lines. Blank lines
are skipped, and failure line numbers refer to the original statement. Dates
are returned as UTC. The supplied `Currency` is attached to every parsed
transaction; supported values include EGP, USD, GBP, SAR, AED, EUR, KWD, QAR,
BHD, OMR, JOD, CHF, JPY, CAD, AUD, CNY, and TRY.

## ACME format

Each nonblank line has an amount, reference, and date separated by `//`:

```text
amount//reference//yyyyMMdd
```

For example:

```text
1,2//invoice-1//20260102
```

The last `//` starts the date, so references may contain `//`. Amounts use a
comma decimal separator and are rounded to two decimal places; one fractional
digit is accepted and padded (`1,2` becomes `1.20`).

## PayTech format

Each nonblank line has an eight-digit date immediately followed by the amount,
then a reference and slash-separated metadata key/value pairs. The fields are
separated by `#`:

```text
yyyyMMddamount#reference#key/value/key/value
```

For example:

```text
20250615156,50#payment-1#note/debt payment/internal_reference/A462JE81
```

The metadata section may be empty (`...#reference#`). Keys must be nonempty
and unique, and each key must have a value. PayTech amounts use the same comma
decimal separator and two-decimal rounding as ACME.

## Results and money

`ParsedTransaction` provides `TransactionAmount`, `Currency`, `Reference`,
`Date`, and optional `Metadata`. `FailedTransaction` provides the original
line number, trimmed line text, and a reason such as `Invalid date` or
`Invalid amount`.

`Money` stores a decimal amount and currency, rounds construction to two
decimal places, and supports arithmetic with other `Money` values of the same
currency. It also supports adding or subtracting a nonnegative decimal amount.
