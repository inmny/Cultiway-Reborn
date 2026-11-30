using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从脚下的原版浅水送出小水梭，只伤到第一个真正触梭的敌方泳者。</summary>
/// <param name="order">正式点选、伤害倍率和地块许可。</param>
/// <param name="path">出手时选定的浅水直线。</param>
/// <param name="appearance">水梭卷起的水脊形态。</param>
internal sealed class SeaSkimCast(ActiveAbilityTarget order, SeaSkimPath path, SpellAppearance appearance) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SeaSkim", "element_root/water",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
        Pattern = new("#83cbd3")
        {
            Power = true,
            Scale = true,
            Sequential = true,
            VisualScale = true,
            VisualGrowth = true,
            Release = 0f,
            Results = [SpellResultKind.Damage, SpellResultKind.WaterReached, SpellResultKind.GroundContact],
            Create = (input, aim, part, look, _) => Create(input, aim, part.Slot.Scale, look),
        },
    };

    /// <summary>基础法术登记编号、灵力费用、最大点选距离与减伤前的水伤。</summary>
    internal const string AbilityId = "basic.sea_skim";
    internal const float Cost = 5f, Range = 4f, BaseDamage = 12f;

    /// <summary>梭尖速度按每世界秒的地格数计，尾涡寿命用世界秒计。</summary>
    internal const float Speed = 5.8f, Fade = .37f;

    /// <summary>出手确认、敌我关系、受击请求和画层都由本次施放持有。</summary>
    private double started;
    private long caster, recipient;
    private Kingdom kingdom;
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;
    private SeaSkimDrawing drawing;

    /// <summary>每拍只保留仍在原版水面游泳的敌人边界。</summary>
    private Dictionary<long, AbilityCapsule> before = new(), after = new();

    /// <summary>最后推进时点、梭尖位置及真实停止结果。</summary>
    private float advanced, distance, stoppedAt = -1f;
    private Vector3 contact;
    private Vector2 away;
    private bool broke, pending, cancelled;

    /// <summary>水梭已经离手，继续按原地图和许可走完。</summary>
    protected override bool SurvivesSource => true;

    /// <summary>在支付前确认施术者在浅水水线旁，并点选四格内的地面位置。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">正式点选和本次地块许可。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target) =>
        FindPath(source, target.Position, target) != null;

    /// <summary>供基础法术正式登记使用，从出手时的真实坐标建立水梭。</summary>
    /// <param name="input">正式入口交付的来源及选点。</param>
    /// <param name="target">正式点选和本次地块许可。</param>
    internal static SeaSkimCast Create(PixelWorldCastInput input, ActiveAbilityTarget target)
        => Create(input, target, 1f, default);

    /// <summary>用阵位宽度在出手时建立真正参与碰撞的水梭。</summary>
    /// <param name="input">正式入口交付的来源及选点。</param>
    /// <param name="target">正式点选和本次地块许可。</param>
    /// <param name="widthScale">阵位的梭面宽度倍率。</param>
    /// <param name="appearance">水脊目标大小及长成时间。</param>
    private static SeaSkimCast Create(PixelWorldCastInput input, ActiveAbilityTarget target, float widthScale,
        SpellAppearance appearance)
    {
        SeaSkimPath route = FindPath(input.Source, input.Target, target, widthScale);
        return route == null ? null : new SeaSkimCast(target, route, appearance);
    }

    /// <summary>取施术者脚下的原版浅水，点选位置可以隔着岸以便直线遇岸收住。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="aim">实际点选的平面坐标。</param>
    /// <param name="target">本次目标和地块许可。</param>
    /// <param name="widthScale">梭面的横向展开倍率。</param>
    private static SeaSkimPath FindPath(Actor source, Vector2 aim, in ActiveAbilityTarget target, float widthScale = 1f)
    {
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || !AtWaterline(source) ||
            source.position_height > .06f || target.Object != null || target.WorldScope?.IsValid() == false)
            return null;

        Vector2 foot = source.current_position;
        float squared = (aim - foot).sqrMagnitude;
        if (!(squared > .0001f && squared <= Range * Range)) return null;
        var route = new SeaSkimPath(map, target.WorldScope, foot, aim, widthScale);
        WorldTile tile = route.TileAt(aim);
        return route.IsWater(foot) && tile != null && target.WorldScope?.Allows(AbilityId, tile) != false ? route : null;
    }

    /// <summary>排除原版飞行、悬浮、跳起、乘船及藏在容器里的角色。</summary>
    /// <param name="actor">要检查的原版人物。</param>
    private static bool AtWaterline(Actor actor) => !actor.isInAir() && !actor.isInsideSomething() &&
        !actor.asset.is_boat && actor.move_jump_offset.y == 0f;

    /// <summary>在水线出梭，收集最初的实际泳姿并准备一次正式水伤。</summary>
    /// <param name="input">本次正式施放提供的来源与阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        started = Map.getCurWorldTime();
        caster = Source.id;
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(caster, kingdom);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Water, damageOrigin: order.RuntimeData.DamageOrigin);
        drawing = Own(new SeaSkimDrawing(Root, path, unchecked((int)Id), appearance));
        Capture(before);
        Report("割沫出梭", path.Origin, 0f, path.Forward, kind: EffectEventKind.Released);
        drawing.Draw(0f, 0f, -1f, default, default, false);
    }

    /// <summary>先把成形和完整推进分成直线段，再按真实接触或挡面结束。</summary>
    /// <param name="elapsed">从出手开始实际经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= advanced) return;
        if (order.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }

        if (stoppedAt < 0f)
        {
            Capture(after);
            float end = Mathf.Min(path.Reach, elapsed * path.Speed);
            if (distance < SeaSkimPath.FullyFormedAt && end > SeaSkimPath.FullyFormedAt)
                Sweep(SeaSkimPath.FullyFormedAt, elapsed);
            if (stoppedAt < 0f) Sweep(end, elapsed);
            if (stoppedAt < 0f && distance >= path.Reach)
                Stop(path.Reach / path.Speed, path.Front(distance), -path.Forward, "割沫收梭", EffectEventKind.Recovering);
            (before, after) = (after, before);
        }
        advanced = elapsed;

        float age = stoppedAt < 0f ? -1f : elapsed - stoppedAt;
        if (age >= Fade && !pending)
        {
            Report("割沫散尽", contact, elapsed, path.Forward, kind: EffectEventKind.Completed);
            Complete();
            return;
        }
        drawing.Draw(distance, elapsed, age, contact, away, broke);
    }

    /// <summary>在第一道实际挡面之前，找梭体与相邻两拍泳姿的首次接触。</summary>
    /// <param name="end">本段梭尖计划到达的距离。</param>
    /// <param name="frameTime">本拍采集到人物体积的时点。</param>
    private void Sweep(float end, float frameTime)
    {
        AbilityCapsule start = path.Body(distance), finish = path.Body(end);
        SeaSkimPath.Stop block = path.FirstStop(start, finish, kingdom, caster);
        float from = Mathf.InverseLerp(advanced, frameTime, distance / path.Speed);
        float to = Mathf.InverseLerp(advanced, frameTime, end / path.Speed);
        long first = FirstSwimmer(path, start, finish, before, after, from, to, block.At, out float earliest,
            out Vector3 point);
        if (first != 0)
        {
            distance = Mathf.Lerp(distance, end, earliest);
            recipient = first;
            Stop(distance / path.Speed, point, -path.Forward, "割沫触泳身", EffectEventKind.Contact);
            pending = CombatDamageEffects.QueueContact(damage, first, point, 1f, Resolve);
            if (!pending) Resolve(default);
        }
        else if (block.At <= 1f)
        {
            distance = Mathf.Lerp(distance, end, block.At);
            Stop(distance / path.Speed, block.Point, block.Away, block.Phase, EffectEventKind.Clash);
            if (block.Phase == "割沫破岸" && path.TryBankWater(block, out Vector2 water))
                ReportResult(SpellResultKind.WaterReached, water, -block.Away);
        }
        else distance = end;
    }

    internal static long FirstSwimmer(SeaSkimPath path, in AbilityCapsule start, in AbilityCapsule finish,
        IReadOnlyDictionary<long, AbilityCapsule> before, IReadOnlyDictionary<long, AbilityCapsule> after,
        float from, float to, float blockedAt, out float earliest, out Vector3 point)
    {
        earliest = 1f;
        point = default;
        long first = 0L;
        foreach (var sample in after)
        {
            bool known = before.TryGetValue(sample.Key, out AbilityCapsule last);
            if (!known && to < 1f) continue;

            AbilityCapsule oldBody = known ? last.At(sample.Value, from) : sample.Value;
            AbilityCapsule newBody = known ? last.At(sample.Value, to) : sample.Value;
            bool touched = known
                ? AbilityPairSweep.Find(start, finish, oldBody, newBody, out float at, out Vector3 touch, out _)
                : AbilityPairSweep.Find(finish, finish, newBody, newBody, out at, out touch, out _);
            if (!known) at = 1f;
            if (!touched || at >= blockedAt || at > earliest || at == earliest && first != 0 && sample.Key >= first ||
                !path.IsWater(touch) || !path.IsWater(Vector3.Lerp(oldBody.A, newBody.A, at))) continue;

            first = sample.Key;
            earliest = at;
            point = touch;
        }

        return first;
    }

    /// <summary>沿用原版液体判定，让游泳身体的下缘沉在水线下。</summary>
    /// <param name="samples">收集这拍实际游泳敌人的体积。</param>
    private void Capture(Dictionary<long, AbilityCapsule> samples) => Capture(path, enemies, samples);

    internal static void Capture(SeaSkimPath path, in CombatTargeting.CastEnemies enemies,
        Dictionary<long, AbilityCapsule> samples)
    {
        samples.Clear();
        foreach (Actor actor in CombatTargeting.EnemiesAround(path.Origin, path.Reach + 2f, enemies))
        {
            if (!AtWaterline(actor) || actor.position_height > 0f || !actor.isAffectedByLiquid() ||
                !SwimSlapPath.IsShallow(actor.current_tile) || !path.IsWater(actor.current_position)) continue;

            float height = SpatialActorPose.Height(actor);
            Vector3 foot = SpatialActorPose.Foot(actor);
            foot.z -= height * .24f;
            samples[actor.id] = ActorHitBoundary.Create(foot, height, Vector3.zero);
        }
    }

    /// <summary>保存真实停点，此后只剩水花和尾涡。</summary>
    /// <param name="at">首次相碰或走完选点的时刻。</param>
    /// <param name="point">实测触点和相对水线的高度。</param>
    /// <param name="rebound">遇挡或触身后水花退开的方向。</param>
    /// <param name="phase">实际结束的原因。</param>
    /// <param name="kind">实录事件种类。</param>
    private void Stop(float at, Vector3 point, Vector2 rebound, string phase, EffectEventKind kind)
    {
        stoppedAt = at;
        contact = point;
        away = rebound;
        broke = kind is EffectEventKind.Clash or EffectEventKind.Contact;
        Report(phase, point, at, path.Forward, recipient, kind: kind, height: point.z);
    }

    /// <summary>回读正式受击队列确认的扣血或护盾吸收。</summary>
    /// <param name="result">一次真实伤害的结算结果。</param>
    private void Resolve(DamageSettlement result)
    {
        pending = false;
        if (cancelled || Map != World.world) return;
        string phase = result.HealthLost > 0 ? "割沫水伤" : result.ShieldAbsorbed > 0f ? "割沫护盾吸收" : "割沫触身未伤";
        Report(phase, contact, (float)(Map.getCurWorldTime() - started), path.Forward, recipient, result.HealthLost,
            result.ShieldAbsorbed, result.HealthLost > 0 ? EffectEventKind.Damage : EffectEventKind.WorldResult,
            height: contact.z);
        if (result.HealthLost <= 0) return;
        ReportResult(SpellResultKind.Damage, contact, path.Forward, recipient, result.HealthLost, height: contact.z);
        if (!path.TryHitBank(contact, out Vector2 bank)) return;

        Vector2 direction = (bank - (Vector2)contact).normalized;
        float at = (float)(Map.getCurWorldTime() - started);
        if (appearance.Target > 1f) drawing.ConfirmBankSplash(contact, bank, at);
        Report("割沫伤后拍岸", bank, at, direction, recipient, kind: EffectEventKind.WorldResult);
        ReportResult(SpellResultKind.GroundContact, bank, direction, recipient, result.HealthLost);
    }

    /// <summary>跟随共用施放回收画层，换世界后不再记录上一世界的受击结果。</summary>
    protected override void OnCancel() => cancelled = true;
}
