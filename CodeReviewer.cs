using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace CodeReviewerApp;

public sealed class ReviewerOptions
{
    public string SystemPrompt { get; set; } = "";
    public float Temperature { get; set; } = 0.1f;
}

public sealed class CodeReviewer(
    IChatClient chat,
    IOptionsMonitor<ReviewerOptions> options)
{
    public async IAsyncEnumerable<string> ReviewAsync(
        string code,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        var cfg = options.CurrentValue;
        Console.WriteLine($"[DEBUG Prompt]: {cfg.SystemPrompt}");

        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, cfg.SystemPrompt),
            new(ChatRole.User, code)
        };

        var chatOpts = new ChatOptions { Temperature = cfg.Temperature };

        await foreach (var update in chat.GetStreamingResponseAsync(messages, chatOpts, ct))
        {
            if (!string.IsNullOrEmpty(update.Text))
                yield return update.Text;
        }
    }
}