using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>冰屏的四代配方、落点规则和随挡面移动的画法。</summary>
internal static class IceScreenV4
{
    /// <summary>一段定点冰屏，起冰完成后独立承受来袭，挡击后可以接其他效果。</summary>
    internal static SpellRecipe Recipe { get; } = new(new ScreenShape(InkPatterns.CrystalWall, SpellV4Decorations.Ice))
    {
        Origin = GroundSlot,
        Trajectory = SpellTrajectories.Still,
        Windup = IceScreenCast.Rise,
        Duration = IceScreenCast.Lifetime - IceScreenCast.Rise,
        PublicDecorations = [SpellV4Decorations.Ice],
        Contact = new ContactRule(SpellEventKind.None, SpellEventKind.None, barrier: IceScreenCast.Capacity),
    };

    /// <summary>同样的落点、宽度和挡面规则可换成较短的急障或较久的蓄力障。</summary>
    internal static SpellRecipe Barrier(string material, InkPattern paint, float windup, float duration, float force,
        ScaleChange change)
    {
        var result = Recipe.Copy(new ScreenShape(paint, material));
        result.Gesture = SpellGesture.Wall;
        result.Windup = windup;
        result.Duration = duration;
        result.PublicDecorations = [material];
        result.Contact = new ContactRule(SpellEventKind.None, SpellEventKind.None, barrier:force);
        result.Changes = change;
        return result;
    }

    /// <summary>基础冰屏从点选格的地表升起。</summary>
    /// <param name="aim">整次施放的瞄准资料。</param>
    /// <param name="slot">四代为这一段排出的阵位。</param>
    private static Vector3 GroundSlot(in CastAim aim, Vector3 slot) => new(slot.x, slot.y, 0f);

    /// <summary>从实际朝向和尺寸得到矩形挡面，原画法按相同坐标绘制。</summary>
    private sealed class ScreenShape(InkPattern pattern, string material) : InkScreen(pattern,
        SpellSkin.For(material).Color, IceScreenCast.Tail), IScenePlacement
    {
        /// <summary>直接施放核对距离，所有阵位都检查挡面覆盖的干地和任务许可。</summary>
        /// <param name="cast">本次施放的来源和任务范围。</param>
        /// <param name="step">四代为这一段排出的阵位。</param>
        /// <param name="volume">这一段实际挡面的边界。</param>
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume)
        {
            var scope = cast.Order.WorldScope;
            if (scope?.IsValid() == false) return false;
            if (!step.IsFollowUp && (cast.LocalCaster == null && cast.Caster == null ||
                !IceScreenCast.InRange((Vector2)(step.Aim - cast.Foot)))) return false;
            return IceScreenCast.CanPlaceSurface(volume, scope, cast.WorldAbility, cast);
        }

        /// <summary>挡面从脚点向上延伸。</summary>
        /// <param name="frame">这一段当前的位置和尺寸。</param>
        public override SpellVolume Measure(in SpellFrame frame)
        {
            var half = Vector3.Scale(new Vector3(IceScreenCast.HalfLength, IceScreenCast.HalfDepth,
                IceScreenCast.Height * .5f), frame.Size);
            return new SpellVolume(frame.Position + Vector3.forward * half.z, half, frame.Forward, false);
        }
    }
}
