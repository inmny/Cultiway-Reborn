using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在掌前聚火，向脚下推出一道短扇，完全展开时结算一次火伤。</summary>
/// <param name="order">受理时的倍率、目标和地图许可。</param>
/// <param name="reachScale">扇面实际能铺开的距离倍率。</param>
/// <param name="appearance">离地火褶的高度和生长时长。</param>
/// <param name="targets">各扇需要避开已结算敌人时使用的共用记录。</param>
/// <param name="selected">寻敌配方交给本扇的瞄准对象编号。</param>
internal static class FanEmberCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FanEmber", "element_root/fire",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
;

    /// <summary>供基础法术登记的编号、灵力消耗和最大瞄准距离。</summary>
    internal const string AbilityId = "basic.fan_ember";
    internal const float Cost = 4f, Range = 3.65f;

    /// <summary>聚火、展开和收屑的世界秒数，以及基础火伤。</summary>
    internal const float Windup = .16f, Unfold = .22f, Cool = .29f, BaseDamage = 14f;

    internal static bool PaintPose(Actor actor, SpriteRenderer renderer, Vector2 forward, float elapsed, float opened)
    {
        if (renderer.sprite == null) return false;
        float gather = Mathf.SmoothStep(0f, 1f, elapsed / Windup);
        float send = Mathf.Sin(Mathf.PI * opened);
        Vector2 lean = forward * (.22f * send - .10f * gather * (1f - send));
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(lean.x, lean.y, -.065f * (gather + send)),
            renderer.sprite.bounds.size.y * scale * .65f, renderer.transform.position, scale, null, Vector2.zero,
            flipX: Mathf.Abs(forward.x) > .01f ? forward.x > 0f : actor.flip);
        return true;
    }
}
