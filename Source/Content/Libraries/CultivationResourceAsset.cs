using Cultiway.Abstract;
using Cultiway.Core;

namespace Cultiway.Content.Libraries;

/// <summary>读取或消耗修炼资源时所需的角色和地块上下文。</summary>
public readonly struct CultivationResourceContext
{
    /// <summary>创建一次修炼资源访问上下文。</summary>
    public CultivationResourceContext(ActorExtend actor, int tileX = -1, int tileY = -1, int radius = 0)
    {
        Actor = actor;
        TileX = tileX;
        TileY = tileY;
        Radius = radius;
    }

    /// <summary>支付修炼消耗的角色。</summary>
    public ActorExtend Actor { get; }

    /// <summary>指定来源地块横坐标；负数表示使用角色当前地块。</summary>
    public int TileX { get; }

    /// <summary>指定来源地块纵坐标；负数表示使用角色当前地块。</summary>
    public int TileY { get; }

    /// <summary>主动吐纳可达半径。零表示只操作指定格。</summary>
    public int Radius { get; }
}

/// <summary>从一项修炼资源中原子地扣除不超过请求值的数量。</summary>
public delegate float CultivationResourceWithdrawer(in CultivationResourceContext context, float requestedAmount);

/// <summary>只读查询一项修炼资源的当前可用量。</summary>
public delegate float CultivationResourceReader(in CultivationResourceContext context);

/// <summary>只读查询一项修炼资源在当前上下文中的容量。</summary>
public delegate float CultivationResourceCapacityReader(in CultivationResourceContext context);

/// <summary>可由内容模块注册并供修炼规则消耗的资源资产。</summary>
public class CultivationResourceAsset : Asset
{
    /// <summary>资源在界面中使用的本地化名称键。</summary>
    public string DisplayNameKey;
    /// <summary>由主图地表提供的资源，离界者不得从停放格支用。</summary>
    internal bool LocalField;
    /// <summary>同类原料收进随身储备后仍保留原来的性质。</summary>
    internal CultivationResourceAsset Origin;

    /// <summary>资源在紧凑进度条中使用的图标路径。</summary>
    public string IconPath;

    /// <summary>只读返回当前可支付量，不得在查询中修改来源状态。</summary>
    public CultivationResourceReader GetAvailable;

    /// <summary>只读返回当前容量；为空表示该资源没有适合展示的固定上限。</summary>
    public CultivationResourceCapacityReader GetCapacity;

    /// <summary>可存回的来源自行校验容量并返回实际增加量。</summary>
    internal System.Func<ActorExtend, float, float> Store;
    /// <summary>需要寻找短期富集点的来源提供本格只读余额。通用背景资源不必登记。</summary>
    internal System.Func<int, float> Local;
    /// <summary>新增量达到这个尺度时立即通知附近的调查者。</summary>
    internal float Signal;
    /// <summary>同一来源最小采集圈的实际可用量。</summary>
    internal System.Func<WorldTile, float> Coverage;
    /// <summary>集中来源可留下的比例和自然半衰期。零值表示全部立即流动。</summary>
    internal float RetainedShare, HalfLifeDays;

    /// <summary>读取并扣除实际可支付量；返回值必须位于 0 到请求值之间。</summary>
    public CultivationResourceWithdrawer WithdrawUpTo;
}
