namespace SOS.Shared.Responses;

public sealed class ApiResponse<T>
{
    public required bool Success { get; init; }
    public string? Message { get; init; }
    public T? Data { get; init; }
    public IReadOnlyList<string> Errors { get; init; } = [];
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;

    public static ApiResponse<T> Ok(T data, string? message = null) =>
        new()
        {
            Success = true,
            Message = message,
            Data = data
        };

    public static ApiResponse<T> Fail(string message, params string[] errors) =>
        new()
        {
            Success = false,
            Message = message,
            Errors = errors
        };
}
