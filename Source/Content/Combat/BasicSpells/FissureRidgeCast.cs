using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿脚下的一条窄缝逐段翻土，在土脊抬起的当拍结算一次伤害。</summary>
/// <param name="order">施放的目标、威力和地块许可。</param>
/// <param name="scale">真实行程和土带宽度的倍率。</param>
/// <param name="look">巨相的高度与成形时间。</param>
/// <param name="targets">要求整阵对同一人物只结算一次时的名单。</param>
internal static class FissureRidgeCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FissureRidge", "element_root/earth",
        Cost, Range, 0f)
;

    /// <summary>正式能力编号。</summary>
    internal const string AbilityId = "basic.fissure_ridge";
    /// <summary>灵力消耗、从脚点量起的行程，以及土脊半宽。</summary>
    internal const float Cost = 6f, Range = 4f, HalfWidth = .43f;
    /// <summary>每段从自己的抬起时点算起的回落和消失时间，以及挡点土尘的寿命。</summary>
    internal const float FallAfter = .12f, RidgeLife = .28f, DustLife = .17f;

    /// <summary>完整路程的分段数。</summary>
    internal const int SectionCount = 3;
    /// <summary>出脚、第一段抬起以及后续两段的间隔，单位为世界秒。</summary>
    internal const float SendAt = .06f, FirstLead = .16f, Beat = .17f;
    /// <summary>留开施术者的脚点，且只把足够长的地缝抬成实土。</summary>
    internal const float FootGap = .16f, MinimumRidge = .32f;
    /// <summary>走普通减伤和护盾的单次土伤。</summary>
    internal const float BaseDamage = 20f;

    /// <summary>本帧真正抬起的一段，长度从施术者最初站位量起。</summary>
    /// <param name="from">段起点距离。</param>
    /// <param name="to">段终点距离。</param>
    /// <param name="raisedAt">该段实际抬起的施放时间。</param>
    internal readonly struct Ridge(float from, float to, float raisedAt)
    {
        /// <summary>段的真实起止距离。</summary>
        internal readonly float From = from, To = to;
        /// <summary>该段实际抬起的施放时间。</summary>
        internal readonly float RaisedAt = raisedAt;
    }

    /// <summary>只接触脚点仍贴着地面的敌人。</summary>
    /// <param name="actor">准备选中或结算的人物。</param>
    internal static bool Grounded(Actor actor) =>
        !actor.isInAir() && !actor.isFlying() && actor.position_height <= .0001f;

    internal static bool FirstBlock(MapBox map, ConstructionWorldScope scope, Vector2 origin, Vector2 forward,
        float halfWidth, float distance, out float limit, out Vector2 contact)
    {
        Vector2 end = origin + forward * distance;
        Vector2 across = new(-forward.y, forward.x);
        Vector2 width = across * halfWidth;
        var first = new AbilityCapsule(0, origin - width, origin + width, 0f, null);
        var last = new AbilityCapsule(0, end - width, end + width, 0f, null);
        float padX = Mathf.Abs(width.x), padY = Mathf.Abs(width.y);
        int left = Mathf.CeilToInt(Mathf.Min(origin.x, end.x) - padX) - 1;
        int right = Mathf.FloorToInt(Mathf.Max(origin.x, end.x) + padX);
        int bottom = Mathf.CeilToInt(Mathf.Min(origin.y, end.y) - padY) - 1;
        int top = Mathf.FloorToInt(Mathf.Max(origin.y, end.y) + padY);
        float halfProjection = (Mathf.Abs(forward.x) + Mathf.Abs(forward.y)) * .5f;
        float closest = float.PositiveInfinity;
        contact = end;
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            if (OpenTile(map.GetTile(column, row), scope)) continue;
            Vector2 centre = new(column + .5f, row + .5f);
            if (Vector2.Dot(centre - origin, forward) + halfProjection <= 0f) continue;
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, .5f));
            if (!AbilityPairSweep.Find(first, last, cell, cell, out float fraction, out Vector3 point, out _) ||
                fraction >= closest) continue;

            closest = fraction;
            Vector2 head = origin + forward * (distance * fraction);
            Vector2 face = new(Mathf.Clamp(head.x, column, column + 1f), Mathf.Clamp(head.y, row, row + 1f));
            Vector2 offset = face - head;
            contact = Mathf.Abs(Vector2.Dot(offset, forward)) <= .0001f &&
                Mathf.Abs(Vector2.Dot(offset, across)) <= halfWidth
                ? face : new Vector2(Mathf.Clamp(point.x, column, column + 1f), Mathf.Clamp(point.y, row, row + 1f));
        }
        limit = closest <= 1f ? Mathf.Clamp(Vector2.Dot(contact - origin, forward), 0f, distance) : distance;
        return closest <= 1f;
    }

    /// <summary>选人和推进共用同样的地面与许可规则。</summary>
    /// <param name="tile">实际脚下或即将通过的地块。</param>
    /// <param name="scope">本次施放的地块许可。</param>
    internal static bool OpenTile(WorldTile tile, ConstructionWorldScope scope) =>
        tile?.Type is { ground: true, block: false, wall: false, mountains: false, liquid: false, lava: false } &&
        tile.top_type is not ({ wall: true } or { block: true }) && scope?.Allows(AbilityId, tile) != false;
}
