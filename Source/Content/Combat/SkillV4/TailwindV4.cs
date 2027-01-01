using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.TailwindCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class TailwindV4
{
    private const float TouchRadius = .48f;

    internal static SpellRecipe Recipe { get; } = new(new WindShape())
    {
        Origin = SpellOrigins.AtSource,
        Windup = GatherTime,
        Duration = .01f,
        ContactEvents =
        [
            new(SpellEventKind.Expired, context => WorldSpellEffects.TouchClosestFriend(context, TransferReach, CanHasten),
                SpellRepeat.OncePerPart, emits: SpellEventKind.Actor),
        ],
        Effects =
        [
            new(SpellEventKind.Actor, Hasten, SpellRepeat.OncePerTarget,
                emits: SpellEventKind.StatusApplied | SpellEventKind.Arrived) { Meaning = new("Aid","haste",HasteTime) },
        ],
    };

    private static bool CanHasten(Actor actor) => !CombatStatusEffects.HasStatus(actor, StatusEffects.HasteBlessing);

    private static void Hasten(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent touch = context.Result;
        var target = new SpellOperations.Recipient(cast, touch.Target);
        if (!SpellOperations.Affect(context, "haste", HasteTime, actor => CanHasten(actor) ?
            GiveHaste(cast.PresentAuthor, actor, MoveBonus * cast.EffectScale) : default)) return;
        Vector2 origin = target.Foot, last = origin;
        double expires = cast.Now + FollowupWindow;
        context.AwaitResult(confirm =>
        {
            bool done = false;
            cast.Batch.Enroll(Step, () => done || cast.Ended);
            return true;

            void Step()
            {
                if (cast.Ended) return;
                if (!target.Alive || cast.Now > expires || !(target.Person == null ? target.Body.Has("haste", cast.Now) :
                    CombatStatusEffects.HasStatus(target.Person, StatusEffects.HasteBlessing)))
                {
                    done = true;
                    confirm(default);
                    return;
                }
                Vector3 foot = target.Foot;
                Vector2 step = (Vector2)foot - last;
                if (target.Body != null ? foot.z > .01f : target.Person.under_forces || target.Person.isInAir()) origin = foot;
                else if (step.sqrMagnitude > .000001f && Vector2.Distance(foot, origin) >= FollowupStep && cast.Allows(foot))
                {
                    done = true;
                    confirm(new SpellEvent(SpellEventKind.Arrived, foot, target.Id, Vector2.Distance(foot, origin), step.normalized));
                }
                last = foot;
            }
        });
    }

    private sealed class WindShape : SpellShape, ISceneLaunch, IInkBody, IWorldSpellSelfFollow
    {
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
                part.MoveOrigin(cast.Foot, part.Step.Forward);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, frame.Size * TouchRadius, frame.Forward, true);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            DrawAt(frame, brush, frame.Progress * GatherTime);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            DrawAt(frame, brush, GatherTime);

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world ||
                result.Kind is not (SpellEventKind.Expired or SpellEventKind.StatusApplied)) return;
            bool applied = result.Kind == SpellEventKind.StatusApplied;
            var local = applied ? world.Cast.Local?.Find(result.Target) : null;
            Actor receiver = applied && local == null ? world.Cast.ContactPerson(result.Target) : null;
            ActorData identity = receiver?.data;
            Vector3 point = result.Point;
            SpellFrame stopped = frame;
            WindArt art = Art(world, frame.Seed);
            if (applied) art.Start(point);
            float duration = !applied ? EmptyTime : ReleaseTime + .23f + .98f * InkPatterns.Expansion(frame.Size.z);
            world.KeepArt(frame.Seed, duration, age =>
            {
                Actor body = identity != null && receiver.data == identity && receiver.isAlive() ? receiver : null;
                if (applied && body == null && local is not { Alive: true }) return;
                Vector3 foot = body != null ? SpatialActorPose.Foot(body) : local is { Alive: true } ? local.Foot : point;
                art.Draw(stopped, foot, age, age / duration, applied, body?.under_forces == true || foot.z > .01f);
            });
        }

        private static void DrawAt(in SpellFrame frame, ISpellBrush brush, float time)
        {
            if (brush is not WorldSpellBrush world) return;
            Art(world, frame.Seed).Draw(frame, frame.Position, time, 0, false, false);
        }

        private static WindArt Art(WorldSpellBrush world, int index) => world.UseArt(index, _ => new WindArt(world));
    }

    /// <summary>本次受术者的脚步，由所属场地读取。画笔只接收已经确认的位移。</summary>
    private sealed class WindArt(WorldSpellBrush world) : IDisposable
    {
        /// <summary>最近一段同向步伐的时点和距离。</summary>
        private float stepAt = -1f, stepDistance;
        /// <summary>上一拍脚点和当前步向。</summary>
        private Vector2 previous, stepDirection;

        /// <summary>从实际受术处开始，转施不连回施术者。</summary>
        /// <param name="foot">接触时的脚点。</param>
        internal void Start(Vector2 foot) => previous = foot;

        /// <summary>聚风时收小风圈，成功后按步向舒展，空收时只退去原有气流。</summary>
        /// <param name="frame">本次施放的尺寸和种子。</param>
        /// <param name="point">受术位置。</param>
        /// <param name="time">当前阶段时间。</param>
        /// <param name="phase">收势比例。</param>
        /// <param name="applied">是否确认加速。</param>
        /// <param name="forced">是否脱离正常脚步。</param>
        internal void Draw(in SpellFrame frame, Vector3 point, float time, float phase, bool applied, bool forced)
        {
            if (applied) ReadStep(point, forced, time, ref previous, ref stepDirection, ref stepAt, ref stepDistance);
            float step = 1 - Mathf.InverseLerp(.025f, StepMemory, time - stepAt);
            float scale = frame.Size.z;
            float radius = applied ? 1.15f + 2.65f * InkPatterns.Expansion(scale) :
                Mathf.Lerp(1.35f, .85f, time / GatherTime);
            world.Paint(InkPatterns.Slipstream, new(InkPose.Project(point), Vector2.right * radius,
                Vector2.up * (radius * .4f), time, phase, scale, world.Seed + frame.Seed,
                stepDirection * (stepDistance * step)), SpellSkin.For(SpellV4Decorations.Wind).Color, 2);
        }

        public void Dispose() { }
    }
}
