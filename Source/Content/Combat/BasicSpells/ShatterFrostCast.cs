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

/// <summary>把掌前的一块冰面压碎，一次扫过身前低处的敌人。</summary>
/// <param name="order">正式受理给出的倍率、瞄准对象和世界许可。</param>
/// <param name="spread">横向铺开的倍率，宽锋牺牲纵向行程。</param>
/// <param name="appearance">巨相放大和展开节奏。</param>
internal static class ShatterFrostCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ShatterFrost", "skill_modifiers/freeze",
        Cost, Range, 0f)
    {
        AimRule = (caster, _) => CanStart(caster),
        AlsoCheckDefaultAim = true,
    };

    /// <summary>基础法术登记编号、灵力费用及瞄准距离。</summary>
    internal const string AbilityId = "basic.shatter_frost";
    internal const float Cost = 5f, Range = 2.30f;

    /// <summary>冰面成形、开裂、压碎和碎面走完的世界秒数，行进从实际压碎时点起算。</summary>
    internal const float FormAt = .12f, CrackAt = .19f, BreakAt = .25f, FrontFor = .14f;

    /// <summary>压碎后归还站姿及结束绘制的世界秒数。</summary>
    internal const float RecoverAfter = .19f, FinishAfter = .42f;

    /// <summary>冰伤基础值及起手时允许的最高脚点。</summary>
    internal const float BaseDamage = 18f;
    private const float StandHeight = .10f;

    /// <summary>碎面前后深度、后掠和两侧张开幅度，位置以起脚点为准。</summary>
    private const float FirstDepth = .84f, LastDepth = 2.28f, Thickness = .38f,
        Rake = .23f, SideBase = .22f, SideSlope = .40f;

    /// <summary>起手需要站在原版实地上，沿用实际离地、受力和涉水状态。</summary>
    /// <param name="actor">准备起手的人物。</param>
    internal static bool CanStart(Actor actor) =>
        actor != null && actor.position_height <= StandHeight && !actor.isInAir() && !actor.under_forces &&
        !actor.isAffectedByLiquid() && IsLand(TileAt(World.world, actor.current_position));

    /// <summary>同一片碎面的前沿深度，画面与碰撞共用。</summary>
    /// <param name="progress">实际压碎到锋面收断之间的比例。</param>
    private static float Depth(float progress) => Mathf.Lerp(FirstDepth, LastDepth, progress);

    /// <summary>碎面上边沿的离地高度，碎冰向前下压时逐渐降低。</summary>
    /// <param name="progress">碎面的行进比例。</param>
    internal static float Top(float progress) => Mathf.Lerp(.23f, .09f, progress);

    /// <summary>定位碎面里的一点。横向两翼后掠，前后边带有实际厚度。</summary>
    /// <param name="progress">碎面的行进比例。</param>
    /// <param name="lane">从左侧负一到右侧正一。</param>
    /// <param name="row">从后沿零到前沿一。</param>
    internal static Vector2 FacePoint(float progress, float lane, float row)
    {
        float tip = Depth(progress), back = tip - Thickness;
        float frontSide = lane * (SideBase + SideSlope * tip) / (1f + SideSlope * Rake);
        return new Vector2(Mathf.Lerp(back, tip - Rake * Mathf.Abs(frontSide), row),
            Mathf.Lerp(lane * (SideBase + SideSlope * back), frontSide, row));
    }

    /// <summary>夹出脚点同时位于碎面前后、左右和高度之内的时间段。</summary>
    /// <param name="first">帧间起点的局部脚点。</param><param name="last">帧间终点的局部脚点。</param>
    /// <param name="from">起点时碎面的推进比例。</param><param name="until">终点时碎面的推进比例。</param>
    /// <param name="enter">首次进入的帧间比例。</param><param name="leave">最后离开的帧间比例。</param>
    internal static bool Overlap(Vector3 first, Vector3 last, float from, float until, out float enter, out float leave)
    {
        enter = 0f;
        leave = 1f;
        float near = Depth(from), far = Depth(until);
        if (!Clip(first.x - near + Thickness, last.x - far + Thickness, ref enter, ref leave) ||
            !Clip(Top(from) - first.z, Top(until) - last.z, ref enter, ref leave)) return false;

        for (int wing = -1; wing <= 1; wing += 2)
        {
            float firstSide = wing * first.y, lastSide = wing * last.y;
            if (!Clip(SideBase + SideSlope * first.x - firstSide, SideBase + SideSlope * last.x - lastSide,
                    ref enter, ref leave) ||
                !Clip(near - first.x - Rake * firstSide, far - last.x - Rake * lastSide,
                    ref enter, ref leave)) return false;
        }
        return true;
    }

    /// <summary>只保留移动线段在边界内侧的时间。</summary>
    /// <param name="first">段首在该边界内的距离。</param><param name="last">段末在该边界内的距离。</param>
    /// <param name="enter">已保留的起始比例。</param><param name="leave">已保留的末尾比例。</param>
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

    internal static bool FindGround(Vector3 first, Vector3 last, ref float enter, float leave,
        Func<Vector2, bool> allows, out Vector3 point)
    {
        enter = FrostFanCast.FirstAllowed(first, last, enter, leave, allows);
        point = Vector3.Lerp(first, last, enter);
        return !float.IsPositiveInfinity(enter);
    }

    /// <summary>从原版地图读取实际坐标下的地块。</summary>
    /// <param name="map">本次所在世界。</param><param name="point">地图平面位置。</param>
    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>要求脚下为可接触的实地。</summary>
    /// <param name="tile">实际脚下的地块。</param>
    internal static bool IsLand(WorldTile tile) =>
        tile?.Type is { ground: true, liquid: false, block: false, wall: false } && tile.top_type?.wall != true;

    internal static bool PaintCaster(SpriteRenderer renderer, Vector2 forward, float time, float brokenAt, bool facingRight)
    {
        if (renderer.sprite == null) return false;
        float windup = Mathf.InverseLerp(0f, BreakAt, time);
        float load = brokenAt < 0f ? Mathf.Sin(windup * Mathf.PI * .7f) : 0f;
        float press = brokenAt < 0f ? Mathf.InverseLerp(.83f, 1f, windup) * .70f :
            1f - Mathf.SmoothStep(0f, 1f, (time - brokenAt) / RecoverAfter);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        Vector3 lean = (Vector3)(forward * (.19f * press - .11f * load)) -
            Vector3.forward * (.05f * load + .13f * press);
        FormNativeSpriteDeformation.SetAction(renderer, lean, renderer.sprite.bounds.size.y * scale * .65f,
            renderer.transform.position, scale, null, Vector2.zero, flipX: facingRight);
        return true;
    }
}
