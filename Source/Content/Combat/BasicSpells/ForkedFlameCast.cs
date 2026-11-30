using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>短蓄后同时沿两条斜路送出矮火，每次施放只给同一敌人结算一次火伤。</summary>
/// <param name="order">正式施放提供的倍率、攻击阵营和地块许可。</param>
/// <param name="appearance">本阵位的火脊外观倍率和生长时间。</param>
/// <param name="selected">该阵位选中的敌人。零表示原术按地点瞄准。</param>
/// <param name="aimOffset">以一支火舌对准所选敌人时，身体朝向的偏角。</param>
/// <param name="primary">当前阵位是否承担远景主相。</param>
internal static partial class ForkedFlameCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ForkedFlame", "element_root/fire",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
;

    /// <summary>登记编号、实际灵力、从脚下量起的最远距离和基础火伤。</summary>
    internal const string AbilityId = "basic.forked_flame";
    internal const float Cost = 4f, Range = 3.25f, BaseDamage = 18f;

    /// <summary>两支的偏角与厚度。距离上限包含舌尖的圆端。</summary>
    internal const float HalfAngle = 21f, Radius = .22f, RootReach = .26f;
    internal const float Lift = .29f;

    /// <summary>从起手量起的出焰、回身时点，以及每支停下后的散尽时长。</summary>
    internal const float ReleaseAt = .165f, Fade = .20f;
    internal const float RecoverAt = .48f;

    /// <summary>单支的地图方向、到梢时间及实测伸展长度。</summary>
    /// <param name="axis">以施放朝向为准的斜向。</param>
    /// <param name="reachAt">畅通时完整伸展的世界秒数。</param>
    internal sealed class Branch(Vector2 axis, float reachAt)
    {
        internal readonly Vector2 Axis = axis;
        internal readonly float ReachAt = reachAt;
        internal float PreviewReach, Reach;
        internal float StopAt = float.PositiveInfinity;

        /// <summary>被实际挡面截断时，高处火脊也停在挡点以内。</summary>
        internal bool Clipped;

        /// <summary>该时刻未考虑阻挡时，火舌圆端的中心距离。</summary>
        /// <param name="time">从起手经过的世界秒数。</param>
        internal float TipAt(float time, float reach = Range, float radius = Radius) =>
            Mathf.Lerp(RootReach, reach - radius, Mathf.InverseLerp(ReleaseAt, ReachAt, time));
    }

    /// <summary>一支火的实际触点及事件，目标为零时表示遇挡或到梢。</summary>
    /// <param name="time">触点发生的施放秒数。</param>
    /// <param name="point">带离地高度的真实位置。</param>
    /// <param name="axis">火舌来向。</param>
    /// <param name="target">接触的人物编号。</param>
    /// <param name="phase">该支遇挡或到梢的名称。</param>
    internal readonly struct Meeting(float time, Vector3 point, Vector2 axis, long target, string phase = null)
    {
        internal readonly float Time = time;
        internal readonly Vector3 Point = point;
        internal readonly Vector2 Axis = axis;
        internal readonly long Target = target;
        internal readonly string Phase = phase;
    }

    internal static Branch[] CreateBranches(Vector2 forward)
    {
        Vector2 side = new(-forward.y, forward.x);
        float angle = HalfAngle * Mathf.Deg2Rad;
        Vector2 ahead = forward * Mathf.Cos(angle), spread = side * Mathf.Sin(angle);
        return [new Branch(ahead + spread, .375f), new Branch(ahead - spread, .355f)];
    }

    internal static bool PaintPose(SpriteRenderer renderer, Vector2 forward, bool right, float time)
    {
        if (renderer.sprite == null) return false;
        float tuck = Mathf.SmoothStep(0f, 1f, time / ReleaseAt) *
            (1f - Mathf.SmoothStep(0f, 1f, (time - ReleaseAt) / .07f));
        float push = Mathf.SmoothStep(0f, 1f, (time - ReleaseAt) / .08f) *
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.25f, RecoverAt, time)));
        Vector2 lean = forward * (.20f * push - .13f * tuck);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(lean.x, lean.y, -.07f * tuck),
            renderer.sprite.bounds.size.y * scale * .64f, renderer.transform.position, scale, null, Vector2.zero,
            flipX: right);
        return true;
    }

    internal static Vector3 At(Vector3 foot, Vector2 axis, float reach) =>
        foot + (Vector3)(axis * reach) + Vector3.forward * Lift;

    internal static AbilityCapsule Shape(Vector3 foot, Vector2 axis, float tip, float radius) =>
        new(0, At(foot, axis, RootReach), At(foot, axis, tip), radius, null);

    /// <summary>读实际外缘。窄根已在挡面里面时，整支收住。</summary>
    /// <param name="tip">触及挡面时圆端的中心距离。</param>
    internal static float EdgeAt(float tip, float radius = Radius) => tip > RootReach ? tip + radius : 0f;
}
