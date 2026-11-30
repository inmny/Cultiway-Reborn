using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Friflo.Engine.ECS;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>直发一枚短毒矢，只对最先碰到的敌人结算一次。</summary>
/// <param name="order">正式受理确定的归属、倍率和任务边界。</param>
/// <param name="appearance">巨矢的展翼倍率和成形时间。</param>
internal sealed partial class VenomDartCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.VenomDart", "skill_modifiers/poison",
        Cost, Range, 0f, target => new VenomDartCast(target))
    {
        Pattern = new("#A7D56C")
        {
            Release = ReleaseAt,
            Power = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Damage],
            Create = (_, aim, _, look, _) => new VenomDartCast(aim, look),
        },
    };

    /// <summary>公共接入使用的法术编号。</summary>
    internal const string AbilityId = "basic.venom_dart";

    /// <summary>公共接入使用的灵力价格。</summary>
    internal const float Cost = 5f;

    /// <summary>由出手处量到矢尖的最远距离，单位为地块。</summary>
    internal const float Range = 7f;

    /// <summary>矢头半径、矢头中心的起始前伸、整矢长度与飞行速度。</summary>
    internal const float HeadRadius = .22f, LaunchLead = .20f, DartLength = .94f, Speed = 16f;

    /// <summary>出手、回身、飞行上限和各类收尾的世界秒数。</summary>
    internal const float ReleaseAt = .13f, RecoverAt = .29f,
        ReachAt = ReleaseAt + (Range - LaunchLead - HeadRadius) / Speed,
        ImpactTime = .20f, MissTime = .13f, CueTime = .34f;

    /// <summary>一次基础伤害、已有毒的标称时长及每秒伤害。</summary>
    internal const float BaseDamage = 10f, PoisonDuration = 2.5f, PoisonPerSecond = 2f;

    /// <summary>同时比较本帧与上一帧的人体边界。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private readonly HashSet<long> excluded = new();

    /// <summary>各结局在结束飞行后只播放各自的画面。</summary>
    internal enum FlightEnd { Flying, Enemy, Blocked, Missed }
    private VenomDartDrawing drawing;

    /// <summary>战斗入口的敌我、伤害和归属资料。</summary>
    private CombatTargeting.CastEnemies enemies;
    private Kingdom kingdom;
    private GetHitEvent damage;
    private long casterId, victimId;

    /// <summary>固定射向、矢头起点及最后的实际接触点和法线。</summary>
    private Vector2 forward;
    private Vector3 launch, endPoint, endNormal;

    /// <summary>实际施加的毒，以及画面提示开始的时间。</summary>
    private Entity poisonStatus;
    private float poisonAt = -1f;

    /// <summary>原版世界时钟与本次飞行、结算的进度。</summary>
    private double startTime;
    private float time, endAt;
    private FlightEnd ending;
    private bool released, waitingForDamage, stopped;

    /// <summary>出手后飞行和余势可以自行结束。</summary>
    protected override bool SurvivesSource => released;

    /// <summary>受理时锁定射向，采集第一帧身体位置并建立画层。</summary>
    /// <param name="input">施术人、瞄准点和攻击阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        startTime = Map.getCurWorldTime();
        Vector2 aim = input.Target - Source.current_position;
        forward = aim.sqrMagnitude > .0001f ? aim.normalized : Source.flip ? Vector2.right : Vector2.left;
        casterId = Source.id;
        kingdom = input.Opponents ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(casterId, kingdom, order.Object?.getID() ?? 0L);
        launch = LaunchCentre();
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Poison, damageOrigin: order.RuntimeData.DamageOrigin);
        CaptureBodies();
        RememberBodies();
        drawing = Own(new VenomDartDrawing(Root, appearance));
        Report("毒矢凝锋", launch, 0f, forward, kind: EffectEventKind.Preparing, height: launch.z);
    }

    /// <summary>跟随出手位置到离手为止，再沿固定直线查碰撞并绘制对应收尾。</summary>
    /// <param name="elapsed">从受理至本帧的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (ending == FlightEnd.Flying)
        {
            if (order.WorldScope?.IsValid() == false)
            {
                Cancel();
                return;
            }

            if (!released)
            {
                launch = LaunchCentre();
                if (elapsed >= ReleaseAt)
                {
                    released = true;
                    Report("毒矢出手", launch, ReleaseAt, forward, kind: EffectEventKind.Released, height: launch.z);
                }
            }

            CaptureBodies();
            if (released) Sweep(Mathf.Max(time, ReleaseAt), Mathf.Min(elapsed, ReachAt), elapsed);
            if (ending == FlightEnd.Flying) RememberBodies();
        }

        time = elapsed;
        if (ending != FlightEnd.Flying && !waitingForDamage)
        {
            float finish = endAt + (ending == FlightEnd.Missed ? MissTime : ImpactTime);
            if (poisonAt >= 0f) finish = Mathf.Max(finish, poisonAt + CueTime);
            if (appearance.Target > 1f) finish = Mathf.Max(finish, endAt + VenomDartDrawing.GrandFade);
            if (elapsed >= Mathf.Max(finish, RecoverAt))
            {
                Report("毒矢收束", endPoint, elapsed, forward, kind: EffectEventKind.Completed, height: endPoint.z);
                Complete();
                return;
            }
        }
        Vector3 centre = ending == FlightEnd.Flying ? released ? CentreAt(elapsed) : launch : endPoint;
        drawing.Draw(elapsed, centre, launch, forward, ending, endAt, endNormal, released, 1f);
        if (poisonAt >= 0f) drawing.DrawPoisonCue(elapsed - poisonAt, Map.units.get(victimId), poisonStatus, forward);
    }

    protected override bool Paint(Actor actor, SpriteRenderer renderer) =>
        actor == Source && SourceAlive && VenomDartDrawing.PaintCaster(actor, renderer, forward, time);

    /// <summary>矢头由身体前方、约半身高的位置发出。</summary>
    private Vector3 LaunchCentre() => LaunchCentre(Source, forward);

    internal static Vector3 LaunchCentre(Actor source, Vector2 forward)
    {
        Vector3 foot = SpatialActorPose.Foot(source);
        return foot + (Vector3)forward * LaunchLead +
            Vector3.forward * Mathf.Clamp(SpatialActorPose.Height(source) * .56f, .24f, 1.10f);
    }

    /// <summary>按共用敌我规则采集射程附近的可受击身体。</summary>
    private void CaptureBodies() => CombatTargeting.CaptureBodies(
        (Vector2)launch - forward * LaunchLead, Range, enemies, excluded, bodies);

    /// <summary>为下一次扫掠保留真实身体前态。</summary>
    private void RememberBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies) previousBodies[body.Id] = body.Boundary;
    }

    /// <summary>离手后只沿锁定方向移动，矢头的离地高度保持不变。</summary>
    /// <param name="at">施放内的世界时点。</param>
    private Vector3 CentreAt(float at) => launch + (Vector3)forward * ((at - ReleaseAt) * Speed);

    /// <summary>先求本段最早的地形和人物接触，再在之前的路段查询共用屏障。</summary>
    /// <param name="start">本段实际开始时点。</param><param name="end">本段实际结束时点。</param>
    /// <param name="elapsed">当前原版帧的时点，用于取人物同步位置。</param>
    private void Sweep(float start, float end, float elapsed)
    {
        Vector3 from = CentreAt(start), to = CentreAt(end);
        var first = new AbilityCapsule(0, from, from, HeadRadius, null);
        var last = new AbilityCapsule(0, to, to, HeadRadius, null);
        float nearest = FirstWall(first, last, out Vector3 point, out Vector3 normal);
        long target = 0;
        float frameStart = Mathf.InverseLerp(time, elapsed, start), frameEnd = Mathf.InverseLerp(time, elapsed, end);
        foreach (var body in bodies)
        {
            AbilityCapsule latest = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule prior)) prior = latest;
            var before = prior.At(latest, frameStart);
            var after = prior.At(latest, frameEnd);
            if (!AbilityPairSweep.Find(first, last, before, after, out float fraction, out Vector3 hit, out Vector3 hitNormal) ||
                fraction > nearest || fraction == nearest && (target == 0 || body.Id >= target) ||
                !Allows(TileAt(hit)) || !Allows(TileAt(Vector3.Lerp(before.A, after.A, fraction)))) continue;
            nearest = fraction;
            point = hit;
            normal = hitNormal;
            target = body.Id;
        }

        Vector3 limit = Vector3.Lerp(from, to, Mathf.Min(1f, nearest));
        if (ConstructedAbilityService.InterceptFireOrb(from, limit, HeadRadius, kingdom, casterId, damage.Damage, false,
                out var barrier, out Vector3 orbit))
        {
            Vector3 centre = barrier?.Centre ?? orbit;
            float at = start + Mathf.Clamp(Vector2.Dot((Vector2)(centre - from), forward) / Speed, 0f, end - start);
            Stop(FlightEnd.Blocked, at, barrier?.Point ?? orbit, barrier == null ? (Vector3)forward : -barrier.Normal,
                barrier == null ? "毒矢遭环火拦截" : "毒矢撞屏障", EffectEventKind.Clash);
        }
        else if (target != 0)
            Strike(target, point, normal, Mathf.Lerp(start, end, nearest));
        else if (nearest <= 1f)
            Stop(FlightEnd.Blocked, Mathf.Lerp(start, end, nearest), point, normal, "毒矢遇阻", EffectEventKind.Clash);
        else if (end >= ReachAt)
            Stop(FlightEnd.Missed, end, to + (Vector3)forward * HeadRadius, Vector3.zero,
                "毒矢飞空", EffectEventKind.Recovering);
    }

    /// <summary>按矢头实际宽度扫过格面，取第一个墙面、地图边缘或任务边界。</summary>
    /// <param name="first">本段起始矢头。</param><param name="last">本段末端矢头。</param>
    /// <param name="point">实际撞点。</param><param name="normal">由矢头指向格面。</param>
    private float FirstWall(in AbilityCapsule first, in AbilityCapsule last, out Vector3 point, out Vector3 normal)
        => FirstWall(Map, order.WorldScope, Definition, forward, first, last, out point, out normal);

    internal static float FirstWall(MapBox map, ConstructionWorldScope scope, string ability, Vector2 forward,
        in AbilityCapsule first, in AbilityCapsule last, out Vector3 point, out Vector3 normal)
    {
        float nearest = float.PositiveInfinity;
        point = normal = default;
        float radius = Mathf.Max(first.Radius, last.Radius);
        int left = Mathf.CeilToInt(Mathf.Min(first.A.x, last.A.x) - radius) - 1;
        int right = Mathf.FloorToInt(Mathf.Max(first.A.x, last.A.x) + radius);
        int bottom = Mathf.CeilToInt(Mathf.Min(first.A.y, last.A.y) - radius) - 1;
        int top = Mathf.FloorToInt(Mathf.Max(first.A.y, last.A.y) + radius);
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (tile != null && scope?.Allows(ability, tile) != false &&
                !tile.Type.block && !tile.Type.wall && tile.top_type?.wall != true) continue;
            Vector3 centre = new(column + .5f, row + .5f, first.A.z);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, radius));
            if (!AbilityPairSweep.Find(first, last, cell, cell, out float fraction, out _, out _) || fraction >= nearest)
                continue;

            Vector3 head = Vector3.Lerp(first.A, last.A, fraction);
            Vector3 surface = new(Mathf.Clamp(head.x, column, column + 1f), Mathf.Clamp(head.y, row, row + 1f), head.z);
            Vector3 toward = surface - head;
            if (fraction == 0f && toward.sqrMagnitude >= (radius - .00001f) * (radius - .00001f) &&
                Vector2.Dot(toward, forward) <= 0f) continue;
            nearest = fraction;
            point = surface;
            normal = toward.sqrMagnitude > .000001f ? toward.normalized : forward;
        }
        return nearest;
    }

    /// <summary>将实际触敌交给正式伤害队列一次。</summary>
    /// <param name="target">首个碰到的敌人编号。</param><param name="point">实际触点。</param>
    /// <param name="normal">矢头指向敌体的接触方向。</param><param name="at">扫掠求出的接触时点。</param>
    private void Strike(long target, Vector3 point, Vector3 normal, float at)
    {
        victimId = target;
        Stop(FlightEnd.Enemy, at, point, normal, "毒矢触敌", EffectEventKind.Contact, target);
        waitingForDamage = CombatDamageEffects.QueueContact(damage, target, point, 1f, Settle);
    }

    /// <summary>有扣血才尝试施毒；使用已有状态及原有抗性，保留已在生效的毒。</summary>
    /// <param name="result">共用受击队列交回的实际扣血和护盾吸收。</param>
    private void Settle(DamageSettlement result)
    {
        waitingForDamage = false;
        if (stopped || Map != World.world || result.SettledCount == 0) return;
        float at = (float)(Map.getCurWorldTime() - startTime);
        if (result.HealthLost > 0)
        {
            Report("毒矢伤害", endPoint, at, forward, victimId, result.HealthLost, result.ShieldAbsorbed,
                EffectEventKind.Damage, height: endPoint.z);
            if (order.WorldScope?.IsValid() != false)
                ReportResult(SpellResultKind.Damage, endPoint, forward, victimId, result.HealthLost,
                    height: endPoint.z);
        }
        else if (result.ShieldAbsorbed > 0f)
            Report("毒矢护盾吸收", endPoint, at, forward, victimId, shield: result.ShieldAbsorbed,
                kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: endPoint.z);

        if (result.HealthLost <= 0 || order.WorldScope?.IsValid() == false) return;
        Actor victim = Map.units.get(victimId);
        if (!Allows(victim?.current_tile)) return;
        Actor owner = damage.AttackerIsActor ? Map.units.get(damage.AttackerID) : null;
        poisonStatus = ApplyPoison(victim, owner, damage.AttackerPowerLevel ?? 0f);
        if (poisonStatus.IsNull) return;
        poisonAt = at;
        Report("毒矢中毒", endPoint, at, forward, victimId, kind: EffectEventKind.WorldResult,
            strength: poisonStatus.GetComponent<AliveTimeLimit>().value, height: endPoint.z);
    }

    internal static Entity ApplyPoison(Actor victim, Actor owner, float power)
    {
        if (victim?.data == null || !victim.isAlive() || victim.hasTrait(S_Trait.poison_immune) ||
            CombatStatusEffects.TryGetActiveStatus(victim, StatusEffects.Poison, out _)) return default;
        Entity poison = CombatStatusEffects.ApplyConfirmedStatus(victim, StatusEffects.Poison, PoisonDuration, owner, power);
        if (poison.IsNull || !CombatStatusEffects.TryGetActiveStatus(victim, StatusEffects.Poison, out Entity active) ||
            active != poison) return default;
        ref var tick = ref poison.GetComponent<StatusTickState>();
        tick.Value = PoisonPerSecond;
        tick.Element = ElementComposition.Static.Poison;
        return poison;
    }

    /// <summary>将实际空间位置换算为安全的地图格查询。</summary>
    /// <param name="point">世界平面位置。</param>
    private WorldTile TileAt(Vector2 point) => Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>地图外和任务禁止的位置挡住飞行，也不接收伤害或状态。</summary>
    /// <param name="tile">当前经过的地图格。</param>
    private bool Allows(WorldTile tile) => tile != null && order.WorldScope?.Allows(Definition, tile) != false;

    /// <summary>记录实际结束位置和时点，从此停止扫掠。</summary>
    /// <param name="result">飞行结局。</param><param name="at">结束飞行的实际时点。</param>
    /// <param name="point">接触或飞空所在位置。</param><param name="normal">接触面的朝向。</param>
    /// <param name="phase">供实录读取的阶段名。</param><param name="kind">阶段类型。</param><param name="target">触敌编号。</param>
    private void Stop(FlightEnd result, float at, Vector3 point, Vector3 normal, string phase, EffectEventKind kind, long target = 0)
    {
        ending = result;
        endAt = at;
        endPoint = point;
        endNormal = normal;
        Report(phase, point, at, forward, target, kind: kind, height: point.z);
    }

    /// <summary>提前退出时终止本次回执与绘制，在原地图记录中断。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (Finished || Map != World.world) return;
        Vector3 point = ending != FlightEnd.Flying ? endPoint : released ? CentreAt(time) : launch;
        Report("毒矢中止", point, time, forward, kind: EffectEventKind.Interrupted, height: point.z);
    }
}
