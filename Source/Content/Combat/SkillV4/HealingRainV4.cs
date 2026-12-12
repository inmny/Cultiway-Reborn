using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>润雨用原来的落雨和回血亮点，友方接触与实际恢复分别发出结果。</summary>
internal static class HealingRainV4
{
    internal static SpellRecipe Recipe { get; } = new(new RainShape())
    {
        Windup = HealingRainCast.WindupTime,
        Duration = .01f,
        ContactEvents =
        [
            new(SpellEventKind.Expired, WorldSpellEffects.TouchGroundAtEnd, SpellRepeat.OncePerPart, emits: SpellEventKind.Ground),
            new(SpellEventKind.Ground, CollectRecipients, SpellRepeat.OncePerPart, emits: SpellEventKind.Actor),
        ],
        Effects = [new(SpellEventKind.Actor, context => WorldSpellEffects.Restore(context, HealingRainCast.HealRatio),
            SpellRepeat.OncePerTarget, emits: SpellEventKind.Healed)],
    };

    private static void CollectRecipients(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        Vector3 centre = context.Result.Point;
        float reach = context.Part.Volume.Half.x;
        if (world.Local != null)
        {
            foreach (var unit in world.LocalTargets(centre, reach, friendly: true))
                context.Emit(new SpellEvent(SpellEventKind.Actor, unit.Foot, unit.Id, direction: context.Part.Frame.Forward));
            return;
        }
        Actor caster = world.Caster;
        bool casterIncluded = false;
        CombatTargeting.ForEachActor(caster, centre, reach, CombatTargeting.TargetDisposition.Any, Mark);
        if (!casterIncluded) Mark(caster);

        void Mark(Actor actor)
        {
            if (actor?.data == null || !actor.isAlive() || !world.Allows(actor.current_position) ||
                (actor.current_position - (Vector2)centre).sqrMagnitude > reach * reach ||
                !SkillTargetRelationResolver.IsFriendly(caster, actor, world.AttackKingdom)) return;
            if (actor == caster) casterIncluded = true;
            context.Emit(new SpellEvent(SpellEventKind.Actor, SpatialActorPose.Foot(actor), actor.id,
                direction: context.Part.Frame.Forward));
        }
    }

    private sealed class RainShape : SpellShape
    {
        public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, HealingRainCast.Radius);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, -HealingRainCast.WindupTime * (1f - frame.Progress));

        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, Mathf.Lerp(-.10f, 0f, frame.Progress));

        private static void Paint(in SpellFrame frame, ISpellBrush brush, float age)
        {
            if (brush is not WorldSpellBrush world) return;
            var art = FindRain(world, frame);
            art.Place(frame.Position, frame.Size);
            art.Draw(age);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            if (result.Kind == SpellEventKind.Healed)
            {
                world.FindArt<HealingRainCast.RegularRain>(frame.Seed)?.MarkRecovery(result.Point);
                return;
            }
            if (result.Kind != SpellEventKind.Ground) return;
            var art = FindRain(world, frame);
            art.Place(result.Point, frame.Size);
            world.KeepArt(frame.Seed, HealingRainCast.FinishAfter, art.Draw);
        }

        private static HealingRainCast.RegularRain FindRain(WorldSpellBrush world, in SpellFrame frame)
        {
            int seed = unchecked((int)world.Cast.Id - frame.Seed);
            return world.UseArt(frame.Seed, root => new HealingRainCast.RegularRain(root, seed));
        }
    }
}
