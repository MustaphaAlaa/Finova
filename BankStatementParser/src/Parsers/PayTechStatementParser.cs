using BankStatementParser.Models;

namespace BankStatementParser.Parsers;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;

internal static class PayTechStatementParser
{
    private const char Separator = '#';
    private const char PairSeparator = '/';
    private const string DateFormat = "yyyyMMdd";


    internal static TransactionParseResult Parse(string statement, Currency currency)
    {
        if (string.IsNullOrWhiteSpace(statement))
            return null;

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

    // Format: yyyyMMdd Amount # Reference # key/value/key/value  (no spaces between parts)
    private static bool TryParseLine(
        ReadOnlySpan<char> line,
        Currency currency,
        [NotNullWhen(true)] out ParsedTransaction? transaction,
        [NotNullWhen(false)] out string? reason)
    {
        transaction = null;
        reason = null;

        var first = line.IndexOf(Separator);
        var afterFirst = line[(first + 1)..];
        var second = afterFirst.IndexOf(Separator);

        if (first <= DateFormat.Length || second <= 0)
        {
            reason = "Invalid transaction format";
            return false;
        }

        if (!DateTime.TryParseExact(
                line[..DateFormat.Length],
                DateFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var date))
        {
            reason = "Invalid date";
            return false;
        }

        if (!StatementsParserUtility.TryParseAmount(line[DateFormat.Length..first], out var amount))
        {
            reason = "Invalid amount";
            return false;
        }

        if (!TryParseMetadata(afterFirst[(second + 1)..], out var metadata))
        {
            reason = "Invalid key-value pairs";
            return false;
        }

        transaction = new ParsedTransaction(
            new Money(amount, currency),
            afterFirst[..second].ToString(),
            date,
            metadata);
        return true;
    }


    private static bool TryParseMetadata(
        ReadOnlySpan<char> value,
        [NotNullWhen(true)] out Dictionary<string, string>? metadata)
    {
        metadata = null;
        var pairs = new Dictionary<string, string>(StringComparer.Ordinal);

        while (!value.IsEmpty)
        {
            var keyEnd = value.IndexOf(PairSeparator);

            if (keyEnd <= 0) // empty key, or a key with no value
                return false;


            var key = value[..keyEnd].ToString();
            value = value[(keyEnd + 1)..];

            var valueEnd = value.IndexOf(PairSeparator);
            var item = valueEnd < 0 ? value : value[..valueEnd];

            if (!pairs.TryAdd(key, item.ToString())) // duplicate key
                return false;

            value = valueEnd < 0 ? ReadOnlySpan<char>.Empty : value[(valueEnd + 1)..];
        }

        metadata = pairs;
        return true;
    }
}