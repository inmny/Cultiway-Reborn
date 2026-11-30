using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从脚边滚出一块重砾，在第一处挡面或接地敌人前收住。</summary>
/// <param name="order">本次施放的阵营与地块许可。</param>
/// <param name="size">石体的大小。厚砾翻得慢，能走的中心距离也较短。</param>
/// <param name="appearance">远景岩层的外观大小和生长时间。</param>
internal sealed partial class RollingCobbleCast(ActiveAbilityTarget order, float size = 1f,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.RollingCobble", "element_root/earth",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
        Pattern = new("#d6b388")
        {
            Release = ReleaseAt,
            Sequential = true,
            Scale = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.GroundContact],
            Create = (input, target, part, art, _) => CanAim(input.Source, target)
                ? new RollingCobbleCast(target, part.Slot.Scale, art) : null,
        },
    };

    /// <summary>供基础法术登记使用的编号。</summary>
    internal const string AbilityId = "basic.rolling_cobble";

    /// <summary>建议灵力消耗及从脚点量到砾石前缘的最大距离。</summary>
    internal const float Cost = 4f, Range = 3.6f;

    /// <summary>砾石半径、每世界秒的行程及判定接地的余量。</summary>
    internal const float Radius = .43f, Speed = 3.9f, FootTolerance = .015f;

    /// <summary>推出和人物收身的时点，单位为世界秒。</summary>
    internal const float ReleaseAt = .12f, RecoverAt = .32f;

    /// <summary>石体实际半径、翻滚速度，以及成形和力尽的时点。</summary>
    private readonly float cobbleRadius = Radius * size;
    private readonly float rollSpeed = Speed / Mathf.Max(1f, size);
    private float FullAt => ReleaseAt + cobbleRadius / rollSpeed;
    private float ReachAt => ReleaseAt +
        Mathf.Min(Range - cobbleRadius, (Range - Radius) / Mathf.Max(1f, size)) / rollSpeed;

    /// <summary>平地短推的行程、世界秒数及停在挡面前的余量。</summary>
    internal const float PushDistance = .43f, SlideTime = .11f, StopGap = .012f;

    /// <summary>同一批敌人前后两拍的位置和实际身体边界。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private readonly HashSet<long> excluded = new();

    /// <summary>实际出手脚点、来向、砾心止点、触点及推人前的位置。</summary>
    private Vector2 origin, forward, stop, pushStart;
    private Vector3 contact;

    /// <summary>本次选敌使用的共用敌我规则。</summary>
    private CombatTargeting.CastEnemies enemies;

    /// <summary>上一拍、连续接触时点及原版观察到接触的时点。</summary>
    private float time, stopAt, observedAt = -1f;

    /// <summary>出手后允许石块离手走完，以及尚待回读的实际推移。</summary>
    private bool released;
    private long pushed;
    private RollingCobbleDrawing drawing;

    /// <summary>砾石离开脚边后自行收束。</summary>
    protected override bool SurvivesSource => released;

    /// <summary>选点用来定向，施术者须立足于干地，可以朝阻挡格瞄准。</summary>
    /// <param name="source">本次实际施术者。</param>
    /// <param name="target">选点及此次地块许可。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target)
    {
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || !Grounded(source) ||
            source.under_forces || target.Object != null || target.WorldScope?.IsValid() == false) return false;

        Vector2 foot = source.current_position;
        float squared = ((Vector2)target.Position - foot).sqrMagnitude;
        WorldTile aimed = TileAt(map, target.Position);
        return squared > .000001f && squared <= Range * Range && aimed != null &&
            target.WorldScope?.Allows(AbilityId, aimed) != false && IsDry(TileAt(map, foot), target.WorldScope);
    }

    /// <summary>由基础法术入口调用，复核当前脚点后建立一次施放。</summary>
    /// <param name="input">实际施术者与出手方向。</param>
    /// <param name="target">受理的地面目标和许可。</param>
    internal static RollingCobbleCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanAim(input.Source, target) ? new RollingCobbleCast(target) : null;

    /// <summary>记下人物脚点与来向，将画布交给共用施放回收。</summary>
    /// <param name="input">本次原版施放资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = Source.current_position;
        forward = (input.Target - origin).normalized;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? order.AttackKingdom ?? Source.kingdom);
        SampleBodies();
        RememberBodies();
        drawing = Own(new RollingCobbleDrawing(Root, (int)Id, appearance, DryAt));
        Report("滚砾起势", origin, 0f, forward, kind: EffectEventKind.Preparing);
    }

    /// <summary>先跟随出手脚点，再比较这一拍的挡面和敌人，最后画停下的砾石和余屑。</summary>
    /// <param name="elapsed">从本次受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (observedAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false ||
                !released && (!Grounded(Source) || Source.under_forces || !DryAt(Source.current_position)))
            {
                Cancel();
                return;
            }

            if (!released)
            {
                origin = Source.current_position;
                if (elapsed >= ReleaseAt)
                {
                    released = true;
                    Report("滚砾推出", origin, ReleaseAt, forward, kind: EffectEventKind.Released);
                }
            }

            SampleBodies();
            if (released)
            {
                float first = Mathf.Max(time, ReleaseAt), last = Mathf.Min(elapsed, ReachAt);
                if (first < FullAt && last > first) Sweep(first, Mathf.Min(last, FullAt), elapsed);
                if (observedAt < 0f && last > FullAt) Sweep(Mathf.Max(first, FullAt), last, elapsed);
                if (observedAt < 0f && last >= ReachAt)
                    Stop(ReachAt, elapsed, GroundAt(ReachAt), "滚砾力尽", EffectEventKind.Recovering);
            }
            if (observedAt < 0f) RememberBodies();
        }

        time = elapsed;
        ReadPush();
        if (observedAt >= 0f && elapsed - observedAt >= RollingCobbleDrawing.DebrisTime && pushed == 0)
        {
            Report("滚砾散尽", stop, elapsed, forward, kind: EffectEventKind.Completed);
            Complete();
        }
        else if (released)
        {
            float at = observedAt < 0f ? elapsed : stopAt;
            drawing.Draw(GroundAt(at), forward, RadiusAt(at), TravelAt(at), cobbleRadius, at,
                observedAt < 0f ? -1f : elapsed - observedAt, contact);
        }
    }

    /// <summary>采集路线附近的实际敌人。</summary>
    private void SampleBodies() => CombatTargeting.CaptureBodies(origin, Range, enemies, excluded, bodies);

    /// <summary>保留这拍的位置，供下拍按同步的空间位置找最先接触者。</summary>
    private void RememberBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies) previousBodies[body.Id] = body.Boundary;
    }

    /// <summary>取已经滚出的实际距离。</summary>
    /// <param name="at">本次施放的时点。</param>
    private float TravelAt(float at) => (Mathf.Clamp(at, ReleaseAt, ReachAt) - ReleaseAt) * rollSpeed;

    /// <summary>取砾心正下的地面点。</summary>
    /// <param name="at">本次施放的时点。</param>
    private Vector2 GroundAt(float at) => origin + forward * TravelAt(at);

    /// <summary>成形时后缘留在脚点前，长成后保持同样大小。</summary>
    /// <param name="at">本次施放的时点。</param>
    private float RadiusAt(float at) => Mathf.Min(cobbleRadius, TravelAt(at));

    /// <summary>贴地石体的下边恒在地面，画面翻面不带动碰撞高度。</summary>
    /// <param name="at">本次施放的时点。</param>
    private AbilityCapsule CobbleAt(float at)
    {
        float radius = RadiusAt(at);
        Vector3 centre = (Vector3)GroundAt(at) + Vector3.forward * radius;
        return new AbilityCapsule(0, centre, centre, radius, null);
    }

    /// <summary>同段比较最早挡面和各人的连续接触，恰好同时才按编号破同分。</summary>
    /// <param name="from">这一段开始时点。</param>
    /// <param name="to">这一段结束时点。</param>
    /// <param name="elapsed">原版当前拍时点。</param>
    private void Sweep(float from, float to, float elapsed)
    {
        AbilityCapsule first = CobbleAt(from), last = CobbleAt(to);
        float blocked = FirstBlock(first, last, out Vector3 wall);
        float frameFrom = Mathf.InverseLerp(time, elapsed, from), frameTo = Mathf.InverseLerp(time, elapsed, to);
        Actor target = FirstBody(Map, order.WorldScope, first, last, bodies, previousBodies, frameFrom, frameTo,
            blocked, out float earliest, out Vector3 touch);

        if (target != null)
        {
            Stop(Mathf.Lerp(from, to, earliest), elapsed, touch, "滚砾接触", EffectEventKind.Contact, target.id);
            Push(target);
        }
        else if (blocked <= 1f)
        {
            Stop(Mathf.Lerp(from, to, blocked), elapsed, wall, "滚砾遇阻", EffectEventKind.Clash);
            // 从撞停的石心下接续，保留挡面和所属地块的限制。
            if (DryAt(stop)) ReportResult(SpellResultKind.GroundContact, stop, forward);
        }
    }

    internal static Actor FirstBody(MapBox map, ConstructionWorldScope scope, in AbilityCapsule first,
        in AbilityCapsule last, List<CombatTargeting.TargetBody> bodies, Dictionary<long, AbilityCapsule> previousBodies,
        float frameFrom, float frameTo, float blocked, out float earliest, out Vector3 touch)
    {
        earliest = float.PositiveInfinity;
        Actor target = null;
        touch = default;
        foreach (var body in bodies)
        {
            AbilityCapsule current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
            var before = previous.At(current, frameFrom);
            var after = previous.At(current, frameTo);
            if (!AbilityPairSweep.FindWithin(first, last, before, after, 0f, 1f, blocked,
                    out float fraction, out Vector3 point, out _) ||
                fraction > earliest || fraction == earliest && target != null && body.Id >= target.id) continue;

            Actor actor = map.units.get(body.Id);
            AbilityCapsule atTouch = before.At(after, fraction);
            if (actor == null || !Grounded(actor) || atTouch.A.z - atTouch.Radius > FootTolerance ||
                FirstBlock(map, scope, GroundPoint(point), GroundPoint(atTouch.A), out _) <= 1f ||
                FirstBlock(map, scope, GroundPoint(point), GroundPoint(actor.current_position), out _) <= 1f) continue;
            earliest = fraction;
            target = actor;
            touch = point;
        }
        return target;
    }

    /// <summary>用同一形状扫入原版格子，保留第一个实际碰到的格面或格角。</summary>
    /// <param name="first">从这里开始扫过。</param>
    /// <param name="last">没有遮挡时的终点。</param>
    /// <param name="point">最先碰到的挡面位置。</param>
    private float FirstBlock(in AbilityCapsule first, in AbilityCapsule last, out Vector3 point)
        => FirstBlock(Map, order.WorldScope, first, last, out point);

    internal static float FirstBlock(MapBox map, ConstructionWorldScope scope, in AbilityCapsule first,
        in AbilityCapsule last, out Vector3 point)
    {
        Bounds swept = AbilityContactIndex.Swept(first, last);
        Vector3 min = swept.min, max = swept.max;
        float nearest = float.PositiveInfinity;
        point = default;
        for (int row = Mathf.CeilToInt(min.y) - 1; row <= Mathf.FloorToInt(max.y); row++)
        for (int column = Mathf.CeilToInt(min.x) - 1; column <= Mathf.FloorToInt(max.x); column++)
        {
            if (IsDry(map.GetTile(column, row), scope)) continue;
            Vector3 centre = new(column + .5f, row + .5f, .5f);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, .5f));
            if (!AbilityPairSweep.Find(cell, cell, first, last, out float fraction, out Vector3 face, out _) ||
                fraction >= nearest) continue;

            if (fraction == 0f && first.Radius == 0f)
            {
                var inside = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.4999f, .4999f, .5f));
                if (!AbilityPairSweep.Find(inside, inside, first, last, out _, out _, out _)) continue;
            }

            nearest = fraction;
            point = face;
        }
        return nearest;
    }

    /// <summary>把实际位置压到地面，供脚点之间的挡面检查使用。</summary>
    /// <param name="point">实际地图坐标。</param>
    private static AbilityCapsule GroundPoint(Vector2 point) => new(0, point, point, 0f, null);

    /// <summary>在干地许可内缩短推距，再交给共用原版贴地位移。</summary>
    /// <param name="target">砾石第一个实际碰到的原版人物。</param>
    private void Push(Actor target)
    {
        if (Push(Map, order.WorldScope, target, forward, out pushStart)) pushed = target.id;
    }

    internal static bool Push(MapBox map, ConstructionWorldScope scope, Actor target, Vector2 forward, out Vector2 start)
    {
        start = target.current_position;
        if (target.under_forces || !target.asset.can_be_moved_by_powers || target.isImmovable() ||
            BodyControlState.IsBusy(target.id, BodyOccupancy.Stance) || !IsDry(TileAt(map, start), scope)) return false;

        Vector2 goal = start + forward * PushDistance;
        float block = FirstBlock(map, scope, GroundPoint(start), GroundPoint(goal), out _);
        float distance = block <= 1f ? block * PushDistance - StopGap : PushDistance;
        if (distance <= 0f) return false;

        ConstructedActorImpulse.BeginDirected(target, forward * (distance / SlideTime), SlideTime,
            ConstructedAbilityService.BodyTerrain);
        return true;
    }

    /// <summary>共用推力收稳后读取原版人物的真实脚点和位移。</summary>
    private void ReadPush()
    {
        if (pushed == 0) return;
        Actor target = Map.units.get(pushed);
        if (target?.isAlive() == true && ConstructedActorImpulse.Owns(target) && target.under_forces) return;
        if (target?.isAlive() == true)
        {
            Vector2 foot = target.current_position;
            float distance = Vector2.Dot(foot - pushStart, forward);
            if (distance > 0f)
                Report("滚砾推移", foot, time, forward, pushed, kind: EffectEventKind.WorldResult, strength: distance,
                    height: target.position_height);
        }
        pushed = 0;
    }

    /// <summary>保存石体实际止点与实录触点，此后只画余势。</summary>
    /// <param name="at">连续行程中求出的时点。</param>
    /// <param name="elapsed">原版观察到停下的这一拍。</param>
    /// <param name="point">实际接触处，或自然力尽的位置。</param>
    /// <param name="phase">导出事件名。</param>
    /// <param name="kind">导出事件类别。</param>
    /// <param name="target">实际碰到的人物编号。</param>
    private void Stop(float at, float elapsed, Vector3 point, string phase, EffectEventKind kind, long target = 0)
    {
        stopAt = at;
        observedAt = elapsed;
        stop = GroundAt(at);
        contact = point;
        Report(phase, point, at, forward, target, kind: kind, height: point.z);
    }

    /// <summary>同一个世界内中止时记下最后位置，托管画层交由共用入口回收。</summary>
    protected override void OnCancel()
    {
        if (!Finished && Map == World.world)
            Report("滚砾中止", observedAt < 0f ? GroundAt(time) : stop, time, forward,
                kind: EffectEventKind.Interrupted);
    }

    /// <summary>保留原版整身，只让躯干沿来向收身、推出和回正。</summary>
    /// <param name="actor">正由原版绘制的人物。</param>
    /// <param name="renderer">原版整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
        => actor == Source && PaintCaster(actor, renderer, forward, time);

    internal static bool PaintCaster(Actor actor, SpriteRenderer renderer, Vector2 forward, float time)
    {
        if (!Grounded(actor) || actor.under_forces || renderer.sprite == null || time >= RecoverAt)
            return false;

        float brace = Mathf.Sin(Mathf.PI * Mathf.Clamp01(time / ReleaseAt));
        float push = Mathf.InverseLerp(.085f, .155f, time) * (1f - Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(.155f, RecoverAt, time)));
        Vector3 lean = (Vector3)forward * (.22f * push - .08f * brace) - Vector3.forward * (.07f * brace);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, lean, renderer.sprite.bounds.size.y * scale * .64f,
            renderer.transform.position, scale, null, Vector2.zero, flipX: Mathf.Abs(forward.x) > .01f ? forward.x > 0f : actor.flip);
        return true;
    }

    /// <summary>排除实际离地、乘船或藏身的人物。</summary>
    /// <param name="actor">当前读取脚点的原版人物。</param>
    internal static bool Grounded(Actor actor) => !actor.isInAir() && actor.position_height <= FootTolerance &&
        !actor.isInsideSomething() && !actor.asset.is_boat && !actor.mustAvoidGround();

    /// <summary>按足下真实坐标读原版格子。</summary>
    /// <param name="map">本次施放的世界。</param>
    /// <param name="point">实际地图位置。</param>
    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>墙、建筑、液体以及许可外的格子都不承载滚砾。</summary>
    /// <param name="tile">当前实际地块。</param>
    /// <param name="scope">本次受理的可选地块许可。</param>
    internal static bool IsDry(WorldTile tile, ConstructionWorldScope scope) =>
        tile?.Type is { ground: true, wall: false, block: false, mountains: false, liquid: false, lava: false } &&
        tile.top_type is not ({ wall: true } or { block: true } or { liquid: true } or { lava: true }) &&
        tile.building?.isAlive() != true && scope?.Allows(AbilityId, tile) != false;

    /// <summary>判断实际地图点是否落在可滚动的干地。</summary>
    /// <param name="point">脚下位置或将要落下的碎屑位置。</param>
    private bool DryAt(Vector2 point) => IsDry(TileAt(Map, point), order.WorldScope);
}
