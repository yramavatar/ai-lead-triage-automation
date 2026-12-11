using System.Net;
using LeadTriage.Output;
using LeadTriage.Triage;

namespace LeadTriage.Tests;

public class PipelineTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "triage-tests-" + Guid.NewGuid().ToString("N"));
    private string Inbox => Path.Combine(_root, "inbox");
    private string Out => Path.Combine(_root, "out");

    public PipelineTests()
    {
        Directory.CreateDirectory(Inbox);
        File.WriteAllText(Path.Combine(Inbox, "a.json"),
            """{"id":"a","from_name":"Ann Lee","from_email":"ann@example.com","subject":"Quote","body":"We are looking for a new website, budget $5,000."}""");
        File.WriteAllText(Path.Combine(Inbox, "b.json"),
            """{"id":"b","from_name":"Bot","subject":"SEO","body":"Guaranteed ranking! Click here. Unsubscribe."}""");
        File.WriteAllText(Path.Combine(Inbox, "broken.json"), "{ not json");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private sealed class RecordingNotifier : INotifier
    {
        public List<TriagedMessage> Sent { get; } = new();
        public Task NotifyAsync(TriagedMessage item, CancellationToken cancellationToken = default)
        {
            Sent.Add(item);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Triages_writes_csv_and_alerts_only_hot_leads()
    {
        var notifier = new RecordingNotifier();
        var pipeline = new TriagePipeline(new MockTriageClassifier(), notifier, Inbox, Out);

        var summary = await pipeline.RunOnceAsync();

        Assert.Equal(2, summary.Processed);
        Assert.Equal(1, summary.Failed); // the broken file
        Assert.Single(notifier.Sent);
        Assert.Equal("a", notifier.Sent[0].Message.Id);

        var lines = File.ReadAllLines(pipeline.CsvPath);
        Assert.Equal(3, lines.Length); // header + 2 rows
        Assert.Contains("sales_lead,high,Ann Lee", lines[1]);
        Assert.True(File.Exists(pipeline.JsonPath));
    }

    [Fact]
    public async Task Running_again_skips_messages_already_processed()
    {
        var pipeline = new TriagePipeline(new MockTriageClassifier(), new RecordingNotifier(), Inbox, Out);
        await pipeline.RunOnceAsync();

        var second = await pipeline.RunOnceAsync();

        Assert.Equal(0, second.Processed);
        Assert.Equal(3, File.ReadAllLines(pipeline.CsvPath).Length);
    }

    private sealed class CaptureHandler : HttpMessageHandler
    {
        public string? Body { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Body = await request.Content!.ReadAsStringAsync(ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task Webhook_posts_slack_style_text()
    {
        var handler = new CaptureHandler();
        var notifier = new WebhookNotifier(new HttpClient(handler), new Uri("https://hooks.example/test"));
        var item = new TriagedMessage(
            new InboxMessage { Id = "x", Body = "..." },
            new TriageResult { Category = "sales_lead", Priority = "high", ContactName = "Ann Lee", Budget = "$5,000", Summary = "Wants a website." });

        await notifier.NotifyAsync(item);

        Assert.StartsWith("{\"text\":", handler.Body);
        Assert.Contains("HIGH sales lead", handler.Body);
        Assert.Contains("Budget: $5,000", handler.Body);
    }
}
