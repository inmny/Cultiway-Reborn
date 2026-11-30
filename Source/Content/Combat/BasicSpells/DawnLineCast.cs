using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿点选方向推出一截低位暖光，只在首次触及受伤友方时恢复生命。</summary>
/// <param name="order">正式入口交付的作用倍率、阵营和地块许可。</param>
/// <param name="appearance">本阵位的巨相大小和长成时间。</param>
/// <param name="assignedReceiver">选人配方指定的伤员，普通点选留空。</param>
internal static partial class DawnLineCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.DawnLine", "element_root/pos",
        Cost, Range, 0f,
ActiveAbilityTargetMode.Point)
    {
        Role = BasicSpellRole.Support,
    };

    /// <summary>基础法术登记编号。</summary>
    internal const string AbilityId = "basic.dawn_line";

    /// <summary>一次受理的灵力、脚下到最远光沿的距离和基础生命恢复量。</summary>
    internal const float Cost = 4f, Range = 4.8f, BaseHeal = 8f;

    /// <summary>光沿离脚点的起步距离、横轴半长、圆角和前进速度。</summary>
    internal const float StartReach = .27f, HalfSpan = .23f, Rim = .12f, Speed = 17f;

    /// <summary>生发前的收身、人物回正、双片展开和空收的世界秒数。</summary>
    internal const float Windup = .12f, Recovery = .16f, HealFade = .32f, EmptyFade = .18f;

    /// <summary>巨相实收后的金片有更长的翻折和消散时间。</summary>
    internal const float CrownFade = .96f;

    /// <summary>取真实脚点上方的低位出光位置。</summary>
    /// <param name="actor">施术者。</param>
    internal static Vector3 LightOrigin(Actor actor) =>
        SpatialActorPose.Foot(actor) + Vector3.forward * Mathf.Clamp(SpatialActorPose.Height(actor) * .32f, .23f, .45f);

    /// <summary>按真实朝向给整身贴图画收身、送光和回正。</summary>
    /// <param name="actor">显示的人物。</param>
    /// <param name="renderer">整身贴图。</param>
    /// <param name="direction">本束光的出手方向。</param>
    /// <param name="gather">蓄光的完成比例。</param>
    /// <param name="flight">生发后经过的世界秒数，蓄光时为负。</param>
    internal static bool PaintBody(Actor actor, SpriteRenderer renderer, Vector2 direction, float gather, float flight)
    {
        if (renderer.sprite == null || flight >= Recovery) return false;
        float lean = flight < 0f ? -.10f * Mathf.SmoothStep(0f, 1f, gather)
            : .21f * (1f - PixelMotion.EaseOut(flight / Recovery));
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .58f;
        bool right = Mathf.Abs(direction.x) > .01f ? direction.x > 0f : actor.flip;
        FormNativeSpriteDeformation.SetAction(renderer, (Vector3)direction * lean,
            shoulder, renderer.transform.position, scale, null, Vector2.zero, flipX: right);
        return true;
    }
}
