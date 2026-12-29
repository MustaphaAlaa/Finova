namespace Shared.DTO;

public record ResultResponse<T>(
    bool IsSuccess,
    T Value,
    string Error
);