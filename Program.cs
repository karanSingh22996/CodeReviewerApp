using System.ClientModel;
using System.Text;
using CodeReviewerApp;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenAI;

var builder = Host.CreateApplicationBuilder(args);

// Plain `dotnet run` pe bhi user-secrets load karne ke liye
builder.Configuration.AddUserSecrets<Program>(optional: true);

// 1) Prompt & temperature config bind karo
builder.Services.Configure<ReviewerOptions>(
    builder.Configuration.GetSection("CodeReviewer"));

// 2) Gemini ko OpenAI-compatible endpoint se IChatClient bana ke DI mein rakho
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

// 3) Apni service register karo
builder.Services.AddSingleton<CodeReviewer>();

using var host = builder.Build();
var reviewer = host.Services.GetRequiredService<CodeReviewer>();

Console.WriteLine("=== 3-Rule C# Code Reviewer Ready ===");
Console.WriteLine("Code paste karo -> nayi line pe END likh ke Enter -> EXIT se quit.\n");

while (true)
{
    Console.WriteLine("--- Code paste karo ---");
    var sb = new StringBuilder();

    while (true)
    {
        var line = Console.ReadLine();
        if (line is null || line.Trim().Equals("EXIT", StringComparison.OrdinalIgnoreCase))
            return;
        if (line.Trim().Equals("END", StringComparison.OrdinalIgnoreCase))
            break;
        sb.AppendLine(line);
    }

    var code = sb.ToString().Trim();
    if (string.IsNullOrEmpty(code))
        continue;

    Console.WriteLine("\n--- AI Review ---");
    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));

    try
    {
        await foreach (var chunk in reviewer.ReviewAsync(code, cts.Token))
            Console.Write(chunk);
        Console.WriteLine("\n");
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