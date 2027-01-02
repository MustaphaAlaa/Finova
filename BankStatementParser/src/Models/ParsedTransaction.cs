using System.Text.Json;

namespace BankStatementParser.Models;

public sealed record ParsedTransaction(
    Money TransactionAmount,
    string Reference,
    DateTime Date,
    Dictionary<string, string>? Metadata = null)
{
    public Currency Currency => TransactionAmount.Currency;
}
