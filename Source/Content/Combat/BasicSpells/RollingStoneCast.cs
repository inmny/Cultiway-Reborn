using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从脚下沿固定方向滚出一块岩石，只伤害最先实际碰到的敌人。</summary>
/// <param name="order">正式受理给出的攻击归属、倍率和任务许可。</param>
/// <param name="appearance">岩块外观与成形速度，实际碰撞仍取原术的石心。</param>
/// <param name="selected">阵位是否已按正式选敌规则确定瞄准对象。</param>
internal sealed partial class RollingStoneCast(ActiveAbilityTarget order, SpellAppearance appearance = default,
    bool selected = false) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.rolling_stone", "Cultiway.BasicSpell.RollingStone", "element_root/earth",
        6f, Range, 0f, target => new RollingStoneCast(target))
    {
        Pattern = new("#C7AE8A")
        {
            Release = ReleaseAt,
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            AimAtEnemies = true,
            CanPlace = (_, aim, _) => aim.Object is not Actor actor || IsGroundTarget(actor),
            Create = (_, aim, part, look, _) => new RollingStoneCast(aim, look, part.Selected != 0),
            Results = [SpellResultKind.Damage, SpellResultKind.GroundContact],
        },
    };

    /// <summary>从出手处量到岩石前缘的最远距离，单位为地块。</summary>
    internal const float Range = 7f;

    /// <summary>岩石半径、滚动速度与单次基础土伤。</summary>
    internal const float Radius = .60f, Speed = 5.6f, BaseDamage = 26f;

    /// <summary>出手、岩块成形、滚动终点与碎屑回收时点，单位为世界秒。</summary>
    internal const float ReleaseAt = .18f, FullAt = ReleaseAt + Radius / Speed,
        ReachAt = ReleaseAt + (Range - Radius) / Speed, DebrisTime = .78f;

    /// <summary>保留人物前后两帧的身体边界，敌人横移动时也能求出首次碰撞。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private readonly HashSet<long> excluded = new();

    /// <summary>出手人与敌人的阵营约定。</summary>
    private CombatTargeting.CastEnemies enemies;

    /// <summary>交给共用受击队列的本次土伤。</summary>
    private GetHitEvent damage;

    /// <summary>出手处、锁定方向、碎裂点和石面朝阻挡处的方向。</summary>
    private Vector2 origin, forward, blockNormal;
    private Vector3 impact;

    /// <summary>前一帧及碎裂时点。</summary>
    private float time, endAt = -1f;

    /// <summary>记录是否出手、是否打中人物、是否等候伤害结果及是否已退出。</summary>
    private bool released, struck, waitingForDamage, stopped;

    /// <summary>巨岩成形时只留下一个可用于验收的事件。</summary>
    private bool showedQuarry;
    private RollingStoneDrawing drawing;
    private bool Grand => appearance.Target > 1f;

    /// <summary>岩石离手后可以自行滚完。</summary>
    protected override bool SurvivesSource => released;

    /// <summary>锁定瞄准方向，记住第一帧人物位置。</summary>
    /// <param name="input">实际来源及选定方向。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = Source.current_position;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom,
            order.Object?.getID() ?? 0L);
        Vector2 point = input.Target;
        if (selected && order.Object is Actor chosen)
            Report("滚石择敌", point, 0f, (point - origin).normalized, chosen.id, kind: EffectEventKind.Preparing);
        else if (Grand)
        {
            Actor target = CombatTargeting.EnemiesAround(point, .65f, enemies)
                .Where(actor => IsGroundTarget(actor) &&
                    Passable(actor.current_tile) && ((Vector2)actor.current_position - origin).sqrMagnitude <= Range * Range)
                .OrderBy(actor => ((Vector2)actor.current_position - point).sqrMagnitude)
                .ThenBy(actor => actor.id).FirstOrDefault();
            if (target != null)
            {
                point = target.current_position;
                Report("滚石择敌", point, 0f, (point - origin).normalized, target.id, kind: EffectEventKind.Preparing);
            }
        }
        Vector2 aim = point - origin;
        forward = aim.sqrMagnitude > .0001f ? aim.normalized : Source.flip ? Vector2.right : Vector2.left;
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Earth, damageOrigin: order.RuntimeData.DamageOrigin);
        CaptureBodies();
        RememberBodies();
        drawing = Own(new RollingStoneDrawing(Root, (int)Id, appearance, at => GroundAt(at), RadiusAt, TravelAt,
            point => Passable(TileAt(point))));
        Report("滚石起势", origin, 0f, forward, kind: EffectEventKind.Preparing);
    }

    /// <summary>先确定脚下出手点，再比较本步沿途的接触，最后画岩石或碎屑。</summary>
    /// <param name="elapsed">施放以来的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (endAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false)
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
                    Report("滚石出手", origin, ReleaseAt, forward, kind: EffectEventKind.Released);
                }
            }

            CaptureBodies();
            if (released)
            {
                float start = Mathf.Max(time, ReleaseAt), end = Mathf.Min(elapsed, ReachAt);
                // 成形阶段边滚边长，后半程半径固定，分别用连续的直线扫掠。
                if (start < FullAt && end > start) Sweep(start, Mathf.Min(end, FullAt), elapsed);
                if (endAt < 0f && end > FullAt) Sweep(Mathf.Max(start, FullAt), end, elapsed);
                if (Grand && !showedQuarry && endAt < 0f && end >= ReleaseAt + appearance.Seconds)
                {
                    showedQuarry = true;
                    Report("滚石叠岩", GroundAt(end), end, forward, kind: EffectEventKind.Active,
                        height: RadiusAt(end) * appearance.At(end - ReleaseAt, appearance.Seconds));
                }
                if (endAt < 0f && end >= ReachAt)
                {
                    Vector2 rest = GroundAt(ReachAt);
                    BreakAt(ReachAt, rest, "滚石力尽", EffectEventKind.Recovering);
                    ReportResult(SpellResultKind.GroundContact, rest, forward);
                }
            }
            if (endAt < 0f) RememberBodies();
        }

        time = elapsed;
        if (endAt >= 0f && elapsed >= endAt + DebrisTime && !waitingForDamage)
        {
            Report("滚石散尽", impact, elapsed, forward, kind: EffectEventKind.Completed);
            Complete();
            return;
        }
        if (released || Grand)
            drawing.Draw(elapsed, origin, forward, released, endAt, impact, blockNormal, struck);
    }

    protected override bool Paint(Actor actor, SpriteRenderer renderer) =>
        actor == Source && SourceAlive && RollingStoneDrawing.PaintCaster(actor, renderer, forward, time);

    /// <summary>用共用规则取得滚动路线附近的敌人。</summary>
    private void CaptureBodies() => CombatTargeting.CaptureBodies(origin, Range, enemies, excluded, bodies);

    /// <summary>将当前身体边界留给下一步的连续碰撞。</summary>
    private void RememberBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies) previousBodies[body.Id] = body.Boundary;
    }

    /// <summary>岩石已经滚出的距离。</summary>
    /// <param name="at">本次施放的时点。</param>
    private static float TravelAt(float at) => (Mathf.Clamp(at, ReleaseAt, ReachAt) - ReleaseAt) * Speed;

    /// <summary>岩心正下方的实际地面位置，供绘制及碰撞共用。</summary>
    /// <param name="at">本次施放的时点。</param>
    private Vector2 GroundAt(float at) => origin + forward * TravelAt(at);

    /// <summary>成形时岩块从脚下往前长，后缘始终留在出手点前方。</summary>
    /// <param name="at">本次施放的时点。</param>
    private static float RadiusAt(float at) => Mathf.Min(Radius, TravelAt(at));

    /// <summary>用触地的球形表示岩块占据的实际空间。</summary>
    /// <param name="at">本次施放的时点。</param>
    private AbilityCapsule StoneAt(float at)
    {
        Vector3 centre = GroundAt(at);
        float radius = RadiusAt(at);
        centre.z = radius;
        return new AbilityCapsule(0, centre, centre, radius, null);
    }

    /// <summary>同一时间段比较地块和移动敌体；同一时刻先算地块，敌体之间按编号固定顺序。</summary>
    /// <param name="start">本段开始时点。</param>
    /// <param name="end">本段结束时点。</param>
    /// <param name="elapsed">当前原版帧的时点，用于取人物同步的前后位置。</param>
    private void Sweep(float start, float end, float elapsed)
    {
        AbilityCapsule first = StoneAt(start), last = StoneAt(end);
        bool blocked = FirstBlock(first, last, out float blockAt, out Vector3 wallPoint, out Vector2 normal);
        float from = Mathf.InverseLerp(time, elapsed, start), to = Mathf.InverseLerp(time, elapsed, end);
        float nearest = float.PositiveInfinity;
        Vector3 contact = default;
        long target = 0;

        foreach (var body in bodies)
        {
            AbilityCapsule current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
            var before = previous.At(current, from);
            var after = previous.At(current, to);
            if (!AbilityPairSweep.Find(first, last, before, after, out float fraction, out Vector3 point, out _) ||
                blocked && fraction >= blockAt - .00001f ||
                fraction > nearest || fraction == nearest && body.Id >= target ||
                !Allows(TileAt(point)) || !Allows(TileAt(Vector3.Lerp(before.A, after.A, fraction)))) continue;

            nearest = fraction;
            contact = point;
            target = body.Id;
        }

        if (target != 0)
        {
            struck = true;
            BreakAt(Mathf.Lerp(start, end, nearest), contact, "滚石碰撞", EffectEventKind.Contact, target);
            waitingForDamage = CombatDamageEffects.QueueContact(damage, target, contact, 1f, result =>
            {
                waitingForDamage = false;
                if (stopped || Map != World.world || result.SettledCount == 0) return;
                if (result.HealthLost > 0 || result.ShieldAbsorbed > 0f)
                    Report("滚石受击结算", impact, endAt, forward, target, result.HealthLost, result.ShieldAbsorbed,
                        result.HealthLost > 0 ? EffectEventKind.Damage : EffectEventKind.Clash,
                        strength: result.HealthLost > 0 ? result.HealthLost : result.ShieldAbsorbed, height: impact.z);
                if (result.HealthLost > 0)
                    ReportResult(SpellResultKind.Damage, contact, forward, target, result.HealthLost, height: contact.z);
            });
        }
        else if (blocked)
        {
            blockNormal = normal;
            BreakAt(Mathf.Lerp(start, end, blockAt), wallPoint, "滚石遇阻", EffectEventKind.Clash);
        }
    }

    /// <summary>用实际石宽扫过相邻方格，取最早碰到的格面或角，格外视作地图边界。</summary>
    /// <param name="first">本段起始岩块。</param>
    /// <param name="last">本段末端岩块。</param>
    /// <param name="nearest">第一次碰到阻挡的进度。</param>
    /// <param name="point">实际碰到的格面或角。</param>
    /// <param name="normal">岩心指向接触处的地面方向。</param>
    private bool FirstBlock(in AbilityCapsule first, in AbilityCapsule last, out float nearest,
        out Vector3 point, out Vector2 normal)
        => FirstBlock(Map, order.WorldScope, Definition, forward, first, last, out nearest, out point, out normal);

    internal static bool FirstBlock(MapBox map, ConstructionWorldScope scope, string ability, Vector2 forward,
        in AbilityCapsule first, in AbilityCapsule last, out float nearest, out Vector3 point, out Vector2 normal)
    {
        nearest = float.PositiveInfinity;
        point = default;
        normal = default;
        int left = Mathf.CeilToInt(Mathf.Min(first.A.x - first.Radius, last.A.x - last.Radius)) - 1;
        int right = Mathf.FloorToInt(Mathf.Max(first.A.x + first.Radius, last.A.x + last.Radius));
        int bottom = Mathf.CeilToInt(Mathf.Min(first.A.y - first.Radius, last.A.y - last.Radius)) - 1;
        int top = Mathf.FloorToInt(Mathf.Max(first.A.y + first.Radius, last.A.y + last.Radius));
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (IsRollingGround(tile) && scope?.Allows(ability, tile) != false) continue;
            float height = Mathf.Max(Radius, Mathf.Max(first.Radius, last.Radius));
            Vector3 centre = new(column + .5f, row + .5f, height);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, height));
            if (!AbilityPairSweep.Find(first, last, cell, cell, out float fraction, out _, out _) ||
                fraction >= nearest) continue;

            Vector3 stone = Vector3.Lerp(first.A, last.A, fraction);
            Vector2 touch = CellSurface(stone, column, row);
            if (fraction == 0f && LeavingSurface(first, last, touch, column, row)) continue;

            nearest = fraction;
            point = new Vector3(touch.x, touch.y, stone.z);
            normal = (touch - (Vector2)stone).normalized;
            if (normal == Vector2.zero) normal = forward;
        }
        return nearest <= 1f;
    }

    /// <summary>起点已经挨着格边时，允许岩块沿边滚开；继续向格内压入仍立即碎裂。</summary>
    /// <param name="first">起始岩块。</param>
    /// <param name="last">末端岩块。</param>
    /// <param name="touch">最靠近起始中心的格面点。</param>
    /// <param name="column">相碰格的列。</param>
    /// <param name="row">相碰格的行。</param>
    private static bool LeavingSurface(in AbilityCapsule first, in AbilityCapsule last, Vector2 touch, int column, int row)
    {
        const float tolerance = .00001f;
        Vector2 away = (Vector2)first.A - touch;
        if (first.Radius == 0f && away == Vector2.zero)
            return ((Vector2)last.A - CellSurface(last.A, column, row)).magnitude >= last.Radius - tolerance;
        return away.magnitude >= first.Radius - tolerance &&
            Vector2.Dot(away.normalized, last.A - first.A) >= last.Radius - first.Radius - tolerance;
    }

    /// <summary>取方格内最接近岩心的一点，保留对角接触的实际位置。</summary>
    /// <param name="point">岩心的地图位置。</param>
    /// <param name="column">地块列。</param>
    /// <param name="row">地块行。</param>
    private static Vector2 CellSurface(Vector2 point, int column, int row) =>
        new(Mathf.Clamp(point.x, column, column + 1f), Mathf.Clamp(point.y, row, row + 1f));

    /// <summary>明确挡石的表面包括封闭地块、墙、液面与任务范围外。</summary>
    /// <param name="tile">实际地图格，地图外为空。</param>
    private bool Passable(WorldTile tile) =>
        IsRollingGround(tile) && Allows(tile);

    /// <summary>阵位只会朝站在可滚地面上的敌人锁向。</summary>
    /// <param name="actor">候选瞄准对象。</param>
    private static bool IsGroundTarget(Actor actor) =>
        !actor.isInAir() && !actor.isFlying() && actor.position_height <= .0001f && IsRollingGround(actor.current_tile);

    /// <summary>检查原版地块是否允许滚石通行。</summary>
    /// <param name="tile">原版地块，地图外为空。</param>
    internal static bool IsRollingGround(WorldTile tile) =>
        tile?.Type is { ground: true, block: false, wall: false, liquid: false, lava: false } &&
        tile.top_type?.wall != true;

    /// <summary>伤害和经过的地块都受正式任务许可约束。</summary>
    /// <param name="tile">本次要作用的地块。</param>
    private bool Allows(WorldTile tile) => tile != null && order.WorldScope?.Allows(Definition, tile) != false;

    /// <summary>取得实际接触点或敌人脚下的地块。</summary>
    /// <param name="point">地图平面上的位置。</param>
    private WorldTile TileAt(Vector2 point) => Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>锁定碎裂时点和位置，接下来只播放余势。</summary>
    /// <param name="at">实际碰撞或滚动终点时点。</param>
    /// <param name="point">接触点或力尽位置。</param>
    /// <param name="phase">发生的实际动作。</param>
    /// <param name="kind">导出窗口使用的事件种类。</param>
    /// <param name="target">实际碰到的人物编号。</param>
    private void BreakAt(float at, Vector3 point, string phase, EffectEventKind kind, long target = 0)
    {
        endAt = at;
        impact = point;
        Report(phase, point, at, forward, target, kind: kind, height: point.z);
    }

    /// <summary>退出后停止记录受击回执，并让共用施放回收画层。</summary>
    protected override void OnCancel() => stopped = true;
}
