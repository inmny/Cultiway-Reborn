using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ReturnMirrorCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class ReturnMirrorV4
{
    internal static SpellRecipe Recipe { get; } = new(new MirrorShape())
    {
        ConstructedBarrier = ActionSimulation.ReturnMirrorCapacity,
        Reflects = true,
        Origin = AtReach,
        Duration = .01f,
        AfterTravel = Lifetime + Tail,
        Contact = new ContactRule(SpellEventKind.Ground | SpellEventKind.Intercepted | SpellEventKind.Reflected |
            SpellEventKind.Interrupted, SpellEventKind.Interrupted),
    };

    private static Vector3 AtReach(in CastAim aim, Vector3 slot) => (Vector2)aim.Source + aim.Forward * Reach;

    /// <summary>沿用真正的反射面，接回反射回执后才起霜。</summary>
    internal static SpellRecipe Frost()
    {
        var recipe = Recipe.Copy(new MirrorShape(true));
        recipe.Effects = [new(SpellEventKind.Reflected, effect =>
        {
            Vector2 p = effect.Result.Point;
            var cast = (WorldSpellCast)effect.World;
            if (cast.Allows(p)) effect.Spawn(GroundAreaV4.FrostBank,new CastAim(p,p,effect.Part.Frame.Forward));
        }, SpellRepeat.OncePerPart) { Continuation = GroundAreaV4.FrostBank }];
        return recipe;
    }

    private sealed class MirrorShape(bool cold = false) : SpellShape, IInkBody, IInkPlane, ISpellShadowArt, IWorldSpellContacts
    {
        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position + Vector3.forward * Middle, Vector3.Scale(new Vector3(HalfWidth, Surface, HalfHeight),
                frame.Size), frame.Forward, false);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f) return SpellEventKind.None;
            int slot = part.Step.Index;
            var state = cast.Motion<MirrorMotion>(slot) ?? cast.StartMotion(slot,
                new MirrorMotion(cast, WorldSpellEffects.GroundScale(next.ContactSize)));
            if (!state.Raised && !state.Raise(next, part.Step.Forward))
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
            state.Deliver(contacts);
            return SpellEventKind.None;
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if(brush is WorldSpellBrush world)Paint(frame,world,null,Pigment.Glass);
        }

        public void Paint(in SpellFrame frame,WorldSpellBrush world,InkPattern surface,in Pigment pigment)
        {
            var state = world.Cast.Motion<MirrorMotion>(frame.Seed);
            float size = state?.Size ?? WorldSpellEffects.GroundScale(frame.ContactSize);
            float age = state == null ? frame.Age : (float)(world.PictureTime - state.Opened);
            float fall = state is { Closed: >= 0 } ? (float)(world.PictureTime - state.Closed) :
                world.Cast.Local != null ? age - Lifetime : -1f;
            float rise = Mathf.SmoothStep(0, 1, age / RiseTime(size));
            float remaining = 1f - Mathf.Clamp01(fall / Tail);
            if (remaining <= 0f) return;
            // 主图构造绕仪镜底座翻立，洞天挡面按本地法体的半轴定位。
            var volume = Measure(frame);
            bool local = world.Cast.Local != null;
            float height = local ? volume.Centre.z : Lift + (Middle - Lift) * size;
            Vector2 centre = (Vector2)frame.Position + Vector2.up * (height * rise * WorldSpellBrush.HeightProjection);
            Vector2 across = frame.Side * (local ? volume.Half.x : HalfWidth * size);
            Vector2 up = Vector2.up * ((local ? volume.Half.z : HalfHeight * size) * WorldSpellBrush.HeightProjection);
            // 正面、背缘和侧壁使用真实法线，侧向不放大拦截面积。
            float depth=local?volume.Half.y:Surface*size;
            Vector2 normal=frame.Forward;
            if(normal.y>0)normal=-normal;
            var pose=new InkPose(centre,across,up*rise,age,remaining,size,world.Seed+frame.Seed,
                normal*(depth*2f),ground:frame.Position.y,section:new(height*rise,up.y*rise/WorldSpellBrush.HeightProjection));
            float range=across.magnitude+up.magnitude+1.4f;
            // 已装配整面的画稿负责正反面和侧缘。只在没有画稿时使用原装镜框。
            if (!world.Paint(surface ?? (cold ? InkPatterns.FrostGlass : InkPatterns.HandMirror),
                    pose, pigment, range)) return;
            if (Config.shadows_active) world.Shade.Shadow(frame.Position, across.magnitude, .16f, remaining * .55f, frame.Side);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world ||
                result.Kind is not (SpellEventKind.Intercepted or SpellEventKind.Reflected)) return;
            var pose = new InkPose(InkPose.Project(result.Point), result.DirectionOr(frame.Forward), default,
                0, 0, frame.DetailScale, world.Seed + frame.Seed);
            world.After(InkPatterns.Pulse, pose, Pigment.Glass, Tail);
            if (result.Kind == SpellEventKind.Reflected)
                world.After(InkPatterns.Sparks, pose, Pigment.Bronze, Tail);
        }
    }

    /// <summary>跟踪已建立的真实截面及订阅，开启、拦截、归还都不依赖可见性。</summary>
    private sealed class MirrorMotion(WorldSpellCast cast, float size) : IWorldSpellSurface
    {
        private readonly List<SpellContact> pending = new();
        private readonly ConstructionWorldScope scope = cast.Order.WorldScope is { } original
            ? new ConstructionWorldScope(original.IsValid, (_, tile) => original.Allows(cast.WorldAbility, tile)) : null;
        internal float Size => size;
        internal double Opened => opened;
        internal double Closed => closed;
        private Vector2 centre, facing;
        private long barrier;
        private double opened, closed = -1d;
        internal bool Raised => barrier != 0;
        public bool IsPresent => Raised && closed < 0d;

        internal bool Raise(in SpellFrame frame, Vector2 axis)
        {
            centre = frame.Position;
            facing = axis;
            if (frame.Position.z > .035f || !FitsFace(centre, facing, scope, cast.WorldAbility, size)) return false;
            var target = new ActiveAbilityTarget(null, centre, attackKingdom: cast.AttackKingdom,
                runtimeData: cast.Order.RuntimeData, worldScope: scope);
            PixelFxPresentation.RegisterReturnMirrorPainter();
            float rise = RiseTime(size);
            if (!ActionSimulation.StartReturnMirror(cast.Caster, target, centre, facing, size, rise,
                    out barrier, out opened, allowMultiple: true)) return false;
            ActionSimulation.ActionConfirmed += Observe;
            ActionSimulation.ReflectionConfirmed += ReflectConstruction;
            WorldSpellCast.FireReflected += ReflectFire;
            pending.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Ground, centre, direction: facing)));
            return true;
        }

        private void Observe(ConstructedActionEvent action)
        {
            if (action.CastId != barrier || action.Fact.Node != 0 || closed >= 0d) return;
            AbilityActionEvent fact = action.Fact;
            if (fact.Kind is AbilityActionEventKind.Completed or AbilityActionEventKind.Interrupted)
                closed = opened + fact.Age;
            else if (fact.Kind == AbilityActionEventKind.Contact && fact.ContactKind == AbilityActionContactKind.Ability)
            {
                Vector3 point = ActionSimulation.ReturnMirrorContactPoint(fact.Point);
                Vector2 side = Vector2.Dot((Vector2)point - centre, facing) < 0f ? -facing : facing;
                pending.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Intercepted, point, amount: 1f, direction: side)));
            }
        }

        private void ReflectConstruction(ConstructedReflection shot)
        {
            if (shot.BarrierNode != 0) return;
            ReflectFire(shot.BarrierCast, ActionSimulation.ReturnMirrorContactPoint(shot.Position),
                shot.OutgoingVelocity, shot.WorldTime, shot.PreviousOwner, shot.Force);
        }

        private void ReflectFire(long id, Vector3 point, Vector3 velocity, double now, long previousOwner, float force)
        {
            if (id != barrier || closed >= 0d) return;
            pending.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Reflected, point, previousOwner, force,
                ((Vector2)velocity).normalized)));
            closed = now;
            ActionSimulation.Cancel(barrier);
        }

        internal void Deliver(List<SpellContact> contacts)
        {
            contacts.AddRange(pending);
            pending.Clear();
        }

        public void Dispose()
        {
            ActionSimulation.ActionConfirmed -= Observe;
            ActionSimulation.ReflectionConfirmed -= ReflectConstruction;
            WorldSpellCast.FireReflected -= ReflectFire;
            if (IsPresent) ActionSimulation.Cancel(barrier);
        }
    }
}
