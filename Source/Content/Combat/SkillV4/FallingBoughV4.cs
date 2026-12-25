using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FallingBoughCast;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>坠枝沿四代路线翻落，触地和木伤分别选用。</summary>
internal static class FallingBoughV4
{
    /// <summary>默认沿原来的斜落曲线，允许换成直落、抛弧或其他路线。</summary>
    internal static SpellRecipe Recipe { get; } = new(new BoughShape())
    {
        Origin = BehindSlot,
        Gesture = SpellGesture.Falling,
        Trajectory = Fall,
        Windup = FallAt,
        Duration = LandAt - FallAt,
        Contact = new ContactRule(SpellEventKind.Ground, SpellEventKind.Ground),
        ContactEvents =
        [
            new(SpellEventKind.Expired, WorldSpellEffects.TouchGroundAtEnd, SpellRepeat.OncePerPart,
                emits: SpellEventKind.Ground),
            new(SpellEventKind.Ground,
                context => WorldSpellEffects.ContactGroundCircle(context, GroundReach, skipSwimming: true, preferSelected: false),
                emits: SpellEventKind.Actor),
        ],
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Wood)],
    };

    /// <summary>保留原画稿用到的斜侧朝向。</summary>
    private static Vector2 Angle(Vector2 direction) => new Vector2(direction.x < 0f ? -1f : 1f, -.46f).normalized;

    /// <summary>从每个独立的落点往后上方放置枝条。</summary>
    private static Vector3 BehindSlot(in CastAim aim, Vector3 slot) =>
        slot - (Vector3)(Angle(aim.Forward) * StartDistance) + Vector3.forward * StartHeight;

    /// <summary>水平与垂直分别加速，沿用原来的落木动势。</summary>
    private static Vector3 Fall(in CastStep step, float age)
    {
        float progress = Mathf.Clamp01(age / (LandAt - FallAt));
        float travel = progress * (.42f + .58f * progress);
        Vector3 point = Vector3.Lerp(step.Origin, step.Aim, travel);
        point.z = Mathf.Lerp(step.Origin.z, step.Aim.z, progress * progress);
        return point;
    }

    /// <summary>只负责原落木形状以及对应各阶段的原像素画稿。</summary>
    private sealed class BoughShape : SpellShape, IIndependentShape, ISpellShadowArt
    {
        /// <summary>枝条着地时实际扫到的圆形区域。</summary>
        public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, Radius);

        /// <summary>蓄势在实际阵位画出原短影。</summary>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame).DrawRoute(frame.Aim, frame.Position, frame.Progress * FallAt, -1f, frame.Size);
        }

        /// <summary>折枝的翻转和暗亮木面跟着四代给出的轨迹。</summary>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame).DrawRoute(frame.Aim, frame.Position, FallAt + frame.Age, frame.Progress, frame.Size);
        }

        /// <summary>实际触地后保留原断木和散屑。</summary>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.Ground || brush is not WorldSpellBrush world) return;
            FallingBoughDrawing art = Art(world, frame);
            Vector2 point = result.Point;
            Vector3 size = frame.Size;
            world.KeepArt(frame.Seed, art.SettleAfter, age => art.DrawLand(point, age, size));
        }

        /// <summary>预告、飞行和断枝共用同一份原画稿。</summary>
        private static FallingBoughDrawing Art(WorldSpellBrush world, in SpellFrame frame)
        {
            int seed = unchecked((int)world.Cast.Id - frame.Seed);
            Vector2 angle = Angle(frame.Forward);
            return world.UseArt(frame.Seed, root => new FallingBoughDrawing(root, Vector2.zero, angle, seed, 1f, null));
        }
    }
}
