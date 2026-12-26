using System.Collections.Generic;
using Cultiway.Content.Components;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using UnityEngine;
using strings;

namespace Cultiway.Content;

/// <summary>契约和信任随原单位保存，乘坐姿态只在本次同行期间存在。</summary>
internal struct Riding : IComponent
{
    internal long Companion;
    internal Vector2 Previous, Heading;
    internal float Pace, Charge;
    internal double LastStep;
}

/// <summary>骑士负责寻路，契约兽提供脚力。只轮转已经上马的人，双方仍有自己的碰撞、生命和死亡。</summary>
internal sealed class RidingSystem : QuerySystem<ActorBinder, Riding>
{
    private readonly List<Entity> ended = new();
    private const string Trust = "cw.bond.trust";
    internal static void Depart(Actor person)
    {
        if (person?.data == null || !person.TryGetExtend(out var owner)) return;
        if (owner.HasComponent<Riding>()) Dismount(owner);
        if (SpiritBond.Other(person) is { } peer && peer.TryGetExtend(out var partner) && partner.HasComponent<Riding>())
            Dismount(partner);
    }

    private static void Dismount(ActorExtend owner)
    {
        owner.E.RemoveComponent<Riding>();
        owner.MarkCultiwayStatsDirty();
    }


    internal static void Fed(Actor keeper, Actor animal)
    {
        animal.data.get(Trust, out int trust, 0);
        animal.data.set(Trust, Mathf.Min(12, trust + 1));
        TryMount(keeper, animal);
    }

    /// <summary>战场只读取同一场内两名活体的位置，绝不取访客停放在主图的坐标。</summary>
    internal static bool Follow(Core.SubWorlds.Runtime.SubWorldCombat scene, Core.SubWorlds.Runtime.SubWorldCombat.Fighter pet)
    {
        var animal = pet.Person;
        if (animal?.data == null || animal.isSapient() || pet.Weapon != null || pet.Forced || pet.Afflicted(scene.Time) ||
            SpiritBond.Other(animal) is not { } keeper || !SpiritBond.IsKeeper(keeper) ||
            !keeper.TryGetExtend(out var owner) || !owner.TryGetComponent(out Knight k) || k.level < 2 ||
            scene.FindPerson(keeper.id) is not { Alive: true } rider || rider.Forced || rider.Afflicted(scene.Time) ||
            rider.Foot.z > .1f || !rider.Allied(pet) || (pet.Foot - rider.Foot).sqrMagnitude > 4 ||
            animal.stats[S.size] < keeper.stats[S.size] * .8f) return false;
        animal.data.get(Trust, out int trust, 0);
        if (trust < 2) return false;
        Vector3 seat = rider.Foot + Vector3.down * .32f;
        if (!scene.Contains(seat) || !scene.ClearPath(pet.Foot, seat)) return false;
        pet.Move(seat);
        return (pet.Foot - seat).sqrMagnitude < .01f;
    }

    private static bool Grounded(Actor a) => a?.data != null && a.isAlive() && !a.isBaby() &&
        !a.isFlying() && !a.isInMagnet() && !a.isInsideSomething() && !a.under_forces && !a.is_unconscious &&
        a.current_tile != null && !a.current_tile.Type.liquid && !a.current_tile.Type.block &&
        !a.current_tile.Type.lava && !a.isImmovable() && !CombatControl.BlocksMovement(a) &&
        !ModClass.I.SubWorldManager.IsAway(a);

    internal static void TryMount(Actor keeper, Actor animal)
    {
        if (animal == null || !SpiritBond.IsKeeper(keeper) || SpiritBond.Other(keeper) != animal ||
            !keeper.TryGetExtend(out var owner) || !owner.TryGetComponent(out Knight k) || k.level < 2 ||
            owner.HasComponent<Riding>() || !Grounded(keeper) || !Grounded(animal) ||
            ControllableUnit.isControllingUnit(animal) || animal.has_attack_target ||
            (keeper.current_position - animal.current_position).sqrMagnitude > 4 ||
            animal.stats[S.size] < keeper.stats[S.size] * .8f) return;
        animal.data.get(Trust, out int trust, 0);
        if (trust < 2 || !KnightCombat.KnightTechniqueRuntimeService.IsStraightPathClear(
            animal.current_position, keeper.current_position)) return;
        owner.E.AddComponent(new Riding { Companion = animal.id, Previous = keeper.current_position,
            Pace = Mathf.Clamp(animal.stats[S.speed] * (.1f + .02f * trust), 1, 15) });
        owner.MarkCultiwayStatsDirty();
    }

    protected override void OnUpdate()
    {
        ended.Clear();
        double now = World.world.getCurWorldTime();
        Query.ForEachEntity((ref ActorBinder binder, ref Riding ride, Entity e) =>
        {
            var keeper = binder.Actor;
            var beast = World.world.units.get(ride.Companion);
            if (!Grounded(keeper) || !Grounded(beast) || SpiritBond.Other(keeper) != beast ||
                ControllableUnit.isControllingUnit(beast) || (beast.current_position - keeper.current_position).sqrMagnitude > 9 ||
                !KnightCombat.KnightTechniqueRuntimeService.IsStraightPathClear(beast.current_position, keeper.current_position))
            {
                ended.Add(e);
                return;
            }
            Vector2 step = keeper.current_position - ride.Previous;
            ride.Previous = keeper.current_position;
            if (step.sqrMagnitude > .000001f)
            {
                if (Vector2.Dot(ride.Heading, step.normalized) < .6f) ride.Charge = 0;
                ride.Heading = step.normalized;
                ride.Charge = Mathf.Min(5, ride.Charge + step.magnitude);
                ride.LastStep = now;
            }
            else if (now - ride.LastStep > .55) ride.Charge = 0;
            beast.stopMovement();
            beast.skipBehaviour();
            beast.setCurrentTile(keeper.current_tile);
            beast.current_position = keeper.current_position + Vector2.down * .32f;
            beast.flip = keeper.flip;
        });
        foreach (var e in ended)
        {
            if (e.GetComponent<ActorBinder>().Actor is { } person) Dismount(person.GetExtend());
            else e.RemoveComponent<Riding>();
        }
        ended.Clear();
    }

    /// <summary>沿冲势的第一次近身武器接触消耗距离积累。转弯、停住、受控或离地都不能蓄力。</summary>
    internal static void Charge(ActorExtend target, BaseSimObject source, ref ElementComposition elements,
        ref AttackType kind, ref float damage, ref bool ignore)
    {
        if (damage <= 0 || kind != AttackType.Weapon || source is not Actor rider ||
            !rider.TryGetExtend(out var owner) || !owner.HasComponent<Riding>() || !Grounded(rider) ||
            !Grounded(target.Base) || DamageResolutionContext.IsReaction) return;
        ref var ride = ref owner.GetComponent<Riding>();
        Vector2 offset = target.Base.current_position - rider.current_position;
        if (offset.sqrMagnitude > 12 || Vector2.Dot(ride.Heading, offset.normalized) < .65f ||
            ride.Charge < 1 || SpiritBond.Other(rider) is not { } mount || mount.id != ride.Companion || !Grounded(mount)) return;
        damage *= 1 + ride.Charge * .08f;
        ride.Charge = 0;
    }
}

/// <summary>熟用留下的印记归实际装备。转手仍在，换武器不继承。</summary>
internal static class Armament
{
    internal static int Read(Actor owner, string key)
    {
        if (owner.getWeapon()?.data is not { } data) return 0;
        data.get(key, out int count, 0);
        return count;
    }

    internal static void Train(Actor owner, string key)
    {
        if (owner.getWeapon()?.data is not { } data) return;
        int n = Read(owner, key);
        if (n < 100) data.set(key, n + 1);
    }
    internal const string Focus = "cw.staff.focus", Form = "cw.arm.form";
}
