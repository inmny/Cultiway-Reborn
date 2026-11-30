using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>送出一枚木萤，只在碰到点选的人物时提交一次木伤。</summary>
/// <param name="order">正式受理的目标、倍率和任务边界。</param>
/// <param name="appearance">木萤的叶冠大小与生长时间。</param>
internal static class WoodWispCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WoodWisp", "element_root/wood",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
;

    /// <summary>正式接入使用的法术编号。</summary>
    internal const string AbilityId = "basic.wood_wisp";

    /// <summary>灵力消耗和从出手脚点量起的射程。</summary>
    internal const float Cost = 5f, Range = 6f;

    /// <summary>聚光时间、曲线采样间隔和收尾时间，单位为世界秒。</summary>
    internal const float ReleaseAt = .12f, FinishAfter = .26f;

    /// <summary>木萤接触半径、最多修正的距离和每秒修正速度。</summary>
    internal const float BodyRadius = .24f, CorrectionRange = 1.35f, CorrectionSpeed = 8f;

    /// <summary>交给正常抗性和护盾处理的基础木伤。</summary>
    internal const float BaseDamage = 18f;

    internal static Vector3 HandAt(Actor actor, Vector2 heading) => SpatialActorPose.Foot(actor) + (Vector3)(heading * .22f) +
        Vector3.forward * Mathf.Clamp(SpatialActorPose.Height(actor) * .56f, .25f, 1.15f);

    internal static float FirstBlock(MapBox map, Vector3 from, Vector3 to, float radius,
        ConstructionWorldScope scope, string ability, out Vector3 point)
    {
        int left = Mathf.CeilToInt(Mathf.Min(from.x, to.x) - radius) - 1;
        int right = Mathf.FloorToInt(Mathf.Max(from.x, to.x) + radius);
        int bottom = Mathf.CeilToInt(Mathf.Min(from.y, to.y) - radius) - 1;
        int top = Mathf.FloorToInt(Mathf.Max(from.y, to.y) + radius);
        Vector3 flatFrom = (Vector2)from, flatTo = (Vector2)to;
        var first = new AbilityCapsule(0, flatFrom, flatFrom, radius, null);
        var last = new AbilityCapsule(0, flatTo, flatTo, radius, null);
        float nearest = float.PositiveInfinity;
        point = default;
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (tile != null && scope?.Allows(ability, tile) != false &&
                !tile.Type.block && !tile.Type.wall && tile.top_type?.wall != true) continue;

            Vector3 centre = new(column + .5f, row + .5f, 0f);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, .5f));
            if (!AbilityPairSweep.Find(first, last, cell, cell, out float fraction, out _, out _) || fraction >= nearest)
                continue;
            Vector3 head = Vector3.Lerp(from, to, fraction);
            Vector3 surface = new(Mathf.Clamp(head.x, column, column + 1f), Mathf.Clamp(head.y, row, row + 1f), head.z);
            Vector2 away = head - surface;
            if (fraction == 0f && away.sqrMagnitude >= (radius - .00001f) * (radius - .00001f) &&
                Vector2.Dot(away, flatTo - flatFrom) >= 0f) continue;
            nearest = fraction;
            point = surface;
        }
        return nearest;
    }
}
