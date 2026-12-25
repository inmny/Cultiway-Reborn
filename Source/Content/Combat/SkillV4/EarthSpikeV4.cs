using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.EarthSpikeCast;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>把岩突的裂地预警、实际破土与土伤分开。</summary>
internal static class EarthSpikeV4
{
    /// <summary>基础岩突就在预警点起岩；改用轨迹时只在实际到达的地面起岩。</summary>
    internal static SpellRecipe Recipe { get; } = new(new SpikeShape())
    {
        Windup = WarningTime,
        Duration = .01f,
        ContactEvents =
        [
            new(SpellEventKind.Expired, WorldSpellEffects.TouchGroundAtEnd, SpellRepeat.OncePerPart,
                emits: SpellEventKind.Ground),
            new(SpellEventKind.Ground, context => WorldSpellEffects.ContactGroundCircle(context, float.PositiveInfinity),
                emits: SpellEventKind.Actor),
        ],
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Earth)],
    };

    /// <summary>随当前位置绘制原岩突，预警、破土和松裂使用原来的画稿。</summary>
    private sealed class SpikeShape : SpellShape, IIndependentShape, IWorldSpellGroundBurst
    {
        /// <summary>用原作用半径提供圆形触地区。</summary>
        public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, Radius);

        /// <summary>以起手位置及当前进度画原岩纹。</summary>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame).Draw(frame.Progress * WarningTime, -1f);
        }

        /// <summary>起岩前让岩纹沿已选轨迹移动。</summary>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame).Draw(WarningTime, -1f);
        }

        /// <summary>在实际破土地留下原岩层和碎屑。</summary>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.Ground || brush is not WorldSpellBrush world) return;
            var landed = new SpellFrame(result.Point, frame.Forward, frame.Size, frame.Age, frame.Progress, frame.Seed);
            EarthSpikeDrawing art = Art(world, landed);
            world.KeepArt(frame.Seed, SettleAfter, age => art.Draw(WarningTime + age, age));
        }

        /// <summary>保持本份碎屑种子与图层，只更新位置及尺寸。</summary>
        private static EarthSpikeDrawing Art(WorldSpellBrush world, in SpellFrame frame)
        {
            int seed = unchecked((int)world.Cast.Id - frame.Seed);
            EarthSpikeDrawing art = world.UseArt(frame.Seed, root =>
                new EarthSpikeDrawing(root, Vector2.zero, false, seed, Radius, default));
            art.Place(frame.Position, frame.Forward.x < 0f, WorldSpellEffects.GroundScale(frame.Size), frame.Size.z);
            return art;
        }
    }
}
