using System.ComponentModel.DataAnnotations;

namespace AzureOpenAIChatDemo.Configuration;

/// <summary>
/// Settings that control when older conversation turns are summarized
/// so prompt size stays bounded.
/// </summary>
public sealed class HistorySummarizationOptions
{
    /// <summary>
    /// When true, older turns are summarized once history exceeds the configured limits.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Summarize when the number of prior turns is greater than this value.
    /// </summary>
    [Range(4, 200)]
    public int MaxHistoryMessages { get; set; } = 4;

    /// <summary>
    /// Number of most-recent turns kept verbatim after summarization.
    /// </summary>
    [Range(2, 100)]
    public int KeepRecentMessages { get; set; } = 2;

    /// <summary>
    /// Summarize when the combined character length of the running summary
    /// and prior turns exceeds this value (a rough token proxy).
    /// </summary>
    [Range(500, 200_000)]
    public int MaxHistoryCharacters { get; set; } = 1500;

    /// <summary>
    /// System prompt used for the summarization completion.
    /// </summary>
    public string Prompt { get; set; } =
        """
        You compress conversation history into a concise summary that will be used as context for future replies.
        Preserve user goals, constraints, decisions, names, technical details, code identifiers, and unresolved questions.
        Omit greetings, filler, and duplicated information.
        Do not add facts that are not present. Use short paragraphs or bullets.
        """;
}
