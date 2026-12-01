using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>霜地按实际落圈采集脚点，每次成功减速沿用原版脚霜跟随。</summary>
internal static class FrostGroundV4
{
    internal static SpellRecipe Recipe { get; } = new(new FrostShape())
    {
        Windup = FrostGroundCast.WarningTime,
        Duration = .01f,
        ContactEvents =
        [
            new(SpellEventKind.Expired, WorldSpellEffects.TouchGroundAtEnd, SpellRepeat.OncePerPart, emits: SpellEventKind.Ground),
            new(SpellEventKind.Ground, GatherFeet, SpellRepeat.OncePerPart, emits: SpellEventKind.Actor),
        ],
        Effects = [new(SpellEventKind.Actor, Slow, SpellRepeat.OncePerTarget, emits: SpellEventKind.StatusApplied)],
    };

    private static void GatherFeet(SpellEffectContext context) =>
        WorldSpellEffects.ContactGroundCircle(context, .0001f, preferSelected: false, accepts: OnGround);

    private static bool OnGround(Actor actor)
    {
        Vector2 point = actor.current_position;
        return FrostGroundCast.IsGrounded(actor, World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)));
    }

    private static void Slow(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent touch = context.Result;
        Actor actor = World.world.units.get(touch.Target);
        if (actor?.data == null || !world.Allows(touch.Point)) return;
        var applied = CombatStatusEffects.ApplyContactStatus(actor, StatusEffects.Slow, FrostGroundCast.SlowTime,
            world.Caster, world.Caster.GetExtend().GetPowerLevel(), ConstructionStatusApplication.Refresh,
            new BaseStats { [strings.S.multiplier_speed] = FrostGroundCast.SpeedChange });
        if (applied.IsNull || applied.Tags.Has<TagRecycle>()) return;
        world.Visuals.FindArt<FrostPicture>(context.Part.Frame.Seed)?.Mark(actor, world.Caster, applied);
        context.Emit(new SpellEvent(SpellEventKind.StatusApplied, touch.Point, touch.Target,
            CombatStatusEffects.GetStatusRemaining(actor, StatusEffects.Slow), touch.Direction));
    }

    private sealed class FrostShape : SpellShape
    {
        public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, FrostGroundCast.Radius);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            FrostPicture picture = Art(world, frame);
            picture.Draw(frame.Position, frame.Size, frame.Progress, -1f);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame).Draw(frame.Position, frame.Size, 1f, -1f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.Ground || brush is not WorldSpellBrush world) return;
            FrostPicture picture = Art(world, frame);
            Vector3 point = result.Point, size = frame.Size;
            world.KeepArt(frame.Seed, FrostGroundCast.SlowTime, age => picture.Draw(point, size, 1f, age));
        }

        private static FrostPicture Art(WorldSpellBrush world, in SpellFrame frame)
        {
            int seed = unchecked((int)world.Cast.Id - frame.Seed);
            return world.UseArt(frame.Seed, root => new FrostPicture(root, seed));
        }
    }

    private sealed class FrostPicture(Transform root, int seed) : IDisposable
    {
        private readonly FrostGroundDrawing drawing = new(root, Vector2.zero, seed, default, FrostGroundCast.Radius, false);
        private readonly List<FrostGroundCast.FrostedTarget> marks = new();

        internal void Mark(Actor actor, Actor caster, Friflo.Engine.ECS.Entity status) =>
            marks.Add(new FrostGroundCast.FrostedTarget(actor.id, caster.id, status, FrostGroundDrawing.CreateFoot(root)));

        internal void Draw(Vector3 point, Vector3 size, float warning, float age)
        {
            drawing.Place(point, size);
            drawing.Draw(warning, age);
            for (int index = marks.Count - 1; index >= 0; index--)
            {
                if (marks[index].Draw(World.world)) continue;
                marks[index].Canvas.Dispose();
                marks.RemoveAt(index);
            }
        }

        public void Dispose()
        {
            foreach (var mark in marks) mark.Canvas.Dispose();
            drawing.Dispose();
        }
    }
}
