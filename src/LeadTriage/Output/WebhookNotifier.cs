using System.Net.Http.Json;
using LeadTriage.Triage;

namespace LeadTriage.Output;

public interface INotifier
{
    Task NotifyAsync(TriagedMessage item, CancellationToken cancellationToken = default);
}

/// <summary>
/// Posts an alert to a Slack incoming webhook (Microsoft Teams, Discord and Zapier/Make
/// webhooks accept the same simple {"text": "..."} payload).
/// </summary>
public sealed class WebhookNotifier : INotifier
{
    private readonly HttpClient _http;
    private readonly Uri _url;

    public WebhookNotifier(HttpClient http, Uri url)
    {
        _http = http;
        _url = url;
    }

    public async Task NotifyAsync(TriagedMessage item, CancellationToken cancellationToken = default)
    {
        using var response = await _http.PostAsJsonAsync(_url, new { text = FormatAlert(item) }, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public static string FormatAlert(TriagedMessage item)
    {
        var r = item.Result;
        var lines = new List<string>
        {
            $":rotating_light: *{r.Priority.ToUpperInvariant()} {r.Category.Replace('_', ' ')}* from {Fallback(r.ContactName)}"
                + (r.Company.Length > 0 ? $" ({r.Company})" : ""),
            $"> {r.Summary}",
        };
        if (r.Budget.Length > 0) lines.Add($"Budget: {r.Budget}");
        if (r.Timeline.Length > 0) lines.Add($"Timeline: {r.Timeline}");
        if (r.ContactEmail.Length > 0) lines.Add($"Email: {r.ContactEmail}");
        if (r.Phone.Length > 0) lines.Add($"Phone: {r.Phone}");
        return string.Join('\n', lines);
    }

    private static string Fallback(string value) => value.Length > 0 ? value : "unknown sender";
}

/// <summary>Used when no WEBHOOK_URL is set: prints the alert instead of sending it.</summary>
public sealed class ConsoleNotifier : INotifier
{
    public Task NotifyAsync(TriagedMessage item, CancellationToken cancellationToken = default)
    {
        Console.WriteLine("  [alert, dry run: set WEBHOOK_URL to send]");
        foreach (var line in WebhookNotifier.FormatAlert(item).Split('\n')) Console.WriteLine("    " + line);
        return Task.CompletedTask;
    }
}
