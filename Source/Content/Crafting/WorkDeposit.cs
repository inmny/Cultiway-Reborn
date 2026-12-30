namespace Cultiway.Content.Crafting;

/// <summary>随工契封存的客金和保金。余款含运费与印费，赔付只从保金出。</summary>
internal sealed class WorkDeposit
{
    public long Guild, Site;
    public int Total, Balance, Pledge, Refund, Compensated, Commission;
    public bool Settled;
}
