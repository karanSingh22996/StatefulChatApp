using Microsoft.Extensions.AI;
using System;
using System.Collections.Generic;
using System.Text;

namespace StatefulChatApp
{
    public sealed class ChatHistoryBudget(string systemPrompt, int maxInputTokens)
    {
        private readonly List<ChatMessage> _history = [new(ChatRole.System, systemPrompt)];

        public static int EstimateTokens(string? text)
            => string.IsNullOrEmpty(text) ? 0 : (text.Length + 3) / 4;

        public int TotalTokens() => _history.Sum(m => EstimateTokens(m.Text));

        public IReadOnlyList<ChatMessage> AddUserAndTrim(string userText)
        {
            var sysTokens = EstimateTokens(_history[0].Text);
            var userTokens = EstimateTokens(userText);

            if (sysTokens + userTokens > maxInputTokens)
                throw new InvalidOperationException(
                    $"Message too large (~{sysTokens + userTokens} tokens vs budget {maxInputTokens}).");

            _history.Add(new(ChatRole.User, userText));

            while (TotalTokens() > maxInputTokens && _history.Count > 2)
            {
                _history.RemoveAt(1);
                if (_history.Count > 2 && _history[1].Role == ChatRole.Assistant)
                    _history.RemoveAt(1);
            }

            return _history;
        }

        public void AddAssistant(string reply) => _history.Add(new(ChatRole.Assistant, reply));
        public void RollbackLastUser()
        {
            if (_history.Count > 1 && _history[^1].Role == ChatRole.User)
                _history.RemoveAt(_history.Count - 1);
        }
    }
}
