using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.HailFallCast;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>把雹粒组的轨迹、地面结算圈和原冰伤分开。</summary>
internal static class HailFallV4
{
    private const float Height = 3.18f, Flight = LandAt - FallAt;

    /// <summary>在每个阵位保留原立体坠速，可用其他路线和命中词条覆盖。</summary>
    internal static SpellRecipe Recipe { get; } = new(new HailShape())
    {
        Origin = SpellOrigins.AboveSlot(Height),
        Gesture = SpellGesture.Falling,
        Trajectory = Fall,
        Windup = FallAt,
        Duration = Flight,
        Contact = new ContactRule(SpellEventKind.Ground, SpellEventKind.Ground),
        ContactEvents =
        [
            new(SpellEventKind.Expired, WorldSpellEffects.TouchGroundAtEnd, SpellRepeat.OncePerPart,
                emits: SpellEventKind.Ground),
            new(SpellEventKind.Ground, context => WorldSpellEffects.ContactGroundCircle(context, .0001f,
                preferSelected: false, accepts: HasGroundedFoot), emits: SpellEventKind.Actor),
        ],
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Ice)],
    };

    /// <summary>原画落速从缓到快，始终以四代提供的起终点为界。</summary>
    private static Vector3 Fall(in CastStep step, float age)
    {
        float progress = Mathf.Clamp01(age / Flight);
        return Vector3.Lerp(step.Origin, step.Aim, progress * progress);
    }

    /// <summary>保持原雹粒地影、冰面翻滚及触地碎屑的画法。</summary>
    private sealed class HailShape : SpellShape, IWorldSpellGroundBurst
    {
        /// <summary>整簇只在实际落地那一拍使用这一圆形作用区。</summary>
        public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, Radius);

        /// <summary>沿用原地面预告。</summary>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed).Draw(frame.Aim, FallAt * frame.Progress, -1f,
                    widthScale: WorldSpellEffects.GroundScale(frame.Size), heightScale: frame.Size.z);
        }

        /// <summary>雹粒的相对间距保留原画，整簇跟随四代实际飞行坐标。</summary>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            float progress = Mathf.Clamp01(frame.Progress);
            float referenceHeight = Height * (1f - progress * progress);
            Art(world, frame.Seed).Draw(frame.Position, FallAt + progress * Flight, -1f,
                frame.Position.z - referenceHeight, WorldSpellEffects.GroundScale(frame.Size), frame.Size.z);
        }

        /// <summary>在实际落点播放原冰片与跳起的碎屑。</summary>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.Ground || brush is not WorldSpellBrush world) return;
            HailFallDrawing art = Art(world, frame.Seed);
            Vector2 point = result.Point;
            float scale = WorldSpellEffects.GroundScale(frame.Size), height = frame.Size.z;
            world.KeepArt(frame.Seed, ScatterFor, age => art.Draw(point, LandAt + age, age,
                widthScale: scale, heightScale: height));
        }

        /// <summary>同一簇共用原雹粒的种子与画层。</summary>
        private static HailFallDrawing Art(WorldSpellBrush world, int part)
        {
            int seed = unchecked((int)world.Cast.Id - part);
            return world.UseArt(part, root => new HailFallDrawing(root, seed, Radius, default));
        }
    }
}
