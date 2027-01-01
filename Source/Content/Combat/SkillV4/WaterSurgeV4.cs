using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.WaterSurgeCast;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>涌潮用四代推进原浪头，触敌和抵达浅水可接独立词条。</summary>
internal static class WaterSurgeV4
{
    /// <summary>基础版从脚边送出十格，沿波前采集真实触点。</summary>
    internal static SpellRecipe Recipe { get; } = new(new WaveShape())
    {
        SurfaceBound = true,
        Origin = AtFeet,
        Trajectory = SpellTrajectories.Advance(Range / Travel),
        Windup = Windup,
        Duration = Travel,
        Contact = new ContactRule(SpellEventKind.Actor, SpellEventKind.None),
        ContactEvents =
        [
            new(SpellEventKind.Expired, TouchWater, SpellRepeat.OncePerPart, emits: SpellEventKind.WaterReached),
        ],
        Effects = [WorldSpellEffects.Damage(Damage, ElementComposition.Static.Water)],
    };

    /// <summary>本来的出手在脚边；多份同时保留阵位间距。</summary>
    private static Vector3 AtFeet(in CastAim aim, Vector3 slot) =>
        (Vector2)(aim.Source + slot - aim.Target);

    /// <summary>只有波前真正抵达未冻结的浅水时才发出接续事件。</summary>
    private static void TouchWater(SpellEffectContext context)
    {
        Vector3 front = context.Result.Point;
        var world = (WorldSpellCast)context.World;
        if (front.z > .04f || !world.Allows(front)) return;
        var cell = Vector2Int.FloorToInt(front);
        var tile = world.Local == null ? World.world.GetTileSimple(cell.x, cell.y) : null;
        if (world.Local is { } scene ? !scene.Wet(cell) || scene.Frozen.Contains(scene.Site(front)) :
            tile.isTemporaryFrozen() || tile.main_type != TileLibrary.shallow_waters && tile.main_type != TileLibrary.pit_shallow_waters) return;
        context.Emit(new SpellEvent(SpellEventKind.WaterReached, front, direction: context.Part.Frame.Forward));
    }

    /// <summary>保留原贴地弧面，按新轨迹的位置、速度和方向扫过。</summary>
    private sealed class WaveShape : SpellShape, IInkRim, IWorldSpellContacts
    {
        public void Trace(WorldSpellCast cast,in SpellFrame frame,bool preparing,InkPath path)
        {
            float front=preparing?0:Range*frame.Progress;
            float spread=preparing?frame.Progress:Mathf.Clamp01(Mathf.Sqrt(front/FrontInset(1)));
            for(int i=-5;i<=5;i++)
            {
                float lane=i*.2f*spread;
                float swept=Mathf.Min(front,FrontInset(lane)*frame.ContactSize.y);
                var offset=frame.Side*(lane*HalfWidth*frame.ContactSize.x)-frame.Forward*swept;
                path.Push(frame.Position+(Vector3)offset);
            }
        }

        /// <summary>给共用装饰和阵位检查提供浪头范围。</summary>
        public override SpellVolume Measure(in SpellFrame frame) => new(
            frame.Position + Vector3.forward * (CrestHeight * frame.Size.z * .5f),
            new Vector3(HalfWidth * frame.Size.x, ContactDepth * frame.Size.y, CrestHeight * frame.Size.z * .5f),
            frame.Forward, false);

        /// <summary>从两帧间扫过的真实波前带取触点。</summary>
        public SpellEventKind CollectContacts(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            SpellFrame previous = part.Frame;
            Vector2 middle = ((Vector2)previous.Position + (Vector2)next.Position) * .5f;
            float reach = HalfWidth * next.Size.x + ContactDepth * next.Size.y +
                Vector2.Distance(previous.Position, next.Position) * .5f;
            var enemies = new CombatTargeting.CastEnemies(world.Caster.id, world.AttackKingdom ?? world.Caster.kingdom,
                part.Step.TargetId);
            foreach (Actor actor in CombatTargeting.EnemiesAround(middle, reach, enemies))
            {
                Vector3 foot = SpatialActorPose.Foot(actor);
                Vector2 offset = (Vector2)(foot - next.Position);
                float lane = Vector2.Dot(offset, next.Side) / (HalfWidth * next.Size.x);
                if (Mathf.Abs(lane) > 1f || !world.Allows(foot)) continue;
                float after = Vector2.Dot(offset, next.Forward) + FrontInset(lane) * next.Size.y;
                float before = after + Vector2.Dot(next.Position - previous.Position, next.Forward);
                if (after > .001f || before < -ContactDepth * next.Size.y) continue;
                float touchAt = before > .001f ? Mathf.InverseLerp(before, after, 0f) : 0f;
                float height = Mathf.Lerp(previous.Position.z, next.Position.z, touchAt);
                if (foot.z < height - .04f || foot.z > height + CrestHeight * next.Size.z) continue;
                contacts.Add(new SpellContact(touchAt, new SpellEvent(SpellEventKind.Actor, foot, actor.id, lane, next.Forward)));
            }
            return SpellEventKind.None;
        }

        /// <summary>用原涌潮的画法从阵位涌出近脚水缘。</summary>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame, 0f, frame.Forward).Prepare(frame.Progress);
        }

        /// <summary>把画稿的波前放到此刻的真实位置。</summary>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame, Range * frame.Progress, frame.Forward).Draw(Windup + Travel * frame.Progress, Range * frame.Progress);
        }

        /// <summary>触敌时在真实脚点画水花，到达终点后保留原来的退水。</summary>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            if (result.Kind == SpellEventKind.Actor)
            {
                Art(world, frame, Range * frame.Progress, result.DirectionOr(frame.Forward))
                    .Splash(result.Point, result.Point.z, result.Amount, Windup + Travel * frame.Progress);
            }
            if (result.Kind == SpellEventKind.Expired)
            {
                WaterSurgeDrawing art = Art(world, frame, Range, frame.Forward);
                world.KeepArt(frame.Seed, Recovery, age => art.Draw(Windup + Travel + age, Range));
            }
        }

        /// <summary>同一阵位复用旧画层和泡沫数据，只更新波前的位置、朝向和体量。</summary>
        private static WaterSurgeDrawing Art(WorldSpellBrush world, in SpellFrame frame, float depth, Vector2 forward)
        {
            int seed = unchecked((int)world.Cast.Id - frame.Seed);
            float width = HalfWidth * frame.Size.x;
            WaterSurgeDrawing art = world.UseArt(frame.Seed, root =>
                new WaterSurgeDrawing(root, Vector2.zero, Vector2.right, Vector2.up, seed, width, default));
            art.Follow(frame.Position, forward, depth, width, frame.Size.z);
            return art;
        }
    }
}
