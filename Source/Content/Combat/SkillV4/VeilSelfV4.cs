using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static class VeilSelfV4
{
    private const float FootRadius = .46f;

    internal static SpellRecipe Recipe { get; } = new(new VeilShape())
    {
        Origin = SpellOrigins.AtSource,
        Duration = .01f,
        ContactEvents =
        [
            new(SpellEventKind.Expired, SpellOperations.Bind(WorldSpellEffects.TouchCasterAndGround, SpellOperations.AtCaster), SpellRepeat.OncePerPart,
                emits: SpellEventKind.Actor | SpellEventKind.Ground),
        ],
        Effects =
        [
            new(SpellEventKind.Actor, SpellOperations.Bind(HideCaster, SpellOperations.Status("concealed", VeilSelfCast.Duration)), SpellRepeat.OncePerTarget, emits: SpellEventKind.StatusApplied),
        ],
    };

    private static void HideCaster(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        Actor caster = cast.Caster;
        if (!VeilSelfCast.CanStart(caster) || caster.id != context.Result.Target) return;
        context.EmitStatus(VeilSelfCast.ConcealSelf(caster, cast.EffectScale));
    }

    private sealed class VeilShape : SpellShape, IWorldSpellLaunch
    {
        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
                part.MoveOrigin(SpatialActorPose.Foot(world.Caster), part.Step.Forward);
        }

        public override SpellVolume Measure(in SpellFrame frame)
        {
            float reach = FootRadius * WorldSpellEffects.GroundScale(frame.Size);
            return new SpellVolume(frame.Position, new Vector3(reach, reach, FootRadius * frame.Size.z),
                frame.Forward, true);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame).Sink(frame.Position, frame.Position, Vector2.zero, .09f + .15f * frame.Progress);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            if (result.Kind == SpellEventKind.StatusApplied && world.Cast.Local != null)
            {
                var drawing = Art(world, frame);
                var foot = result.Point;
                world.KeepArt(frame.Seed, VeilSelfPresentation.AshTime, age => drawing.Sink(foot, foot, Vector2.zero, age));
                return;
            }
            if (result.Kind == SpellEventKind.StatusApplied)
            {
                float size = Mathf.Max(WorldSpellEffects.GroundScale(frame.Size), frame.Size.z);
                VeilSelfPresentation.Play(world.Cast.VisualRoot, World.world, world.Cast.Caster, null,
                    new SpellAppearance(size, .20f));
            }
            if (result.Kind == SpellEventKind.Expired && frame.Age > .05f)
            {
                VeilSelfDrawing art = Art(world, frame);
                Vector3 point = result.Point;
                const float end = .21f;
                world.KeepArt(frame.Seed, VeilSelfPresentation.AshTime - end,
                    age => art.Sink(point, point, Vector2.zero, end + age));
            }
        }

        private static VeilSelfDrawing Art(WorldSpellBrush world, in SpellFrame frame)
        {
            float body = Mathf.Clamp(world.Cast.BodyHeight, .55f, 2.3f);
            float height = body * frame.Size.z;
            long seed = world.Cast.Id - frame.Seed;
            return world.UseArt(frame.Seed, root => new VeilSelfDrawing(root, seed, height));
        }
    }
}
