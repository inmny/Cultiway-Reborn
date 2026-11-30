using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿出手方向推进一次弧形浪头，以贴地的波前扫过敌人。</summary>
/// <param name="order">正式受理时提供的目标、作用倍率和任务边界。</param>
/// <param name="widthScale">阵位实际横扫宽度的倍率。</param>
/// <param name="appearance">波后水面和离地卷浪的增长。</param>
/// <param name="targets">选择整阵只结算一次时的共用命中记录。</param>
internal static class WaterSurgeCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.water_surge", "Cultiway.BasicSpell.WaterSurge", "element_root/water",
        6f, Range, 0f)
;

    /// <summary>瞄准距离也是浪头中央最远能到达的距离。</summary>
    internal const float Range = 10f;

    /// <summary>实际波前半宽、浪头可接触的纵深及离地高度。</summary>
    internal const float HalfWidth = 1.8f, ContactDepth = .58f, CrestHeight = .46f;

    /// <summary>蓄势、推移和退水的世界秒数。</summary>
    internal const float Windup = .20f, Travel = .64f, Recovery = .30f;

    /// <summary>交给正常防御结算的基础水伤害。</summary>
    internal const float Damage = 18f;

    /// <summary>给绘制和命中提供同一个浪头推移距离。</summary>
    /// <param name="elapsed">自受理以来的世界秒数。</param>
    internal static float FrontAt(float elapsed) => Range * Mathf.InverseLerp(Windup, Windup + Travel, elapsed);

    /// <summary>从波前中央到左右两端的后掠距离。</summary>
    /// <param name="lane">横向位置除以半宽，左右边缘分别为负一和一。</param>
    internal static float FrontInset(float lane) => .56f * lane * lane;

    /// <summary>按原身法画出收手、推浪和回正，供共用施放入口调用。</summary>
    internal static bool PaintGesture(Actor actor, SpriteRenderer renderer, Vector2 direction, float time)
    {
        const float settle = .21f;
        if (renderer.sprite == null || time >= Windup + settle) return false;

        float load = Mathf.Sin(Mathf.InverseLerp(0f, Windup, time) * Mathf.PI);
        float push = Mathf.InverseLerp(Windup - .06f, Windup, time) *
            (1f - Mathf.InverseLerp(Windup + .04f, Windup + settle, time));
        bool right = Mathf.Abs(direction.x) > .01f ? direction.x > 0f : actor.flip;
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .65f;
        FormNativeSpriteDeformation.SetAction(renderer,
            new Vector3((.18f * push - .11f * load) * (right ? 1f : -1f), 0f, -.10f * load),
            shoulder, renderer.transform.position, scale, null, Vector2.zero, flipX: right);
        return true;
    }
}
