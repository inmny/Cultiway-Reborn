using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using UnityEngine;

namespace Cultiway.Content.Systems.Render;

internal sealed partial class RealmDisplayRenderSystem
{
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

        internal bool Submit(ActorExtend owner, List<RealmMark> marks, Vector2 at, float height, double now, bool breakthrough)
        {
            if (next.Count >= Limit) return false;
            if (next.Count == 0) layer.Begin(space == 0 ? PixelWorldCast.WorldEffectRoot(World.world) :
                ModClass.I.SubWorldManager.EffectOrigin(space));
            var actor = owner.Base;
            long id = actor.id;
            if (!previous.TryGetValue(id, out var track) || track.Space != space ||
                now < track.Time || now - track.Time > .5 || (at - track.At).sqrMagnitude > 9)
                track = new Track { Space = space, Time = now, At = at, Fired = double.NegativeInfinity };
            float dt = (float)(now - track.Time);
            if (dt > 0)
            {
                var lag = Vector2.ClampMagnitude((track.At - at) * (.23f / dt), 1.28f);
                track.Wake = Vector2.Lerp(track.Wake, lag, 1 - Mathf.Exp(-dt * 10));
            }
            track.At = at;
            track.Time = now;
            Look look = Look.Choose(owner, marks, out var main, out track.School, out track.Echo);
            track.Level = main.Level;
            track.SystemId = main.SystemId;
            if (look.Body == null) return false;
            float age = (float)(now - track.Fired);
            float surge = Mathf.Clamp01(age / 1.16f);
            float power = breakthrough ? 1 : Mathf.Max(actor.has_attack_target ? .44f : 0, 4 * surge * (1 - surge));
            float scale = Mathf.Clamp(height, .86f, 1.43f) * (.89f + .042f * main.Definition.RealmLevel);
            var pose = new InkPose(at - layer.Offset, track.Wake, Vector2.up * height, (float)(now % 4096) + (id % 73) * .23f,
                power, scale, (int)id, actionAge: age <= 2 ? age : -1);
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
