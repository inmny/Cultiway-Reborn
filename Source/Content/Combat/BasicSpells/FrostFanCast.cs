using System;
using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>原地向前送出一片贴地霜锋，每个触锋的敌人只受一次冰伤。</summary>
/// <param name="order">本次受理的目标、实际倍率和任务许可。</param>
/// <param name="scale">地面扫锋的实际范围倍率。</param>
/// <param name="appearance">晶棱外形的增长倍率与时长。</param>
/// <param name="targets">阵内选用只作用一次时，共同记录已触锋的对象。</param>
internal static class FrostFanCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.frost_fan", "Cultiway.BasicSpell.FrostFan", "skill_modifiers/freeze",
        5f, Range, 0f)
    {
        AimRule = (caster, _) => CanStart(caster),
        AlsoCheckDefaultAim = true,
    };

    /// <summary>正式瞄准距离，也是霜锋中央推进的最远距离，单位为地块。</summary>
    internal const float Range = 4.6f;

    /// <summary>霜锋起始距离、厚度、展开斜率和外翼的后掠斜率。</summary>
    internal const float StartDepth = .48f, FrontWidth = .29f, Spread = .64f, Rake = .32f;

    /// <summary>实际出手、扫锋结束、人物回正和余屑散尽的世界秒数。</summary>
    internal const float ReleaseAt = .18f, FrontUntil = .53f, PoseUntil = .32f, FinishAt = .97f;

    /// <summary>交给正常防御处理的基础冰伤和足下高度上限。</summary>
    internal const float BaseDamage = 20f;
    private const float GroundHeight = .10f;

    /// <summary>按人物当前的世界脚点检查能否在实地起脚。</summary>
    /// <param name="source">准备施放霜棘的人物。</param>
    internal static bool CanStart(Actor source) =>
        source != null && IsLow(source) && IsLand(TileAt(World.world, source.current_position));

    /// <summary>取出这一个时点的实际锋深，供命中和绘制共用。</summary>
    /// <param name="at">施放后的世界秒数。</param>
    internal static float FrontAt(float at) =>
        Mathf.Lerp(StartDepth, Range, Mathf.InverseLerp(ReleaseAt, FrontUntil, at));

    /// <summary>用同一条外缘把指定锋深和左右比例转成地图上的前、横坐标。</summary>
    /// <param name="depth">中央到起脚点的距离。</param>
    /// <param name="lane">从左缘负一到右缘正一的比例。</param>
    internal static Vector2 EdgeAt(float depth, float lane)
    {
        float transverse = depth * (Spread / (1f + Rake * Spread)) * lane;
        return new Vector2(depth - Rake * Mathf.Abs(transverse), transverse);
    }

    /// <summary>将同一帧的人物路径夹进半片霜锋：先夹左右边，再夹同时移动的锋尖和锋尾。</summary>
    /// <param name="first">这段起点的前、横坐标。</param>
    /// <param name="last">这段终点的前、横坐标。</param>
    /// <param name="near">起点时刻的霜锋深度。</param>
    /// <param name="far">终点时刻的霜锋深度。</param>
    /// <param name="wing">当前半翼的横向符号。</param>
    /// <param name="enter">最早进入该半翼的时间比例。</param>
    /// <param name="leave">最晚离开该半翼的时间比例。</param>
    internal static bool Overlap(Vector2 first, Vector2 last, float near, float far, int wing,
        out float enter, out float leave)
    {
        enter = 0f;
        leave = 1f;
        float firstSide = first.y * wing, lastSide = last.y * wing;
        float firstDepth = first.x + Rake * firstSide, lastDepth = last.x + Rake * lastSide;
        return Clip(firstSide, lastSide, ref enter, ref leave) &&
            Clip(Spread * first.x - firstSide, Spread * last.x - lastSide, ref enter, ref leave) &&
            Clip(near - firstDepth, far - lastDepth, ref enter, ref leave) &&
            Clip(firstDepth - near + FrontWidth, lastDepth - far + FrontWidth, ref enter, ref leave);
    }

    /// <summary>仅保留线性边界的内侧，边上的零值也属于边界。</summary>
    /// <param name="first">段首距边界的有符号值。</param>
    /// <param name="last">段尾距边界的有符号值。</param>
    /// <param name="enter">已经求得的最早进入比例。</param>
    /// <param name="leave">已经求得的最晚离开比例。</param>
    private static bool Clip(float first, float last, ref float enter, ref float leave)
    {
        if (first < 0f)
        {
            if (last < 0f) return false;
            enter = Mathf.Max(enter, first / (first - last));
        }
        else if (last < 0f) leave = Mathf.Min(leave, first / (first - last));
        return enter <= leave;
    }

    internal static float FirstAllowed(Vector2 first, Vector2 last, float enter, float leave, Func<Vector2, bool> allowed)
    {
        Vector2 start = Vector2.Lerp(first, last, enter);
        if (allowed(start)) return enter;

        Vector2 end = Vector2.Lerp(first, last, leave);
        float earliest = float.PositiveInfinity;
        for (int row = Mathf.FloorToInt(Mathf.Min(start.y, end.y)); row <= Mathf.FloorToInt(Mathf.Max(start.y, end.y)); row++)
        for (int col = Mathf.FloorToInt(Mathf.Min(start.x, end.x)); col <= Mathf.FloorToInt(Mathf.Max(start.x, end.x)); col++)
        {
            float inside = enter, outside = leave;
            if (!Clip(first.x - col, last.x - col, ref inside, ref outside) ||
                !Clip(col + 1f - first.x, col + 1f - last.x, ref inside, ref outside) ||
                !Clip(first.y - row, last.y - row, ref inside, ref outside) ||
                !Clip(row + 1f - first.y, row + 1f - last.y, ref inside, ref outside)) continue;

            float sample = Mathf.Min(inside + .0001f, outside);
            if (sample < earliest && allowed(Vector2.Lerp(first, last, sample))) earliest = sample;
        }
        return earliest;
    }

    /// <summary>按原版地块坐标读取实际脚下。</summary>
    /// <param name="map">需要查找的世界。</param>
    /// <param name="point">世界平面坐标。</param>
    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>排除水面、岩壁及阻挡地块。</summary>
    /// <param name="tile">要判断的地块。</param>
    internal static bool IsLand(WorldTile tile) =>
        tile?.Type is { ground: true, block: false, wall: false, liquid: false };

    /// <summary>只有贴着地面的人物才会起脚或被霜锋碰到。</summary>
    /// <param name="actor">施术者或可能被扫到的敌人。</param>
    internal static bool IsLow(Actor actor) => actor.position_height <= GroundHeight &&
        !actor.isInAir() && !actor.under_forces && !actor.isAffectedByLiquid();

    internal static bool PaintCaster(SpriteRenderer renderer, Vector2 forward, float time, bool facingRight)
    {
        if (renderer.sprite == null || time >= PoseUntil) return false;
        float load = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0f, ReleaseAt, time));
        float press = Mathf.InverseLerp(ReleaseAt - .055f, ReleaseAt, time) *
            (1f - Mathf.InverseLerp(ReleaseAt + .035f, PoseUntil, time));
        float bodyScale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        Vector3 lean = (Vector3)(forward * (.17f * press - .10f * load)) - Vector3.forward * (.08f * load + .10f * press);
        FormNativeSpriteDeformation.SetAction(renderer, lean, renderer.sprite.bounds.size.y * bodyScale * .65f,
            renderer.transform.position, bodyScale, null, Vector2.zero, flipX: facingRight);
        return true;
    }
}
