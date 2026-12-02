using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>点选近处地面，从来向上方沿斜直线坠下一团压实的干砂。</summary>
/// <param name="order">正式受理给出的倍率及世界范围。</param>
/// <param name="appearance">砂体与碎砂的外观倍率及增长时长。</param>
internal static partial class SandMeteorCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SandMeteor", "element_root/earth",
        Cost, Range, Radius, ActiveAbilityTargetMode.Point)
    {
        Channel = ActiveAbilityChannel.World | ActiveAbilityChannel.Combat,
        AdvancedCombat = true,
    };

    /// <summary>基础法术登记编号。</summary>
    internal const string AbilityId = "basic.sand_meteor";

    /// <summary>灵力费用、最大瞄准距离及触地冲砂半径。</summary>
    internal const float Cost = 5f, Range = 4f, Radius = .85f;

    /// <summary>起坠时点、正常下降时长、地表下降时的追查时限及碎砂寿命。</summary>
    internal const float FallAt = .14f, FallFor = .38f, FallLimit = .86f, ScatterFor = .34f;

    /// <summary>砂团的水平来路、初始高度、短边半径和前后两端的距离。</summary>
    internal const float Approach = 2.65f, DropHeight = 3.8f, BodyRadius = .23f, BodyLength = .62f;

    /// <summary>走通常减伤的基础土伤，以及脚点允许离地的最大高度。</summary>
    internal const float BaseDamage = 20f, GroundReach = .08f;

    internal static Vector3 ReadLaunch(Vector2 source, bool right, Vector2 aim, AbilityHeightField terrain,
        out Vector3 landing, out Vector2 direction)
    {
        Vector2 approach = (aim - source).normalized;
        if (Mathf.Abs(approach.x) < .47f)
            approach = new Vector2((right ? 1f : -1f) * .54f, approach.y).normalized;

        Vector2 start = aim - approach * Approach;
        start = new Vector2(Mathf.Clamp(start.x, .7f, MapBox.width - .7f),
            Mathf.Clamp(start.y, .7f, MapBox.height - .7f));
        if (Mathf.Abs(aim.x - start.x) < .32f)
            start.x = aim.x + (aim.x < MapBox.width * .5f ? .5f : -.5f) * Approach;
        direction = (aim - start).normalized;
        float height = GroundAt(terrain, aim);
        landing = new Vector3(aim.x, aim.y, height + BodyRadius);
        return new Vector3(start.x, start.y, Mathf.Max(height, GroundAt(terrain, start)) + DropHeight + BodyRadius);
    }

    /// <summary>前段由缓到快，过了原落点后保持末段速度。</summary>
    /// <param name="at">本次施放内的时点。</param>
    internal static float TravelAt(float at)
    {
        float progress = Mathf.Max(0f, (at - FallAt) / FallFor);
        return progress <= 1f ? progress * (.24f + .76f * progress) : 1f + 1.76f * (progress - 1f);
    }
}
