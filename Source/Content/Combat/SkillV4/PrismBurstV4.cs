using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.PrismBurstCast;
using PrismRay = Cultiway.Content.Combat.BasicSpells.PrismBurstCast.Ray;

namespace Cultiway.Content.Combat.SkillV4;

internal static class PrismBurstV4
{
    private const SpellEventKind Stops = SpellEventKind.Interrupted | SpellEventKind.Expired;
    internal static SpellRecipe Recipe { get; } = new(new PrismShape())
    {
        Windup = BurstAt,
        Duration = .01f,
        AfterTravel = .015f,
        Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Obstacle | Stops, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, new ElementComposition(pos: 1f))],
    };

    private sealed class PrismShape : SpellShape, IScenePlacement, ISceneContacts, IInkBody, ISpellShadowArt
    {
        public bool CanPlace(WorldSpellCast world, in CastStep step, in SpellVolume volume)
        {
            return Lands(world, step.Aim, Remap(world));
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f) return SpellEventKind.None;
            PrismArt art = Art(cast.Visuals, part.Step.Index);
            if (next.Position.z > .035f || !art.Lands(next.Position))
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
            else art.Burst(next.Position, part.Step.Forward, next.Size, contacts);
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(.29f, .29f, .14f), frame.Size), frame.Forward, false);

        private static void Form(WorldSpellBrush world,in SpellFrame frame,float gather)
        {
            var pose=new InkPose(InkPose.Project(frame.Position),frame.Forward,frame.Side,frame.Age,
                gather,frame.DetailScale,world.Seed+frame.Seed,ground:frame.Position.y);
            world.Paint(Brushwork.CutLens,pose,Pigment.Glass,2.7f);
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Form(world,frame,frame.Progress);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Form(world,frame,1);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            if (result.Kind is SpellEventKind.Actor or SpellEventKind.Obstacle)
            {
                var glint=new InkPose(InkPose.Project(result.Point),result.DirectionOr(frame.Forward),frame.Side,
                    0,0,.45f,world.Seed+frame.Seed,ground:result.Point.y);
                world.After(InkPatterns.Sparks,glint,Pigment.Bronze,.23f,1.5f,world.FeedbackAge);
            }
            if (result.Kind==SpellEventKind.Expired)
                world.ContinueArt<PrismArt>(frame.Seed)?.Shine(world,result.Point,frame);
        }

        private static PrismArt Art(WorldSpellBrush world,int index) =>
            world.UseArt(index,_=>new PrismArt(world.Cast));
    }

    private static ActiveAbilityTarget Remap(WorldSpellCast cast)
    {
        var original = cast.Order.WorldScope;
        var scope = original == null ? null :
            new ConstructionWorldScope(original.IsValid, (_, tile) => original.Allows(cast.WorldAbility, tile));
        return new ActiveAbilityTarget(null, cast.Order.Position, worldScope: scope);
    }

    private static bool Lands(WorldSpellCast cast, Vector2 point, in ActiveAbilityTarget order) =>
        cast.Local == null ? CanFormAt(World.world, point, order) : cast.DryFoot(point, true);

    private sealed class PrismArt(WorldSpellCast cast) : IDisposable
    {
        internal readonly ActiveAbilityTarget Order = Remap(cast);
        private readonly PrismRay[] rays = new PrismRay[4];

        internal bool Lands(Vector2 point) => PrismBurstV4.Lands(cast, point, Order);

        private bool Open(Vector2 point) =>
            IsOpen(cast,Mathf.FloorToInt(point.x),Mathf.FloorToInt(point.y),Order);

        // 判定一次并冻结四条受阻后的边。蓄势不读场地，亮结破碎后不再次求交。
        internal void Burst(Vector2 centre,Vector2 axis,Vector3 size,List<SpellContact> contacts)
        {
            float length=Length*size.y/size.x, width=HalfWidth*size.x;
            for (int index=0;index<rays.Length;index++)
            {
                var ray=Trace(cast,Order,centre,axis,length,width);
                rays[index]=ray;
                axis=ray.Side;
                if (ray.Block!=null)
                    contacts.Add(new SpellContact(1f,
                        new SpellEvent(SpellEventKind.Obstacle,ray.Stop,direction:ray.Direction)));
            }
            float radius=new Vector2(length,width).magnitude;
            foreach (var enemy in cast.Opponents(centre,radius))
            {
                Vector2 foot=enemy.Foot;
                if (enemy.Foot.z>RayHeight || !Open(foot)) continue;
                int index=FindRay(rays,foot-centre);
                if (index<0) continue;
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor,enemy.Foot,
                    enemy.Id,direction:rays[index].Direction)));
            }
            contacts.Add(new SpellContact(1f,new SpellEvent(SpellEventKind.Expired,centre,direction:axis)));
        }

        internal void Shine(WorldSpellBrush world,Vector3 centre,in SpellFrame frame)
        {
            float duration=frame.DetailScale>1f?.54f:FadeFor;
            for (int i=0;i<rays.Length;i++)
            {
                var ray=rays[i];
                if (ray.Reach<=.01f) continue;
                var pose=new InkPose(centre,ray.Direction*ray.Reach,ray.Side*ray.HalfWidth,0,0,
                    frame.DetailScale,world.Seed+frame.Seed+i,contents:i);
                world.After(Brushwork.DispersedLight,pose,i%2==0?Pigment.Glass:Pigment.Bronze,
                    duration,ray.Reach+ray.HalfWidth+2,world.FeedbackAge);
            }
        }

        public void Dispose() { }
    }
}
