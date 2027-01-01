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
    /// <summary>一次真实行功只唤起已在近景的人物。没有画面时不需要补播。</summary>
    internal static bool Exert(Actor actor, Vector2 direction = default, bool invoke = false)
    {
        var worlds = ModClass.I.SubWorldManager;
        if (actor?.data == null || worlds == null || !Presence.previous.TryGetValue(actor.id, out var last)) return false;
        worlds.Locate(actor, out var room, out _);
        if ((room?.InstanceId ?? 0) != last.Space) return false;
        last.Fired = worlds.TimeOf(actor);
        last.Direction = direction.normalized;
        last.Invoke = invoke;
        Presence.previous[actor.id] = last;
        return true;
    }

    /// <summary>主形可以接手动作的持物画法。留在画面轨迹里的只有相对位置和当前进度。</summary>
    internal readonly struct Bearing(InkPattern form, in InkPose sample)
    {
        internal readonly InkPattern Form = form;
        private readonly Vector2 hand = sample.X, steel = sample.Y, direction = sample.Section;
        private readonly float phase = sample.Phase, age = sample.ActionAge;
        private readonly bool behind = sample.Behind;

        private readonly int parts = sample.Contents;
        private readonly InkMotion swing = sample.Flow;
        private readonly InkToken token = sample.Token;

        /// <summary>战魂继承本人的出锋、收臂和换手，只用常驻身形自己的站位与让位方向。</summary>
        internal InkPose Place(in InkPose owner)
        {
            var move = Form == null ? owner.Flow : swing;
            move.Clearance = owner.Flow.Clearance;
            move.Carries = owner.Flow.Carries;
            return new(owner.At, hand, steel, owner.Time, phase, owner.Scale, owner.Seed, behind: behind,
                actionAge: age, flow: move, ground: owner.Ground, working: 1, section: direction, contents: parts, token: token);
        }
    }

    /// <summary>只在同一个场地把武器交给可持物的主形。未入镜、演武和其他主修照旧使用自己的画布。</summary>
    internal static bool Equip(Actor actor, SubWorldCombat scene, InkPattern form, in InkPose sample)
    {
        if (actor?.data == null || !Presence.previous.TryGetValue(actor.id, out var last) || !last.Motion.Carries) return false;
        var worlds = ModClass.I.SubWorldManager;
        worlds.Locate(actor, out var room, out _);
        if ((room?.InstanceId ?? 0) != last.Space || room?.Combat?.Scene != scene) return false;
        last.Weapon = new Bearing(form, sample);
        Presence.previous[actor.id] = last;
        return true;
    }

    /// <summary>显化自身的大形体占用当前施术者的主形位置。离镜、换界和停拍均不借别人的身形。</summary>
    internal static void YieldSilhouette(Actor actor, SubWorldCombat scene, float amount)
    {
        if (actor?.data == null || !Presence.previous.TryGetValue(actor.id, out var track)) return;
        ModClass.I.SubWorldManager.Locate(actor, out var space, out _);
        if ((space?.InstanceId??0)!=track.Space || space?.Combat?.Scene!=scene) return;
        track.Request = Mathf.Max(track.Request, Mathf.Clamp01(amount));
        Presence.previous[actor.id]=track;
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
            internal Bearing Weapon;
            /// <summary>本拍让出的轮廓比例与消退进度。</summary>
            internal float Request, Retreat;
            internal double Time, Fired;
            internal Vector2 At, Wake;
            /// <summary>最后一次确实出手的朝向。</summary>
            internal Vector2 Direction;
            /// <summary>只认已经交付的掌权动作，切换场地时一并丢弃。</summary>
            internal bool Invoke;
            /// <summary>大形与持物动作共用肩线避让，只有持物者可以接管当前兵刃。</summary>
            internal bool Broad;
            /// <summary>上一拍的持有阶段，用于进阶和易主时收放。</summary>
            internal Visuals.SealStage Seal;
        }

        internal const int Limit = 48;
        internal static Dictionary<long, Track> previous = new();
        private Dictionary<long, Track> next = new();
        private readonly SpellInkBatch batch = new();
        private readonly WorldInkLayer layer = new(0);
        private long space;
        /// <summary>洞天不继承主图的时代光照。</summary>
        private bool night;

        internal void Begin(long focus)
        {
            space = focus;
            night = focus == 0 && World.world.era_manager.isNight();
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
            // 已交战的两人合身时，把胸前让给兵器和对手。只读本场真正的交战对象，不扫描周围人口。
            if (ready)
            {
                Vector2 offset = track.Space == 0 ? actor.attack_target.current_position - actor.current_position :
                    (Vector2)(body.Opponent.Foot - body.Foot);
                float close = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(4.23f, 1.39f, offset.magnitude));
                float need = close * (.46f + .18f * Mathf.Max(recoil, drive));
                track.Request = Mathf.Max(track.Request, need);
            }
            track.Motion.Advance(dt, track.Wake, direction.normalized, gather, drive, ready, recoil);
        }

        /// <summary>只跟随当前主形的真实突破。上一境先收回丹田，下一境随后显形，异象消退前回到平稳。</summary>
        private static float Ascend(ref Track track, List<CultivationBreakthroughCue> cues, in RealmMark main,
            Look[] ranks, ref Look look)
        {
            track.Motion.Rise = 0;
            if (ranks == null || track.SystemId != main.SystemId || cues == null)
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

        /// <summary>只比上一画面同场可见的大形与持物者。按最近的脚点分开肩线，交错时缓进缓出。</summary>
        private static Vector2 MakeRoom(in Track track, long id, float dt)
        {
            float best = 25f;
            long other = long.MaxValue;
            float side = 0f;
            foreach (var pair in previous)
            {
                var near = pair.Value;
                if (pair.Key == id || !near.Broad || near.Space != track.Space) continue;
                var gap = near.At - track.At;
                float score = gap.sqrMagnitude;
                if (score > best || score == best && pair.Key >= other) continue;
                best = score;
                other = pair.Key;
                // 同列或完全重叠时仍取互补的两侧，不随遍历顺序翻转。
                side = Mathf.Abs(gap.x) > .32f ? Mathf.Sign(gap.x) : id < other ? 1 : -1;
            }
            float crowd = Mathf.SmoothStep(0, 1, (5f - Mathf.Sqrt(best)) / 3.5f);
            return Vector2.Lerp(track.Motion.Clearance, new Vector2(side * crowd, crowd), 1 - Mathf.Exp(-dt * 16f));
        }

        internal bool Submit(ActorExtend owner, List<RealmMark> marks, Vector2 at, float height, double now,
            List<CultivationBreakthroughCue> cues, SubWorldCombat.Fighter body, float detailScale, float rise, out string shown)
        {
            shown = null;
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
            if (main.Aspect.Style != null)
            {
                if (track.SystemId == main.SystemId && (track.Level < main.Level || track.Seal < main.Aspect.State.Seal))
                {
                    track.Fired = now;
                    track.Direction = default;
                    track.Invoke = false;
                }
                track.Seal = main.Aspect.State.Seal;
            }
            track.Level = main.Level;
            track.SystemId = main.SystemId;
            float age = (float)(now - track.Fired);
            track.Invoke &= age < 1.16f;
            float surge = Mathf.Clamp01(age / 1.16f);
            var motion = track.Motion;
            float power = Mathf.Max(4 * surge * (1 - surge), Mathf.Max(motion.Rise,
                Mathf.Max(motion.Drive, motion.Ready * .39f + .28f * motion.Gather)));
            float scale = Mathf.Clamp(height, .86f, 1.43f) * Look.RealmScale(main);
            scale *= detailScale * size * (1 - .16f * motion.Gather - .14f * motion.Recoil + .09f * motion.Drive);
            track.Retreat = Mathf.MoveTowards(track.Retreat, track.Request, dt * (track.Request>track.Retreat ? 9 : 4.5f));
            scale *= 1 - .79f * track.Retreat;
            track.Request = 0;
            var pivot = at - layer.Offset + motion.Reach * .32f + Vector2.up * ((1 - size) * .72f + motion.Rise * .16f);
            track.Motion.Carries = look.Idle != null;
            track.Broad = track.Motion.Carries || main.Aspect.State.Step >= 5;
            if (track.Broad)
            {
                track.Motion.Clearance = MakeRoom(track, id, dt);
                pivot.x -= track.Motion.Clearance.x * 1.06f;
                scale *= 1 - (track.Motion.Carries ? .16f : .31f) * track.Motion.Clearance.y;
            }
            else track.Motion.Clearance = default;
            var pose = new InkPose(pivot, track.Wake, Vector2.up * height, (float)(now % 4096) + (id % 73) * .23f,
                power, scale, (int)id, actionAge: age <= 2 ? age : -1, flow: track.Motion, ground: at.y - layer.Offset.y - rise,
                working: ResultArt.Working(space, id), night: night, aspect: main.Aspect.State, invoked: track.Invoke,
                stroke: age <= 1.16f ? track.Direction : default);
            if (!look.Submit(batch, layer, pose, track.Echo, Look.Aside(owner, marks), out shown, track.Weapon)) return false;
            track.Weapon = default;
            next[id] = track;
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
