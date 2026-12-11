namespace Cultiway.Core;

public class StatusAssetExtend
{
    public bool negative;

    /// <summary>正面驱散优先级，零表示这份状态不能被通用驱散选中。</summary>
    public int DispelPriority;
}