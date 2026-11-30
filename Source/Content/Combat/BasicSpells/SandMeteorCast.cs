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

/// <summary>点选近处地面，从来向上方沿斜直线坠下一团压实的干砂。</summary>
/// <param name="order">正式受理给出的倍率及世界范围。</param>
/// <param name="appearance">砂体与碎砂的外观倍率及增长时长。</param>
internal sealed partial class SandMeteorCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SandMeteor", "element_root/earth",
        Cost, Range, Radius,
        target => new SandMeteorCast(target), ActiveAbilityTargetMode.Point)
    {
        Pattern = new("#d4a873")
        {
            Release = FallAt, Power = true, GroundContact = true, VisualScale = true, VisualGrowth = true,
            AimAtEnemies = true,
            Create = (_, aim, _, look, _) => new SandMeteorCast(aim, look),
            Results = [SpellResultKind.GroundContact, SpellResultKind.Damage],
        },
    };

    /// <summary>基础法术登记编号。</summary>
    internal const string AbilityId = "basic.sand_meteor";

    /// <summary>灵力费用、最大瞄准距离及触地冲砂半径。</summary>
    internal const float Cost = 5f, Range = 4f, Radius = .85f;

    /// <summary>起坠时点、正常下降时长、地表下降时的追查时限及碎砂寿命。</summary>
    internal const float FallAt = .14f, FallFor = .38f, FallLimit = .86f, ScatterFor = .34f;

    /// <summary>砂团的水平来路、初始高度、短边半径和前后两端的距离。</summary>
    internal const float Approach = 2.65f, DropHeight = 3.8f, BodyRadius = .23f, BodyLength = .62f;

    /// <summary>走通常减伤的基础土伤，以及脚点允许离地的最大高度。</summary>
    internal const float BaseDamage = 20f, GroundReach = .08f;

    /// <summary>入射线两端、向后的砂身长轴与本次实际平面来向。</summary>
    private Vector3 launch, landing, rear;
    private Vector2 direction;

    /// <summary>当前地表、出手时冻结的敌我规则及伤害请求。</summary>
    private AbilityHeightField terrain;
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;

    /// <summary>当前时点、首次触点与尚未回报的伤害数。</summary>
    private float time, impactAt = -1f;
    private Contact impact;
    private int pending;

    /// <summary>退出后忽略迟到的受击回报。</summary>
    private bool stopped;
    private SandMeteorDrawing drawing;

    /// <summary>砂团成形后可以脱离施术者自行坠完。</summary>
    protected override bool SurvivesSource => time >= FallAt;

    /// <summary>固定落点与来向，并铺出落点提示。</summary>
    /// <param name="input">受理时的地图坐标、施术者和攻击阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        terrain = ConstructedAbilityService.BodyTerrain;
        Vector2 aim = input.Target;
        launch = ReadLaunch(Source.current_position, Source.flip, aim, terrain, out landing, out direction);
        rear = (launch - landing).normalized * BodyLength;
        groundShape = BuildGroundShape(rear, BodyRadius);

        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Earth, damageOrigin: order.RuntimeData.DamageOrigin);
        drawing = Own(new SandMeteorDrawing(Root, (int)Id, appearance, FrontAt, TravelAt));
        Report("陨砂锁点", aim, 0f, direction, kind: EffectEventKind.Preparing, strength: Radius);
        Draw();
    }

    internal static Vector3 ReadLaunch(Vector2 source, bool right, Vector2 aim, AbilityHeightField terrain,
        out Vector3 landing, out Vector2 direction)
    {
        Vector2 approach = (aim - source).normalized;
        if (Mathf.Abs(approach.x) < .47f)
            approach = new Vector2((right ? 1f : -1f) * .54f, approach.y).normalized;

        Vector2 start = aim - approach * Approach;
        start = new Vector2(Mathf.Clamp(start.x, .7f, MapBox.width - .7f),
            Mathf.Clamp(start.y, .7f, MapBox.height - .7f));
        if (Mathf.Abs(aim.x - start.x) < .32f)
            start.x = aim.x + (aim.x < MapBox.width * .5f ? .5f : -.5f) * Approach;
        direction = (aim - start).normalized;
        float height = GroundAt(terrain, aim);
        landing = new Vector3(aim.x, aim.y, height + BodyRadius);
        return new Vector3(start.x, start.y, Mathf.Max(height, GroundAt(terrain, start)) + DropHeight + BodyRadius);
    }

    /// <summary>推进斜落，锁定首个触点，随后播放碎砂并等待伤害回报。</summary>
    /// <param name="elapsed">距受理经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        float previous = time;
        time = elapsed;
        if (impactAt < 0f)
        {
            terrain = ConstructedAbilityService.BodyTerrain;
            if (order.WorldScope?.IsValid() == false || !Allows(TileAt(landing)))
            {
                Cancel();
                return;
            }

            if (previous < FallAt && time >= FallAt)
                Note("陨砂起坠", launch, FallAt, EffectEventKind.Released);
            if (time > FallAt) Sweep(Mathf.Max(previous, FallAt), Mathf.Min(time, FallLimit));
            if (impactAt < 0f && time >= FallLimit)
            {
                Cancel();
                return;
            }
        }

        if (impactAt >= 0f && time >= impactAt + ScatterFor && pending == 0)
        {
            Note("陨砂散尽", impact.Point, time, EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>飞行前端沿固定直线加速，越过原落点后沿同一条线继续查找地表。</summary>
    /// <param name="at">本次施放内的时点。</param>
    private Vector3 FrontAt(float at) => Vector3.LerpUnclamped(launch, landing, TravelAt(at));

    /// <summary>前段由缓到快，过了原落点后保持末段速度。</summary>
    /// <param name="at">本次施放内的时点。</param>
    internal static float TravelAt(float at)
    {
        float progress = Mathf.Max(0f, (at - FallAt) / FallFor);
        return progress <= 1f ? progress * (.24f + .76f * progress) : 1f + 1.76f * (progress - 1f);
    }

    /// <summary>把沿线触点换回实际发生时刻。</summary>
    /// <param name="travel">触点在线上所处的进度。</param>
    private static float TimeAt(float travel) => FallAt + FallFor * (travel <= 1f
        ? 2f * travel / (.24f + Mathf.Sqrt(.24f * .24f + 3.04f * travel))
        : 1f + (travel - 1f) / 1.76f);

    private void Draw() => drawing.Draw(time, landing, rear, direction, terrain,
        order.WorldScope, AbilityId, impact, impactAt, Radius, 1f);

    /// <summary>只在开放地面首次触地时快照敌人，每个人物最多提交一份土伤。</summary>
    private void Land()
    {
        Vector2 centre = impact.Point;
        ReportResult(SpellResultKind.GroundContact, centre, direction);
        var seen = new HashSet<long>();
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, Radius, enemies).ToArray())
        {
            Vector2 point = actor.current_position;
            float height = actor.position_height;
            if (height > GroundReach || actor.isInAir() || actor.under_forces || actor.isAffectedByLiquid() ||
                !OpenPath(point) || !seen.Add(actor.id)) continue;

            long target = actor.id;
            Vector2 outward = (point - centre).normalized;
            if (!CombatDamageEffects.QueueContact(damage, target, new Vector3(point.x, point.y, height), 1f, result =>
            {
                pending--;
                if (stopped || Map != World.world || result.SettledCount == 0) return;
                if (result.HealthLost > 0)
                {
                    ReportResult(SpellResultKind.Damage, point, outward, target, result.HealthLost, height: height);
                    Report("陨砂受伤", point, impactAt, outward, target, result.HealthLost, result.ShieldAbsorbed,
                        EffectEventKind.Damage, height: height);
                }
                else if (result.ShieldAbsorbed > 0f)
                    Report("陨砂护盾吸收", point, impactAt, outward, target, shield: result.ShieldAbsorbed,
                        kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: height);
            })) continue;
            pending++;
            Report("陨砂触敌", point, impactAt, outward, target, kind: EffectEventKind.Contact, height: height);
        }
        if (pending == 0) Note("陨砂落空", impact.Point, impactAt, EffectEventKind.Marker);
    }

    /// <summary>记录真实触点与该处的离地高度，供实录按事件定位。</summary>
    /// <param name="phase">实际动作。</param><param name="point">实际世界坐标。</param>
    /// <param name="at">该动作的施放内时点。</param><param name="kind">实录事件类型。</param>
    /// <param name="strength">有作用范围时记录半径。</param>
    private void Note(string phase, Vector3 point, float at, EffectEventKind kind, float? strength = null) =>
        Report(phase, point, at, direction, kind: kind, strength: strength, height: point.z - GroundAt(point));

    /// <summary>中止时标记当前实际位置，共用入口回收画层。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (Finished || Map != World.world) return;
        Vector3 point = impactAt >= 0f ? impact.Point : time >= FallAt ? FrontAt(time) : landing - Vector3.forward * BodyRadius;
        Note("陨砂中止", point, time, EffectEventKind.Interrupted);
    }
}
