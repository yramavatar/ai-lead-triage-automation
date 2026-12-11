using LeadTriage.Triage;

namespace LeadTriage.Tests;

public class MockClassifierTests
{
    private static InboxMessage Msg(string subject, string body, string name = "Test Person") =>
        new() { Id = "t1", Subject = subject, Body = body, FromName = name, FromEmail = "test@example.com" };

    [Theory]
    [InlineData("Quote for a website", "We are looking for a new website. Budget is $2,000.", Categories.SalesLead, Priorities.High)]
    [InlineData("Site broken", "Our checkout is not working since the update, urgent!", Categories.Support, Priorities.High)]
    [InlineData("Refund", "We were charged twice for the last invoice.", Categories.Billing, Priorities.High)]
    [InlineData("Win now", "You are a winner! Click here to claim. Unsubscribe anytime.", Categories.Spam, Priorities.Low)]
    [InlineData("Internship", "I would like to apply for an internship, resume attached.", Categories.JobApplication, Priorities.Low)]
    public async Task Classifies_common_messages(string subject, string body, string category, string priority)
    {
        var result = await new MockTriageClassifier().ClassifyAsync(Msg(subject, body));

        Assert.Equal(category, result.Category);
        Assert.Equal(priority, result.Priority);
    }

    [Fact]
    public async Task Not_urgent_is_not_treated_as_urgent()
    {
        var result = await new MockTriageClassifier().ClassifyAsync(
            Msg("Login", "I cannot log in to the dashboard. Not urgent, just this week."));

        Assert.Equal(Categories.Support, result.Category);
        Assert.Equal(Priorities.Medium, result.Priority);
    }

    [Fact]
    public async Task Extracts_lead_details()
    {
        var result = await new MockTriageClassifier().ClassifyAsync(Msg("Proposal",
            "I'm the founder of Urban Loom. We are looking for a store, budget $3,000 to $4,000, within 6 weeks. Call +91 98765 43210.",
            "Priya Sharma"));

        Assert.Equal("Urban Loom", result.Company);
        Assert.Equal("$3,000 to $4,000", result.Budget);
        Assert.Equal("within 6 weeks", result.Timeline);
        Assert.Equal("+91 98765 43210", result.Phone);
        Assert.StartsWith("Hi Priya,", result.SuggestedReply);
    }
}
