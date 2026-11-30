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

/// <summary>一枚矮火沿点选方向走短段，压过折点后转一次，遇到首个敌身或挡面就收住。</summary>
/// <param name="order">正式点选的攻击归属、伤害倍率和地块许可。</param>
/// <param name="scale">两段射程和火舌实际宽度的倍率。</param>
/// <param name="appearance">火焰在路途上长高的幅度和时间。</param>
internal static partial class FlameElbowCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FlameElbow", "element_root/fire",
        Cost, Range, 0f,
ActiveAbilityTargetMode.Point)
;

    /// <summary>基础法术登记编号。</summary>
    internal const string AbilityId = "basic.flame_elbow";

    /// <summary>消耗灵力、可点选距离，以及经过普通减伤前的一次火伤。</summary>
    internal const float Cost = 4f, Range = 3f, BaseDamage = 18f;

    /// <summary>从身前出焰，矮火圆头在地图上走完两段。</summary>
    internal const float Lead = .24f, Lift = .39f, Radius = .22f, InboundReach = 1.60f, OutboundReach = 1.10f;

    /// <summary>出焰、实际抵达折点、火舌重新展开和自然路尽的时间。</summary>
    internal const float ReleaseAt = .14f, TurnAt = .38f, LeaveAt = .445f, ReachAt = .62f, GrandFall = .54f;

    /// <summary>火舌在第一段收短的起点、人物回正和末端余屑散尽的时间。</summary>
    internal const float PinchAt = .33f, RecoverAt = .54f, Fade = .19f;
    internal static float ScaleRoute(float scale) => scale + 2.5f * Mathf.Pow(Mathf.Max(0f, scale - 1f), 2f);
    internal static float ScaleRadius(float scale) => Radius * (scale + 2f * Mathf.Clamp01(scale - 1f));

    internal static Vector2 TurnDirection(Vector2 inbound, bool right)
    {
        bool facesRight = Mathf.Abs(inbound.x) > .02f ? inbound.x > 0f : right;
        float side = Mathf.Abs(inbound.y) > .02f ? Mathf.Sign((right ? 1f : -1f) * inbound.y) : facesRight ? -1f : 1f;
        return new Vector2(-inbound.y, inbound.x) * side;
    }

    internal static bool PaintCaster(SpriteRenderer renderer, Vector2 inbound, float time, bool facingRight)
    {
        if (renderer.sprite == null) return false;
        float tuck = Mathf.SmoothStep(0f, 1f, time / ReleaseAt) *
            (1f - Mathf.InverseLerp(ReleaseAt, ReleaseAt + .06f, time));
        float push = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ReleaseAt - .025f, ReleaseAt + .055f, time)) *
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.23f, RecoverAt, time)));
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        Vector3 shift = (Vector3)inbound * (.18f * push - .10f * tuck) - Vector3.forward * (.06f * tuck);
        FormNativeSpriteDeformation.SetAction(renderer, shift, renderer.sprite.bounds.size.y * scale * .59f,
            renderer.transform.position, scale, null, Vector2.zero, flipX: facingRight);
        return true;
    }
}
