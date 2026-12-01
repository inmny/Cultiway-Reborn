using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Visuals;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SparkMineCast;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>鸣珠从原起手方式聚电，按实际终点放电，伤害可由词条替换。</summary>
internal static class SparkMineV4
{
    /// <summary>基础版原地聚电，改轨迹时聚好后可继续移动到实际放电处。</summary>
    internal static SpellRecipe Recipe { get; } = new(new MineShape())
    {
        Windup = ChargeFor,
        Duration = .01f,
        ContactEvents =
        [
            new(SpellEventKind.Expired, WorldSpellEffects.TouchGroundAtEnd, SpellRepeat.OncePerPart,
                emits: SpellEventKind.Ground),
            new(SpellEventKind.Ground,
                context => WorldSpellEffects.ContactGroundCircle(context, GroundReach, preferSelected: false),
                emits: SpellEventKind.Actor),
        ],
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Lightning)],
    };

    /// <summary>原地圈与悬珠跟随编排，只有实际触地时播放放电和余光。</summary>
    private sealed class MineShape : SpellShape
    {
        /// <summary>实际触及敌人的是贴地电圈。</summary>
        public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, Radius);

        /// <summary>使用原鸣珠的聚电进度和阴影。</summary>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed).Draw(frame.Position, ChargeFor * frame.Progress, -1f,
                    WorldSpellEffects.GroundScale(frame.Size), frame.Size.z);
        }

        /// <summary>若更换路线，充好的珠体跟着当前位置飞行。</summary>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed).Draw(frame.Position, ChargeFor, -1f,
                    WorldSpellEffects.GroundScale(frame.Size), frame.Size.z);
        }

        /// <summary>在确认放电位置留下原电纹与声响。</summary>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.Ground || brush is not WorldSpellBrush world) return;
            SparkMineDrawing art = Art(world, frame.Seed);
            Vector3 point = result.Point;
            float width = WorldSpellEffects.GroundScale(frame.Size), height = frame.Size.z;
            SpatialCombatFeedback.Sound(CombatContactFeedback.Lightning, point);
            world.KeepArt(frame.Seed, FadeFor, age => art.Draw(point, ChargeFor + age, age, width, height));
        }

        /// <summary>保留本粒鸣珠的原画布及稳定种子。</summary>
        private static SparkMineDrawing Art(WorldSpellBrush world, int part)
        {
            int seed = unchecked((int)world.Cast.Id - part);
            return world.UseArt(part, root => new SparkMineDrawing(root, seed, Radius, default));
        }
    }
}
