using Cultiway.Core.Libraries;

namespace Cultiway.Core;

public class StatusAssetExtend
{
    public bool negative;

    /// <summary>正面驱散优先级，零表示这份状态不能被通用驱散选中。</summary>
    public int DispelPriority;
    /// <summary>原版状态要附加的共用地图画面。</summary>
    internal StatusSpatialSettings SpatialSettings;
}
