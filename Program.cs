using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using OpenAI;
using StatefulChatApp;
using System.ClientModel;
using System.Text;

var builder = Host.CreateApplicationBuilder(args);

// Plain `dotnet run` pe bhi user-secrets load karne ke liye
builder.Configuration.AddUserSecrets<Program>(optional: true);

// 1) Gemini ko IChatClient bana ke DI mein register karo (Project 1 jaisa)
builder.Services.AddSingleton<IChatClient>(sp =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var apiKey = config["Gemini:ApiKey"];
    var model = config["Gemini:Model"] ?? "gemini-2.5-flash";

    if (string.IsNullOrWhiteSpace(apiKey))
        throw new InvalidOperationException(
            "Gemini API key missing! Run: dotnet user-secrets set \"Gemini:ApiKey\" \"YOUR_KEY\"");

    var openAiClient = new OpenAIClient(
        new ApiKeyCredential(apiKey),
        new OpenAIClientOptions
        {
            Endpoint = new Uri("https://generativelanguage.googleapis.com/v1beta/openai/")
        });

    return openAiClient.GetChatClient(model).AsIChatClient();
});

// 2) Stateful chat budget service register karo (console app hai, single user session)
builder.Services.AddSingleton<ChatHistoryBudget>(sp =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var systemPrompt = config["Chat:SystemPrompt"]
        ?? "You are a concise, helpful .NET mentor. Answer in 2-3 short lines.";
    var maxInputTokens = config.GetValue("Chat:MaxInputTokens", 150);

    return new ChatHistoryBudget(systemPrompt, maxInputTokens);
});
builder.Services.AddSingleton<ChatService>();
using var host = builder.Build();

var chatService = host.Services.GetRequiredService<ChatService>();
var maxInputTokens = host.Services.GetRequiredService<IOptions<ChatSettings>>().Value.MaxInputTokens;

Console.WriteLine($"=== Stateful Chat Ready (Budget: {maxInputTokens} input tokens) ===");
Console.WriteLine("Sawaal type karke Enter dabao -> EXIT se quit.\n");

while (true)
{
    Console.Write("You: ");
    var userInput = Console.ReadLine()?.Trim();

    if (userInput is null || userInput.Equals("EXIT", StringComparison.OrdinalIgnoreCase))
        return;
    if (string.IsNullOrEmpty(userInput))
        continue;

    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));

    try
    {
        Console.Write("AI: ");
        await foreach (var chunk in chatService.AskAsync(userInput, cts.Token))
            Console.Write(chunk);

        Console.WriteLine($"\n[History]: ~{chatService.CurrentTokens}/{maxInputTokens} tokens\n");
    }
    catch (InvalidOperationException ex)
    {
        Console.WriteLine($"\n[Rejected]: {ex.Message}\n");
    }
    catch (OperationCanceledException)
    {
        Console.WriteLine("\n[Timeout: 30 sec mein response poora nahi hua.]\n");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"\n[Error: {ex.Message}]\n");
    }
}