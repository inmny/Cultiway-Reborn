using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在固定落点聚起低雾，只有向外推进的前缘会伤到敌人。</summary>
/// <param name="order">正式受理的目标、伤害倍率和任务边界。</param>
/// <param name="widthScale">本阵位真实雾区的半径倍率。</param>
/// <param name="appearance">雾底和离地雾体的外观倍率与生长时间。</param>
/// <param name="targets">选择整阵只作用一次时，各阵位共用的受术对象记录。</param>
internal sealed class VenomMistCast(ActiveAbilityTarget order, float widthScale = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.venom_mist", "Cultiway.BasicSpell.VenomMist", "skill_modifiers/poison",
        6f, Range, Radius, target => new VenomMistCast(target))
    {
        Pattern = new("#9d62b8")
        {
            Release = ReleaseAt,
            Scale = true,
            Power = true,
            Once = true,
            VisualScale = true,
            VisualGrowth = true,
            AimAtEnemies = true,
            Results = [SpellResultKind.Damage],
            Create = (_, aim, part, look, shared) => new VenomMistCast(aim, part.Slot.Scale, look, shared),
        },
    };

    /// <summary>可选落点的最远距离与毒雾最终半径，单位为地块。</summary>
    internal const float Range = 12f, Radius = 3f;

    /// <summary>短蓄结束、停止扩散和薄雾散尽的世界时点。</summary>
    internal const float ReleaseAt = .24f, FadeAt = 1.14f, EndAt = 1.68f;

    /// <summary>实录按扩散四分之一拍采样巨相展幅及离地高度。</summary>
    private const int GrowthSamples = 4;
    private const float GrowthMarkInterval = (FadeAt - ReleaseAt) / GrowthSamples;

    /// <summary>本阵位的最终伤害半径。</summary>
    private float EffectRadius => Radius * widthScale;

    /// <summary>交给普通抗性和护盾处理的单次毒伤害。</summary>
    private const float BaseDamage = 20f;

    /// <summary>前后两帧的敌人脚下位置，方便同时判断雾和人物的移动。</summary>
    private Dictionary<long, Vector2> previous = new(), current = new();

    /// <summary>本次已经交给受击队列的敌人编号。</summary>
    private readonly HashSet<long> touched = new();

    /// <summary>正式入口锁定的地面落点、共用的敌我筛选和本次实际伤害。</summary>
    private Vector2 centre;
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;

    /// <summary>受本次生命周期管理的画层、上一帧时间和下一次巨相画面采样时点。</summary>
    private VenomMistDrawing drawing;
    private float time;
    private int nextGrowthSample = 1;

    /// <summary>已送出的受击请求，及是否已经回收本次施放。</summary>
    private int pending;
    private bool stopped;

    /// <summary>离手后从落点自行扩散并消退。</summary>
    protected override bool SurvivesSource => time >= ReleaseAt;

    /// <summary>固定受理瞬间的地面落点，在中心开始聚雾。</summary>
    /// <param name="input">已受理的地图落点、来源和选敌所用的阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        centre = input.Target;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom,
            order.Object?.getID() ?? 0L);
        drawing = Own(new VenomMistDrawing(Root, centre, unchecked((int)Id), EffectRadius, appearance, FadeAt - ReleaseAt));
        drawing.Prepare(0f);
        CaptureEnemies();
        Report("蚀雾聚拢", centre, 0f, Vector2.zero, kind: EffectEventKind.Preparing, strength: EffectRadius);
    }

    /// <summary>按世界时间先扫过实际前缘，再画出当前雾层；退场期间只更新画面。</summary>
    /// <param name="elapsed">从正式受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (order.WorldScope?.IsValid() == false || (time < ReleaseAt && !Allows(centre)))
        {
            Cancel();
            return;
        }

        if (time < FadeAt)
        {
            CaptureEnemies();
            if (elapsed >= ReleaseAt)
            {
                if (time < ReleaseAt)
                {
                    damage = PreparePoisonDamage(Source, order.RuntimeData.ResolveEffectScale(),
                        order.RuntimeData.DamageOrigin);
                    Report("蚀雾外扩", centre, ReleaseAt, Vector2.zero, kind: EffectEventKind.Released);
                }
                Sweep(Mathf.Max(time, ReleaseAt), Mathf.Min(elapsed, FadeAt), elapsed);
                if (elapsed >= FadeAt)
                    Report("蚀雾散开", centre, FadeAt, Vector2.zero, kind: EffectEventKind.Recovering);
            }
        }

        time = elapsed;
        if (time >= EndAt && pending == 0)
        {
            Report("蚀雾散尽", centre, EndAt, Vector2.zero, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        if (time < ReleaseAt)
        {
            drawing.Prepare(time / ReleaseAt);
            return;
        }

        var growth = drawing.Draw(time - ReleaseAt, FrontAt(time), Mathf.InverseLerp(FadeAt, EndAt, time));
        if (growth.Height > 0f && nextGrowthSample <= GrowthSamples &&
            time >= ReleaseAt + GrowthMarkInterval * nextGrowthSample)
        {
            Report("蚀雾巨相展开", centre, time, Vector2.zero, kind: EffectEventKind.Active,
                strength: growth.GroundRadius, height: growth.Height);
            nextGrowthSample = Mathf.Max(nextGrowthSample + 1, Mathf.FloorToInt((time - ReleaseAt) / GrowthMarkInterval) + 1);
        }
    }

    /// <summary>画面与接触共用的前缘半径。先推出，靠近外沿时逐渐减速。</summary>
    /// <param name="elapsed">从正式受理起经过的世界秒数。</param>
    private float FrontAt(float elapsed) => FrontAt(elapsed - ReleaseAt, EffectRadius);

    /// <summary>按离手后的时间计算前缘，让新旧画面和命中共用同一条扩散曲线。</summary>
    /// <param name="age">离手后经过的世界秒数。</param>
    /// <param name="radius">雾完全扩开时的半径。</param>
    internal static float FrontAt(float age, float radius)
    {
        float progress = Mathf.Clamp01(age / (FadeAt - ReleaseAt));
        return radius * progress * (1.32f - .32f * progress);
    }

    /// <summary>在离手时确定这一份毒伤，接触后沿普通受击流程结算。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="scale">本次施放的作用倍率。</param>
    /// <param name="origin">本次伤害的来源类别。</param>
    internal static GetHitEvent PreparePoisonDamage(Actor source, float scale, DamageOrigin origin) =>
        CombatDamageEffects.PrepareDamage(source, BaseDamage * scale, ElementComposition.Static.Poison,
            damageOrigin: origin);

    /// <summary>通过共用入口采集位置。外圈多看一格，以便追踪正穿过边缘的人物。</summary>
    private void CaptureEnemies()
    {
        (previous, current) = (current, previous);
        current.Clear();
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, EffectRadius + 1f, enemies))
            if (!touched.Contains(actor.id)) current[actor.id] = actor.current_position;
    }

    /// <summary>只扫这帧内实际扩散的时段，连起两帧的脚下位置来找第一次接触。</summary>
    /// <param name="start">这一帧开始生效的时点。</param>
    /// <param name="end">这一帧停止生效的时点。</param>
    /// <param name="elapsed">这一帧实际经过的世界秒数。</param>
    private void Sweep(float start, float end, float elapsed)
    {
        float from = Mathf.InverseLerp(time, elapsed, start);
        float to = Mathf.InverseLerp(time, elapsed, end);
        float inner = FrontAt(start), outer = FrontAt(end);
        foreach (var enemy in current)
        {
            Vector2 last = previous.TryGetValue(enemy.Key, out var known) ? known : enemy.Value;
            Vector2 before = Vector2.Lerp(last, enemy.Value, from);
            Vector2 after = Vector2.Lerp(last, enemy.Value, to);
            if (!TryReach(before - centre, after - before, inner, outer, out float fraction)) continue;
            Vector2 point = Vector2.Lerp(before, after, fraction);
            if (Allows(point)) Contact(enemy.Key, point, Mathf.Lerp(start, end, fraction));
        }
    }

    /// <summary>求移动脚点与扩张圆前缘第一次相交的时点，已经落在前缘身后的位置视为错过。</summary>
    /// <param name="offset">起点相对雾心的位置。</param>
    /// <param name="step">本段脚点的位移。</param>
    /// <param name="inner">起始前缘半径。</param>
    /// <param name="outer">结束前缘半径。</param>
    /// <param name="fraction">首次相交占本段的比例。</param>
    internal static bool TryReach(Vector2 offset, Vector2 step, float inner, float outer, out float fraction)
    {
        fraction = 0f;
        double gap = (double)offset.x * offset.x + (double)offset.y * offset.y - (double)inner * inner;
        if (gap <= 0d) return gap == 0d;

        double growth = (double)outer - inner;
        double linear = (double)offset.x * step.x + (double)offset.y * step.y - inner * growth;
        double curve = (double)step.x * step.x + (double)step.y * step.y - growth * growth;
        double discriminant = linear * linear - curve * gap;
        if (discriminant < 0d) return false;
        double divisor = Math.Sqrt(discriminant) - linear;
        if (divisor <= 0d) return false;
        fraction = (float)(gap / divisor);
        return fraction <= 1f;
    }

    /// <summary>按相交处的地块许可决定能否作用。</summary>
    /// <param name="point">实际地面位置。</param>
    private bool Allows(Vector2 point)
    {
        WorldTile tile = Map.GetTileSimple(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && order.WorldScope?.Allows(Definition, tile) != false;
    }

    /// <summary>本阵位只作用一次。整阵去重时，第一份受理的接触占用该目标。</summary>
    /// <param name="target">触到雾前缘的原版敌人编号。</param>
    /// <param name="point">敌人实际碰到前缘的位置。</param>
    /// <param name="at">从受理起到接触的世界秒数。</param>
    private void Contact(long target, Vector2 point, float at)
    {
        if (targets?.CanAffect(target) == false) return;

        Vector2 outward = (point - centre).normalized;
        if (!CombatDamageEffects.QueueContact(damage, target, point, 1f, result =>
            {
                pending--;
                if (stopped || Map != World.world || result.SettledCount == 0) return;
                if (result.HealthLost > 0)
                {
                    Report("蚀雾受伤", point, at, outward, target, result.HealthLost, result.ShieldAbsorbed,
                        EffectEventKind.Damage);
                    ReportResult(SpellResultKind.Damage, point, outward, target, result.HealthLost);
                }
                else if (result.ShieldAbsorbed > 0f)
                    Report("蚀雾护盾吸收", point, at, outward, target, shield: result.ShieldAbsorbed,
                        kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed);
            })) return;

        touched.Add(target);
        targets?.Mark(target);
        pending++;
        drawing.Touch(point, outward, at - ReleaseAt);
        Report("蚀雾触敌", point, at, outward, target, kind: EffectEventKind.Contact);
    }

    /// <summary>退出时停止接收画面回执，并在原地图记录提前中止。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && Map == World.world)
            Report("蚀雾中止", centre, time, Vector2.zero, kind: EffectEventKind.Interrupted);
    }
}
