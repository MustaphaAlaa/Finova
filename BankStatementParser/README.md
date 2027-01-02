# BankStatementParser

`BankStatementParser` is a .NET library for parsing bank statement text. The
current public entry point supports ACME statements:

```csharp
using BankStatementParser;
using BankStatementParser.Models;

var parser = new StatementParser(Bank.Acme);
TransactionParseResult result = parser.Parse(statementText, Currency.EGP);
```

## ACME statement format

Each nonblank line contains an amount, a reference, and a date separated by
`//`:

```text
amount//reference//yyyyMMdd
```

Amounts use a comma as the decimal separator and are rounded to two decimal
places. One fractional digit is accepted and padded to the hundredths place,
so `1,0` parses as `1.00` and `1,2` parses as `1.20`. For example:

```text
1,2//invoice-1//20260102
```

The reference may contain `//`; the final separator marks the start of the
date. Leading and trailing whitespace around each line is ignored. Blank lines
are skipped, and malformed nonblank lines are returned in `result.Failed`
without preventing other lines from being parsed.

Successful transactions are available in `result.Succeeded`; lines that could
not be parsed are returned in `result.Failed`. Dates parsed from ACME statements
are UTC. PayTech is listed as a bank but currently has no parser and throws
`NotSupportedException`.

## API naming changes

The initial source used the `Parsers` namespace and names such as `Parser`,
`ParserCurrencies`, and `BanksLibrary`. The reorganized API uses the
`BankStatementParser` namespace, `StatementParser`, `Currency`, and `Bank`.
There are no released compatibility wrappers for these initial names; callers
must update their imports and type names. The internal parser contract is not
part of the public API.
