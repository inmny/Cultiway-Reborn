using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>锁住一个地面小圈，只在火柱冲到最高的一拍结算火伤。</summary>
/// <param name="order">本次实际倍率和任务允许的地块。</param>
/// <param name="scale">地面作用半径倍率。</param>
/// <param name="heightScale">命中高度倍率。</param>
/// <param name="hold">达到峰值后保持柱身的时间。</param>
/// <param name="warningSeconds">地面预警时间。</param>
/// <param name="visualScale">柱身和火冠的外观倍率。</param>
/// <param name="visualGrowth">从起焰开始逐渐长大的时间。</param>
/// <param name="scorchOnHit">实际扣血后是否留下附身灼烧。</param>
internal sealed class FirePillarCast(ActiveAbilityTarget order, float scale = 1f, float heightScale = 1f,
    float hold = 0f, float warningSeconds = FirePillarCast.WarningTime, float visualScale = 1f,
    float visualGrowth = 0f, bool scorchOnHit = false) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FirePillar", "element_root/fire",
        Cost, Range, Radius, target => new FirePillarCast(target), ActiveAbilityTargetMode.Point);

    /// <summary>供基础法术入口和录制工具使用的编号。</summary>
    internal const string AbilityId = "basic.fire_pillar";

    /// <summary>支付灵力、实际点选距离、作用半径与峰值离地高度。</summary>
    internal const float Cost = 6f, Range = 5.5f, Radius = 1.25f, PeakHeight = 3f;

    /// <summary>预警、起焰到峰值，以及峰值后断焰与余烬收完的世界秒数。</summary>
    internal const float WarningTime = .25f, RiseTime = .12f, BreakAfter = .09f, FinishAfter = .69f;

    /// <summary>受理时的落点、朝向和交战阵营。</summary>
    private Vector2 centre, direction;
    private Kingdom kingdom;
    private CombatTargeting.CastEnemies enemies;

    /// <summary>原版入口和四代入口共用的画法。</summary>
    private FirePillarDrawing drawing;

    /// <summary>记录实际出火与结算的拍子，负值表示该阶段还未发生。</summary>
    private float time, releaseAt = -1f, peakAt = -1f;

    /// <summary>仍待回报的受击数及本次施放的收尾状态。</summary>
    private int pending;
    private bool broken, interrupted;

    /// <summary>火伤入队以后，即使来源离场，余烬也会自然落完。</summary>
    protected override bool SurvivesSource => peakAt >= 0f;

    /// <summary>按正式施放给出的坐标锁定地面，立即显示实际作用圈。</summary>
    /// <param name="input">已受理的地面坐标和交战阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        centre = input.Target;
        direction = (centre - (Vector2)SpatialActorPose.Foot(Source)).normalized;
        kingdom = input.Opponents ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(Source.id, kingdom, order.Object?.getID() ?? 0L);
        drawing = Own(new FirePillarDrawing(Root, unchecked((int)Id),
            new SpellAppearance(visualScale, visualGrowth), ReportGrowth));
        Draw();
        Report("炎柱锁点", centre, 0f, direction, kind: EffectEventKind.Preparing, strength: Radius * scale);
    }

    /// <summary>推进预警、起焰和一次喷发，最后等受击回报与余烬散尽再回收。</summary>
    /// <param name="elapsed">施放以来经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (peakAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false)
            {
                Cancel();
                return;
            }

            if (releaseAt < 0f && time >= warningSeconds)
            {
                releaseAt = time;
                Report("炎柱起焰", centre, releaseAt, direction, kind: EffectEventKind.Released);
            }

            if (releaseAt >= 0f && time - releaseAt >= RiseTime)
            {
                if (!Allows(centre))
                {
                    Cancel();
                    return;
                }
                peakAt = time;
                Erupt();
            }
        }

        float age = time - peakAt;
        if (peakAt >= 0f && !broken && age >= BreakAfter + hold)
        {
            broken = true;
            Report("炎柱断焰", centre, time, direction, kind: EffectEventKind.Recovering);
        }
        if (peakAt >= 0f && age >= FinishAfter + hold && pending == 0)
        {
            Report("炎柱散尽", centre, time, direction, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        Draw();
    }

    /// <summary>把原施放的时点交给独立画法。</summary>
    private void Draw()
    {
        if (releaseAt < 0f)
        {
            drawing.Prepare(centre, scale, Mathf.Clamp01(time / warningSeconds));
            return;
        }
        float releaseAge = time - releaseAt;
        drawing.Draw(Map.camera, centre, scale, heightScale, time, Mathf.Clamp01(releaseAge / RiseTime), releaseAge,
            peakAt < 0f ? -1f : time - peakAt, hold);
    }

    /// <summary>沿用原施放的巨相生长和展幅记录。</summary>
    /// <param name="size">这一拍的巨相倍率。</param>
    /// <param name="height">这一拍的可见柱高。</param>
    /// <param name="span">地面映光的完整宽度。</param>
    private void ReportGrowth(float size, float height, float span)
    {
        Report("炎柱巨相生长", centre, time, direction, kind: EffectEventKind.Active, height: height, strength: size);
        Report("炎柱巨相展幅", centre, time, direction, kind: EffectEventKind.Active, strength: span);
    }

    /// <summary>验证锁点或人物脚下仍在本次任务允许的地块内。</summary>
    /// <param name="point">实际地图位置。</param>
    private bool Allows(Vector2 point)
    {
        WorldTile tile = Map.GetTileSimple(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && order.WorldScope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>只在喷发当拍采集圈内敌人，按实际脚点逐个查屏障并送入普通受击队列。</summary>
    private void Erupt()
    {
        Report("炎柱喷发", centre, peakAt, direction, kind: EffectEventKind.Active, strength: Radius * scale);
        GetHitEvent damage = FirePillarEffects.PrepareDamage(Source, order.RuntimeData.ResolveEffectScale(),
            order.RuntimeData.DamageOrigin);
        bool touched = false;
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, Radius * scale, enemies)
                     .Distinct().OrderBy(actor => actor.id).ToArray())
        {
            Vector3 foot = SpatialActorPose.Foot(actor);
            if (foot.z > PeakHeight * heightScale || !Allows(foot) || !(damage.Damage > 0f)) continue;
            touched |= Strike(damage, actor.id, foot);
        }

        if (!touched)
            Report("炎柱落空", centre, peakAt, direction);
    }

    /// <summary>从柱脚到受击脚点检查真实屏障，未被截住的火伤才交给护盾与抗性。</summary>
    /// <param name="damage">已经带来源、倍率和元素的标准伤害。</param>
    /// <param name="target">这名圈内敌人的编号。</param>
    /// <param name="foot">命中当拍的世界脚点，包含实际悬空高度。</param>
    private bool Strike(GetHitEvent damage, long target, Vector3 foot)
    {
        Vector2 outward = ((Vector2)foot - centre).normalized;
        if (FirePillarEffects.TryBlock(centre, foot, kingdom, Source.id, damage.Damage, out Vector3 point,
                out bool orbit))
        {
            Report(orbit ? "炎柱遭环火拦截" : "炎柱撞屏障", point, peakAt, outward, target,
                kind: EffectEventKind.Clash, height: point.z);
            return true;
        }

        if (!CombatDamageEffects.QueueContact(damage, target, foot, 1f, result =>
        {
            pending--;
            if (interrupted || Map != World.world || result.SettledCount == 0) return;
            if (result.HealthLost > 0)
            {
                Report("炎柱受伤", foot, peakAt, outward, target, result.HealthLost, result.ShieldAbsorbed,
                    EffectEventKind.Damage, height: foot.z);
                ReportResult(SpellResultKind.Damage, foot, outward, target, result.HealthLost);
                if (scorchOnHit && FirePillarEffects.Scorch(Map, target, damage))
                    Report("炎柱附身灼烧", foot, peakAt, outward, target, kind: EffectEventKind.Active);
            }
            else if (result.ShieldAbsorbed > 0f)
                Report("炎柱护盾吸收", foot, peakAt, outward, target, shield: result.ShieldAbsorbed,
                    kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: foot.z);
        })) return false;

        pending++;
        Report("炎柱触敌", foot, peakAt, outward, target, kind: EffectEventKind.Contact, height: foot.z);
        return true;
    }

    /// <summary>共同入口收回两张画布，同一世界内记录提前终止。</summary>
    protected override void OnCancel()
    {
        interrupted = true;
        if (!Finished && Map == World.world)
            Report("炎柱中止", centre, time, direction, kind: EffectEventKind.Interrupted);
    }
}
