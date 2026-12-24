namespace Cultiway.Content.Sects;

public readonly struct SectScriptureStudyPlan
{
    public SectScriptureStudyPlan(Book book, int cost, float score, int candidateCount, System.Action onPaid = null)
    {
        Book = book;
        Cost = cost;
        Score = score;
        CandidateCount = candidateCount;
        OnPaid = onPaid;
    }

    /// <summary>贡献扣除后提交选书机会。</summary>
    internal System.Action OnPaid { get; }
    public Book Book { get; }
    public int Cost { get; }
    public float Score { get; }
    public int CandidateCount { get; }
}
