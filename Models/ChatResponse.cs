namespace AzureOpenAIChatDemo.Models;

/// <summary>
/// Chat completion response returned by the API.
/// </summary>
public sealed class ChatResponse
{
    /// <summary>
    /// The assistant's reply text.
    /// </summary>
    /// <example>Dependency Injection (DI) is a design pattern...</example>
    public required string Answer { get; init; }
}
