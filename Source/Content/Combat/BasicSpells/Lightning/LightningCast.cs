using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Visuals;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells.Lightning;

/// <summary>一次落雷的已锁定位置、接触结果与该点的独立画面。</summary>
internal sealed class LightningPoint(Vector2 centre, float at, int seed, LightningDrawing drawing, LightningWater water,
    float radius, float power, int index)
{
    /// <summary>落点锁定后使用的地面坐标、时点和绘制种子。</summary>
    internal readonly Vector2 Centre = centre;
    internal readonly float At = at;
    internal readonly int Seed = seed, Index = index;
    /// <summary>取用本点的画布和预告过的水路。</summary>
    internal readonly LightningDrawing Drawing = drawing;
    internal readonly LightningWater Water = water;
    internal readonly float Radius = radius, Power = power;
    /// <summary>独立于实际伤害范围的雷柱外观与云口高度。</summary>
    internal float SkyHeight => Drawing.Height;
    /// <summary>各落点独立结算时，仍只对同一人结算一次。</summary>
    internal readonly HashSet<long> Affected = new();
    /// <summary>各盾面的实际接触，以及真正被波及的建筑位置。</summary>
    internal readonly List<Vector3> Shields = new();
    /// <summary>原版地块改动和建筑受伤的回执，以及接收回执的时点。</summary>
    internal readonly List<(SurfaceScorch Result, float At)> Scorches = new();
    internal readonly List<(BuildingStrikeResult Result, float At)> DamagedBuildings = new();
    /// <summary>主闪实际接通的时点和真正抵达地面的作用比例。</summary>
    internal float Flashed = -1f, GroundFraction;
}

/// <summary>把定点接通、逐格传导和各落点的确认结果交给同一游戏时间轴。</summary>
internal sealed class LightningCast(LightningSpec spec, ActiveAbilityTarget order, GroundHazardAffix groundAffix = null,
    SpellPatternPlan district = null) : PixelWorldCast
{
    private const string Operation = "lightning.strike";
    private const float WaveGap = .37f, GroundHeight = .28f;
    private static readonly Vector2[] Neighbourhood =
        [Vector2.zero, new(-8f, 4.5f), new(7.5f, -4.5f), new(-3.5f, 9f), new(5f, -9f)];

    private readonly List<LightningPoint> points = new();
    private readonly HashSet<long> injured = new();
    private readonly HashSet<Vector2Int> wetCells = new();
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;
    private Vector2 aim, direction;
    private Kingdom kingdom;
    private long namedTarget;
    /// <summary>只在天鼓使用的上空云层。</summary>
    private LightningStormDrawing storm;
    private long sourceId;
    private float time = -1f, fade = -1f;
    private bool released;
    private int pending;
    private float lastFlash;

    /// <summary>蓄势失去来源也会淡出，出手后的独立落点继续结算。</summary>
    protected override bool SurvivesSource => true;

    /// <summary>固定所有落点。预告亮起后不会追随目标。</summary>
    protected override void Begin(PixelWorldCastInput input)
    {
        aim = input.Target;
        direction = district?.Forward ?? (aim - Source.current_position).normalized;
        if (direction.sqrMagnitude < .5f) direction = Source.flip ? Vector2.right : Vector2.left;
        kingdom = input.Opponents ?? Source.kingdom;
        sourceId = Source.id;
        namedTarget = order.Object?.getID() ?? 0;
        enemies = new CombatTargeting.CastEnemies(sourceId, kingdom, namedTarget);
        Vector2 side = new(-direction.y, direction.x);
        if (district != null)
        {
            foreach (SpellPatternPart part in district.Parts)
                AddPoint(part.Slot.Point, part.Slot.Delay, part.Slot.Scale, part.Slot.Power, part.Slot.Index,
                    new SpellAppearance(district.Recipe.Appearance(part.Slot), district.Recipe.VisualGrowth));
        }
        else
        {
            for (int index = 0; index < spec.Points; index++)
            {
                Vector2 offset = Neighbourhood[index];
                AddPoint(aim + direction * offset.x + side * offset.y, index >= 3 ? WaveGap : 0f, 1f, 1f, index,
                    new SpellAppearance(1f, 0f));
            }
        }

        if ((district?.Recipe.Prelude ?? spec.Points > 1) && points.Count > 0)
            storm = Own(new LightningStormDrawing(Root, points, spec.Windup));
    }

    /// <summary>在阵位附近挑选地面敌人，受理后只保留其当时所在的落点。</summary>
    internal static Actor SelectDistrictTarget(Actor source, SpellPattern recipe, in ActiveAbilityTarget target,
        Vector2 point, float reach, HashSet<long> assigned)
    {
        var scope = target.WorldScope;
        var enemies = new CombatTargeting.CastEnemies(source.id, target.AttackKingdom ?? source.kingdom);
        return CombatTargeting.EnemiesAround(point, recipe.TargetRadius > 0f ? recipe.TargetRadius : 3f, enemies)
            .Where(actor => !assigned.Contains(actor.id) && actor.position_height <= GroundHeight &&
                (actor.current_position - source.current_position).sqrMagnitude <= reach * reach &&
                actor.current_tile != null && scope?.Allows(recipe.Spell, actor.current_tile) != false &&
                scope?.Allows(Operation, actor.current_tile) != false)
            .OrderBy(actor => (actor.current_position - point).sqrMagnitude)
            .ThenBy(actor => actor.id)
            .FirstOrDefault();
    }

    /// <summary>每个点共用真实触地和浅水通路，并保留各自大小、落雷时机。</summary>
    private void AddPoint(Vector2 point, float delay, float scale, float power, int index, SpellAppearance appearance)
    {
        if (!Permitted(point)) return;
        float radius = spec.Radius * scale;
        float at = spec.Windup + delay;
        var water = spec.Water || district?.Recipe.Conduct == true
            ? new LightningWater(Map, point, order.WorldScope, district == null ? LightningWater.Steps : 16) : null;
        var drawing = Own(new LightningDrawing(Root, point, spec.Height, radius,
            water?.Preview.Count > 0 ? water.Reach : 0, appearance));
        points.Add(new LightningPoint(point, at, unchecked((int)(Id * 53) + index * 719), drawing, water, radius, power, index));
        lastFlash = Mathf.Max(lastFlash, at);
        Report("落点锁定", point, 0f, direction, kind: EffectEventKind.Preparing, strength: radius);
    }

    /// <summary>蓄势期间因受击或其它失败撤销预告。</summary>
    internal void Interrupt()
    {
        if (released || fade >= 0f) return;
        fade = Mathf.Max(0f, time);
        Report("引雷中断", aim, fade, direction, kind: EffectEventKind.Interrupted);
    }

    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (order.WorldScope?.IsValid() == false) { Complete(); return; }
        if (!SourceAlive && !released) Interrupt();

        if (fade < 0f && !released && time >= spec.Windup)
        {
            if (points.Count == 0 || district == null && !LightningSkills.Release(Source.GetExtend(), spec, groundAffix?.Cost ?? 0f))
                Interrupt();
            else
            {
                released = true;
                damage = CombatDamageEffects.PrepareDamage(Source, spec.Damage * order.RuntimeData.ResolveEffectScale(),
                    ElementComposition.Static.Lightning, damageOrigin: order.RuntimeData.DamageOrigin);
            }
        }

        foreach (LightningPoint point in points)
        {
            if (released && point.Flashed < 0f && time >= point.At)
            {
                if (Permitted(point.Centre)) Connect(point);
                else point.Flashed = time;
            }

            LightningWater water = point.Water;
            float age = time - point.Flashed;
            if (water?.Advancing == true && !water.Done)
                while (!water.Done && age >= water.NextAge) Conduct(point, water);

            point.Drawing.Draw(point, time, point.Radius, fade, point.At > spec.Windup);
        }

        storm?.Draw(time, fade);

        float end = (district != null ? lastFlash : spec.Windup + (spec.Points > 1 ? WaveGap : 0f)) +
            (spec.Water ? .73f : .44f);
        if (fade >= 0f && time - fade >= .17f || released && time >= end && pending == 0 &&
            points.TrueForAll(p => time - p.Flashed >= .38f && (p.Water?.Advancing != true || p.Water.Done)))
            Complete();
    }

    /// <summary>防护与接地共用实际会消耗的雷力，范围伤害只在抵达地面后发布。</summary>
    private void Connect(LightningPoint point)
    {
        point.Flashed = time;
        float power = damage.Damage * point.Power;
        if (!(power > 0f)) return;
        Report("主闪接通", point.Centre, time, direction, kind: EffectEventKind.Active);
        if (point.SkyHeight > spec.Height)
            Report("云脊开叉", point.Centre, time, direction, kind: EffectEventKind.Active, height: point.SkyHeight);
        float remaining = ConstructedAbilityService.ConductOverhead(point.Centre, spec.Height, kingdom, sourceId, power,
            (spot, absorbed) =>
            {
                point.Shields.Add(spot);
                Report("顶向挡雷", spot, time, direction, shield: absorbed, kind: EffectEventKind.Clash,
                    strength: absorbed, height: spot.z);
            });
        Vector3 contact = remaining > 0f ? point.Centre : point.Shields[point.Shields.Count - 1];
        SpatialCombatFeedback.Sound(CombatContactFeedback.Lightning, contact);
        if (remaining <= 0f) return;

        point.GroundFraction = Mathf.Clamp01(remaining / power);
        point.Drawing.CaptureSurface(Map, point.Radius, order.WorldScope);
        Report("雷击接地", point.Centre, time, direction, kind: EffectEventKind.Contact, strength: point.Radius);
        ReportResult(SpellResultKind.GroundContact, point.Centre, direction, group: point.Index);
        foreach (Actor target in CombatTargeting.EnemiesAround(point.Centre, point.Radius, enemies))
            if (Grounded(target)) Strike(point, target, point.GroundFraction * point.Power);

        if (groundAffix != null)
        {
            var groundDamage = damage;
            if (groundAffix.Fire) groundDamage.Element = ElementComposition.Static.Fire;
            EventSystemHub.Publish(new CombatGroundHazard(groundAffix, Map, Definition, Id, sourceId, kingdom,
                namedTarget, point.Centre, direction, new CombatFootprint(direction, 1f), point.Radius, groundDamage,
                point.GroundFraction * point.Power, point.Seed, order.WorldScope, Operation));
        }

        point.Water?.Start();
        bool broad = district != null || spec.Points > 1;
        EventSystemHub.Publish(new CombatSurfaceStrike(Map, sourceId, kingdom, point.Centre, point.Radius,
            broad ? remaining * .6f : 0f, point.GroundFraction, broad, point.Seed, order.WorldScope, Operation,
            scorch =>
            {
                point.Scorches.Add((scorch, time));
                Report("地块灼痕", scorch.Cell, time, direction, kind: EffectEventKind.WorldResult, strength: scorch.Stage);
            },
            hit =>
            {
                point.DamagedBuildings.Add((hit, time));
                Report("建筑受雷", hit.Contact, time, direction, hit.Id, health: hit.Lost, kind: EffectEventKind.WorldResult);
            }));
    }

    /// <summary>沿已经进入范围的浅水取本拍受击，亮面使用同批格子。</summary>
    private void Conduct(LightningPoint point, LightningWater water)
    {
        wetCells.Clear();
        water.Advance(wetCells);
        if (wetCells.Count == 0) return;
        if (water.VisibleStep > 0 && SourceAlive) LightningSkills.LearnWater(Source.GetExtend());
        Report("浅水导通", point.Centre, time, direction, kind: EffectEventKind.WorldResult, strength: wetCells.Count);
        if (ObservesResults)
            foreach (Vector2Int cell in wetCells)
                ReportResult(SpellResultKind.WaterReached, (Vector2)cell + Vector2.one * .5f, direction,
                    amount: water.VisibleStep, group: point.Index);
        foreach (Actor target in CombatTargeting.EnemiesAround(point.Centre, water.Reach + 1.5f, enemies))
            if (Grounded(target) && wetCells.Contains(LightningWater.CellOf(target.current_position)))
                Strike(point, target, point.GroundFraction * point.Power * .58f);
    }

    private bool Grounded(Actor actor) => actor.position_height <= GroundHeight && Permitted(actor.current_position);

    private bool Permitted(Vector2 point)
    {
        var cell = LightningWater.CellOf(point);
        WorldTile tile = Map.GetTileSimple(cell.x, cell.y);
        return tile != null && order.WorldScope?.Allows(Operation, tile) != false;
    }

    /// <summary>按词条决定多处雷击能否重复命中，确认实际受伤才尝试打断。</summary>
    private void Strike(LightningPoint point, Actor target, float scale)
    {
        long targetId = target.id;
        var affected = district?.Recipe.Overlap == SpellPatternOverlap.Independent ? point.Affected : injured;
        if (!affected.Add(targetId)) return;
        Vector2 location = target.current_position;
        float struck = time;
        if (CombatDamageEffects.QueueContact(damage, targetId, location, scale, result =>
            {
                pending--;
                if (result.SettledCount == 0) return;
                if (result.HealthLost > 0)
                {
                    Report("实际受击", location, struck, direction, targetId, result.HealthLost, result.ShieldAbsorbed,
                        EffectEventKind.Damage);
                    ReportResult(SpellResultKind.Damage, location, direction, targetId, result.HealthLost, point.Index);
                }
                else if (result.ShieldAbsorbed > 0f)
                    Report("个人护体", location, struck, direction, targetId, shield: result.ShieldAbsorbed,
                        kind: EffectEventKind.Clash);

                if (spec.Interrupt && result.HealthLost > 0 && ConstructedAbilityService.InterruptPreparing(Map.units.get(targetId)))
                    Report("截断蓄势", location, struck, direction, targetId, kind: EffectEventKind.Interrupted);
            })) pending++;
        else affected.Remove(targetId);
    }

    /// <summary>重心先收后压，严格使用原版整身姿态。</summary>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !SourceAlive || renderer.sprite == null) return false;
        float second = storm?.SecondAt ?? spec.Windup;
        bool gathersAgain = fade < 0f && second > spec.Windup && time >= spec.Windup + .13f;
        float finish = fade >= 0f ? fade : gathersAgain ? second : spec.Windup;
        float recovery = 1f - Mathf.Clamp01((time - finish) / .22f);
        if (recovery <= 0f) return false;
        float gathering = gathersAgain ? Mathf.InverseLerp(spec.Windup + .13f, second, time) : Mathf.Clamp01(time / spec.Windup);
        float load = Mathf.Sin(gathering * Mathf.PI);
        float strike = fade < 0f ? Mathf.InverseLerp(finish - .06f, finish, time) : 0f;
        bool right = Mathf.Abs(direction.x) > .01f ? direction.x > 0f : Source.flip;
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float bodyHeight = renderer.sprite.bounds.size.y * scale;
        FormNativeSpriteDeformation.SetAction(renderer,
            new Vector3((.16f * strike - .13f * load) * recovery * (right ? 1f : -1f), 0f, -.18f * strike * recovery),
            bodyHeight * .65f, renderer.transform.position, scale, null, Vector2.zero, flipX: right);
        return true;
    }
}
