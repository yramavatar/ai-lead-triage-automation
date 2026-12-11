using Anthropic;
using LeadTriage;
using LeadTriage.Output;
using LeadTriage.Triage;

// Usage: dotnet run -- [--input samples/inbox] [--output output] [--watch [seconds]]
string input = Arg("--input") ?? "samples/inbox";
string output = Arg("--output") ?? "output";
bool watch = args.Contains("--watch");
int interval = int.TryParse(Arg("--watch"), out var s) && s > 0 ? s : 30;

if (!Directory.Exists(input))
{
    Console.Error.WriteLine($"Input folder not found: {input}");
    return 1;
}

var apiKey = Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");
ITriageClassifier classifier = string.IsNullOrWhiteSpace(apiKey)
    ? new MockTriageClassifier()
    : new ClaudeTriageClassifier(
        new AnthropicClient { ApiKey = apiKey },
        Environment.GetEnvironmentVariable("CLAUDE_MODEL") ?? "claude-opus-5-5",
        Environment.GetEnvironmentVariable("BUSINESS_CONTEXT")
            ?? "Brightpath Digital, a small web design and software agency that builds websites, e-commerce stores and custom web apps.");

var webhook = Environment.GetEnvironmentVariable("WEBHOOK_URL");
INotifier notifier = Uri.TryCreate(webhook, UriKind.Absolute, out var url)
    ? new WebhookNotifier(new HttpClient { Timeout = TimeSpan.FromSeconds(15) }, url)
    : new ConsoleNotifier();

var pipeline = new TriagePipeline(classifier, notifier, input, output);
using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

Console.WriteLine($"AI lead triage | mode: {classifier.Mode} | alerts: {(notifier is WebhookNotifier ? "webhook" : "dry run")} | inbox: {input}");

try
{
    do
    {
        var summary = await pipeline.RunOnceAsync(cts.Token);
        if (summary.Processed > 0 || summary.Failed > 0 || !watch)
        {
            Console.WriteLine($"Done: {summary.Processed} triaged, {summary.Alerts} alerts, {summary.Failed} failed.");
            if (summary.Processed > 0) Console.WriteLine($"Results: {pipeline.CsvPath} and {pipeline.JsonPath}");
        }
        if (watch) await Task.Delay(TimeSpan.FromSeconds(interval), cts.Token);
    } while (watch);
}
catch (OperationCanceledException)
{
    Console.WriteLine("Stopped.");
}
return 0;

string? Arg(string name)
{
    int i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length && !args[i + 1].StartsWith("--") ? args[i + 1] : null;
}
