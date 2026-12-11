using System.Text.Json.Serialization;

namespace LeadTriage.Triage;

/// <summary>One incoming message: an email or a website form submission.</summary>
public sealed record InboxMessage
{
    [JsonPropertyName("id")] public required string Id { get; init; }
    [JsonPropertyName("channel")] public string Channel { get; init; } = "email";
    [JsonPropertyName("from_name")] public string? FromName { get; init; }
    [JsonPropertyName("from_email")] public string? FromEmail { get; init; }
    [JsonPropertyName("subject")] public string? Subject { get; init; }
    [JsonPropertyName("body")] public required string Body { get; init; }
    [JsonPropertyName("received_at")] public DateTimeOffset? ReceivedAt { get; init; }
}

public static class Categories
{
    public const string SalesLead = "sales_lead";
    public const string Support = "support_request";
    public const string Billing = "billing";
    public const string Partnership = "partnership";
    public const string JobApplication = "job_application";
    public const string Spam = "spam";
    public const string Other = "other";

    public static readonly string[] All = { SalesLead, Support, Billing, Partnership, JobApplication, Spam, Other };
}

public static class Priorities
{
    public const string High = "high";
    public const string Medium = "medium";
    public const string Low = "low";

    public static readonly string[] All = { High, Medium, Low };
}

/// <summary>What the classifier worked out about a message. Empty strings mean "not mentioned".</summary>
public sealed record TriageResult
{
    [JsonPropertyName("category")] public required string Category { get; init; }
    [JsonPropertyName("priority")] public required string Priority { get; init; }
    [JsonPropertyName("contact_name")] public string ContactName { get; init; } = "";
    [JsonPropertyName("contact_email")] public string ContactEmail { get; init; } = "";
    [JsonPropertyName("company")] public string Company { get; init; } = "";
    [JsonPropertyName("phone")] public string Phone { get; init; } = "";
    [JsonPropertyName("budget")] public string Budget { get; init; } = "";
    [JsonPropertyName("timeline")] public string Timeline { get; init; } = "";
    [JsonPropertyName("summary")] public required string Summary { get; init; }
    [JsonPropertyName("suggested_reply")] public string SuggestedReply { get; init; } = "";
}

/// <summary>A message together with its triage result.</summary>
public sealed record TriagedMessage(InboxMessage Message, TriageResult Result);
