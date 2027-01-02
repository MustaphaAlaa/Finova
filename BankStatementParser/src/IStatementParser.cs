using BankStatementParser.Models;

namespace BankStatementParser;

/// <summary>
/// Parses bank statement text into transactions and per-line failures.
/// </summary>
public interface IStatementParser
{
    TransactionParseResult Parse(string statement, Currency currency);
}