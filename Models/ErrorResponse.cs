namespace AzureOpenAIChatDemo.Models;

/// <summary>
/// Standard error payload returned by the exception middleware.
/// </summary>
public sealed class ErrorResponse
{
    /// <summary>
    /// HTTP status code.
    /// </summary>
    public required int Status { get; init; }

    /// <summary>
    /// Short error title.
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    /// Human-readable error detail.
    /// </summary>
    public required string Detail { get; init; }

    /// <summary>
    /// Correlation / trace identifier for diagnostics.
    /// </summary>
    public string? TraceId { get; init; }
}
