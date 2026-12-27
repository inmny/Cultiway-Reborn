namespace Cultiway.Content.Components;

/// <summary>当事人查明差额时亲见的主图脚点。跨界后不会追踪远方位置。</summary>
public sealed class PracticeEvidence
{
    /// <summary>收取人、受害者、查明时的主图月。</summary>
    public long Source, Witness, Month;
    /// <summary>最后亲见地点。</summary>
    public int Tile;
    /// <summary>查明当日的姓名和所涉书版。</summary>
    public string Name, Book;
}
