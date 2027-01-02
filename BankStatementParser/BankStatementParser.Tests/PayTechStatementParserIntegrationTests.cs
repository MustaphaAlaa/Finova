using BankStatementParser.Models;

namespace BankStatementParser.Tests;

public sealed class PayTechStatementParserIntegrationTests
{
    [Fact]
    public void Parse_MixedStatementKeepsValidTransactionsAndReportsOriginalLineNumbers()
    {
        const string statement =
            "  20260101125,75#salary-1#source/payroll  \r\n" +
            "not a transaction\r\n" +
            "\r\n" +
            "2026023010,00#invalid-date#reason/test\r\n" +
            "202603010,00#fee-refund#\r\n" +
            "202604011,00#duplicate#tag/one/tag/two";

        var result = new StatementParser(Bank.PayTech).Parse(statement, Currency.EUR);

        Assert.Collection(
            result.Succeeded,
            first =>
            {
                Assert.Equal(125.75m, first.TransactionAmount.Amount);
                Assert.Equal(Currency.EUR, first.Currency);
                Assert.Equal("salary-1", first.Reference);
                Assert.Equal(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), first.Date);
                Assert.Equal("payroll", first.Metadata!["source"]);
            },
            second =>
            {
                Assert.Equal(0m, second.TransactionAmount.Amount);
                Assert.Equal(Currency.EUR, second.Currency);
                Assert.Equal("fee-refund", second.Reference);
                Assert.Equal(new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc), second.Date);
                Assert.Empty(second.Metadata!);
            });

        Assert.Collection(
            result.Failed,
            first => Assert.Equal(new FailedTransaction(2, "not a transaction", "Invalid transaction format"), first),
            second => Assert.Equal(new FailedTransaction(4, "2026023010,00#invalid-date#reason/test", "Invalid date"),
                second),
            third => Assert.Equal(
                new FailedTransaction(6, "202604011,00#duplicate#tag/one/tag/two", "Invalid key-value pairs"), third));
    }
}
