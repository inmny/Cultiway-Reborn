using System.Linq;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.LightningLinkDrawing;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>锁定一名敌人，首击确实扣血后才尝试向附近另一名敌人放电。</summary>
/// <param name="order">正式受理的敌人对象、作用倍率与任务边界。</param>
/// <param name="jumpEnabled">本次首击扣血后是否允许跳闪。</param>
/// <param name="sharedTargets">已由同一阵势预留或命中的人物。</param>
/// <param name="relayOrigin">外来接续的实际发端。</param>
/// <param name="appearance">只控制放电画面的尺度和增长。</param>
internal static class LightningLinkCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.LightningLink", "artifact_atoms/thunder_pattern",
        6f, Range, 0f, ActiveAbilityTargetMode.Object)
;

    /// <summary>供正式能力登记与实战记录共用的编号。</summary>
    internal const string AbilityId = "basic.lightning_link";

    /// <summary>从施术者到首名敌人的最大距离，单位为地块。</summary>
    internal const float Range = 8f;

    /// <summary>从首击触点到第二名敌人的最大距离，单位为地块。</summary>
    internal const float JumpRange = 4f;

    /// <summary>蓄势时长、首击结算到跳闪的间隔，以及施术者出手后的回正时间，单位为世界秒。</summary>
    internal const float ChargeTime = .20f;
    internal const float JumpDelay = .07f, RecoveryTime = .16f;

    /// <summary>首击基础雷伤和第二段保留的伤害比例。</summary>
    internal const float BaseDamage = 18f, JumpScale = .65f;

    /// <summary>一段电弧的实际端点、时点和对应的像素画层。</summary>
    /// <param name="from">实际发力点。</param>
    /// <param name="to">交给受击队列的触点。</param>
    /// <param name="target">本段唯一受击的人物编号。</param>
    /// <param name="at">电弧开始的施放秒数。</param>
    /// <param name="jump">是否为二段跳闪。</param>
    internal sealed class Discharge(Vector3 from, Vector3 to, long target, float at, bool jump)
    {
        /// <summary>两个实际世界点及其沿地图的方向。</summary>
        internal readonly Vector3 From = from, To = to;
        internal readonly Vector2 Direction = ((Vector2)(to - from)).normalized;

        /// <summary>唯一受击人物、放电时点及是否为二段跳闪。</summary>
        internal readonly long Target = target;
        internal readonly float At = at;
        internal readonly bool Jump = jump;

        /// <summary>标准结算确认的接触反馈时点及扣血结果。</summary>
        internal float ImpactAt = -1f;
        internal bool Hurt;

        /// <summary>这个放电段的原版画层和两端在其中的像素坐标。</summary>
        internal PixelWorldCanvas Canvas, Ground;
        internal Vector2 StartPixel, EndPixel;
    }
}
