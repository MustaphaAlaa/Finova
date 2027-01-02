using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using BankStatementParser.Models;

namespace BankStatementParser.Parsers;

internal static class AcmeStatementParser
{
    private const string Separator = "//";
    private const string DateFormat = "yyyyMMdd";

    private static readonly NumberFormatInfo AmountFormat =
        NumberFormatInfo.ReadOnly(new NumberFormatInfo { NumberDecimalSeparator = "," });

    internal static TransactionParseResult Parse(string statement, Currency currency)
    {
        ArgumentNullException.ThrowIfNull(statement);

        if (!Enum.IsDefined(currency))
            throw new ArgumentOutOfRangeException(nameof(currency), currency, "Unknown currency.");

        var succeeded = new List<ParsedTransaction>();
        var failed = new List<FailedTransaction>();
        var lineNumber = 0;

        foreach (var rawLine in statement.AsSpan().EnumerateLines())
        {
            lineNumber++;
            var line = rawLine.Trim();

            if (line.IsEmpty)
                continue;

            if (TryParseLine(line, currency, out var transaction, out var reason))
                succeeded.Add(transaction);
            else
                failed.Add(new FailedTransaction(lineNumber, line.ToString(), reason));
        }

        return new TransactionParseResult(succeeded, failed);
    }

    private static bool TryParseLine(
        ReadOnlySpan<char> line,
        Currency currency,
        [NotNullWhen(true)] out ParsedTransaction? transaction,
        [NotNullWhen(false)] out string? reason)
    {
        transaction = null;
        reason = null;

        var first = line.IndexOf(Separator, StringComparison.Ordinal);
        var last = line.LastIndexOf(Separator, StringComparison.Ordinal);

        if (first <= 0 || last < first + Separator.Length + 1)
        {
            reason = "Invalid transaction format";
            return false;
        }

        if (!TryParseAmount(line[..first], out var amount))
        {
            reason = "Invalid amount";
            return false;
        }

        if (!DateTime.TryParseExact(
                line[(last + Separator.Length)..],
                DateFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var date))
        {
            reason = "Invalid date";
            return false;
        }

        transaction = new ParsedTransaction(
            new Money(amount, currency),
            line[(first + Separator.Length)..last].ToString(),
            date);
        return true;
    }

    private static bool TryParseAmount(ReadOnlySpan<char> value, out decimal amount)
    {
        amount = 0;

        var comma = value.IndexOf(',');

        if (comma < 1 ||
            !decimal.TryParse(value, NumberStyles.AllowDecimalPoint, AmountFormat, out amount))
        {
            return false;
        }

        amount = Math.Round(amount, 2, MidpointRounding.AwayFromZero);

        return true;
    }
}
