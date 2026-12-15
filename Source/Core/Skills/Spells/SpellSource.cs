using UnityEngine;

namespace Cultiway.Core.Skills.Spells;

/// <summary>按原法体到达作用点的方式选取投送规则。</summary>
internal enum SpellDelivery { None, Flight, Drop, Directed, Recipient, Overhead, Site, Surface }

/// <summary>出手的空间载体。投送方式由法体决定，同一种载体可以承载多种投送。</summary>
internal enum SpellSourceKind { Cloud, Array, Gate, Vein, Core, Avatar, Artifact, Imprint, Borrow, Companion, Device, Dharma }

/// <summary>寄在状态上的后招可以另选实际放行时机；默认有周期就等实际生效。</summary>
internal enum ImprintTiming { Default, Cadence, Hurt, Absorbed, Expired, Purged }

/// <summary>配方只存投送规则。人物、器身和移动出口由每次施放单独持有。</summary>
internal sealed class SpellSource(SpellDelivery delivery, float height, float searchRadius = 0f, float lockAhead = 0f,
    SpellSourceKind kind = SpellSourceKind.Cloud, bool expanded = false, bool adaptive = false, float reach = 0f, ImprintTiming timing = ImprintTiming.Default)
{
    /// <summary>整阵共用的施法源类型。</summary>
    internal readonly SpellSourceKind Kind = kind;
    /// <summary>来源进阶只拓展空间布置，不增加出手次数。</summary>
    internal readonly bool Expanded = expanded;
    /// <summary>三阶可以在原有份数内换宿主，或从战斗中刚生成的环境取样。</summary>
    internal readonly bool Adaptive = adaptive;
    /// <summary>局部搜索和从出口重新瞄准的距离上限。</summary>
    internal readonly float Reach = reach;
    /// <summary>时机与份数、出口独立，不修改原术。</summary>
    internal readonly ImprintTiming Timing = timing;
    internal SpellSource WithTiming(ImprintTiming next) =>
        new(Delivery, Height, SearchRadius, LockAhead, Kind, Expanded, Adaptive, Reach, next);
    internal readonly SpellDelivery Delivery = delivery;
    internal readonly float Height = height;
    internal readonly float SearchRadius = searchRadius;
    internal readonly float LockAhead = lockAhead;
    internal bool DeliversProjectile => Delivery is SpellDelivery.Flight or SpellDelivery.Directed or SpellDelivery.Recipient;
    internal readonly float Transit = delivery is SpellDelivery.Site or SpellDelivery.Surface ? .36f : 0f;

    /// <summary>预警、出手和投送共同使用的世界位置。</summary>
    internal Vector3 Outlet(in CastStep step)
    {
        Vector3 outlet = step.Origin;
        if (Transit > 0f || Delivery == SpellDelivery.Overhead) outlet.z += Height;
        return outlet;
    }

    /// <summary>只负责送达原作用点，抵达后由原法术处理地面或人物。</summary>
    internal Vector3 Position(SpellInstance part, float age)
    {
        float progress = Mathf.Clamp01(age / Transit);
        return Vector3.Lerp(part.SourceOutlet, part.Step.Origin, progress * (.46f + .54f * progress));
    }
}
