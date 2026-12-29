using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Content.Components;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Core.Visuals.ActorActions;
using UnityEngine;

namespace Cultiway.Content.Systems.Render;

internal sealed partial class RealmDisplayRenderSystem
{
    /// <summary>连续入镜的主修由常驻画层演进，旧短效只保留脚印和余势。</summary>
    internal static bool Carries(long owner, string system) =>
        Presence.previous.TryGetValue(owner, out var t) && t.Space == 0 && t.SystemId == system;

    /// <summary>一次真实行功只唤起已在近景的人物。没有画面时不需要补播。</summary>
    internal static bool Exert(Actor actor)
    {
        var worlds = ModClass.I.SubWorldManager;
        if (actor?.data == null || worlds == null || !Presence.previous.TryGetValue(actor.id, out var last)) return false;
        worlds.Locate(actor, out var room, out _);
        if ((room?.InstanceId ?? 0) != last.Space) return false;
        last.Fired = worlds.TimeOf(actor);
        Presence.previous[actor.id] = last;
        return true;
    }

    /// <summary>只保留上帧镜头内的数值。位移取本场脚点，暂停不推进，转场、传送和离镜不接旧尾巴。</summary>
    private sealed class Presence
    {
        internal struct Track
        {
            internal long Space;
            internal int Level;
            /// <summary>由本人最近一次入镜时的境界过渡，只保留上一境的序号。</summary>
            internal int From;
            /// <summary>主线程在原有轨迹上推进，工作线程只取副本。</summary>
            internal InkMotion Motion;
            internal string SystemId, School;
            internal bool Echo;
            internal double Time, Fired;
            internal Vector2 At, Wake;
        }

        private const int Limit = 48;
        internal static Dictionary<long, Track> previous = new();
        private Dictionary<long, Track> next = new();
        private readonly SpellInkBatch batch = new();
        private readonly WorldInkLayer layer = new(0);
        private long space;

        internal void Begin(long focus)
        {
            space = focus;
            next.Clear();
        }

        /// <summary>先读本场整身动作，再将阶段和进度换成收拢、送力和卸力。没有出手就不会获得前冲。</summary>
        private static void Follow(ref Track track, Actor actor, SubWorldCombat.Fighter body, double now, float dt)
        {
            var direction = Vector2.zero;
            var phase = ActorActionPhase.Recover;
            float progress = 1, recoil = 0;
            bool ready = false;
            if (track.Space == 0)
            {
                ready = actor.has_attack_target && actor.attack_target?.isAlive() == true;
                if (ActorActions.TryRead(actor, now, out var action) &&
                    action.Source is ActorActionSource.NativeAttack or ActorActionSource.Ability)
                {
                    (phase, progress) = action.Timing(now);
                    direction = action.Direction;
                }
                if (ActorActions.TrySampleReaction(actor, now, out var reaction))
                    recoil = Mathf.Clamp01(Mathf.Abs(reaction.Rotation) / 16 + Mathf.Abs(reaction.Scale.y - 1) * 4);
            }
            else if (body != null)
            {
                ready = body.Opponent?.Alive == true;
                var clip = ActorActionClips.Get(body.Weapon?.Motion ?? body.Motion);
                (phase, progress) = clip.Timing((float)(now - body.MotionStart), body.MotionDuration);
                direction = body.Weapon?.ActionDirection ?? (ready ? (Vector2)(body.Opponent.Foot - body.Foot)
                    : body.FacingRight ? Vector2.right : Vector2.left);
                recoil = Mathf.Clamp01(1 - (float)(now - body.LastHit) / .25f);
            }
            float gather = phase == ActorActionPhase.Prepare ? Mathf.SmoothStep(.16f, 1, progress) : 0;
            float drive = phase switch
            {
                ActorActionPhase.Act => Mathf.Lerp(1, .68f, progress),
                ActorActionPhase.Contact => 1,
                ActorActionPhase.Recover => .68f * Mathf.SmoothStep(1, 0, progress),
                _ => 0
            };
            track.Motion.Advance(dt, track.Wake, direction.normalized, gather, drive, ready, recoil);
        }

        /// <summary>只跟随当前主形的真实突破。上一境先收回丹田，下一境随后显形，异象消退前回到平稳。</summary>
        private static float Ascend(ref Track track, List<CultivationBreakthroughCue> cues, in RealmMark main,
            Look[] ranks, ref Look look)
        {
            track.Motion.Rise = 0;
            if (track.SystemId != main.SystemId || cues == null)
            {
                track.From = -1;
                return 1;
            }
            foreach (var cue in cues)
            {
                if (cue.SystemId != main.SystemId || cue.Level != main.Level) continue;
                var system = Cultiway.Core.Progression.ProgressionService.GetRegistered(main.SystemId);
                float duration = BreakthroughVisualManager.Instance.GetDuration(system, main.Level);
                float t = Mathf.Clamp01(1 - cue.Remaining / duration);
                if (track.Level < main.Level) track.From = track.Level;
                float gather = Mathf.SmoothStep(0, 1, t / .085f);
                float unfurl = Mathf.SmoothStep(0, 1, (t - .085f) / .16f);
                track.Motion.Rise = unfurl * Mathf.SmoothStep(1, 0, (t - .51f) / .47f);
                if (track.From < 0) return 1;
                if (t < .085f)
                {
                    look = ranks[track.From];
                    return 1 - .74f * gather;
                }
                if (t < .245f) return .18f + .82f * unfurl;
                break;
            }
            track.From = -1;
            return 1;
        }

        internal bool Submit(ActorExtend owner, List<RealmMark> marks, Vector2 at, float height, double now,
            List<CultivationBreakthroughCue> cues, SubWorldCombat.Fighter body)
        {
            if (next.Count >= Limit) return false;
            if (next.Count == 0) layer.Begin(space == 0 ? PixelWorldCast.WorldEffectRoot(World.world) :
                ModClass.I.SubWorldManager.EffectOrigin(space));
            var actor = owner.Base;
            long id = actor.id;
            if (!previous.TryGetValue(id, out var track) || track.Space != space ||
                now < track.Time || now - track.Time > .5 || (at - track.At).sqrMagnitude > 9)
                track = new Track { Space = space, Time = now, At = at, From = -1, Fired = double.NegativeInfinity };
            float dt = (float)(now - track.Time);
            if (dt > 0)
            {
                var lag = Vector2.ClampMagnitude((track.At - at) * (.23f / dt), 1.28f);
                track.Wake = Vector2.Lerp(track.Wake, lag, 1 - Mathf.Exp(-dt * 10));
            }
            track.At = at;
            track.Time = now;
            Look look = Look.Choose(owner, marks, out var main, out track.School, out track.Echo, out var ranks);
            if (look.Body == null) return false;
            if (dt > 0) Follow(ref track, actor, body, now, dt);
            float size = Ascend(ref track, cues, main, ranks, ref look);
            track.Level = main.Level;
            track.SystemId = main.SystemId;
            float age = (float)(now - track.Fired);
            float surge = Mathf.Clamp01(age / 1.16f);
            var motion = track.Motion;
            float power = Mathf.Max(4 * surge * (1 - surge), Mathf.Max(motion.Rise,
                Mathf.Max(motion.Drive, motion.Ready * .39f + .28f * motion.Gather)));
            float scale = Mathf.Clamp(height, .86f, 1.43f) * (.89f + .042f * main.Definition.RealmLevel);
            scale *= size * (1 - .16f * motion.Gather - .14f * motion.Recoil + .09f * motion.Drive);
            var pivot = at - layer.Offset + motion.Reach * .32f + Vector2.up * ((1 - size) * .72f + motion.Rise * .16f);
            var pose = new InkPose(pivot, track.Wake, Vector2.up * height, (float)(now % 4096) + (id % 73) * .23f,
                power, scale, (int)id, actionAge: age <= 2 ? age : -1, flow: motion);
            if (!batch.Add(layer, look.Body, pose, look.Material, 3, false)) return false;
            next[id] = track;
            if (track.Echo) batch.Add(layer, InkPatterns.Wisp, pose, PracticeArt.Summon.Ink, 3, true);
            if (look.Detail != null) batch.Add(layer, look.Detail, pose, look.Material, 3, true);
            return true;
        }

        internal void Publish()
        {
            try { layer.Publish(batch); }
            finally
            {
                batch.Reset();
                (previous, next) = (next, previous);
                next.Clear();
            }
        }

        internal void Clear()
        {
            previous.Clear();
            next.Clear();
            batch.Reset(true);
            layer.Release();
        }
    }
}
