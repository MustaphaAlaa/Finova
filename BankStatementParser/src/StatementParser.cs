using BankStatementParser.Models;
using BankStatementParser.Parsers;

namespace BankStatementParser;

public sealed class StatementParser : IStatementParser
{
    private readonly Bank _bank;

    public StatementParser(Bank bank)
    {
        if (!Enum.IsDefined(bank))
            throw new ArgumentOutOfRangeException(nameof(bank), bank, "Unknown bank.");

        _bank = bank;
    }

    /// <summary>
    /// Parses a statement using the selected bank's supported format.
    /// </summary>
    /// <exception cref="NotSupportedException">
    /// The selected bank does not yet have a parser implementation.
    /// </exception>
    public TransactionParseResult Parse(string statement, Currency currency) =>
        _bank switch
        {
            Bank.Acme => AcmeStatementParser.Parse(statement, currency),
            Bank.PayTech => PayTechStatementParser.Parse(statement, currency),
            _ => throw new ArgumentOutOfRangeException(nameof(_bank), _bank, "Unknown bank."),
        };
}
