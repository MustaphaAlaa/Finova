namespace BankStatementParser.Models;

public sealed record FailedTransaction(int LineNumber, string Transaction, string Reason);
