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

## Parser benchmarks

Benchmarks live in `benchmarks/BankStatementParser.Benchmarks`, separate from
the production library. Run them from the repository root in Release mode:

```sh
dotnet run -c Release --project benchmarks/BankStatementParser.Benchmarks
```

BenchmarkDotNet constructs the parsers and transaction data in global setup.
Each bank parses the same workload sizes: 1, 120, 1,000, and 10,000 valid
transaction lines, with varying amounts, dates, and references. Both banks use
the same currency; PayTech lines include two metadata pairs. Input generation
is outside the measured operation. Parsing includes the normal result objects
and collections.

### Results

Measured batch results from BenchmarkDotNet:

| Bank | Lines in batch | Mean time / batch | Allocated memory / batch |
| --- | ---: | ---: | ---: |
| ACME | 1 | 124.5 ns | 296 B |
| PayTech | 1 | 179.5 ns | 656 B |
| ACME | 120 | 14,057.7 ns | 19,537 B |
| PayTech | 120 | 20,854.5 ns | 62,738 B |
| ACME | 1,000 | 116,795.6 ns | 160,670 B |
| PayTech | 1,000 | 179,561.0 ns | 520,683 B |
| ACME | 10,000 | 1,952,133.8 ns | 1,702,628 B |
| PayTech | 10,000 | 4,954,356.2 ns | 5,302,903 B |

Per-line metrics calculated from the measured 1,000-line batches (batch mean
and allocation divided by 1,000):

| Bank | Mean Time / Line (99.9% CI half width) | Allocated Memory / Line |
| --- | ---: | ---: |
| ACME | 116.796 ± 1.684 ns | 160.67 B |
| PayTech | 179.561 ± 1.468 ns | 520.683 B |

The 1-line entries above are direct BenchmarkDotNet measurements. The
1,000-line per-line figures are calculated metrics, shown separately so the
batch measurements remain clear.

### Machine and configuration

Measured host:

- CPU: Apple M2, ARM64; 8 physical cores (4 performance and 4 efficiency),
  8 logical cores
- RAM: 16 GB
- OS: macOS 27.0.1 (Darwin 27.0.0)
- .NET SDK: 10.0.405
- .NET runtime: 10.0.16 (`osx-arm64`)
- BenchmarkDotNet: 0.15.8
- Configuration: Release, .NET 10 runtime, `MemoryDiagnoser`, 3 launches,
  5 warmup iterations, 15 measured iterations per case; `Job.Default` with
  1, 120, 1,000, and 10,000 transactions per statement
