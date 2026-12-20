using System.Collections.Generic;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class SpellSourceRuntime
{
    /// <summary>一组出口共享前招身份和候选范围，施法进度只在本次编排里保存。</summary>
    private sealed class Binding(int capacity, string permission)
    {
        internal readonly List<BindingMark> Marks = new();
        internal readonly int Capacity = capacity;
        internal readonly string Permission = permission;
        internal int Parent = -1;
        internal SpellEventKind On;
        internal float Checked = -1f, Searched = -1f, MaterialChecked = -1f;
        internal bool FollowFoot;
        internal bool Environment;
        internal System.Action StopWatching;
    }

    /// <summary>每道印只认实际持有人及原状态层。失去宿主后不重新按同名状态查找。</summary>
    private sealed class BindingMark
    {
        internal Vector3 Point;
        internal float Opened, Pulse = -1f;
        internal string Material;
        internal bool Valid = true;
        internal Actor Actor;
        internal Core.SubWorlds.Runtime.SubWorldCombat.Fighter LocalHost;
        internal Core.SubWorlds.Runtime.SubWorldCombat.LocalStatus LocalStatus;
        internal long Identity;
        internal Building Building;
        internal Entity Status, Item;
        internal Status Native;
        internal System.Func<long, bool> Attached;
        internal bool Linked, Periodic;
        internal long Consumed;
        internal int LastBeat = -1;
        internal long Confirmed;
        internal bool Terminal;
        internal float DetachedAt = -1f;
        internal SpellFieldIndex.Site? Site;
        internal WorldTile Tile;
    }

    /// <summary>先取真实接续的目标，再处理主动点选。借势必须在排程时找到可用源。</summary>
    private bool Bind(Group group, int count, string permission, SpellEffectContext? trigger)
    {
        SpellSource source = group.Source;
        var binding = group.Binding = new Binding(source.Expanded ? Min(count, 8) : 1, permission);
        if (source.Kind == SpellSourceKind.Borrow)
        {
            binding.Environment = true;
            FindSites(group, group.Begins);
        }
        else if (world.Local != null)
        {
            binding.FollowFoot = true;
            if (trigger is { } cause)
            {
                binding.Parent = cause.Part.Step.Index - cause.Part.Step.FormationIndex;
                binding.On = cause.Result.Kind;
            }
            var hit = trigger?.Result ?? new SpellEvent(SpellEventKind.Actor, group.Aim.Target, group.Aim.TargetId);
            Attach(group, hit, group.Begins);
        }
        else if (trigger is { } effect)
        {
            binding.Parent = effect.Part.Step.Index - effect.Part.Step.FormationIndex;
            binding.On = effect.Result.Kind;
            binding.FollowFoot = true;
            if (effect.Result.Kind == SpellEventKind.StatusApplied && effect.Result.Subject == SpellSubject.Actor)
                Attach(group, effect.Result, group.Begins, effect.Part.HoldsStatus);
            else if (!world.OriginArtifact.IsNull && effect.Part.Depth == 0)
                binding.Marks.Add(new BindingMark { Item = world.OriginArtifact, Opened = group.Begins });
            else if (effect.Result.Subject is SpellSubject.Actor or SpellSubject.Object && effect.Result.Target != 0)
                Attach(group, effect.Result, group.Begins, effect.Part.HoldsStatus);
            else
            {
                binding.Environment = true;
                FindSites(group, group.Begins);
            }
        }
        else
        {
            var target = world.Order.Object;
            if (target != null)
            {
                binding.FollowFoot = true;
                Attach(group, new SpellEvent(SpellEventKind.Actor, group.Aim.Target, target.getID(),
                    subject: target.isActor() ? SpellSubject.Actor : SpellSubject.Object), group.Begins);
            }
            else
            {
                // 空地点选优先寄在该处的活动法域，否则施术者自身是发射位置。
                FindSites(group, group.Begins);
                binding.Environment = binding.Marks.Count > 0;
                if (!binding.Environment) Attach(group, new SpellEvent(SpellEventKind.Actor, group.Aim.Source, world.Caster.id), group.Begins);
            }
        }
        foreach (var mark in binding.Marks)
            if (Refresh(group, mark))
            {
                if (!world.Previewing && (world.Local == null || world.Local.Runtime != null &&
                    group.Source.Timing is ImprintTiming.Expired or ImprintTiming.Purged)) Listen(group);
                return true;
            }
        return false;
    }

    /// <summary>同一前招的后续实效只补充可用宿主，不能再造一套份数。</summary>
    internal void Observe(SpellInstance parent, in SpellEvent result, float now)
    {
        if (result.Subject != SpellSubject.Actor || result.Target == 0) return;
        foreach (Group group in groups)
        {
            if (group.End >= 0f || !group.Source.Expanded || group.Source.Kind != SpellSourceKind.Imprint ||
                group.Binding is not { Environment: false } binding || binding.Parent < 0 ||
                binding.Parent != parent.Step.Index - parent.Step.FormationIndex || binding.On != result.Kind ||
                binding.Marks.Count >= binding.Capacity || !binding.Marks[0].Item.IsNull) continue;
            Attach(group, result, now, parent.HoldsStatus);
        }
    }

    /// <summary>按回执定位真实宿主，原版没有可追踪状态实例时不冒充同名模组状态。</summary>
    private void Attach(Group group, in SpellEvent result, float now, System.Func<long, bool> attached = null)
    {
        Binding binding = group.Binding;
        if (world.Local != null)
        {
            long id = result.Subject is SpellSubject.Actor or SpellSubject.Object ? result.Target : group.Aim.TargetId;
            var host = id == 0 ? world.LocalCaster : world.Local.Find(id);
            if (host is not { Alive: true }) return;
            var shared = result.Kind == SpellEventKind.StatusApplied ? result.Status.Instance : default;
            if (!shared.IsNull && !StatusService.HeldBy(shared, host.Person)) return;
            var attachedStatus = shared.IsNull ? host.Status(result.Status.Id) : null;
            if (result.Kind == SpellEventKind.StatusApplied && shared.IsNull && attachedStatus == null) return;
            foreach (var existing in binding.Marks)
                if (existing.LocalHost == host && existing.LocalStatus == attachedStatus && existing.Status == shared) return;
            var entry = new BindingMark
            {
                LocalHost = host, Identity = host.Id, Opened = now, LocalStatus = attachedStatus,
                Status = shared, Linked = !shared.IsNull,
                Periodic = group.Source.Timing == ImprintTiming.Default && (attachedStatus?.Damage > 0 ||
                    !shared.IsNull && shared.TryGetComponent(out StatusTickState periodic) && periodic.Value > 0f)
            };
            entry.Consumed = LocalSerial(entry, group.Source.Timing);
            binding.Marks.Add(entry);
            return;
        }
        if (result.Subject == SpellSubject.Object)
        {
            var building = World.world.buildings.get(result.Target);
            if (building != null && building.isAlive())
                binding.Marks.Add(new BindingMark { Building = building, Identity = result.Target, Opened = now });
            return;
        }
        Actor actor = World.world.units.get(result.Target);
        if (actor?.data == null || !actor.isAlive()) return;
        Entity status = result.Kind == SpellEventKind.StatusApplied ? result.Status.Instance : default;
        Status native = null;
        if (result.Kind == SpellEventKind.StatusApplied)
        {
            if (!status.IsNull)
            {
                if (!StatusService.HeldBy(status, actor)) return;
            }
            else if (attached != null)
            {
                if (!attached(result.Target)) return;
            }
            else if (result.Status.Id == null || !actor.getStatusesDict().TryGetValue(result.Status.Id, out native) ||
                     native.is_finished || native.sim_object != actor) return;
        }
        foreach (BindingMark mark in binding.Marks)
            if (mark.Identity == result.Target && mark.Status == status) return;
        var added = new BindingMark
        {
            Actor = actor, Identity = result.Target, Status = status, Native = native, Attached = attached, Opened = now, Linked = !status.IsNull,
            Periodic = group.Source.Timing == ImprintTiming.Default && !status.IsNull &&
                status.TryGetComponent(out StatusTickState tick) && tick.Value > 0f,
            Consumed = group.Source.Timing == ImprintTiming.Default ? StatusService.PulseSerial(status) : 0L,
        };
        if (Refresh(group, added)) binding.Marks.Add(added);
    }

    /// <summary>按时间推进一次宿主采样。状态实际扣血或恢复后才放行一个节拍，齐发共用该回执。</summary>
    internal bool Continue(SpellInstance part, float local, float now, out bool wait)
    {
        wait = false;
        if (!outlets.TryGetValue(part.Step.Index, out Outlet port) || port.Owner.End >= 0f) return false;
        Group g = port.Owner;
        if (g.Binding is not { } b) return true;
        if (b.Checked != now)
        {
            b.Checked = now;
            bool checkCells = now - b.MaterialChecked >= .10f;
            if (checkCells) b.MaterialChecked = now;
            foreach (var mark in b.Marks)
                if (mark.Valid && (checkCells || !b.Environment)) mark.Valid = Refresh(g, mark);
        }
        if (local < part.PreparationAt) return true;
        if (b.Environment && local >= part.Step.Start)
        {
            var slot = port.Mark ?? b.Marks[port.Slot % b.Marks.Count];
            if (slot.Valid) slot.Valid = Refresh(g, slot);
        }
        if (g.Source.Adaptive && b.Environment && b.Searched != port.Beat.Due)
        {
            b.Searched = port.Beat.Due;
            FindSites(g, now);
        }
        if (port.Mark == null) port.Mark = b.Marks[port.Slot % b.Marks.Count];
        if (!port.Mark.Valid && g.Source.Adaptive)
            foreach (var other in b.Marks)
                if (other.Valid) { port.Mark = other; break; }
        if (!port.Mark.Valid || b.Environment && local >= part.Step.Start && !Refresh(g, port.Mark)) return false;
        var selected = port.Mark;
        bool reactive = g.Source.Timing is ImprintTiming.Hurt or ImprintTiming.Absorbed or ImprintTiming.Expired or ImprintTiming.Purged;
        if ((selected.Periodic || reactive) && local >= part.Step.Start && selected.LastBeat != port.Beat.Ports[0].Index)
        {
            long serial = selected.LocalHost != null ? LocalSerial(selected, g.Source.Timing) : selected.Periodic ? StatusService.PulseSerial(selected.Status) : selected.Confirmed;
            if (selected.Terminal && selected.Consumed != 0) return false;
            if (serial <= selected.Consumed)
            {
                // 不让无限时长或一直空跳的状态永久占住一轮接续。
                if (now - part.Step.Start > 12f) return false;
                wait = true;
                return true;
            }
            selected.Consumed = serial;
            selected.LastBeat = port.Beat.Ports[0].Index;
        }
        return true;
    }

    /// <summary>每拍重读人物脚点、所属关系和法域有效格。空地、残影和同名新状态不接管旧出口。</summary>
    private bool Refresh(Group group, BindingMark mark)
    {
        if (mark.LocalHost is { } host)
        {
            if (!host.Alive || mark.Linked && !mark.Terminal && !StatusService.HeldBy(mark.Status, host.Person)) return false;
            if (mark.LocalStatus is { } state && (state.Removed || world.Local.Time >= state.Until))
            {
                var ending = state.Removed ? ImprintTiming.Purged : ImprintTiming.Expired;
                if (group.Source.Timing != ending) return false;
                mark.Terminal = true;
            }
            mark.Point = host.Foot + Vector3.forward * 1.78f;
        }
        else if (mark.Actor != null)
        {
            var actor = mark.Actor;
            if (actor.data?.id != mark.Identity || !actor.isAlive()) return false;
            if (mark.Terminal) return world.Allows(mark.Point, group.Binding.Permission);
            if (mark.Attached != null && !mark.Attached(mark.Identity)) return false;
            if (mark.Linked && !StatusService.HeldBy(mark.Status, actor))
            {
                // 自然到期的持有关系在下一次回收时才正式解除，等候确切原因，不能猜测。
                if (group.Source.Timing != ImprintTiming.Expired) return false;
                if (mark.DetachedAt < 0f) mark.DetachedAt = group.Binding.Checked;
                return group.Binding.Checked - mark.DetachedAt <= .25f;
            }
            if (mark.Native is { } native && (native.is_finished || native.sim_object != actor || native.asset == null ||
                !actor.getStatusesDict().TryGetValue(native.asset.id, out var held) || held != native)) return false;
            mark.Point = SpatialActorPose.Foot(actor) + Vector3.forward * (Max(.9f, SpatialActorPose.Height(actor)) + .78f);
        }
        else if (mark.Building != null)
        {
            if (!mark.Building.isAlive() || mark.Building.getID() != mark.Identity) return false;
            mark.Point = (Vector3)mark.Building.current_position + Vector3.forward * 1.7f;
        }
        else if (!mark.Item.IsNull)
        {
            if (!mark.Item.IsAvailable() || !world.Caster.GetExtend().E.TryGetRelation<EquippedArtifactRelation, Entity>(mark.Item, out var link) ||
                link.state is not (ArtifactControlState.Operating or ArtifactControlState.Overloaded)) return false;
            if (ArtifactBodyDrawing.Find(mark.Item) is { Closing: false } body)
            {
                if (!body.TrySampleOutlet(World.world.getCurWorldTime(), out mark.Point, WorldSpellBrush.HeightProjection)) return false;
            }
            else if (!ArtifactManifestationTools.TryResolveSpatialBodyAnchor(mark.Item, ArtifactBodyAnchorRef.ForwardTip, out mark.Point))
                return false;
        }
        else if (mark.Site is { } site)
        {
            if (!site.Active) return false;
        }
        else if (world.Local is { } scene)
        {
            if (!scene.Contains(mark.Point) || !scene.Materials.TryGetValue(scene.Site(mark.Point), out string held) || held != mark.Material) return false;
        }
        else if (mark.Tile == null || mark.Tile.Type.block || mark.Tile.top_type?.wall == true ||
                 BorrowedMatter.Medium(mark.Tile, group.Material) != mark.Material) return false;
        return world.Allows(mark.Point, group.Binding.Permission);
    }

    /// <summary>只随人移动尚未离手的瞄点。落地后留下的法域独立运作。</summary>
    private static long LocalSerial(BindingMark mark, ImprintTiming timing) => timing switch
    {
        ImprintTiming.Hurt => mark.LocalHost.Injuries,
        ImprintTiming.Absorbed => mark.LocalHost.Absorptions,
        ImprintTiming.Expired or ImprintTiming.Purged => mark.Terminal ? 1 : 0,
        _ => mark.Linked ? StatusService.PulseSerial(mark.Status) : mark.LocalStatus?.Pulses ?? 0
    };

    private void AimFromHost(Outlet port, SpellInstance part)
    {
        var group = port.Owner;
        var host = port.Mark.Actor;
        if (!group.Binding.FollowFoot || host == null || part.Recipe.Source.Delivery == SpellDelivery.Recipient ||
            part.Recipe.SharesEffect || part.Step.Shape is GroundBurstV4.Placed) return;
        Vector3 foot = SpatialActorPose.Foot(host);
        Vector3 shift = (Vector2)(foot - group.Aim.Target);
        Vector3 aim = port.OriginalAim + shift;
        if (part.Recipe.Source.DeliversProjectile)
        {
            // 从敌方印记向周围真实敌人转射。无第二目标时仍以原宿主脚点为目标。
            if (port.Victim == null && port.VictimId == 0)
            {
                port.VictimId = -1;
                var enemies = new CombatTargeting.CastEnemies(world.Caster.id, world.AttackKingdom ?? world.Caster.kingdom);
                float best = Min(7f, part.Recipe.Source.Reach);
                foreach (Actor candidate in CombatTargeting.EnemiesAround(foot, best, enemies))
                {
                    float d = Vector2.Distance(foot, candidate.current_position);
                    if (candidate == host || d > best || !world.Allows(candidate.current_position, group.Binding.Permission)) continue;
                    best = d;
                    port.Victim = candidate;
                    port.VictimId = candidate.id;
                }
            }
            if (port.Victim != null && port.Victim.data?.id == port.VictimId && port.Victim.isAlive() &&
                Vector2.Distance(foot, port.Victim.current_position) <= part.Recipe.Source.Reach)
                aim = SpatialActorPose.Foot(port.Victim) + port.OriginalAim - group.Aim.Target;
            part.MoveOrigin(port.Point, part.Step.Forward, aim);
        }
        else if (part.Recipe.Source.Delivery == SpellDelivery.Site)
        {
            Vector3 placed = port.OriginalOrigin + shift;
            if ((part.Step.Origin - placed).sqrMagnitude < .0001f) return;
            part.MoveOrigin(placed, part.Step.Forward, aim);
            if (!world.Previewing && part.Step.Shape is GroundAreaV4.AreaShape ground) ground.Prepare(world, part);
        }
    }
}
