using System;
using Cultiway.Core;

namespace Cultiway.Content.Libraries;

/// <summary>计算角色在指定地块执行某种环境修炼时的环境质量。</summary>
public delegate float CultivationTileQualityResolver(ActorExtend actor, WorldTile tile);

/// <summary>把当前环境质量转换为修炼方式倍率。</summary>
public delegate float CultivationEnvironmentMultiplierResolver(ActorExtend actor, float quality);

/// <summary>在一次环境修炼结算完成后应用该方式的风险或额外资源变化。</summary>
public delegate void CultivationEnvironmentTickAction(
    in CultivationTriggerContext context,
    float quality,
    CultivationSettlementResult settlement);

/// <summary>
/// 描述环境修炼共同需要的元素目标、选址、寻路、修炼资源和逐次结算扩展。
/// </summary>
public sealed class CultivationEnvironmentRule
{
    /// <summary>用于功法生成适合度计算的目标元素组成。</summary>
    public ElementComposition TargetComposition;

    /// <summary>返回地块的 0..1 环境质量；零表示只能作为无合适地点时的回退位置。</summary>
    public CultivationTileQualityResolver GetTileQuality;
    /// <summary>足下与邻域提供的地貌特征。多个特征等权合参，独立于落脚许可。</summary>
    internal SiteAspect Landscape;

    /// <summary>可借用的天然条件，在同一次选址和到场结算中读取。</summary>
    internal SpiritVeins.SiteBenefit? Benefit;

    /// <summary>根据角色和当前环境质量计算方式倍率。</summary>
    public CultivationEnvironmentMultiplierResolver GetMultiplier;

    /// <summary>同一条线性曲线承担真实倍率和可证明的最高倍率。自定义委托不假定单调。</summary>
    private sealed class Curve(float start, float slope)
    {
        internal float Read(ActorExtend owner, float quality) => start + slope * quality;
        internal float Maximum => Math.Max(start, start + 1.25f * slope);
    }

    /// <summary>质量最高包括奇观提供的额外四分之一。</summary>
    internal static CultivationEnvironmentMultiplierResolver Linear(float start, float slope) =>
        new Curve(start, slope).Read;

    /// <summary>天气、可变价格或未知曲线留给完整报价。</summary>
    internal float UpperRate => Light == 0 && Concentration == 0 && ResourcePerWakan >= 1 &&
        Reserve == null && GetMultiplier?.Target is Curve curve ? Math.Max(0, curve.Maximum) : float.PositiveInfinity;

    /// <summary>本方式从哪个实际资源池支付修炼消耗。</summary>
    public CultivationResourceAsset Resource;

    /// <summary>获得一点灵气需要消耗的资源量；浊气使用全局折算率。</summary>
    public float ResourcePerWakan = 1f;

    /// <summary>有限资源浓度达到半饱和所需的余额。零表示品质不依赖库存。</summary>
    internal float Concentration;
    /// <summary>可从损耗中截留的个人来源。下次有空才允许重新炼化。</summary>
    internal CultivationResourceAsset Reserve;
    /// <summary>只按实际扣除和实际入账之间的差额留存。</summary>
    internal float Retain;
    /// <summary>短时采集的每日原料上限、入袋率和储备辅助运转最多占用的在岗份额。</summary>
    internal float GatherPerDay, Recovery, ProcessingShare;

    /// <summary>报价与最终扣取共用上界。采集只在安全、有成批来源且仍有空间时值得停留。</summary>
    internal float Collectible(ActorExtend owner, float stock, float days)
    {
        if (Resource?.Local == null || stock < Resource.Signal || GatherPerDay <= 0 ||
            Reserve?.Store == null || Reserve.GetCapacity == null || Reserve.GetAvailable == null ||
            Recovery <= 0 || Recovery > 1 || Resource == Reserve) return 0;
        var context = new CultivationResourceContext(owner);
        float room = Reserve.GetCapacity(in context) - Reserve.GetAvailable(in context);
        return Math.Max(0, Math.Min(Math.Min(stock, room / Recovery), GatherPerDay * (float)Math.Min(days, WorldCalendar.ShiftDays)));
    }

    /// <summary>有副产物的来源按人物承受情况限制折价。</summary>
    internal Func<ActorExtend, float> Load;

    /// <summary>把整个实际采集范围的浓度与地表品质结合，不能把地表当库存。</summary>
    internal float AtStock(ActorExtend actor, WorldTile tile, float stock, bool preview = false, double? at = null)
    {
        float quality = Landscape == 0 ? 0 : preview ? CultivationField.Preview(tile, Landscape, at ?? WorldCalendar.Today) :
            CultivationField.Quality(tile, Landscape);
        if (GetTileQuality != null) quality = Math.Max(quality, Math.Clamp(GetTileQuality(actor, tile), 0, 1));
        if (Concentration > 0 && stock > 0) quality = Math.Max(quality, stock / (stock + Concentration));
        if (Benefit is not { } benefit) return quality;
        float strength = SpiritVeins.WonderField.Strength(tile, benefit);
        return Math.Max(quality, strength) + .25f * strength;
    }

    /// <summary>成本只折减基础损耗，最少保留原损耗的十分之一。数值变化不累乘上次报价。</summary>
    internal static float Conversion(float price, float quality, float mastery, float pressure)
    {
        if (price <= 1) return price;
        float usable = Math.Clamp(quality, 0, 1) * (.75f + .25f * Math.Clamp(mastery / 100, 0, 1)) *
            (1 - Math.Clamp(pressure, 0, 1));
        return 1 + (price - 1) * (1 - .9f * usable);
    }

    internal float Price(float quality, float mastery, float pressure) => Concentration > 0
        ? Conversion(ResourcePerWakan, quality, mastery, pressure) : ResourcePerWakan;

    /// <summary>资源结算后执行的风险、残留物或其他临时效果。</summary>
    public CultivationEnvironmentTickAction AfterSettlement;

    /// <summary>返回功法生成时使用的 0..1 时代匹配度；无时代要求时为空。</summary>
    public Func<ActorExtend, float> GetEraMatch;

    /// <summary>候选地块存在建筑时是否拒绝，供日月和天雷等露天修炼使用。</summary>
    public bool PreferOutdoors;

    /// <summary>前往目标时是否允许路径经过水域。</summary>
    public bool WalkOnWater;

    /// <summary>前往目标时是否允许路径经过山体等阻挡地块。</summary>
    public bool WalkOnBlocks;

    /// <summary>前往目标时是否允许路径经过熔岩。</summary>
    public bool WalkOnLava;

    /// <summary>选址时是否允许原版标记为会伤害单位的地块。</summary>
    public bool AllowDamagingTerrain;

    /// <summary>基础环境归一化到 0..1，匹配的奇观可把质量额外提高至 1.25。</summary>
    public float ResolveQuality(ActorExtend actor, WorldTile tile)
    {
        if (tile?.Type == null) return 0;
        if (Concentration <= 0 || Resource == null) return AtStock(actor, tile, 0);
        var context = new CultivationResourceContext(actor, tile.x, tile.y, CultivationField.Radius(actor));
        return AtStock(actor, tile, Resource.GetAvailable(in context));
    }

    /// <summary>取日华为正、月华为负。零表示只使用原地表倍率。</summary>
    internal int Light;

    /// <summary>取时间段上的平均波幅，整日和整月不受结算时刻及调度粒度影响。</summary>
    private static double Wave(double end, double duration, double period)
    {
        double span = Math.PI * Math.Max(0, duration) / period;
        double angle = 2 * Math.PI * (end % period) / period - span;
        return Math.Cos(angle) * (span < 1e-6 ? 1 : Math.Sin(span) / span);
    }

    /// <summary>日中最亮，月华另取三十日的盈亏。与时代、天气分开相乘。</summary>
    internal static float Illumination(int light, double end, double days) =>
        (float)(.91 - light * .34 * Wave(end, days, 1) - (light < 0 ? .18 * Wave(end, days, 30) : 0));

    /// <summary>勘察按未来五日估算，结算只用真实经过的日数。天象取落点当前覆盖。</summary>
    internal float MultiplierAt(ActorExtend actor, WorldTile tile, float quality, float days = -1, float? previewLight = null)
    {
        float rate = GetMultiplier?.Invoke(actor, quality) ?? 1;
        if (Light != 0)
        {
            float sky = days < 0 ? previewLight ?? Illumination(Light, WorldCalendar.Today + 5, 5)
                : Illumination(Light, WorldCalendar.Today, days);
            rate *= sky * OpportunityWorld.Current.Radiance(actor.Base, tile, Light > 0);
        }
        return Math.Max(0, rate);
    }

    /// <summary>按角色当前地块解析环境倍率。</summary>
    public float ResolveMultiplier(ActorExtend actor)
    {
        if (actor?.Base == null || GetMultiplier == null) return 1f;
        return MultiplierAt(actor, actor.Base.current_tile, ResolveQuality(actor, actor.Base.current_tile), 0);
    }
}
