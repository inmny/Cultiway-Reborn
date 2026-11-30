using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>抛出的砂扇完全张开时，对无遮挡的敌人各结算一次土伤。</summary>
/// <param name="order">正式受理的目标、伤害倍率和任务范围。</param>
/// <param name="spread">砂扇的张角倍率，越向两侧铺开，落点越靠近脚下。</param>
/// <param name="appearance">砂浪离地卷起的高度和增长时间。</param>
internal static class SandSprayCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SandSpray", "element_root/earth",
        Cost, Range, 0f)
;

    /// <summary>技能栏登记、任务许可和录制共用的编号。</summary>
    internal const string AbilityId = "basic.sand_spray";

    /// <summary>由基础法术入口支付的灵力与接受的瞄准距离。</summary>
    internal const float Cost = 5f, Range = 4f;

    /// <summary>作用扇面从脚前开始，左右各张开三十六度。</summary>
    internal const float InnerRange = .45f, HalfAngle = 36f;

    /// <summary>交给抗性、减伤和护盾处理的基础土伤。</summary>
    internal const float BaseDamage = 14f;

    /// <summary>砂扇从出手到到达的世界秒数，主体和粗砂共用。</summary>
    internal const float Travel = .18f, CrestTravel = .36f;

    /// <summary>蓄势、命中后回正和收完余砂的世界秒数。</summary>
    internal const float Windup = .11f, RecoverAfter = .09f, FinishAfter = .31f;

    internal static void ReadWalls(MapBox map, Vector2 origin, float reach, ConstructionWorldScope scope,
        List<Vector2Int> walls)
    {
        float scan = reach + .5f;
        walls.Clear();
        for (int row = Mathf.CeilToInt(origin.y - scan) - 1; row <= Mathf.FloorToInt(origin.y + scan); row++)
        for (int column = Mathf.CeilToInt(origin.x - scan) - 1; column <= Mathf.FloorToInt(origin.x + scan); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (tile?.Type is { block: false, wall: false } && tile.top_type?.wall != true &&
                scope?.Allows(AbilityId, tile) != false) continue;
            walls.Add(new Vector2Int(column, row));
        }
    }

    internal static float FirstObstruction(Vector2 origin, Vector2 point, IReadOnlyList<Vector2Int> walls)
    {
        Vector2 delta = point - origin;
        float first = float.PositiveInfinity;
        foreach (Vector2Int wall in walls)
        {
            float enter = 0f, leave = 1f;
            if (!ClipAxis(origin.x, delta.x, wall.x, ref enter, ref leave) ||
                !ClipAxis(origin.y, delta.y, wall.y, ref enter, ref leave) || leave <= 0f) continue;
            first = Mathf.Min(first, enter);
            if (first == 0f) break;
        }
        return first;
    }

    /// <summary>把线段经过格子一轴的起止比例并入当前交集。</summary>
    /// <param name="start">射线起点在这一轴的位置。</param>
    /// <param name="delta">终点相对起点的偏移。</param>
    /// <param name="cell">格子在这一轴的较小边。</param>
    /// <param name="enter">当前最晚的进入比例。</param>
    /// <param name="leave">当前最早的离开比例。</param>
    private static bool ClipAxis(float start, float delta, int cell, ref float enter, ref float leave)
    {
        if (delta == 0f) return start >= cell && start <= cell + 1f;
        float near = (cell - start) / delta, far = (cell + 1f - start) / delta;
        enter = Mathf.Max(enter, Mathf.Min(near, far));
        leave = Mathf.Min(leave, Mathf.Max(near, far));
        return enter <= leave;
    }

    internal static bool PaintPose(Actor actor, SpriteRenderer renderer, Vector2 forward, float elapsed, float sinceRelease,
        float travel, bool? face = null)
    {
        if (renderer.sprite == null) return false;
        float load = sinceRelease < 0f ? Mathf.Sin(Mathf.PI * .5f * Mathf.Clamp01(elapsed / Windup)) : 0f;
        float push = sinceRelease < 0f ? 0f : 1f - Mathf.InverseLerp(.035f, travel + RecoverAfter, sinceRelease);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        Vector3 lean = (Vector3)(forward * (.17f * push - .10f * load)) - Vector3.forward * (.08f * load + .05f * push);
        bool right = face ?? (Mathf.Abs(forward.x) > .01f ? forward.x > 0f : actor.flip);
        FormNativeSpriteDeformation.SetAction(renderer, lean, renderer.sprite.bounds.size.y * scale * .65f,
            renderer.transform.position, scale, null, Vector2.zero, flipX: right);
        return true;
    }
}
