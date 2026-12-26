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
    /// <summary>上次实际随行的场内时刻。马具只在接触时查验，换手不能继续借力。</summary>
    internal double Contact;
    internal double LastStep;
    /// <summary>只从两次真实脚点计算冲势。两界使用各自的单调时钟，跃迁和急转会卸力。</summary>
    internal void Move(Vector2 point, double now)
    {
        Vector2 step = point - Previous;
        Previous = point;
        Contact = now;
        if (now - LastStep > .55 || now < LastStep || step.sqrMagnitude > 9) Charge = 0;
        if (step.sqrMagnitude <= .000001f || step.sqrMagnitude > 9) return;
        if (Vector2.Dot(Heading, step.normalized) < .6f) Charge = 0;
        Heading = step.normalized;
        Charge = Mathf.Min(5, Charge + step.magnitude);
        LastStep = now;
    }

    /// <summary>正面近身碰撞只消费一次。装备按当前持有的加工成品计入。</summary>
    internal float Strike(ActorExtend actor, Vector2 offset, double now)
    {
        if (Charge < 1 || now - LastStep > .55 || now < LastStep || offset.sqrMagnitude > 12 ||
            Vector2.Dot(Heading, offset.normalized) < .65f) return 1;
        float boost = Charge * (.08f + RidingSystem.Fit(actor) * .04f);
        Charge = 0;
        return 1 + boost;
    }

}

/// <summary>骑士负责寻路，契约兽提供脚力。只轮转已经上马的人，双方仍有自己的碰撞、生命和死亡。</summary>
internal sealed class RidingSystem : QuerySystem<ActorBinder, Riding>
{
    private readonly List<Entity> ended = new();
    private const string Trust = "cw.bond.trust";
    /// <summary>随身鞍具只取最合适的一件，按实际余量与杂质决定稳定性。</summary>
    internal static float Fit(ActorExtend owner)
    {
        float best = 0;
        foreach (var item in owner.GetItems())
            if (item.TryGetComponent(out MaterialLot part) && part.Supports(MaterialStructure.Harness) &&
                Crafting.MaterialWorkshop.Available(item))
                best = Mathf.Max(best, Mathf.Clamp01(part.Units / 60f) * Mathf.Clamp01(1 - part.Impurity));
        return best;
    }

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
        if ((pet.Foot - seat).sqrMagnitude >= .01f) return false;
        ref var ride = ref rider.Ride;
        if (ride.Companion != animal.id || scene.Time - ride.Contact > .55)
            ride = new Riding { Companion = animal.id, Previous = rider.Foot };
        ride.Move(rider.Foot, scene.Time);
        return true;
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
            ride.Move(keeper.current_position, now);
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
        if (damage <= 0 || kind != AttackType.Weapon || DamageResolutionContext.IsReaction ||
            source is not Actor rider || !rider.TryGetExtend(out var owner) || !owner.HasCultisys<Knight>()) return;
        var worlds = ModClass.I.SubWorldManager;
        if (worlds.Locate(rider, out var space, out _))
        {
            var scene = space.Combat?.Scene;
            if (scene?.FindPerson(rider.id) is not { Alive: true } body || body.Ride.Companion <= 0 ||
                scene.FindPerson(target.Base.id) is not { Alive: true } victim || body.Allied(victim) ||
                body.Forced || body.Afflicted(scene.Time) || body.Foot.z > .1f || victim.Foot.z > .1f ||
                SpiritBond.Other(rider)?.id != body.Ride.Companion ||
                scene.FindPerson(body.Ride.Companion) is not { Alive: true } mount || mount.Forced ||
                mount.Afflicted(scene.Time) || (mount.Foot - body.Foot).sqrMagnitude > 4 ||
                scene.Time - body.Ride.Contact > .55) return;
            damage *= body.Ride.Strike(owner, victim.Foot - body.Foot, scene.Time);
            return;
        }
        if (!owner.HasComponent<Riding>() || !Grounded(rider) || !Grounded(target.Base)) return;
        ref var ride = ref owner.GetComponent<Riding>();
        if (SpiritBond.Other(rider) is not { } beast || beast.id != ride.Companion || !Grounded(beast) ||
            (beast.current_position - rider.current_position).sqrMagnitude > 9) return;
        damage *= ride.Strike(owner, target.Base.current_position - rider.current_position, World.world.getCurWorldTime());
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
