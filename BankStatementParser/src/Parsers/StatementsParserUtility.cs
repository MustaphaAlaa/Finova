using System.Globalization;

namespace BankStatementParser.Parsers;

internal static class StatementsParserUtility
{
    private static readonly NumberFormatInfo AmountFormat =
        NumberFormatInfo.ReadOnly(new NumberFormatInfo { NumberDecimalSeparator = "," });

    public static bool TryParseAmount(ReadOnlySpan<char> value, out decimal amount)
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