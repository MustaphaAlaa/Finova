using System.Globalization;
using BankStatementParser.Models;
using FsCheck.Xunit;

namespace BankStatementParser.Tests;

public sealed class PayTechStatementParserTests
{
    [Fact]
    public void Parse_ValidPayTechLine_ParsesFieldsAndMetadata()
    {
        const string line = "20250615156,50#202506159000001#note/debt payment march/internal_reference/A462JE81";

        var result = new StatementParser(Bank.PayTech).Parse(line, Currency.USD);

        var transaction = Assert.Single(result.Succeeded);
        Assert.Empty(result.Failed);
        Assert.Equal(156.50m, transaction.TransactionAmount.Amount);
        Assert.Equal(Currency.USD, transaction.Currency);
        Assert.Equal("202506159000001", transaction.Reference);
        Assert.Equal(new DateTime(2025, 6, 15, 0, 0, 0, DateTimeKind.Utc), transaction.Date);
        Assert.Equal("debt payment march", transaction.Metadata!["note"]);
        Assert.Equal("A462JE81", transaction.Metadata["internal_reference"]);
    }

    [Fact]
    public void Parse_EmptyMetadata_IsAccepted()
    {
        var result = new StatementParser(Bank.PayTech).Parse("202601011,00#ref#", Currency.EUR);

        var transaction = Assert.Single(result.Succeeded);
        Assert.Empty(result.Failed);
        Assert.Empty(transaction.Metadata!);
    }

    [Theory]
    [InlineData("bad", "Invalid transaction format")]
    [InlineData("202602301,00#ref#key/value", "Invalid date")]
    [InlineData("20260101abc#ref#key/value", "Invalid amount")]
    [InlineData("202601011,00#ref#key", "Invalid key-value pairs")]
    [InlineData("202601011,00#ref#/value", "Invalid key-value pairs")]
    [InlineData("202601011,00#ref#key/value/key/other", "Invalid key-value pairs")]
    public void Parse_InvalidPayTechLine_ReturnsExpectedFailure(string line, string reason)
    {
        var result = new StatementParser(Bank.PayTech).Parse(line, Currency.GBP);

        Assert.Empty(result.Succeeded);
        Assert.Equal(new FailedTransaction(1, line, reason), Assert.Single(result.Failed));
    }

    [Property]
    public bool Parse_GeneratedValidTransactionsPreservesValues(int cents, int dayOffset)
    {
        var normalizedCents = (int)((uint)cents % 100_000_000);
        var amount = normalizedCents / 100m;
        var date = new DateTime(2000, 1, 1).AddDays((uint)dayOffset % 36_525);
        var amountText = amount.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',');
        var reference = $"ref-{normalizedCents}";
        var metadataValue = $"value-{(uint)dayOffset}";
        var line = $"{date:yyyyMMdd}{amountText}#{reference}#generated/{metadataValue}";

        var result = new StatementParser(Bank.PayTech).Parse(line, Currency.CAD);
        if (result.Failed.Count != 0 || result.Succeeded.Count != 1)
            return false;

        var transaction = result.Succeeded[0];
        return transaction.TransactionAmount.Amount == amount
               && transaction.Currency == Currency.CAD
               && transaction.Reference == reference
               && transaction.Date == DateTime.SpecifyKind(date, DateTimeKind.Utc)
               && transaction.Metadata is not null
               && transaction.Metadata.Count == 1
               && transaction.Metadata["generated"] == metadataValue;
    }

    [Property]
    public bool Parse_GeneratedDuplicateMetadataKeysAreRejected(int value)
    {
        var line = $"202601011,00#ref#duplicate/first/duplicate/{value.ToString(CultureInfo.InvariantCulture)}";
        var result = new StatementParser(Bank.PayTech).Parse(line, Currency.JPY);

        return result.Succeeded.Count == 0
               && result.Failed.Count == 1
               && result.Failed[0] == new FailedTransaction(1, line, "Invalid key-value pairs");
    }
}
