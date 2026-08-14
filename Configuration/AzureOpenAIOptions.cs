using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;

namespace AzureOpenAIChatDemo.Configuration;

/// <summary>
/// Strongly typed configuration for Azure OpenAI settings.
/// Bound from the <c>AzureOpenAI</c> section in appsettings.json.
/// </summary>
public sealed class AzureOpenAIOptions
{
    /// <summary>
    /// Configuration section name.
    /// </summary>
    public const string SectionName = "AzureOpenAI";

    /// <summary>
    /// Azure OpenAI resource endpoint (e.g. https://your-resource.openai.azure.com/).
    /// </summary>
    [Required]
    [Url]
    public string Endpoint { get; set; } = string.Empty;

    /// <summary>
    /// Azure OpenAI API key.
    /// </summary>
    [Required]
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Model deployment name (e.g. gpt-4o-mini).
    /// </summary>
    [Required]
    public string DeploymentName { get; set; } = string.Empty;

    /// <summary>
    /// System prompt applied to every chat request.
    /// </summary>
    public string SystemPrompt { get; set; } = "You are a helpful .NET expert.";

    /// <summary>
    /// Conversation history summarization settings.
    /// </summary>
    [ValidateObjectMembers]
    public HistorySummarizationOptions HistorySummarization { get; set; } = new();
}
