using BankStatementParser.Models;

namespace BankStatementParser.Tests;

public sealed class StatementParserIntegrationTests
{
    [Fact]
    public void Parse_MixedAcmeStatement_ContinuesAfterBadLinesAndReturnsCurrencyTaggedTransactions()
    {
        var parser = new StatementParser(Bank.Acme);
        const string statement =
            "  1250,75//salary-2026//20260131  \r\n" +
            "not a transaction\r\n" +
            "0,00//fee-refund//20260201\r\n" +
            "10,50//invalid-date//20260230\r\n" +
            "  -2,00//reversal//20260301  ";

        var result = parser.Parse(statement, Currency.EUR);

        Assert.Collection(
            result.Succeeded,
            first =>
            {
                Assert.Equal(1250.75m, first.TransactionAmount.Amount);
                Assert.Equal(Currency.EUR, first.Currency);
                Assert.Equal("salary-2026", first.Reference);
                Assert.Equal(new DateTime(2026, 1, 31, 0, 0, 0, DateTimeKind.Utc), first.Date);
            },
            second =>
            {
                Assert.Equal(0m, second.TransactionAmount.Amount);
                Assert.Equal(Currency.EUR, second.Currency);
                Assert.Equal("fee-refund", second.Reference);
                Assert.Equal(new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc), second.Date);
            });

        Assert.Collection(
            result.Failed,
            first => Assert.Equal(new FailedTransaction(2, "not a transaction", "Invalid transaction format"), first),
            second => Assert.Equal(new FailedTransaction(4, "10,50//invalid-date//20260230", "Invalid date"), second),
            third => Assert.Equal(new FailedTransaction(5, "-2,00//reversal//20260301", "Invalid amount"), third));
    }
}
