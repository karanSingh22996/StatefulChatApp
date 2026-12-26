using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace StatefulChatApp;

public sealed class ChatSettings
{
    public string SystemPrompt { get; set; } = "";
    public int MaxInputTokens { get; set; } = 150;
    public int MaxOutputTokens { get; set; } = 200;
    public float Temperature { get; set; } = 0.3f;
}

public sealed class ChatService(
    IChatClient chat,
    ChatHistoryBudget budget,
    IOptionsMonitor<ChatSettings> options)
{
    public int CurrentTokens => budget.TotalTokens();

    // AskAsync neeche aayega
    public async IAsyncEnumerable<string> AskAsync(
        string userInput,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        var cfg = options.CurrentValue;

        // 1) Guard clause + trim
        var messages = budget.AddUserAndTrim(userInput);
        var completed = false;

        try
        {
            var chatOpts = new ChatOptions
            {
                Temperature = cfg.Temperature,
                MaxOutputTokens = cfg.MaxOutputTokens
            };

            // 2) Chunks collect karte hue caller ko stream karo
            var replyBuilder = new StringBuilder();
            await foreach (var update in chat.GetStreamingResponseAsync(messages, chatOpts, ct))
            {
                if (!string.IsNullOrEmpty(update.Text))
                {
                    replyBuilder.Append(update.Text);
                    yield return update.Text;
                }
            }

            // 3) Stream complete hone ke baad hi poora reply save karo
            var reply = replyBuilder.ToString();
            if (!string.IsNullOrWhiteSpace(reply))
                budget.AddAssistant(reply);
        }
        finally
        {
            if (!completed)
                budget.RollbackLastUser();
        }
    }

}