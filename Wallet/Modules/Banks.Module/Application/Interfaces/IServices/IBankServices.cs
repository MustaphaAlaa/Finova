using Banks.Application.Dtos;

namespace Banks.Application.Interfaces.IServices;

public interface IBankServices
{
    Task WriteToInboxAsync(BankTransactionWebhookRequest request,
        CancellationToken ct);
    Task WriteToInboxAsync(string request,
        CancellationToken ct);
}