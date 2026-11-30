using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从施术者脚下向四周推出一道贴地冲环，只在前缘碰到敌人脚下时结算。</summary>
/// <param name="order">本次施放的伤害倍率、敌对关系和任务边界。</param>
/// <param name="radiusScale">阵位对前缘最远距离的倍率。</param>
/// <param name="appearance">巨相的高度与折片展开节奏。</param>
/// <param name="targets">整阵选择只作用一次时共用的目标记录。</param>
/// <param name="relay">接过震环的友军。普通施放直接从施术者脚下出手。</param>
internal sealed class ChaosRingCast(ActiveAbilityTarget order, float radiusScale = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null, Actor relay = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ChaosRing", "element_root/entropy",
        7f, 0f, Radius, target => new ChaosRingCast(target), ActiveAbilityTargetMode.Self)
    {
        AiWeight = BasicSpellDefinition.NearbyWeight(Radius),
        Pattern = new("#ADA0C5")
        {
            RepeatSelf = true,
            Power = true,
            Scale = true,
            VisualScale = true,
            VisualGrowth = true,
            Once = true,
            Release = ReleaseAt,
            Results = [SpellResultKind.Damage],
            TransferReach = RelayReach,
            CanTransfer = CanRelay,
            Create = (input, request, part, look, shared) =>
                new ChaosRingCast(request, part.Slot.Scale, look, shared,
                    request.Object is Actor recipient && recipient != input.Source ? recipient : null),
        },
    };

    /// <summary>本术的稳定编号。</summary>
    private const string AbilityId = "basic.chaos_ring";

    /// <summary>递给友军的最远距离，单位为地块。</summary>
    private const float RelayReach = 6.5f;

    /// <summary>单道前缘能到达的最远距离，单位为地块。</summary>
    internal const float Radius = 4.5f;

    /// <summary>出手、减速、前缘到头和余纹收尽的世界时点。</summary>
    internal const float ReleaseAt = .14f, SlowAt = .27f, BaseSweepEnd = .50f, FadeTime = .25f;

    /// <summary>本阵位扫到的最远距离。</summary>
    private float Reach => Radius * radiusScale;

    /// <summary>扩圈沿用原来的减速位置，收窄时随内圈缩回。</summary>
    private float TurnRadius => SlowRadius * Mathf.Min(1f, radiusScale);

    /// <summary>前缘按原速度扫过外圈的结束时点。</summary>
    private float SweepEnd => SlowAt + (BaseSweepEnd - SlowAt) * (Reach - TurnRadius) / (Radius - SlowRadius);

    /// <summary>前缘结束后让余纹持续原来的时间。</summary>
    private float EndAt => SweepEnd + FadeTime;

    /// <summary>减速处的半径，以及贴地冲环触得到的最高脚点。</summary>
    internal const float SlowRadius = 2.6f, GroundReach = .20f;

    /// <summary>每名敌人送进常规抗性和护盾结算的基础混沌伤害。</summary>
    internal const float BaseDamage = 22f;

    /// <summary>前后两次采集的脚下位置和离地高度，以及本次已经入队的敌人。</summary>
    private Dictionary<long, Vector3> previousFeet = new(), currentFeet = new();
    private readonly HashSet<long> touched = new();

    /// <summary>当前负责把震环推出的人。</summary>
    private Actor LaunchActor => relay ?? Source;

    /// <summary>只供巨相折锋绘制读取的变化曲线。</summary>
    private readonly SpellAppearance crestAppearance = appearance;

    /// <summary>蓄势时跟随脚下，出手后固定的中心，以及已经推进到的时间。</summary>
    private Vector2 centre;
    private float time;
    private ChaosRingDrawing drawing;

    /// <summary>本次出手时确定的敌我关系与伤害。</summary>
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;

    /// <summary>正在等待的受击结果，以及是否已退出本次施放。</summary>
    private int pending;
    private bool stopped;

    /// <summary>离脚后的冲环在原地扫完，蓄势时随人物退出。</summary>
    protected override bool SurvivesSource => time >= ReleaseAt;

    /// <summary>只有站在许可地块上的友军可以代为传出震环。</summary>
    /// <param name="caster">支付灵力并承担伤害归属的施术者。</param>
    /// <param name="actor">拟接震环的人。</param>
    /// <param name="aim">这次施放的世界许可。</param>
    private static bool CanRelay(Actor caster, Actor actor, ActiveAbilityTarget aim) =>
        actor != null && actor != caster && actor.isAlive() && !actor.isInsideSomething() && !actor.isInMagnet() &&
        !actor.isInAir() && actor.position_height <= GroundReach && actor.current_tile != null &&
        ((Vector2)actor.current_position - (Vector2)caster.current_position).sqrMagnitude <= RelayReach * RelayReach &&
        SkillTargetRelationResolver.IsFriendly(caster, actor) && aim.WorldScope?.Allows(AbilityId, actor.current_tile) != false;

    /// <summary>从施术者或已选友军的实际脚下开始蓄势。</summary>
    /// <param name="input">正式入口提供的施术者及阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        centre = LaunchActor.current_position;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom);
        drawing = Own(new ChaosRingDrawing(Root, unchecked((int)Id), Reach, crestAppearance, Allows));
        if (Allows(centre)) CaptureFeet();
        Draw(0f);
        Report("震环蓄势", centre, 0f, Vector2.zero, kind: EffectEventKind.Preparing, strength: Reach);
    }

    /// <summary>先跟随脚下蓄势，再固定中心并扫过前缘，随后让余纹消退。</summary>
    /// <param name="elapsed">从正式受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        bool gathering = time < ReleaseAt;
        if (gathering) centre = LaunchActor.current_position;
        if (order.WorldScope?.IsValid() == false ||
            gathering && (!Allows(centre) || relay != null && !CanRelay(Source, relay, order)))
        {
            Cancel();
            return;
        }

        if (time < SweepEnd)
        {
            CaptureFeet();
            if (elapsed >= ReleaseAt)
            {
                if (time < ReleaseAt)
                {
                    damage = CombatDamageEffects.PrepareDamage(Source,
                        BaseDamage * order.RuntimeData.ResolveEffectScale(), new ElementComposition(entropy: 1f),
                        damageOrigin: order.RuntimeData.DamageOrigin);
                    Report("震环出手", centre, ReleaseAt, Vector2.zero, kind: EffectEventKind.Released, strength: Reach);
                }

                Sweep(Mathf.Max(time, ReleaseAt), Mathf.Min(elapsed, SweepEnd), elapsed);
                if (elapsed >= SweepEnd)
                {
                    Report("震环余纹", centre, SweepEnd, Vector2.zero, kind: EffectEventKind.Recovering);
                    if (touched.Count == 0) Report("震环落空", centre, SweepEnd, Vector2.zero);
                }
            }
        }

        if (elapsed >= EndAt && pending == 0)
        {
            time = elapsed;
            Report("震环收尽", centre, EndAt, Vector2.zero, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        if (time < EndAt) Draw(elapsed);
        time = elapsed;
    }

    /// <summary>画面和命中共用同一条贴地前缘。起势快，到外沿时减速。</summary>
    /// <param name="at">从受理起算的世界秒数。</param>
    private float FrontAt(float at) => FrontAt(at, Reach, TurnRadius, SweepEnd);

    internal static float FrontAt(float at, float reach, float turn, float sweepEnd) => at <= SlowAt
        ? turn * Mathf.InverseLerp(ReleaseAt, SlowAt, at)
        : Mathf.Lerp(turn, reach, Mathf.InverseLerp(SlowAt, sweepEnd, at));

    protected override bool Paint(Actor actor, SpriteRenderer renderer) =>
        actor == LaunchActor && SourceAlive && ChaosRingDrawing.PaintPose(renderer, time);

    private void Draw(float at) => drawing.Draw(centre, at, FrontAt(at), TurnRadius, SweepEnd, EndAt);

    /// <summary>用共用选敌入口采集脚点，外圈留出移动采样余地。</summary>
    private void CaptureFeet()
    {
        (previousFeet, currentFeet) = (currentFeet, previousFeet);
        currentFeet.Clear();
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, Reach + 3f, enemies))
        {
            if (touched.Contains(actor.id) || actor.isInAir()) continue;
            Vector2 point = actor.current_position;
            currentFeet[actor.id] = new Vector3(point.x, point.y, actor.position_height);
        }
    }

    /// <summary>把脚点在前后两次采集之间连起来，分别检查减速前后的实际相交。</summary>
    /// <param name="start">这次更新内开始扫过的时点。</param>
    /// <param name="end">这次更新内最后一个有效时点。</param>
    /// <param name="elapsed">本次采集脚点的时点。</param>
    private void Sweep(float start, float end, float elapsed)
    {
        foreach (var enemy in currentFeet)
        {
            Vector3 latest = enemy.Value;
            if (!previousFeet.TryGetValue(enemy.Key, out Vector3 prior))
            {
                if (elapsed == end && Mathf.Abs(((Vector2)latest - centre).magnitude - FrontAt(end)) < .00001f)
                    TryContact(enemy.Key, latest, end);
                continue;
            }

            if (start <= SlowAt && SweepFoot(enemy.Key, prior, latest, start, Mathf.Min(end, SlowAt), elapsed))
                continue;
            if (end > SlowAt)
                SweepFoot(enemy.Key, prior, latest, Mathf.Max(start, SlowAt), end, elapsed);
        }
    }

    /// <summary>求脚点到圆心的距离等于前缘半径的时点，再核对该处的高度与地块许可。</summary>
    /// <param name="target">正在检查的敌人编号。</param>
    /// <param name="prior">上次采集的脚点。</param>
    /// <param name="latest">本次采集的脚点。</param>
    /// <param name="start">本段起点时刻。</param>
    /// <param name="end">本段终点时刻。</param>
    /// <param name="elapsed">本次采集脚点的时点。</param>
    private bool SweepFoot(long target, Vector3 prior, Vector3 latest, float start, float end, float elapsed)
    {
        Vector3 before = Vector3.Lerp(prior, latest, Mathf.InverseLerp(time, elapsed, start));
        Vector3 after = Vector3.Lerp(prior, latest, Mathf.InverseLerp(time, elapsed, end));
        if (Mathf.Min(before.z, after.z) > GroundReach) return false;

        if (before.z > GroundReach || after.z > GroundReach)
        {
            float lands = Mathf.InverseLerp(before.z, after.z, GroundReach);
            Vector3 foot = Vector3.Lerp(before, after, lands);
            foot.z = GroundReach;
            float at = Mathf.Lerp(start, end, lands);
            if (before.z > GroundReach)
            {
                before = foot;
                start = at;
            }
            else
            {
                after = foot;
                end = at;
            }
        }

        var (first, second) = Crossings((Vector2)before - centre, (Vector2)(after - before), FrontAt(start), FrontAt(end));
        return Reach(first) || Reach(second);

        bool Reach(double fraction)
        {
            if (fraction < -.0000001d || fraction > 1.0000001d) return false;
            return TryContact(target, Vector3.Lerp(before, after, (float)fraction),
                Mathf.Lerp(start, end, (float)fraction));
        }
    }

    /// <summary>在半径匀速增长的一段内，按先后求脚点与前缘的两个可能交点。</summary>
    /// <param name="offset">脚点起始位置相对圆心的偏移。</param>
    /// <param name="step">脚点在这一段内的位移。</param>
    /// <param name="start">本段开始时的半径。</param>
    /// <param name="end">本段结束时的半径。</param>
    internal static (double First, double Second) Crossings(Vector2 offset, Vector2 step, float start, float end)
    {
        const double none = double.PositiveInfinity;
        double growth = (double)end - start;
        double constant = (double)offset.x * offset.x + (double)offset.y * offset.y - (double)start * start;
        double slope = (double)offset.x * step.x + (double)offset.y * step.y - start * growth;
        double curve = (double)step.x * step.x + (double)step.y * step.y - growth * growth;
        if (Math.Abs(curve) < 1e-12d)
            return Math.Abs(slope) < 1e-12d
                ? (Math.Abs(constant) < 1e-12d ? 0d : none, none)
                : (-constant / (2d * slope), none);

        double discriminant = slope * slope - curve * constant;
        if (discriminant < 0d) return (none, none);
        double root = Math.Sqrt(discriminant);
        double numerator = -slope - (slope >= 0d ? root : -root);
        if (numerator == 0d) return (0d, none);
        double first = numerator / curve, second = constant / numerator;
        return (Math.Min(first, second), Math.Max(first, second));
    }

    /// <summary>本图内符合任务许可的位置才会画出前缘或承接伤害。</summary>
    /// <param name="point">实际地面位置。</param>
    private bool Allows(Vector2 point)
    {
        WorldTile tile = Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && order.WorldScope?.Allows(Definition, tile) != false;
    }

    /// <summary>每个敌人接触后只入队一次，观察记录分开标注接触和实际扣血或吸收。</summary>
    /// <param name="target">与前缘相交的敌人编号。</param>
    /// <param name="foot">实际相交的脚点与离地高度。</param>
    /// <param name="at">从受理到接触的世界秒数。</param>
    private bool TryContact(long target, Vector3 foot, float at)
    {
        Vector2 point = foot;
        if (foot.z > GroundReach || !Allows(point) || targets?.CanAffect(target) == false) return false;
        Vector2 outward = (point - centre).normalized;
        if (!CombatDamageEffects.QueueContact(damage, target, foot, 1f, result =>
        {
            pending--;
            if (stopped || Map != World.world || result.SettledCount == 0) return;
            if (result.HealthLost > 0)
            {
                Report("震环受伤", point, at, outward, target, result.HealthLost, result.ShieldAbsorbed,
                    EffectEventKind.Damage, height: foot.z);
                ReportResult(SpellResultKind.Damage, point, outward, target, result.HealthLost, height: foot.z);
            }
            else if (result.ShieldAbsorbed > 0f)
                Report("震环护盾吸收", point, at, outward, target, shield: result.ShieldAbsorbed,
                    kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: foot.z);
        })) return false;

        touched.Add(target);
        targets?.Mark(target);
        pending++;
        Report("震环触敌", point, at, outward, target, kind: EffectEventKind.Contact, height: foot.z);
        return true;
    }

    /// <summary>退出时收回画层，仍处在原世界时记录提前中止。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && Map == World.world)
            Report("震环中止", centre, time, Vector2.zero, kind: EffectEventKind.Interrupted);
    }
}
