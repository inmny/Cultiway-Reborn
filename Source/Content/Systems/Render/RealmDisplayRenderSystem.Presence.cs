using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using UnityEngine;
using static Cultiway.Content.Visuals.PixelFx.InkPatterns;
using Form = Cultiway.Content.Visuals.CultivationVisualProfile.Form;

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

    /// <summary>每个组合只选一个主要轮廓。细节复用另一种画法，高负载时先省去。</summary>
    private readonly struct Look(InkPattern body, Pigment material, InkPattern detail)
    {
        internal readonly InkPattern Body = body, Detail = detail;
        internal readonly Pigment Material = material;

        private static readonly Look
            Mist = new(CloudTrain, Pigment.Spirit, Streamers),
            Blood = new(RisingDrops, PracticeArt.Restore.Ink, Streamers),
            Echo = new(Attendants, PracticeArt.Summon.Ink, Drift),
            Sword = new(Scabbard, Pigment.Glass, Streamers),
            Magic = new(StarFrame, new Pigment("#271548","#522281","#9250de","#cf92ff","#fff7ff","#76ffff"), Satellites),
            Knight = new(Mantle, Pigment.Flame, Drift),
            Beast = new(Plumes, new Pigment("#332044","#732046","#dd4032","#ff9040","#fff5bd","#ffeaba"), Drift);

        /// <summary>只认正在运转的佩器、当前已学篇章和生效成果。高一级的普通体系不能盖掉明确的修法特征。</summary>
        internal static Look Choose(ActorExtend owner, List<RealmMark> marks, out int tier)
        {
            RealmMark head = marks[0];
            int xian = -1;
            foreach (var mark in marks)
            {
                if (mark.Definition.RealmLevel > head.Definition.RealmLevel) head = mark;
                if (mark.Profile.Drawing == Form.Xian) xian = mark.Definition.RealmLevel;
            }
            if (xian >= 0)
            {
                tier = xian;
                if (Pledges.Occupied(owner) > 0) return Echo;
                if (GeneralSettings.EnableCultibookSystems && owner.TryGetComponent(out ActorCultibookState state) &&
                    state.MainCultibook is { Pattern: { } plan, Clause: { Use: PracticeUse.Vitality } term } &&
                    (state.Notes?.Current?.Depth(plan, state.MainMastery) ?? 1) >= term.Chapter) return Blood;
                if (CoreFormationEffectResolver.TryGetFormation(owner, out var source))
                    foreach (var atom in source.Snapshot.atoms)
                        if (atom.IsActive(source.Stage) && (atom.atom_id == CoreFormationAtoms.PathSword.id ||
                            atom.atom_id == CoreFormationAtoms.ManifestSwordEmbryo.id)) return Sword;
            }
            tier = head.Definition.RealmLevel;
            return head.Profile.Drawing switch
            {
                Form.Xian => Mist, Form.Magic => Magic, Form.Knight => Knight, Form.Yao => Beast,
                _ => default
            };
        }
    }

    /// <summary>只保留上帧镜头内的数值。位移取本场脚点，暂停不推进，转场、传送和离镜不接旧尾巴。</summary>
    private sealed class Presence
    {
        internal struct Track
        {
            internal long Space;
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
            Look look = Look.Choose(owner, marks, out int tier);
            if (look.Body == null) return false;
            float surge = Mathf.Clamp01((float)(now - track.Fired) / 1.16f);
            float power = breakthrough ? 1 : Mathf.Max(actor.has_attack_target ? .44f : 0, 4 * surge * (1 - surge));
            float scale = Mathf.Clamp(height, .86f, 1.43f) * (.87f + .075f * tier);
            var pose = new InkPose(at - layer.Offset, track.Wake, Vector2.up * height, (float)(now % 4096) + (id % 73) * .23f,
                power, scale, (int)id);
            if (!batch.Add(layer, look.Body, pose, look.Material, 3, false)) return false;
            next[id] = track;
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
