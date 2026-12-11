using System.Text.Json;
using LeadTriage.Output;
using LeadTriage.Triage;

namespace LeadTriage;

public sealed record PipelineSummary(int Processed, int Failed, int Alerts, IReadOnlyList<TriagedMessage> Items);

/// <summary>
/// Reads new messages from the inbox folder, classifies each one, writes the results
/// to CSV and JSON, and sends an alert for every high-priority sales lead or customer problem.
/// Already processed message ids are remembered, so it is safe to run again or on a schedule.
/// </summary>
public sealed class TriagePipeline
{
    private static readonly JsonSerializerOptions JsonOut = new() { WriteIndented = true };

    private readonly ITriageClassifier _classifier;
    private readonly INotifier _notifier;
    private readonly string _inputDir;
    private readonly string _outputDir;

    public TriagePipeline(ITriageClassifier classifier, INotifier notifier, string inputDir, string outputDir)
    {
        _classifier = classifier;
        _notifier = notifier;
        _inputDir = inputDir;
        _outputDir = outputDir;
    }

    public string CsvPath => Path.Combine(_outputDir, "triage.csv");
    public string JsonPath => Path.Combine(_outputDir, "triage.json");
    private string StatePath => Path.Combine(_outputDir, "processed-ids.txt");

    public static bool ShouldAlert(TriageResult r) =>
        r.Priority == Priorities.High &&
        r.Category is Categories.SalesLead or Categories.Support or Categories.Billing;

    public async Task<PipelineSummary> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(_outputDir);
        var done = File.Exists(StatePath)
            ? new HashSet<string>(await File.ReadAllLinesAsync(StatePath, cancellationToken))
            : new HashSet<string>();

        var results = new List<TriagedMessage>();
        int failed = 0, alerts = 0;

        foreach (var file in Directory.EnumerateFiles(_inputDir, "*.json").OrderBy(f => f))
        {
            InboxMessage? message;
            try
            {
                message = JsonSerializer.Deserialize<InboxMessage>(await File.ReadAllTextAsync(file, cancellationToken));
            }
            catch (JsonException ex)
            {
                Console.WriteLine($"! Skipped {Path.GetFileName(file)}: not valid JSON ({ex.Message})");
                failed++;
                continue;
            }
            if (message is null || done.Contains(message.Id)) continue;

            try
            {
                var result = await _classifier.ClassifyAsync(message, cancellationToken);
                var item = new TriagedMessage(message, result);
                results.Add(item);
                Console.WriteLine($"- {message.Id,-8} {result.Category,-16} {result.Priority,-6} {Truncate(result.Summary, 70)}");

                if (ShouldAlert(result))
                {
                    await _notifier.NotifyAsync(item, cancellationToken);
                    alerts++;
                }
                done.Add(message.Id);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // One bad message must not stop the rest; it is retried on the next run.
                Console.WriteLine($"! {message.Id}: {ex.Message}");
                failed++;
            }
        }

        if (results.Count > 0)
        {
            await new CsvLeadWriter(CsvPath).AppendAsync(results, cancellationToken);
            await AppendJsonAsync(results, cancellationToken);
            await File.WriteAllLinesAsync(StatePath, done.OrderBy(x => x), cancellationToken);
        }

        return new PipelineSummary(results.Count, failed, alerts, results);
    }

    private async Task AppendJsonAsync(List<TriagedMessage> results, CancellationToken cancellationToken)
    {
        var all = File.Exists(JsonPath)
            ? JsonSerializer.Deserialize<List<TriagedMessage>>(await File.ReadAllTextAsync(JsonPath, cancellationToken)) ?? new()
            : new List<TriagedMessage>();
        all.AddRange(results);
        await File.WriteAllTextAsync(JsonPath, JsonSerializer.Serialize(all, JsonOut), cancellationToken);
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..(max - 3)] + "...";
}
