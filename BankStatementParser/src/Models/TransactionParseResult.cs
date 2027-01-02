namespace BankStatementParser.Models;

public sealed record TransactionParseResult(
    IReadOnlyList<ParsedTransaction> Succeeded,
    IReadOnlyList<FailedTransaction> Failed);
