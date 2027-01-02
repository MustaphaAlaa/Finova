using System.Text.Json;

namespace BankStatementParser.Models;

public sealed record ParsedTransaction(
    Money Amount,
    string Reference,
    DateTime Date,
    JsonDocument? Metadata = null)
{
    public Currency Currency => Amount.Currency;
}
