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

/// <summary>在原版浅水聚浪，越进近岸后只碰一次接地敌人。</summary>
/// <param name="order">正式施放提供的点选、伤害倍率和许可。</param>
/// <param name="path">本次实际取水点与固定路线。</param>
/// <param name="appearance">阵位选择的巨相规模与增长时间。</param>
/// <param name="targets">各浪共用的去重记录，普通分浪各自寻找目标。</param>
internal sealed class FoamTideCast(ActiveAbilityTarget order, FoamTidePath path, SpellAppearance appearance = default,
    SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FoamTide", "element_root/water",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
        Pattern = new("#a1e8e0")
        {
            Power = true,
            Release = Gather,
            Once = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Damage],
            Create = (input, target, _, look, shared) => CreateAt(input, target, look, shared),
        },
    };

    /// <summary>登记编号、灵力费用、点选范围和减伤前的水伤。</summary>
    internal const string AbilityId = "basic.foam_tide";
    internal const float Cost = 4f, Range = 3.5f, BaseDamage = 12f;

    /// <summary>起浪、压岸及散沫的时长，水上和岸上速度按每世界秒的地格数计。</summary>
    internal const float Gather = .19f, Fold = .09f, Fade = .25f;
    internal const float WaterSpeed = 5.6f, LandSpeed = 4.5f;

    /// <summary>本次攻击的阵营、人物编号、实际伤害和画层。</summary>
    private Kingdom kingdom;
    private long casterId, hit;
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;
    private FoamTideDrawing drawing;

    /// <summary>远景用的高卷浪体及本阵位是否已记录完全展开。</summary>
    private FoamTideGrandDrawing grand;
    private bool grandShown;

    /// <summary>相邻两帧的足点，用来连续检查浪头和移动人物是否碰到。</summary>
    private Dictionary<long, Vector3> previousFeet = new(), currentFeet = new();

    /// <summary>世界时钟、已走路径、实际入岸和实际停止资料。</summary>
    private double started;
    private float advanced, distance, bankAt = -1f, bankDistance, stoppedAt = -1f;
    private Vector2 stop, rebound;
    private bool released, awaitingDamage, cancelled;

    /// <summary>聚浪时需要施术者在场，推出后由浪头自行走完。</summary>
    protected override bool SurvivesSource => released;

    /// <summary>支付前检查能否就近取真实浅水，且只接受近处干岸点选。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">本次点选和许可。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target) =>
        FindPath(source, target.Position, target) != null;

    /// <summary>供正式登记使用，按实际交付的选点冻结本次水源与来向。</summary>
    /// <param name="input">正式入口交付的来源、选点和阵营。</param>
    /// <param name="target">本次点选和许可。</param>
    internal static FoamTideCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CreateAt(input, target, default, null);

    /// <summary>阵位沿用原术选水和验岸，只额外带入画法和人物去重的选择。</summary>
    private static FoamTideCast CreateAt(PixelWorldCastInput input, ActiveAbilityTarget target,
        SpellAppearance appearance, SpellPatternTargets targets)
    {
        FoamTidePath route = FindPath(input.Source, input.Target, target);
        return route == null ? null : new FoamTideCast(target, route, appearance, targets);
    }

    /// <summary>检查点选和接地条件，以原版地图确定取水位置。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="aim">用于定向的地图点。</param>
    /// <param name="target">本次选点和许可。</param>
    private static FoamTidePath FindPath(Actor source, Vector2 aim, in ActiveAbilityTarget target)
    {
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || !HasFeet(source) ||
            Foot(source).z > .045f || target.Object != null || target.WorldScope?.IsValid() == false)
            return null;

        Vector2 foot = source.current_position;
        float length = (aim - foot).sqrMagnitude;
        return length > .000001f && length <= Range * Range ? FoamTidePath.Find(map, foot, aim, target.WorldScope) : null;
    }

    /// <summary>在确认的原版水源内聚白沫，记录敌我关系和一次水伤。</summary>
    /// <param name="input">实际来源、方向资料和攻击阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        started = Map.getCurWorldTime();
        casterId = Source.id;
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(casterId, kingdom);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Water, damageOrigin: order.RuntimeData.DamageOrigin);
        drawing = Own(new FoamTideDrawing(Root, path, unchecked((int)Id)));
        if (appearance.Target > 1f)
            grand = Own(new FoamTideGrandDrawing(Root, path));
        CaptureFeet(previousFeet);
        Report("沫汐聚水", path.Origin, 0f, path.Forward, kind: EffectEventKind.Preparing);
        drawing.Draw(0f, 0f, -1f, -1f, default, default);
    }

    /// <summary>按世界时间从起浪走到跨岸或挡面，再按真实结果收掉窄泡边。</summary>
    /// <param name="elapsed">自开始以来实际经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= advanced) return;
        if (stoppedAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false || !released && !path.CanDraw(path.Origin, true))
            {
                Cancel();
                return;
            }

            CaptureFeet(currentFeet);
            if (elapsed >= Gather)
            {
                if (!released)
                {
                    released = true;
                    Report("沫汐出水", path.Origin, Gather, path.Forward, kind: EffectEventKind.Released);
                }
                float from = Mathf.Max(advanced, Gather);
                if (bankAt < 0f) Move(from, elapsed, false);
                if (stoppedAt < 0f && bankAt >= 0f) Move(Mathf.Max(from, bankAt), elapsed, true);
            }
            (previousFeet, currentFeet) = (currentFeet, previousFeet);
        }
        advanced = elapsed;

        if (stoppedAt >= 0f && elapsed >= stoppedAt + (grand == null ? Fade : FoamTideGrandDrawing.Fade) &&
            !awaitingDamage)
        {
            Report("沫汐散尽", stop, elapsed, path.Forward, kind: EffectEventKind.Completed);
            Complete();
            return;
        }
        drawing.Draw(elapsed, distance, bankAt, stoppedAt, stop, rebound);
        if (grand != null)
        {
            float growth = appearance.At(elapsed, appearance.Seconds);
            var extent = grand.Draw(elapsed, distance, bankAt, stoppedAt, stop, rebound, growth);
            if (!grandShown && released && bankAt < 0f && stoppedAt < 0f &&
                elapsed >= appearance.Seconds && extent.Height > 0f)
            {
                grandShown = true;
                Report("沫汐巨相成浪", path.At(distance), elapsed, path.Forward,
                    kind: EffectEventKind.Active, strength: extent.Width, height: extent.Height);
            }
        }
    }

    /// <summary>先比较实际挡面和地表变化，再检查接地敌人。触岸当帧继续用岸上形状。</summary>
    /// <param name="from">本段开始的施放时间。</param>
    /// <param name="frameEnd">当前帧的施放时间。</param>
    /// <param name="onShore">这段行程是否已入岸。</param>
    private void Move(float from, float frameEnd, bool onShore)
    {
        if (from >= frameEnd) return;
        float speed = onShore ? LandSpeed : WaterSpeed;
        float max = onShore ? Mathf.Min(path.Reach, bankDistance + FoamTidePath.ShoreReach) : path.Reach;
        float end = Mathf.Min(max, distance + (frameEnd - from) * speed);
        float time = from + (end - distance) / speed;
        FoamTidePath.Stop block = path.FirstBlock(distance, end, onShore, kingdom, casterId);
        float change = path.FirstChange(distance, end, onShore);
        float limit = Mathf.Min(1f, block.At, change);

        if (onShore && FirstFoot(distance, end, from, time, frameEnd, limit, out float touch, out Vector3 foot) &&
            touch < Mathf.Min(block.At, change))
        {
            distance = Mathf.Lerp(distance, end, touch);
            Strike(Mathf.Lerp(from, time, touch), foot);
            return;
        }

        distance = Mathf.Lerp(distance, end, limit);
        float at = Mathf.Lerp(from, time, limit);
        if (block.At <= limit)
        {
            rebound = block.Away;
            string phase = block.Surface switch
            {
                FoamTidePath.Surface.Wall => "沫汐撞墙",
                FoamTidePath.Surface.Deep => "沫汐触深水",
                _ => "沫汐触边界"
            };
            Stop(at, block.Point, phase, EffectEventKind.Clash, rebound);
        }
        else if (!onShore && change <= limit)
        {
            bankAt = at;
            bankDistance = distance;
            Report("沫汐压岸", path.At(distance), at, path.Forward, kind: EffectEventKind.WorldResult);
        }
        else if (onShore && change <= limit || distance >= max)
            Stop(at, path.At(distance), onShore ? "沫汐岸沿收浪" : "沫汐水上收浪",
                EffectEventKind.Recovering, path.Forward);
    }

    /// <summary>用两拍的足点检查实际接触，同一时点选编号较小的敌人。</summary>
    /// <param name="start">浪头本段的起点距离。</param>
    /// <param name="end">浪头本段的末点距离。</param>
    /// <param name="from">本段起始时间。</param>
    /// <param name="to">本段结束时间。</param>
    /// <param name="frameEnd">本次实际取得人物脚点的时间。</param>
    /// <param name="limit">挡面或岸沿允许的最晚进度。</param>
    /// <param name="touch">最先接触所占的比例。</param>
    /// <param name="foot">同一时点的实际脚点。</param>
    private bool FirstFoot(float start, float end, float from, float to, float frameEnd, float limit,
        out float touch, out Vector3 foot)
    {
        float begin = Mathf.InverseLerp(advanced, frameEnd, from), finish = Mathf.InverseLerp(advanced, frameEnd, to);
        hit = FindFirstFoot(path, previousFeet, currentFeet, start, end, begin, finish, limit, out touch, out foot, targets);
        return hit != 0;
    }

    internal static long FindFirstFoot(FoamTidePath path, Dictionary<long, Vector3> previousFeet,
        Dictionary<long, Vector3> currentFeet, float start, float end, float begin, float finish, float limit,
        out float touch, out Vector3 foot, SpellPatternTargets targets = null)
    {
        touch = limit;
        foot = default;
        long first = 0;
        foreach (var entry in currentFeet)
        {
            if (targets?.CanAffect(entry.Key) == false) continue;
            if (!previousFeet.TryGetValue(entry.Key, out Vector3 previous)) previous = entry.Value;
            Vector3 before = Vector3.Lerp(previous, entry.Value, begin), after = Vector3.Lerp(previous, entry.Value, finish);
            if (!path.TryFoot(before, after, start, end, touch, out float at) ||
                at == touch && first != 0 && entry.Key >= first) continue;
            first = entry.Key;
            touch = at;
            foot = Vector3.Lerp(before, after, at);
        }
        return touch >= limit && limit < 1f ? 0 : first;
    }

    /// <summary>采集当前敌人的实际足点与原版跳跃高度。</summary>
    /// <param name="feet">本拍足点的存放位置。</param>
    private void CaptureFeet(Dictionary<long, Vector3> feet) => CaptureFeet(path, enemies, feet);

    internal static void CaptureFeet(FoamTidePath path, CombatTargeting.CastEnemies enemies, Dictionary<long, Vector3> feet)
    {
        feet.Clear();
        foreach (Actor actor in CombatTargeting.EnemiesAround(path.Origin, path.Reach + 1f, enemies))
            if (HasFeet(actor)) feet[actor.id] = Foot(actor);
    }

    /// <summary>排除飞行、乘船和容器里的角色。</summary>
    /// <param name="actor">要检查的原版人物。</param>
    private static bool HasFeet(Actor actor) => !actor.asset.is_boat && !actor.isInsideSomething() && !actor.isInAir();

    /// <summary>沿用原版脚点，同时算入跳跃的画面高度。</summary>
    /// <param name="actor">要取脚点的原版人物。</param>
    private static Vector3 Foot(Actor actor)
    {
        Vector3 point = SpatialActorPose.Foot(actor);
        point.z = Mathf.Max(0f, point.z) + Mathf.Max(0f, actor.move_jump_offset.y);
        return point;
    }

    /// <summary>只把第一个真实触足交给正式水伤队列。</summary>
    /// <param name="at">触足的实际施放时间。</param>
    /// <param name="foot">实际接触的足点及高度。</param>
    private void Strike(float at, Vector3 foot)
    {
        Stop(at, foot, "沫汐触足", EffectEventKind.Contact, path.Forward, hit, foot.z);
        awaitingDamage = CombatDamageEffects.QueueContact(damage, hit, foot, 1f, Resolve);
        if (awaitingDamage) targets?.Mark(hit);
        if (!awaitingDamage) Resolve(default);
    }

    /// <summary>敌人真正扣血、护盾吸收或没有结算时，各记一次实际结果。</summary>
    /// <param name="result">受击队列回送的结算资料。</param>
    private void Resolve(DamageSettlement result)
    {
        awaitingDamage = false;
        if (cancelled || Map != World.world) return;
        bool hurt = result.HealthLost > 0;
        bool shielded = result.ShieldAbsorbed > 0f;
        string phase = hurt ? "沫汐水伤" : shielded ? "沫汐护盾吸收" : "沫汐触足未伤";
        Report(phase, stop, (float)(Map.getCurWorldTime() - started), path.Forward, hit, result.HealthLost,
            result.ShieldAbsorbed, hurt ? EffectEventKind.Damage : shielded ? EffectEventKind.Clash : EffectEventKind.WorldResult);
        if (hurt) ReportResult(SpellResultKind.Damage, stop, path.Forward, hit, result.HealthLost);
    }

    /// <summary>冻结真正的停点，之后只允许散沫和已排队的受击回执。</summary>
    /// <param name="at">本次实际停止的时间。</param>
    /// <param name="point">挡面、足点或最远的浪沿位置。</param>
    /// <param name="phase">实录使用的结果名称。</param>
    /// <param name="kind">结果所属的事件种类。</param>
    /// <param name="direction">实际行进或沿挡面回退的方向。</param>
    /// <param name="target">有接触时的敌人编号。</param>
    /// <param name="height">触足的实测高度。</param>
    private void Stop(float at, Vector2 point, string phase, EffectEventKind kind, Vector2 direction, long target = 0,
        float height = 0f)
    {
        stoppedAt = at;
        stop = point;
        Report(phase, point, at, direction, target, kind: kind, height: height);
    }

    /// <summary>同一世界中记录提前打断，画层交由共用施放回收。</summary>
    protected override void OnCancel()
    {
        cancelled = true;
        if (!Finished && drawing != null && Map == World.world)
            Report("沫汐中断", path.At(distance), advanced, path.Forward, kind: EffectEventKind.Interrupted);
    }
}
