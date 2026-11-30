using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>先划出狭长的作用区，再沿同一方向闪通一次，对当拍在光束中的敌人结算阳伤。</summary>
/// <param name="order">正式受理的目标、作用倍率与任务边界。</param>
/// <param name="bandSpread">束光展开的倍率，越宽就越早收在近处。</param>
/// <param name="appearance">巨相的体量与成长时间。</param>
internal static class SunbeamCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.sunbeam", "Cultiway.BasicSpell.Sunbeam", "element_root/pos",
        6f, Range, 0f)
;

    /// <summary>从施术者起算的瞄准距离和光束终点，单位为地块。</summary>
    internal const float Range = 9f;

    /// <summary>从脚下到条带起点的距离，以及条带的半宽，单位为地块。</summary>
    internal const float StartAt = .45f, HalfWidth = .5f;

    internal static float Reach(float widthScale) => Range / Mathf.Lerp(1f, 1.5f, widthScale - 1f);

    /// <summary>预告、束光和回正所用的世界秒数。后两项从实际闪通起算。</summary>
    internal const float WarningTime = .24f, BeamTime = .14f;

    /// <summary>交给标准减伤和护盾处理的纯阳伤害。</summary>
    internal const float BaseDamage = 23f;

    internal static float AnchorHeight(Actor actor) =>
        actor.position_height + Mathf.Clamp(SpatialActorPose.Height(actor) * .55f, .24f, .82f);
}
