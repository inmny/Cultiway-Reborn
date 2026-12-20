using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;
using SubWorldsCombat = Cultiway.Core.SubWorlds.Runtime.SubWorldCombat;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>本次出手借用的移动挂点。只保存原关系的身份，支付和动作仍由原施术者负责。</summary>
internal sealed class SpellStation(Actor owner, SpellSourceKind kind)
{
    /// <summary>借用开始时的主人、宿主与部署代次。</summary>
    private readonly long ownerId = owner?.id ?? 0;
    private long carrier;
    private Entity item;
    private int deployment, revision;
    private YuanshenNodeHandle node;
    /// <summary>同一拍的所有出口共用一次器官或部件取样。</summary>
    private float sampledAt = -1f;
    private Vector3 last;
    private bool valid;

    /// <summary>需要与实际宿主保持联系的来源。</summary>
    internal static bool Mobile(SpellSourceKind? source) => source is SpellSourceKind.Companion or SpellSourceKind.Device or SpellSourceKind.Dharma;

    private SubWorldsCombat scene;
    /// <summary>战术收集和实际出手查同一空间。没有在场实体时拒绝借用主世界入口上的位置。</summary>
    internal static bool Available(Actor owner, SpellSourceKind kind)
    {
        var worlds = ModClass.I.SubWorldManager;
        if (owner?.data == null) return false;
        if (!worlds.TryGetVisitor(owner.id, out long instance, out long local)) return Bind(owner, kind) != null;
        var combat = worlds.Get(instance).Combat;
        return combat?.ReadBody(local)?.Person == owner && Bind(owner, kind, combat.Scene) != null;
    }

    /// <summary>从真实归属选择挂点。主图暂停时，场内的器物仍能参与施放。</summary>
    internal static SpellStation Bind(Actor owner, SpellSourceKind kind, SubWorldsCombat scene = null)
    {
        if (scene is { Runtime: null, Station: { } mount } && mount.Alive && scene.Owns(mount))
            return new SpellStation(null, kind) { scene = scene, carrier = mount.Id };
        if (owner?.data == null || !owner.isAlive()) return null;
        var station = new SpellStation(owner, kind) { scene = scene };
        if (kind == SpellSourceKind.Companion)
        {
            if (!SpiritBond.IsKeeper(owner) || SpiritBond.Other(owner) is not { } beast) return null;
            station.carrier = beast.id;
        }
        else if (kind == SpellSourceKind.Device)
        {
            foreach (var candidate in owner.GetExtend().GetItems())
            {
                if (candidate.IsNull || !candidate.TryGetComponent(out InscribedDevice device) || device.Owner != owner.id || !device.Mobile) continue;
                station.item = candidate;
                station.carrier = device.Carrier;
                station.deployment = device.Deployment;
                station.revision = device.Revision;
                if (station.Resolve(out _)) return station;
            }
            return null;
        }
        else if (kind == SpellSourceKind.Dharma && owner.GetExtend().TryGetComponent(out YuanshenRuntimeState runtime) &&
                 runtime.advanced_nodes != null)
        {
            // 普通分念会获得战术焦点。它不能替换仍在出手的战斗法相。
            foreach (var handle in runtime.advanced_nodes)
            {
                station.node = handle;
                if (station.Resolve(out _)) return station;
            }
            return null;
        }
        else return null;
        return station.Resolve(out _) ? station : null;
    }

    /// <summary>每次施放只在同一时间点复用，按放行时的真实姿态复核。</summary>
    internal bool Sample(float now, out Vector3 position)
    {
        if (now != sampledAt)
        {
            sampledAt = now;
            valid = Resolve(out last);
        }
        position = last;
        return valid;
    }

    /// <summary>从原系统检查双向归属、同世界、控制和有效挂点。</summary>
    private bool Resolve(out Vector3 position)
    {
        position = default;
        if (scene is { Runtime: null })
        {
            var mount = scene.Find(carrier);
            if (!scene.Owns(mount) || !mount.Alive || mount.Afflicted(scene.Time)) return false;
            position = mount.Foot + Vector3.forward * (mount.Height * .65f);
            return true;
        }
        if (owner.data?.id != ownerId || !owner.isAlive()) return false;
        var caster = scene?.FindPerson(ownerId);
        if (scene == null ? ModClass.I.SubWorldManager.IsAway(owner) : caster?.Alive != true) return false;
        if (kind == SpellSourceKind.Dharma)
        {
            if (node.OwnerActorId != ownerId || !YuanshenNodeLockService.TryResolve(node, out Entity entity) ||
                !entity.TryGetComponent(out Cultiway.Core.Components.Position point) ||
                !entity.TryGetComponent(out YuanshenNodeState state) || state.role != YuanshenNodeRole.DharmaForm ||
                state.action == YuanshenNodeAction.Returning || state.IntegrityRatio <= 0f ||
                !YuanshenAnchorNetworkService.IsNodeWithinTether(owner.GetExtend(), entity, point.v2)) return false;
            // 法相在本地依施主的脚点投影，不以入口的主图坐标施放。
            position = scene == null ? point.value : caster.Foot + point.value - SpatialActorPose.Foot(owner);
            return true;
        }
        Actor body = World.world.units.get(carrier);
        if (body?.data == null || !body.isAlive() || body.current_tile == null || body.isInMagnet() || body.is_unconscious ||
            CombatControl.BlocksCast(body)) return false;
        var local = scene?.FindPerson(carrier);
        if (scene == null ? ModClass.I.SubWorldManager.IsAway(body) : local?.Alive != true) return false;
        Vector3 foot = local?.Foot ?? SpatialActorPose.Foot(body);
        if ((foot - (caster?.Foot ?? SpatialActorPose.Foot(owner))).sqrMagnitude > 64f) return false;
        if (kind == SpellSourceKind.Companion)
        {
            if (!SpiritBond.TryOutlet(owner, body, out position, scene != null)) return false;
            if (local != null) position += local.Foot - SpatialActorPose.Foot(body);
            return true;
        }
        if (item.IsNull || !item.TryGetComponent(out InscribedDevice current) || current.Owner != ownerId || current.Carrier != carrier ||
            current.Deployment != deployment || current.Revision != revision || !current.Mobile || !current.Emits(0) ||
            current.Work != DeviceWork.Cast || !body.GetExtend().TryGetComponent(out DeviceCarrier link) || link.Source != item) return false;
        position = current.Mount(0, local == null ? body.current_position : (Vector2)local.Foot).Visible;
        return true;
    }
}
