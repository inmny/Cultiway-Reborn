using System.Runtime.CompilerServices;
using Cultiway.Content.Artifacts;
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
    /// <summary>背部、上鞍起点和脚下运动只属于本次在场。距离决定步序，时间只决定惯性。</summary>
    internal BackSupport Back;
    /// <summary>所在空间的水面、飞行和同行出手记录。不进入登记人口。</summary>
    internal SeatMotion Motion;
    internal double NextAid, LastAid;
    internal int Attacks, Spells;

    /// <summary>只有实际受理后才记录一次协同。</summary>
    internal void Aided(double now, bool magic)
    {
        if (magic) Spells++; else Attacks++;
        LastAid = now;
        NextAid = now + (magic ? 1.65 : .75);
    }

    /// <summary>站稳宽背后可以直立。高速、俯冲及失衡时压低重心。</summary>
    internal readonly bool Standing => Back.Track?.Standing == true && !Unsteady &&
        (Speed < .86f || Motion.Altitude > Back.Track.Flight * .8f);
    internal readonly float Deck => Back.Seat(Motion.Frame).y;
    internal readonly float Clearance => Motion.Local ? Motion.Altitude : 0;
    internal readonly bool Waterborne => Back.Track?.Float == true || Back.Track?.Flight > 0;

    internal double Start, TurnAt;
    /// <summary>首次失衡时刻和是否正在卸力。小幅推挤不会直接切断骑乘。</summary>
    private double shifted;
    internal bool Unsteady;

    /// <summary>两界共用。只容许短促、仍在鞍上的碰撞，绝不抵消原有推力或把远处坐骑拉回来。</summary>
    internal bool Brace(bool pushed, float gapSquared, float lift, double now, Vector2 foot)
    {
        if (!pushed)
        {
            if (Unsteady && (gapSquared > Allowance() || lift > Mathf.Max(.6f, Back.Height))) return false;
            Unsteady = false;
            return true;
        }
        if (!Unsteady)
        {
            shifted = now;
            TurnAt = now;
            Bank = Heading.x > 0 ? -1 : 1;
            Unsteady = true;
        }
        Charge = Speed = 0;
        Contact = now;
        Previous = foot;
        float limit = Allowance();
        float severity = gapSquared / limit + lift / Mathf.Max(.3f, Back.Height);
        // 擦碰只清除冲势。承托点仍近且未腾空时，不能单凭受力标记持续就判定落马。
        return now >= shifted && gapSquared <= limit && lift <= Mathf.Max(.45f, Back.Height * .65f) &&
            (severity < .38f || now - shifted <= .32 + .38 * Tack + .15 * Training);
    }

    /// <summary>按本体宽度和鞍具适配度限制滑离距离。</summary>
    private readonly float Allowance()
    {
        float margin = Mathf.Clamp(Back.Span * .62f + Back.Width * .44f + .28f * Tack, .42f, 1.25f) * (1 + .25f * Training);
        return margin * margin;
    }
    /// <summary>在场时读取驯养程度，改变稳身余量和急转后的恢复。</summary>
    internal float Training;
    /// <summary>只计实际走过的路程，换界、离座、跳点不继承。</summary>
    private float travelled;

    /// <summary>一次行程至多结算一次。没有体力时不积压下次奖励。</summary>
    internal bool FinishLeg()
    {
        if (travelled < 18 || Training >= 1) return false;
        travelled = 0;
        return true;
    }

    internal float Phase, Speed, Bank, Tack;
    /// <summary>移动时取同一拍的真实行进方向，静止时才看人物转身。</summary>
    internal readonly bool Facing(double now, bool fallback) =>
        Speed > 0 && now - LastStep < .24 && Mathf.Abs(Heading.x) > .15f ? Heading.x > 0 : fallback;
    /// <summary>原世界和本地战场从同一动作帧取副座位置。</summary>
    internal readonly Vector3 SeatOffset(int seat, double now, bool facing)
    {
        var point = Back.Seat(Motion.Frame, seat);
        return new Vector3(Facing(now, facing) ? -point.x : point.x, -.025f, Clearance + point.y - Back.Pixel * .5f);
    }

    /// <summary>主世界和本地战场都按实际行程取自然步态。</summary>
    internal readonly int StrideIndex(int count) => Mathf.Min(count - 1, (int)(Phase * count));

    /// <summary>由骑手同一份移动记录派生动作和接触位置。无有效同行记录时回到步行。</summary>
    internal readonly SeatPose Pose(double now, float height)
    {
        if (Companion == 0 || Back.Height <= 0 || now - Contact > .55 || now < Start) return default;
        float settle = Mathf.SmoothStep(0, 1, (float)(now - Start) / .46f);
        float run = Mathf.Clamp01(1 - (float)(now - LastStep) / .24f) * Speed;
        float lean = Mathf.Clamp01(.62f * run + .38f * Charge / 4);
        float sway = Bank * Mathf.Clamp01(1 - (float)(now - TurnAt) / .34f);
        float rise = Deck + height * (Standing ? 0 : .07f * Tack - .31f + .065f * Mathf.Sin(Phase * Mathf.PI * 4) * run);
        rise = rise * settle + Mathf.Sin(settle * Mathf.PI) * height * .31f;
        return new SeatPose(Clearance + Mathf.Max(0, rise), height * .19f * lean, lean, sway, settle);
    }

    /// <summary>脚下位置仍用于寻路。武器、身体和受击共用这个世界内的偏移。</summary>
    internal readonly Vector3 Offset(double now, float height) => Pose(now, height).Offset(Heading);

    /// <summary>只从两次真实脚点计算冲势。两界使用各自的单调时钟，跃迁和急转会卸力。</summary>
    internal void Move(Vector2 point, double now)
    {
        Vector2 step = point - Previous;
        Previous = point;
        float elapsed = Mathf.Max(.001f, (float)(now - Contact));
        Contact = now;
        if (now - LastStep > .55 || now < LastStep || step.sqrMagnitude > 9) Charge = 0;
        if (step.sqrMagnitude <= .000001f || step.sqrMagnitude > 9)
        {
            Speed = Mathf.MoveTowards(Speed, 0, elapsed * 5);
            return;
        }
        Vector2 direction = step.normalized;
        travelled += step.magnitude;
        if (Vector2.Dot(Heading, direction) < .6f)
        {
            Bank = Heading.x * direction.y - Heading.y * direction.x;
            if (Heading != Vector2.zero && Mathf.Abs(Bank) < .1f) Bank = -Heading.x;
            TurnAt = now;
            Charge = 0;
        }
        Speed = Mathf.Lerp(Speed, Mathf.Clamp01(step.magnitude / (elapsed * Mathf.Max(Back.Step, .3f) * 3f)), .65f);
        Phase = Mathf.Repeat(Phase + step.magnitude / Mathf.Max(Back.Step, .3f), 1f);
        Heading = direction;
        Charge = Mathf.Min(5, Charge + step.magnitude * (1 + .2f * Training));
        LastStep = now;
    }

    /// <summary>正面近身碰撞只消费一次。装备按当前持有的加工成品计入。</summary>
    internal float Strike(ActorExtend actor, Vector2 offset, double now)
    {
        if (Unsteady || Charge < 1 || now - LastStep > .55 || now < LastStep || offset.sqrMagnitude > 12 ||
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
    /// <summary>只在完成实际行程时提交，遍历期间不改变人物属性或库存。</summary>
    private readonly List<Actor> practice = new();
    /// <summary>在实体遍历之后提交施法和实际伤害，避免组件增删使引用失效。</summary>
    private readonly List<(Actor Driver, Actor Animal)> assists = new();
    /// <summary>并行原版下落只读身份令牌，不访问主线程的配对表和身体结构。</summary>
    private static ConditionalWeakTable<ActorData, object> lifted = new();
    private static readonly object token = new(), driverToken = new();
    internal static bool HoldsHeight(Actor actor) => actor?.data is { } key && lifted.TryGetValue(key, out _);
    /// <summary>乘员只有实际落座才可在空中使用上身动作。普通飞行仍检查原限制。</summary>
    internal static bool HasSeat(Actor actor) => actor?.data is { } key &&
        lifted.TryGetValue(key, out var value) && value == driverToken;


    /// <summary>骑乘不借用御器或腾云标记，恢复时只归还本次接管的高度。</summary>
    private static void Elevate(Actor actor, float altitude, bool driver = false)
    {
        if (actor?.data == null) return;
        if (altitude > 0)
        {
            if (!HoldsHeight(actor)) lifted.Add(actor.data, driver ? driverToken : token);
            if (!actor.isFlying()) actor.setFlying(true);
            actor.position_height = altitude;
        }
        else if (lifted.Remove(actor.data))
        {
            actor.setFlying(actor.asset.flying);
            if (!actor.under_forces) actor.position_height = 0;
        }
    }

    /// <summary>主图正在同行的有限身份对。相机只查可见交集，不给登记人口增加字段。</summary>
    internal static readonly Dictionary<long, long> Pairs = new();
    /// <summary>反向索引用于压低坐骑头顶的重复标记，不扫描所有同行者。</summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<long, byte> carrying = new();
    internal static bool Carrying(long id) => carrying.ContainsKey(id);
    /// <summary>正常下鞍只留下短暂的视觉收势，逻辑从解除当刻停止。</summary>
    private static readonly Dictionary<long, (Riding Ride, double At)> leaving = new();
    private readonly List<long> finished = new();

    /// <summary>离开世界立即释放视觉和组合状态。</summary>
    internal static void Clear()
    {
        RidingParty.Clear();
        Pairs.Clear();
        lifted = new();
        carrying.Clear();
        leaving.Clear();
        Visuals.MountedArt.Clear();
    }

    /// <summary>读取当前同伴，已下鞍者只能在原地短暂收势。</summary>
    internal static bool Read(Actor rider, double now, out Riding ride, out float off)
    {
        off = 0;
        if (leaving.TryGetValue(rider.id, out var end))
        {
            off = Mathf.SmoothStep(0, 1, (float)(now - end.At) / .4f);
            ride = end.Ride;
            return off < 1;
        }
        ride = default;
        return rider.TryGetExtend(out var owner) && owner.TryGetComponent(out ride);
    }

    /// <summary>正常解约允许翻身落地。被击飞、失去意识和换界直接归还。</summary>
    internal static void StepDown(Actor person)
    {
        var actor = SpiritBond.IsKeeper(person) ? person : SpiritBond.Other(person);
        if (actor == null || HoldsHeight(actor) || !Grounded(actor) || !actor.TryGetExtend(out var owner) ||
            !owner.TryGetComponent(out Riding ride)) return;
        Dismount(owner);
        leaving[actor.id] = (ride, World.world.getCurWorldTime());
        Pairs[actor.id] = ride.Companion;
    }

    private const string Trust = "cw.bond.trust";
    /// <summary>随身鞍具只取最合适的一件，按实际余量与杂质决定稳定性。</summary>
    internal static float Fit(ActorExtend owner) => Gear(owner, MaterialStructure.Harness);

    /// <summary>每个部位只取一件可用实物，受力才磨损。破损、转手或进入别的工序时自动失效。</summary>
    internal static float Gear(ActorExtend owner, MaterialStructure kind, bool use=false)
    {
        float best=0;
        Entity chosen=default;
        foreach (var item in owner.GetItems())
        {
            if (!item.TryGetComponent(out MaterialLot part) || !part.Supports(kind) ||
                !Crafting.MaterialWorkshop.Available(item) || part.FittingWear>=part.Units) continue;
            float quality=Mathf.Clamp01((part.Units-part.FittingWear)/60f)*Mathf.Clamp01(1-part.Impurity);
            if (quality>best) { best=quality; chosen=item; }
        }
        if (use && !chosen.IsNull) chosen.GetComponent<MaterialLot>().FittingWear++;
        return best;
    }

    /// <summary>装载占用真实支撑面。护甲使起步变慢，缰具改善稳定，载架减轻载人消耗。</summary>
    internal static float Burden(ActorExtend rider) => Gear(rider,MaterialStructure.Barding)*.12f+
        Gear(rider,MaterialStructure.Rack)*.06f;

    /// <summary>依照本帧骑姿读取脚点偏移。</summary>
    internal static Vector3 Offset(Actor actor, float height) =>
        actor?.data != null && Pairs.Count > 0 && Pairs.ContainsKey(actor.id) && actor.TryGetExtend(out var owner) && owner.TryGetComponent(out Riding ride)
            ? ride.Offset(World.world.getCurWorldTime(), height) : default;

    /// <summary>支撑资格只在结伴时计算一次，信任和体型要求不依赖武器种类。</summary>
    internal static bool Begin(ActorExtend owner, Actor animal, Vector2 at, double now, out Riding ride)
    {
        ride = default;
        animal.data.get(Trust, out int trust, 0);
        if (animal.isBaby() || !animal.isAdult() || trust < 2 || !BackSupport.Fit(owner.Base, animal, out var back)) return false;
        ride = new Riding { Companion = animal.id, Previous = at,
            Back = back, Start = now, Contact = now, Tack = Mathf.Min(1, Fit(owner)+Gear(owner,MaterialStructure.Reins)*.2f), Training = RidingPractice.Count(animal) / 60f,
            Pace = Mathf.Clamp(animal.stats[S.speed] * (.1f + .02f * trust) * (1-Burden(owner)), 1, 15) };
        return true;
    }

    /// <summary>任一乘员过界时先交还座位，场内不能继续引用原世界的驾驶者。</summary>
    internal static void Depart(Actor person)
    {
        if (person?.data == null || !person.TryGetExtend(out var owner)) return;
        if (owner.HasComponent<ArtifactVehiclePassenger>()) ArtifactVehicleService.Disembark(owner.E);
        if (owner.HasComponent<Riding>()) Dismount(owner);
        if (SpiritBond.Other(person) is { } peer && peer.TryGetExtend(out var partner) && partner.HasComponent<Riding>())
            Dismount(partner);
    }

    private static void Dismount(ActorExtend owner)
    {
        long id = owner.GetComponent<Riding>().Companion;
        carrying.TryRemove(id, out _);
        Elevate(owner.Base, 0);
        Elevate(World.world.units.get(id), 0);
        ArtifactVehicleService.DisembarkAll(owner.E);
        owner.E.RemoveComponent<Riding>();
        if (owner.Base?.data != null) Pairs.Remove(owner.Base.id);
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
        if (animal?.data == null || animal.isSapient() || pet.Weapon != null || pet.LostSupport(scene.Time) ||
            SpiritBond.Other(animal) is not { } keeper || !SpiritBond.IsKeeper(keeper) ||
            !keeper.TryGetExtend(out var owner) ||
            scene.FindPerson(keeper.id) is not { Alive: true } rider || rider.LostSupport(scene.Time) ||
            !rider.Allied(pet) || (pet.Foot - rider.Foot).sqrMagnitude > 4 ||
            animal.stats[S.size] < keeper.stats[S.size] * .8f) return false;
        Vector3 seat = rider.Foot;
        ref var ride = ref rider.Ride;
        bool pushed = pet.Forced || rider.Forced;
        if (!scene.Contains(seat) || !scene.ClearPath(pet.Foot, seat) ||
            !pushed && (pet.Foot.z > .1f || seat.z > .1f))
        {
            ride = default;
            return false;
        }
        if ((ride.Companion != animal.id || scene.Time - ride.Contact > .55) &&
            (pushed || !Begin(owner, animal, rider.Foot, scene.Time, out ride))) return false;
        if (!ride.Brace(pushed, (pet.Foot - seat).sqrMagnitude, Mathf.Max(pet.Foot.z, seat.z), scene.Time, seat))
        {
            ride = default;
            return false;
        }
        pet.Driver = rider;
        if (pushed) return true;
        pet.Move(seat);
        if ((pet.Foot - seat).sqrMagnitude >= .01f) { ride = default; return false; }
        ride.Move(rider.Foot, scene.Time);
        float range = rider.Opponent is { Alive: true } target ? Vector2.Distance(target.Foot, rider.Foot) : -1;
        ride.Motion.Advance(ride.Back, scene.Time, ride.Speed > .05f, range, scene.Wet(Vector2Int.FloorToInt(rider.Foot)), true);
        return true;
    }

    private static bool Grounded(Actor a) => Supported(a) && !a.under_forces && !a.current_tile.Type.liquid;

    /// <summary>硬性失去支撑时立即落地。短促外力由鞍具和背部宽度决定能否稳住。</summary>
    private static bool Supported(Actor a) => a?.data != null && a.isAlive() && !a.isBaby() &&
        (!a.isFlying() || HoldsHeight(a)) && !a.isInMagnet() && !a.isInsideSomething() && !a.is_unconscious &&
        a.current_tile != null && !a.current_tile.Type.block &&
        !a.current_tile.Type.lava && !a.isImmovable() && !CombatControl.CannotHoldOn(a) &&
        !ModClass.I.SubWorldManager.IsAway(a);

    internal static void TryMount(Actor keeper, Actor animal)
    {
        if (animal == null || !SpiritBond.IsKeeper(keeper) || SpiritBond.Other(keeper) != animal ||
            !keeper.TryGetExtend(out var owner) || leaving.ContainsKey(keeper.id) ||
            owner.HasComponent<Riding>() || owner.HasComponent<ArtifactVehiclePassenger>() || !Grounded(keeper) || !Grounded(animal) ||
            ControllableUnit.isControllingUnit(animal) || animal.has_attack_target ||
            (keeper.current_position - animal.current_position).sqrMagnitude > 4 ||
            animal.stats[S.size] < keeper.stats[S.size] * .8f) return;
        if (!KnightCombat.KnightTechniqueRuntimeService.IsStraightPathClear(animal.current_position, keeper.current_position) ||
            !Begin(owner, animal, keeper.current_position,
                World.world.getCurWorldTime(), out var ride)) return;
        animal.cancelAllBeh();
        animal.stopMovement();
        Core.Pathfinding.PathFinder.Instance.Cancel(animal);
        owner.E.AddComponent(ride);
        leaving.Remove(keeper.id);
        Pairs[keeper.id] = animal.id;
        carrying.TryAdd(animal.id, 0);
        if (ride.Back.Capacity > 0)
        {
            RidingParty.Board(keeper, ride);
            ArtifactVehicleService.BoardNearbyPassengers(keeper);
        }
        owner.MarkCultiwayStatsDirty();
    }

    protected override void OnUpdate()
    {
        ended.Clear();
        practice.Clear();
        assists.Clear();
        double now = World.world.getCurWorldTime();
        RidingParty.Resume(now);
        finished.Clear();
        foreach (var row in leaving)
            if (now - row.Value.At >= .4 || now < row.Value.At) finished.Add(row.Key);
        foreach (long id in finished) { leaving.Remove(id); Pairs.Remove(id); }
        Query.ForEachEntity((ref ActorBinder binder, ref Riding ride, Entity e) =>
        {
            var keeper = binder.Actor;
            var beast = World.world.units.get(ride.Companion);
            if (!Supported(keeper) || !Supported(beast) || SpiritBond.Other(keeper) != beast ||
                ControllableUnit.isControllingUnit(beast) || (beast.current_position - keeper.current_position).sqrMagnitude > 9 ||
                (!ride.Waterborne && !KnightCombat.KnightTechniqueRuntimeService.IsStraightPathClear(
                    beast.current_position, keeper.current_position)))
            {
                ended.Add(e);
                return;
            }
            bool pushed = keeper.under_forces || beast.under_forces;
            if (!ride.Brace(pushed, (keeper.current_position - beast.current_position).sqrMagnitude,
                    Mathf.Max(0, Mathf.Max(keeper.position_height, beast.position_height) - ride.Motion.Altitude),
                    now, keeper.current_position))
            {
                ended.Add(e);
                return;
            }
            if (pushed) return;
            ride.Move(keeper.current_position, now);
            if (!keeper.has_attack_target && ride.FinishLeg()) practice.Add(keeper);
            float range = keeper.attack_target is Actor enemy && enemy.isAlive() ?
                Vector2.Distance(enemy.current_position, keeper.current_position) : -1;
            ride.Motion.Advance(ride.Back, now, ride.Speed > .05f, range,
                keeper.current_tile.Type.liquid, false);
            if (ride.Waterborne)
            {
                Elevate(keeper, ride.Motion.Altitude, true);
                Elevate(beast, ride.Motion.Altitude);
            }
            if (now >= ride.NextAid && keeper.has_attack_target)
            {
                ride.NextAid = now + .3;
                assists.Add((keeper, beast));
            }
            beast.stopMovement();
            beast.setCurrentTile(keeper.current_tile);
            beast.current_position = keeper.current_position;
            beast.flip = keeper.flip;
        });
        foreach (var e in ended)
        {
            if (e.GetComponent<ActorBinder>().Actor is { } person) Dismount(person.GetExtend());
            else e.RemoveComponent<Riding>();
        }
        ended.Clear();
        foreach (var driver in practice) RidingPractice.Train(driver);
        practice.Clear();
        foreach (var pair in assists) CompanionAction.Assist(pair.Driver, pair.Animal, now);
        assists.Clear();
    }

    /// <summary>沿冲势的第一次近身武器接触消耗距离积累。转弯、停住、受控或离地都不能蓄力。</summary>
    internal static void Charge(ActorExtend target, BaseSimObject source, ref ElementComposition elements,
        ref AttackType kind, ref float damage, ref bool ignore)
    {
        if (damage>0 && !ignore && !DamageResolutionContext.IsReaction && HasSeat(target.Base) &&
            kind==AttackType.Weapon && source is Actor)
            damage *= 1-.24f*Gear(target,MaterialStructure.Barding,true);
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
