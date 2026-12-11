namespace LeadTriage.Triage;

public interface ITriageClassifier
{
    string Mode { get; }

    Task<TriageResult> ClassifyAsync(InboxMessage message, CancellationToken cancellationToken = default);
}
