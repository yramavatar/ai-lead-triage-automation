using System.Text.RegularExpressions;

namespace LeadTriage.Triage;

/// <summary>
/// Keyword rules and regular expressions. Used when no API key is set, so the whole
/// pipeline (CSV, webhook, watch mode) can be demoed and tested for free.
/// </summary>
public sealed class MockTriageClassifier : ITriageClassifier
{
    public string Mode => "mock";

    public Task<TriageResult> ClassifyAsync(InboxMessage message, CancellationToken cancellationToken = default)
    {
        var text = $"{message.Subject}\n{message.Body}";
        var lower = text.ToLowerInvariant();

        string category =
            Has(lower, "unsubscribe", "seo ranking", "guaranteed", "crypto", "winner", "click here") ? Categories.Spam :
            Has(lower, "invoice", "refund", "charged", "payment failed", "billing") ? Categories.Billing :
            Has(lower, "resume", "cv", "job opening", "internship", "apply for") ? Categories.JobApplication :
            Has(lower, "partner", "collaborat", "affiliate", "reseller") ? Categories.Partnership :
            Has(lower, "error", "not working", "broken", "bug", "can't log", "cannot log", "help with") ? Categories.Support :
            Has(lower, "quote", "pricing", "price", "proposal", "interested in", "looking for", "budget", "demo") ? Categories.SalesLead :
            Categories.Other;

        var budget = Regex.Match(text, @"(?:\$|USD\s?|INR\s?|₹)\s?\d(?:[\d,]*\d)?(?:\.\d+)?[kK]?(?:\s?(?:-|to)\s?(?:\$|₹)?\s?\d(?:[\d,]*\d)?[kK]?)?").Value.Trim();
        var phone = Regex.Match(text, @"\+?\d[\d\s\-]{8,}\d").Value.Trim();
        var timeline = Regex.Match(text, @"(?:within|in|by|before)\s+(?:the\s+)?(?:next\s+)?(?:\d+\s+\w+|end of \w+|\w+day|january|february|march|april|may|june|july|august|september|october|november|december)", RegexOptions.IgnoreCase).Value.Trim();
        var company = Regex.Match(text, @"(?:from|at|work for|founder of|ceo of)\s+([A-Z][\w&]*(?:\s+[A-Z][\w&]*){0,3})").Groups[1].Value.Trim();

        bool urgent = Has(lower, "urgent", "asap", "down since", "charged twice") && !lower.Contains("not urgent");

        string priority = category switch
        {
            Categories.Spam => Priorities.Low,
            Categories.SalesLead when budget.Length > 0 || urgent => Priorities.High,
            Categories.Billing or Categories.Support when urgent => Priorities.High,
            Categories.JobApplication or Categories.Other => Priorities.Low,
            _ => Priorities.Medium,
        };

        // First real sentence, skipping short greetings like "Hello!".
        var firstSentence = Regex.Split(message.Body.Trim(), @"(?<=[.!?])\s")
            .FirstOrDefault(x => x.Length >= 25) ?? message.Body.Trim();
        var summary = firstSentence.Length > 160 ? firstSentence[..157] + "..." : firstSentence;

        return Task.FromResult(new TriageResult
        {
            Category = category,
            Priority = priority,
            ContactName = message.FromName ?? "",
            ContactEmail = message.FromEmail ?? "",
            Company = company,
            Phone = phone,
            Budget = budget,
            Timeline = timeline,
            Summary = summary,
            SuggestedReply = category == Categories.Spam ? "" :
                $"Hi {FirstName(message.FromName)}, thanks for getting in touch. We've received your message and will get back to you within one business day.",
        });
    }

    private static bool Has(string text, params string[] words) => words.Any(text.Contains);

    private static string FirstName(string? name) =>
        string.IsNullOrWhiteSpace(name) ? "there" : name.Trim().Split(' ')[0];
}
