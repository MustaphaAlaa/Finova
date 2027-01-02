using System.Globalization;
using BankStatementParser;
using BankStatementParser.Models;
using FsCheck.Xunit;

namespace BankStatementParser.Tests;

public sealed class StatementParserTests
{
    [Fact]
    public void Parse_AcmeStatement_ReturnsTransactionsAndLineFailures()
    {
        var parser = new StatementParser(Bank.Acme);
        const string statement = "12,34//invoice-1//20260102\n\ninvalid line\n0,x//invoice-2//20260203";

        var result = parser.Parse(statement, Currency.EGP);

        Assert.Equal(2, result.Failed.Count);
        Assert.Single(result.Succeeded);
        AssertTransaction(result.Succeeded[0], 12.34m, "invoice-1", new DateTime(2026, 1, 2), Currency.EGP);
        Assert.Equal(new FailedTransaction(3, "invalid line", "Invalid transaction format"), result.Failed[0]);
        Assert.Equal(new FailedTransaction(4, "0,x//invoice-2//20260203", "Invalid amount"), result.Failed[1]);
    }

    [Fact]
    public void Parse_TrimsLinesButPreservesReferenceWhitespaceAndOriginalLineNumbers()
    {
        var parser = new StatementParser(Bank.Acme);

        var result = parser.Parse("  7,05// ref //20260304  \r\n \t\r\n bad  ", Currency.USD);

        var transaction = Assert.Single(result.Succeeded);
        Assert.Equal(" ref ", transaction.Reference);
        Assert.Equal(Currency.USD, transaction.Currency);
        Assert.Equal(new FailedTransaction(3, "bad", "Invalid transaction format"), Assert.Single(result.Failed));
    }

    [Theory]
    [InlineData("//ref//20260101", "Invalid transaction format")]
    [InlineData("1,00//20260101", "Invalid transaction format")]
    [InlineData("1,00////20260101", "Invalid transaction format")]
    [InlineData("abc//ref//20260101", "Invalid amount")]
    [InlineData("1.00//ref//20260101", "Invalid amount")]
    [InlineData("1,x//ref//20260101", "Invalid amount")]
    [InlineData("-1,00//ref//20260101", "Invalid amount")]
    [InlineData("1,00//ref//20260230", "Invalid date")]
    [InlineData("1,00//ref//20261301", "Invalid date")]
    [InlineData("1,00//ref//2026011", "Invalid date")]
    [InlineData("1,00//ref//2026-01-01", "Invalid date")]
    public void Parse_MalformedLine_ReturnsSpecificFailure(string line, string reason)
    {
        var result = new StatementParser(Bank.Acme).Parse(line, Currency.EUR);

        Assert.Empty(result.Succeeded);
        Assert.Equal(new FailedTransaction(1, line, reason), Assert.Single(result.Failed));
    }

    [Fact]
    public void Parse_ReferenceMayContainSeparators()
    {
        var result = new StatementParser(Bank.Acme).Parse("3,20//ref//part//20260102", Currency.GBP);

        Assert.Equal("ref//part", Assert.Single(result.Succeeded).Reference);
    }

    [Theory]
    [InlineData("1,0", 1.00)]
    [InlineData("1,2", 1.20)]
    [InlineData("15,7", 15.70)]
    public void Parse_OneFractionalDigit_PreservesHundredthsPrecision(string amount, decimal expected)
    {
        var result = new StatementParser(Bank.Acme).Parse($"{amount}//one-decimal//20260101", Currency.USD);

        Assert.Equal(expected, Assert.Single(result.Succeeded).TransactionAmount.Amount);
        Assert.Empty(result.Failed);
    }

    [Fact]
    public void Parse_EmptyOrWhitespaceStatement_ReturnsEmptyCollections()
    {
        var parser = new StatementParser(Bank.Acme);

        foreach (var statement in new[] { "", "\n", " \r\n\t\n" })
        {
            var result = parser.Parse(statement, Currency.EGP);
            Assert.Empty(result.Succeeded);
            Assert.Empty(result.Failed);
        }
    }

    [Fact]
    public void Parse_NullStatement_ThrowsArgumentNullException() =>
        Assert.Throws<ArgumentNullException>(() => new StatementParser(Bank.Acme).Parse(null!, Currency.EGP));

    [Fact]
    public void Parse_UnknownCurrency_ThrowsArgumentOutOfRangeException() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new StatementParser(Bank.Acme).Parse("", (Currency)999));

    [Fact]
    public void Parse_PayTech_ParsesDateAmountReferenceAndMetadata()
    {
        const string line = "20250615156,50#202506159000001#note/debt payment march/internal_reference/A462JE81";

        var result = new StatementParser(Bank.PayTech).Parse(line, Currency.USD);

        var transaction = Assert.Single(result.Succeeded);
        Assert.Empty(result.Failed);
        Assert.Equal(156.50m, transaction.TransactionAmount.Amount);
        Assert.Equal(Currency.USD, transaction.Currency);
        Assert.Equal("202506159000001", transaction.Reference);
        Assert.Equal(new DateTime(2025, 6, 15, 0, 0, 0, DateTimeKind.Utc), transaction.Date);
        Assert.Equal("debt payment march", transaction.Metadata["note"]);
        Assert.Equal("A462JE81", transaction.Metadata["internal_reference"]);
    }

    [Fact]
    public void Constructor_UnknownBank_ThrowsArgumentOutOfRangeException() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new StatementParser((Bank)99));

    [Property]
    public bool Parse_ValidGeneratedAmountsAndDates_RoundTrips(int cents, int dayOffset)
    {
        var normalizedCents = (int)((uint)cents % 100_000_000);
        var amount = normalizedCents / 100m;
        var date = new DateTime(2000, 1, 1).AddDays((uint)dayOffset % 36_525);
        var amountText = amount.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',');
        var line = $"{amountText}//generated-{normalizedCents}//{date:yyyyMMdd}";

        var result = new StatementParser(Bank.Acme).Parse(line, Currency.CAD);
        var transaction = Assert.Single(result.Succeeded);

        Assert.Empty(result.Failed);
        Assert.Equal(amount, transaction.TransactionAmount.Amount);
        Assert.Equal(Currency.CAD, transaction.Currency);
        Assert.Equal($"generated-{normalizedCents}", transaction.Reference);
        Assert.Equal(DateTimeKind.Utc, transaction.Date.Kind);
        Assert.Equal(DateTime.SpecifyKind(date, DateTimeKind.Utc), transaction.Date);
        return true;
    }

    [Property]
    public bool Parse_GeneratedMalformedAmountsBecomeFailures(int malformedAmount)
    {
        var line = $"{malformedAmount.ToString(CultureInfo.InvariantCulture)}//generated//20260101";
        var result = new StatementParser(Bank.Acme).Parse(line, Currency.JPY);

        return result.Succeeded.Count == 0
               && result.Failed.Count == 1
               && result.Failed[0].LineNumber == 1
               && result.Failed[0].Reason == "Invalid amount";
    }

    private static void AssertTransaction(
        ParsedTransaction transaction,
        decimal amount,
        string reference,
        DateTime date,
        Currency currency)
    {
        Assert.Equal(amount, transaction.TransactionAmount.Amount);
        Assert.Equal(currency, transaction.Currency);
        Assert.Equal(reference, transaction.Reference);
        Assert.Equal(DateTimeKind.Utc, transaction.Date.Kind);
        Assert.Equal(DateTime.SpecifyKind(date, DateTimeKind.Utc), transaction.Date);
    }
}
