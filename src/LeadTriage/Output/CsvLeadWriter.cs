using System.Text;
using LeadTriage.Triage;

namespace LeadTriage.Output;

/// <summary>Appends triaged messages to a CSV file that opens in Excel or Google Sheets.</summary>
public sealed class CsvLeadWriter
{
    public static readonly string[] Header =
    {
        "message_id", "received_at", "channel", "category", "priority", "contact_name", "contact_email",
        "company", "phone", "budget", "timeline", "summary", "suggested_reply",
    };

    private readonly string _path;

    public CsvLeadWriter(string path) => _path = path;

    public async Task AppendAsync(IEnumerable<TriagedMessage> rows, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
        bool newFile = !File.Exists(_path) || new FileInfo(_path).Length == 0;

        var sb = new StringBuilder();
        if (newFile) sb.AppendLine(string.Join(',', Header.Select(Escape)));
        foreach (var row in rows) sb.AppendLine(ToLine(row));

        // UTF-8 with BOM so Excel shows names like "José" or "₹" correctly.
        await File.AppendAllTextAsync(_path, sb.ToString(), new UTF8Encoding(newFile), cancellationToken);
    }

    public static string ToLine(TriagedMessage row)
    {
        var m = row.Message;
        var r = row.Result;
        return string.Join(',', new[]
        {
            m.Id, m.ReceivedAt?.ToString("yyyy-MM-dd HH:mm") ?? "", m.Channel, r.Category, r.Priority,
            r.ContactName, r.ContactEmail, r.Company, r.Phone, r.Budget, r.Timeline, r.Summary, r.SuggestedReply,
        }.Select(Escape));
    }

    /// <summary>RFC 4180 quoting, plus a guard against spreadsheet formula injection.</summary>
    public static string Escape(string? value)
    {
        value ??= "";
        if (value.Length > 0 && "=+-@".Contains(value[0]) && !IsNumberLike(value)) value = "'" + value;
        bool quote = value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0;
        value = value.Replace("\"", "\"\"");
        return quote ? $"\"{value}\"" : value;
    }

    private static bool IsNumberLike(string value) => value.Length > 1 && value.Skip(1).All(c => char.IsDigit(c) || c is ' ' or '-');
}
