using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在锁定的实地撑起斜岩，只对撑足当拍接地的敌人结算一次土伤。</summary>
internal sealed class PillarFlakeCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.PillarFlake", "element_root/earth",
        Cost, Range, Radius, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#d9b07a")
        {
            TileCentre = true, GroundContact = true, Scale = true, Once = true,
            VisualScale = true, VisualGrowth = true,
            Release = Windup, Effect = Windup + RiseFor, Power = true,
            Results = [SpellResultKind.GroundContact, SpellResultKind.Damage],
            Create = (input, target, part, look, shared) =>
                Create(input, target, look, part.Slot.Scale, shared),
        },
    };

    /// <summary>基础法术登记编号。</summary>
    internal const string AbilityId = "basic.pillar_flake";

    /// <summary>灵力费用、最远点选距离及脚点作用半径。距离以地格计。</summary>
    internal const float Cost = 5f, Range = 5f, Radius = .60f;

    /// <summary>距受理开始顶起的时点、顶起所用时间、完整岩片的停顿及碎落时长。</summary>
    internal const float Windup = .20f, RiseFor = .13f, HoldFor = .10f, FallFor = .32f;

    /// <summary>交给常规抗性和护盾处理的基础土伤，以及脚点判定的浮点容差。</summary>
    internal const float BaseDamage = 12f;
    private const float GroundTolerance = .0001f;

    /// <summary>受理时的任务许可和伤害倍率，以及真正锁住的原版地格。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly WorldTile tile;
    /// <summary>按阵位取得的外观曲线、实际脚点半径和同阵已结算的人物。</summary>
    private readonly SpellAppearance appearance;
    private readonly float radius;
    private readonly SpellPatternTargets targets;

    /// <summary>固定的地格中心、施放起点、画面倾向及敌我规则。</summary>
    private Vector2 centre, origin, direction;
    private Kingdom kingdom;
    private CombatTargeting.CastEnemies enemies;

    /// <summary>原版画层和经伤害回执确认的脚点。</summary>
    private PillarFlakeDrawing drawing;
    private readonly List<(Vector2 Point, float At)> confirmed = new();

    /// <summary>已推进的时间、撑足时间、断裂时间、待回报的伤害数与回收标记。</summary>
    private float time, impactAt = -1f, fractureAt = -1f;
    private int pending;
    private bool stopped;

    /// <summary>锁下实际原版地格，后续始终取这格的中心。</summary>
    /// <param name="order">点选、任务许可和伤害倍率。</param>
    /// <param name="tile">核对过的干地。</param>
    /// <param name="appearance">本阵位外观的目标大小与生长时间。</param>
    /// <param name="scale">实际伤害半径倍率。</param>
    /// <param name="targets">各阵位共享的人物结算记录。</param>
    private PillarFlakeCast(ActiveAbilityTarget order, WorldTile tile, SpellAppearance appearance,
        float scale, SpellPatternTargets targets)
    {
        this.order = order;
        this.tile = tile;
        this.appearance = appearance;
        radius = Radius * scale;
        this.targets = targets;
    }

    /// <summary>供正式登记在支付之前核对点选。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">原始点选及任务许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) =>
        LockTile(source, target) != null;

    /// <summary>从同一套点选规则建立一次独立施放。</summary>
    /// <param name="input">正式入口送来的施术者和交战资料。</param>
    /// <param name="target">原始点选及任务许可。</param>
    internal static PillarFlakeCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        Create(input, target, default, 1f, null);

    /// <summary>阵式仍使用原术的干地、距离和挡面检查。</summary>
    private static PillarFlakeCast Create(PixelWorldCastInput input, ActiveAbilityTarget target,
        SpellAppearance appearance, float scale, SpellPatternTargets targets) =>
        LockTile(input.Source, target) is { } tile ? new PillarFlakeCast(target, tile, appearance, scale, targets) : null;

    /// <summary>只锁近处开放干地，并沿实际脚下到格心检查墙和屏障。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">实际点选与任务许可。</param>
    private static WorldTile LockTile(Actor source, in ActiveAbilityTarget target)
    {
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || target.Object != null ||
            target.WorldScope?.IsValid() == false) return null;

        Vector2 point = target.Position, foot = SpatialActorPose.Foot(source);
        if (!((point - foot).sqrMagnitude <= Range * Range)) return null;
        WorldTile tile = TileAt(map, point);
        if (!IsDry(tile, target) || (foot - (Vector2)tile.posV3).sqrMagnitude > Range * Range) return null;

        return IsExposed(map, foot, tile.posV3, target, target.AttackKingdom ?? source.kingdom, source.id)
            ? tile : null;
    }

    /// <summary>固定格心和倾向，粗砾先在地面压暗。</summary>
    /// <param name="input">来源朝向和本次攻击阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        centre = tile.posV3;
        origin = SpatialActorPose.Foot(Source);
        direction = (centre - origin).normalized;
        if (direction == Vector2.zero) direction = input.Right ? Vector2.right : Vector2.left;
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(Source.id, kingdom);
        bool leanRight = Mathf.Abs(direction.x) > .12f ? direction.x > 0f : input.Right;
        drawing = Own(new PillarFlakeDrawing(Root, centre, leanRight, unchecked((int)Id), appearance, radius));
        Report("起砾压地", centre, 0f, direction, kind: EffectEventKind.Preparing, strength: radius);
        drawing.Draw(0f, 0f, -1f, time, confirmed);
    }

    /// <summary>地面仍有效才继续顶岩。撑足的一拍结算，之后只保留碎落画面。</summary>
    /// <param name="elapsed">受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;

        float previous = time;
        time = elapsed;
        if (order.WorldScope?.IsValid() == false || !ReferenceEquals(tile, TileAt(Map, centre)) ||
            !IsDry(tile, order))
        {
            Cancel();
            return;
        }

        if (impactAt < 0f)
        {
            if (!IsExposed(Map, origin, centre, order, kingdom, Source.id))
            {
                Cancel();
                return;
            }
            if (previous < Windup && time >= Windup)
                Report("起砾撑起", centre, time, direction, kind: EffectEventKind.Released);
            if (time >= Windup + RiseFor)
            {
                impactAt = time;
                Strike();
            }
        }

        float hold = appearance.Target > 1f ? .32f : HoldFor;
        float fall = appearance.Target > 1f ? .58f : FallFor;
        if (impactAt >= 0f && fractureAt < 0f && time >= impactAt + hold)
        {
            fractureAt = time;
            Report("起砾内碎", centre, time, direction, kind: EffectEventKind.Recovering);
        }
        if (fractureAt >= 0f && time >= fractureAt + fall && pending == 0)
        {
            Report("起砾收尽", centre, time, direction, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        float fracture = fractureAt < 0f ? -1f : Mathf.Clamp01((time - fractureAt) / fall);
        drawing.Draw(Mathf.Clamp01(time / Windup), Mathf.InverseLerp(Windup, Windup + RiseFor, time),
            fracture, time, confirmed);
    }

    /// <summary>在实际生效时采集敌人脚点。去重后沿用正式受击队列和扣血回执。</summary>
    private void Strike()
    {
        Report("起砾生效", centre, impactAt, direction, kind: EffectEventKind.Active, strength: radius);
        ReportResult(SpellResultKind.GroundContact, centre, direction);
        GetHitEvent hit = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Earth, damageOrigin: order.RuntimeData.DamageOrigin);
        var seen = new HashSet<long>();
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, radius, enemies).ToArray())
        {
            Vector3 foot = SpatialActorPose.Foot(actor);
            float height = GroundHeight(actor, foot);
            if (!HasFooting(actor, height) ||
                !IsDry(TileAt(Map, foot), order) || !IsExposed(Map, centre, foot, order, kingdom, Source.id) ||
                targets?.CanAffect(actor.id) == false || !seen.Add(actor.id)) continue;

            long target = actor.id;
            if (!CombatDamageEffects.QueueContact(hit, target, foot, 1f, result =>
            {
                pending--;
                if (stopped || Map != World.world || result.SettledCount == 0) return;
                if (result.HealthLost > 0)
                {
                    ReportResult(SpellResultKind.Damage, foot, direction, target, result.HealthLost, height: height);
                    confirmed.Add((foot, time));
                    Report("起砾受伤", foot, impactAt, direction, target, result.HealthLost,
                        result.ShieldAbsorbed, EffectEventKind.Damage, height: height);
                }
                else if (result.ShieldAbsorbed > 0f)
                    Report("起砾护盾吸收", foot, impactAt, direction, target, shield: result.ShieldAbsorbed,
                        kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: height);
            })) continue;

            targets?.Mark(target);
            pending++;
            Report("起砾触敌", foot, impactAt, direction, target, kind: EffectEventKind.Contact, height: height);
        }
        if (pending == 0) Report("起砾落空", centre, impactAt, direction);
    }

    /// <summary>查当前地表及任务许可。只排除不能起岩的地格，不写入地块。</summary>
    /// <param name="tile">实际脚下或选中的原版格。</param>
    /// <param name="order">本次任务许可。</param>
    internal static bool IsDry(WorldTile tile, in ActiveAbilityTarget order) =>
        !IsBlocked(tile, order) && tile.main_type is { ground: true, liquid: false, lava: false } &&
        tile.Type is { ground: true, liquid: false, lava: false, damage_units: false, walk_multiplier: > 0f };

    /// <summary>原版硬地、建筑及任务禁止格遮挡通路。</summary>
    /// <param name="tile">当前检查的原版格。</param>
    /// <param name="order">本次任务许可。</param>
    private static bool IsBlocked(WorldTile tile, in ActiveAbilityTarget order) =>
        tile == null || tile.Type is { block: true } or { wall: true } or { mountains: true } ||
        tile.top_type is { block: true } or { wall: true } || tile.building?.isAlive() == true ||
        order.WorldScope?.Allows(AbilityId, tile) == false;

    /// <summary>沿地表查实际挡面。用共用扫掠检查硬格，用共用高度入口检查敌方屏障。</summary>
    /// <param name="map">本次施放所在世界。</param>
    /// <param name="from">通路的真实平面起点。</param>
    /// <param name="to">通路的真实平面终点。</param>
    /// <param name="order">本次任务许可。</param>
    /// <param name="kingdom">本次攻击阵营。</param>
    /// <param name="source">施术者编号。</param>
    internal static bool IsExposed(MapBox map, Vector2 from, Vector2 to, in ActiveAbilityTarget order,
        Kingdom kingdom, long source)
    {
        Vector3 start = new(from.x, from.y, .03f), end = new(to.x, to.y, .03f);
        var first = new AbilityCapsule(0, start, start, 0f, null);
        var last = new AbilityCapsule(0, end, end, 0f, null);
        for (int row = Mathf.CeilToInt(Mathf.Min(from.y, to.y)) - 1; row <= Mathf.FloorToInt(Mathf.Max(from.y, to.y)); row++)
        for (int column = Mathf.CeilToInt(Mathf.Min(from.x, to.x)) - 1; column <= Mathf.FloorToInt(Mathf.Max(from.x, to.x)); column++)
        {
            if (!IsBlocked(map.GetTile(column, row), order)) continue;
            Vector3 centre = new(column + .5f, row + .5f, .5f);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: Vector3.one * .5f);
            if (AbilityPairSweep.Find(first, last, cell, cell, out _, out _, out _)) return false;
        }
        return !ConstructedAbilityService.TryClipSweepRay(start, end, kingdom, source, out _);
    }

    /// <summary>从平面坐标读取真正覆盖该点的原版地格。</summary>
    /// <param name="map">施放所在世界。</param>
    /// <param name="point">真实平面位置。</param>
    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    internal static float GroundHeight(Actor actor, Vector3 foot) =>
        Mathf.Max(0f, foot.z) + Mathf.Max(0f, actor.move_jump_offset.y);

    internal static bool HasFooting(Actor actor, float height) =>
        height <= GroundTolerance && !actor.isInAir() && !actor.under_forces && !actor.isAffectedByLiquid();

    /// <summary>中途失去支点时撤掉本次画层，并忽略已经退出的伤害回执。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && Map == World.world)
            Report("起砾中止", centre, time, direction, kind: EffectEventKind.Interrupted);
    }
}
