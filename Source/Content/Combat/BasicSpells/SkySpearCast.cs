using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>举矛对准起手时的空中目标，风矛沿直线飞行，到第一次真实接触为止。</summary>
/// <param name="order">正式入口交付的目标、伤害倍率和地块许可。</param>
/// <param name="appearance">风矛巨相的生长方式，只影响画法。</param>
internal sealed class SkySpearCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SkySpear", "skills/purification_wave",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#a6c9b9")
        {
            Release = Windup,
            Power = true,
            Sequential = true,
            VisualScale = true,
            VisualGrowth = true,
            Create = (input, aim, _, look, _) => CanTarget(input.Source, aim) ? new SkySpearCast(aim, look) : null,
            Results = [SpellResultKind.Damage],
        },
    };

    /// <summary>基础法术登记编号、灵力、平面点选距离和起手最低脚高。</summary>
    internal const string AbilityId = "basic.sky_spear";
    internal const float Cost = 5f, Range = 3.8f, MinTargetHeight = .42f;

    /// <summary>短收势、送出后回正和风矛散尽的世界秒数。</summary>
    internal const float Windup = .12f, Recovery = .13f, Fade = .19f;

    /// <summary>风矛飞速和基础风伤。</summary>
    internal const float Speed = 11f, BaseDamage = 20f;

    /// <summary>可见刃长和矛芯最厚处的半宽，画面与碰撞共同使用。</summary>
    internal const float BladeLength = .82f, BladeRadius = .15f;

    /// <summary>每帧采集身体，用上一帧和这一帧的位置一起求首次接触。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private readonly HashSet<long> excluded = new();

    /// <summary>出手以后继续沿用本次真实来源和攻击阵营。</summary>
    private CombatTargeting.CastEnemies enemies;
    private Kingdom kingdom;
    private long sourceId, aimedId;
    private GetHitEvent damage;

    /// <summary>起手定下的目标胸口、手中矛尖、出手后固定的轴线和收尾位置。</summary>
    private Vector2 facing;
    private Vector3 aim, tip, launch, axis, stop, contact;

    /// <summary>施放时钟、首次离手及停止的时点和一次伤害的回报状态。</summary>
    private float time, releaseAt = -1f, reachAt, stopAt = -1f;
    private bool waitingForDamage, stopped;
    private SkySpearDrawing.End end;

    /// <summary>短暂借用原版整身动作，画布和动作一起随施放回收。</summary>
    private BodyControlLease stance;
    private SkySpearDrawing drawing;

    /// <summary>正式入口支付前查实际对象、离地高度、距离、敌意和任务许可。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="request">点选对象及本次地块许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget request)
    {
        if (source?.data == null || request.Object is not Actor target || target.data == null ||
            !(target.position_height >= MinTargetHeight) ||
            !((target.current_position - source.current_position).sqrMagnitude <= Range * Range) ||
            !SkillTargetRelationResolver.IsHostile(source, target, request.AttackKingdom) ||
            BodyControlState.IsBusy(source.id, BodyOccupancy.Stance) ||
            request.WorldScope?.IsValid() == false) return false;
        return Allows(World.world, request, target.current_position);
    }

    /// <summary>供正式登记使用，目标无效时让共用入口退回支付。</summary>
    /// <param name="input">原版施放的来源与攻击阵营。</param>
    /// <param name="request">本次真实点选。</param>
    internal static SkySpearCast Create(PixelWorldCastInput input, ActiveAbilityTarget request) =>
        CanTarget(input.Source, request) ? new SkySpearCast(request) : null;

    /// <summary>一旦离手，风矛可以独立飞完。</summary>
    protected override bool SurvivesSource => releaseAt >= 0f;

    /// <summary>起手只读取一次指定对象的脚点和体高，之后用固定瞄准点。</summary>
    /// <param name="input">真实来源和攻击阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        var target = (Actor)order.Object;
        sourceId = Source.id;
        aimedId = target.id;
        Vector3 foot = SpatialActorPose.Foot(target);
        aim = foot + Vector3.forward * (SpatialActorPose.Height(target) * .62f);
        facing = ((Vector2)foot - Source.current_position).normalized;
        if (facing == Vector2.zero) facing = Source.flip ? Vector2.right : Vector2.left;
        stance = Own(BodyControlState.TryAcquire(sourceId, BodyOccupancy.Stance, facing));
        Source.stopMovement();
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(sourceId, kingdom, aimedId);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Wind, damageOrigin: order.RuntimeData.DamageOrigin);
        drawing = Own(new SkySpearDrawing(Root, appearance));
        Report("举矛起手瞄准", aim, 0f, facing, aimedId, kind: EffectEventKind.Preparing,
            strength: foot.z, height: aim.z);
        Report("举矛起手脚高", foot, 0f, facing, aimedId, kind: EffectEventKind.WorldResult, height: foot.z);
        DrawGather(0f);
    }

    /// <summary>先用真实掌位送矛，再扫过这帧的直线路段，最后归还身体并收掉余风。</summary>
    /// <param name="elapsed">自起手经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (order.WorldScope?.IsValid() == false || releaseAt < 0f && !stance.IsHeld)
        {
            Cancel();
            return;
        }

        if (releaseAt < 0f)
        {
            if (elapsed < Windup)
            {
                DrawGather(elapsed);
                time = elapsed;
                return;
            }
            Release(elapsed);
        }

        if (elapsed >= releaseAt + Recovery && stance.IsHeld) stance.Dispose();
        if (stopAt < 0f) Sweep(elapsed);
        time = elapsed;
        if (stopAt < 0f)
        {
            tip = TipAt(elapsed);
            bool behind = elapsed - releaseAt < .065f ? axis.y > .16f : axis.y < -.16f;
            drawing.Flight(tip, axis, elapsed - releaseAt, behind, elapsed);
            return;
        }

        float age = elapsed - stopAt;
        if (age >= Fade && elapsed >= releaseAt + Recovery && !waitingForDamage)
        {
            Report("举矛散尽", stop, elapsed, facing, kind: EffectEventKind.Completed, height: stop.z);
            Complete();
        }
        else drawing.Settle(stop, contact, axis, end, age, stopAt);
    }

    /// <summary>从脚点、朝向和实际体高估计掌位，整身贴图也使用同一份收肩偏移。</summary>
    /// <param name="load">当前收肩程度。</param>
    /// <param name="drive">当前送肩程度。</param>
    private Vector3 Hand(float load, float drive) => Hand(Source, facing, load, drive);

    internal static Vector3 Hand(Actor actor, Vector2 facing, float load, float drive) =>
        SpatialActorPose.Hand(actor, facing, SpatialActorPose.Height(actor) * .22f) + Shoulder(facing, load, drive);

    /// <summary>相同的轻微收肩和送肩偏移用于出手位置与原版整身姿态。</summary>
    /// <param name="load">当前收肩程度。</param>
    /// <param name="drive">当前送肩程度。</param>
    private static Vector3 Shoulder(Vector2 facing, float load, float drive) =>
        (Vector3)facing * (.115f * drive - .105f * load) + Vector3.forward * (.045f * drive - .055f * load);

    /// <summary>确定真实掌位后沿最初的瞄准点出手，短余程沿原轴继续。</summary>
    /// <param name="at">实际离手时点。</param>
    private void Release(float at)
    {
        Vector3 hand = Hand(0f, 1f);
        AimFrom(hand, out axis, out launch);
        float overrun = Mathf.Clamp(Range - Vector2.Distance(Source.current_position, aim), 0f, .48f);
        reachAt = at + (Vector3.Distance(launch, aim) + overrun) / Speed;
        releaseAt = time = at;
        Report("举矛离手", launch, at, facing, aimedId, kind: EffectEventKind.Released, height: launch.z);
    }

    /// <summary>从掌位沿实际三维来向伸出矛尖，极近目标也保留前行的一小段。</summary>
    /// <param name="hand">当前掌位。</param>
    /// <param name="direction">掌位指向起手所瞄位置的来向。</param>
    /// <param name="point">这次实际伸出的尖端。</param>
    private void AimFrom(Vector3 hand, out Vector3 direction, out Vector3 point) =>
        AimFrom(hand, aim, facing, out direction, out point);

    internal static void AimFrom(Vector3 hand, Vector3 aim, Vector2 facing, out Vector3 direction, out Vector3 point)
    {
        Vector3 offset = aim - hand;
        direction = offset.sqrMagnitude > 1e-8f ? offset.normalized : facing;
        point = hand + direction * Mathf.Min(.39f, offset.magnitude * .52f);
    }

    /// <summary>按与碰撞一致的轨迹取实际刃尖。</summary>
    /// <param name="at">本次离手以后的世界秒数。</param>
    private Vector3 TipAt(float at) => launch + axis * ((at - releaseAt) * Speed);

    /// <summary>只用实体刃芯碰撞，外围风纹和影子没有作用范围。</summary>
    /// <param name="point">当前飞行的矛尖。</param>
    private AbilityCapsule Blade(Vector3 point) => Blade(point, axis, 1f);

    internal static AbilityCapsule Blade(Vector3 point, Vector3 axis, float scale) => new(0,
        point - axis * (.59f * scale), point - axis * (BladeRadius * scale), BladeRadius * scale, null);

    /// <summary>比较这一段的原版墙、敌方屏障和真实空中身体，最先碰到的东西结束飞行。</summary>
    /// <param name="elapsed">当前世界秒数，用于切取人物的同时运动。</param>
    private void Sweep(float elapsed)
    {
        float until = Mathf.Min(elapsed, reachAt);
        var before = Blade(TipAt(time));
        var after = Blade(TipAt(until));
        end = SkySpearDrawing.End.Open;
        float first = float.PositiveInfinity;
        if (ClipWall(before, after, out float wallAt, out Vector3 wallPoint))
        {
            first = wallAt;
            contact = wallPoint;
            end = SkySpearDrawing.End.Wall;
        }
        if (ConstructedAbilityService.TryClipSkySpear(before, after, kingdom, sourceId,
                out float barrierAt, out Vector3 barrierPoint) && barrierAt < first)
        {
            first = barrierAt;
            contact = barrierPoint;
            end = SkySpearDrawing.End.Barrier;
        }

        CombatTargeting.CaptureBodies(launch, Range, enemies, excluded, bodies);
        float slice = elapsed == time ? 1f : Mathf.InverseLerp(time, elapsed, until);
        long target = 0;
        Vector3 hitFoot = default, frameFoot = default;
        foreach (var body in bodies)
        {
            AbilityCapsule current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
            AbilityCapsule finish = previous.At(current, slice);
            if (!TryAirContact(before, after, previous, finish, out float fraction, out Vector3 point, out Vector3 foot) ||
                fraction > first || fraction == first && (target == 0 || body.Id >= target)) continue;
            if (!Allows(Map, order, foot) || !Allows(Map, order, point)) continue;
            first = fraction;
            target = body.Id;
            contact = point;
            hitFoot = foot;
            frameFoot = FootOf(current);
            end = SkySpearDrawing.End.Body;
        }

        if (end == SkySpearDrawing.End.Open && until < reachAt)
        {
            previousBodies.Clear();
            foreach (var body in bodies) previousBodies[body.Id] = body.Boundary;
            return;
        }

        stopAt = end == SkySpearDrawing.End.Open ? until : Mathf.Lerp(time, until, first);
        stop = TipAt(stopAt);
        switch (end)
        {
            case SkySpearDrawing.End.Body:
                Strike(target, hitFoot, frameFoot);
                break;
            case SkySpearDrawing.End.Wall:
            case SkySpearDrawing.End.Barrier:
                Report(end == SkySpearDrawing.End.Wall ? "举矛遇墙" : "举矛遇屏障", contact, stopAt,
                    facing, kind: EffectEventKind.Clash, height: contact.z);
                break;
            default:
                contact = stop;
                Report("举矛掠空", stop, stopAt, facing, kind: EffectEventKind.Recovering, height: stop.z);
                if (Map.units.get(aimedId) is { } missed && missed.isAlive())
                {
                    Vector3 foot = SpatialActorPose.Foot(missed);
                    Report("举矛掠空时目标脚高", foot, stopAt, facing, aimedId,
                        kind: EffectEventKind.WorldResult, height: foot.z);
                }
                break;
        }
    }

    /// <summary>把原版阻挡地块的实际高度做成有限墙体，比较和矛芯的首次接触。</summary>
    /// <param name="before">本段起点的矛芯。</param>
    /// <param name="after">本段终点的矛芯。</param>
    /// <param name="first">最先遇墙的行程比例。</param>
    /// <param name="point">实际挡住风矛的位置。</param>
    private bool ClipWall(in AbilityCapsule before, in AbilityCapsule after, out float first, out Vector3 point) =>
        ClipWall(Map, before, after, out first, out point);

    internal static bool ClipWall(MapBox map, in AbilityCapsule before, in AbilityCapsule after, out float first,
        out Vector3 point)
    {
        Bounds bounds = AbilityContactIndex.Swept(before, after);
        first = float.PositiveInfinity;
        point = default;
        for (int row = Mathf.CeilToInt(bounds.min.y) - 1; row <= Mathf.FloorToInt(bounds.max.y); row++)
        for (int column = Mathf.CeilToInt(bounds.min.x) - 1; column <= Mathf.FloorToInt(bounds.max.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (tile?.Type is not { block: true, block_height: > 0f } material) continue;
            float half = material.block_height * .5f;
            Vector3 centre = new(column + .5f, row + .5f, half);
            var wall = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, half));
            if (!AbilityPairSweep.Find(before, after, wall, wall, out float at, out Vector3 touch, out _) || at >= first)
                continue;
            first = at;
            point = touch;
        }
        return !float.IsPositiveInfinity(first);
    }

    /// <summary>原版身体边界从脚上方一个半径开始，减去这个半径即为实际脚高。</summary>
    /// <param name="body">共用选敌采集到的身体边界。</param>
    private static Vector3 FootOf(in AbilityCapsule body) => body.A - Vector3.forward * body.Radius;

    /// <summary>只扫两帧之间身体真正腾空的那一段，再取触身时的原版脚点。</summary>
    /// <param name="before">该步开始的矛芯。</param><param name="after">该步结束的矛芯。</param>
    /// <param name="previous">同时段开始的身体。</param><param name="current">同时段结束的身体。</param>
    /// <param name="fraction">占本段的首次接触进度。</param><param name="point">实际接触位置。</param>
    /// <param name="foot">接触当时目标的脚下位置与离地高度。</param>
    internal static bool TryAirContact(in AbilityCapsule before, in AbilityCapsule after, in AbilityCapsule previous,
        in AbilityCapsule current, out float fraction, out Vector3 point, out Vector3 foot)
    {
        fraction = 0f;
        point = foot = default;
        Vector3 first = FootOf(previous), last = FootOf(current);
        const float air = .0001f;
        if (Mathf.Max(first.z, last.z) < air) return false;
        float from = first.z >= air ? 0f : Mathf.InverseLerp(first.z, last.z, air);
        float to = last.z >= air ? 1f : Mathf.InverseLerp(first.z, last.z, air);
        if (!AbilityPairSweep.Find(before.At(after, from), before.At(after, to),
                previous.At(current, from), previous.At(current, to), out float at, out point, out _)) return false;
        fraction = Mathf.Lerp(from, to, at);
        foot = Vector3.Lerp(first, last, fraction);
        return true;
    }

    /// <summary>只对首次真实触身排一次风伤，并分别记下接触高度和目标脚高。</summary>
    /// <param name="target">实际被碰到的敌人编号。</param>
    /// <param name="foot">首次接触时从前后身体边界求得的脚点。</param>
    /// <param name="sample">同一更新拍直接采集到的原版脚点。</param>
    private void Strike(long target, Vector3 foot, Vector3 sample)
    {
        Report("举矛触身", contact, stopAt, facing, target, kind: EffectEventKind.Contact,
            strength: foot.z, height: contact.z);
        Report("举矛触身脚高", foot, stopAt, facing, target, kind: EffectEventKind.WorldResult, height: foot.z);
        Report("举矛触身帧脚高", sample, stopAt, facing, target, kind: EffectEventKind.WorldResult,
            strength: sample.z, height: sample.z);
        waitingForDamage = CombatDamageEffects.QueueContact(damage, target, contact, 1f, result =>
        {
            waitingForDamage = false;
            if (stopped || Map != World.world || result.SettledCount == 0) return;
            EffectEventKind kind = result.HealthLost > 0 ? EffectEventKind.Damage :
                result.ShieldAbsorbed > 0f ? EffectEventKind.Clash : EffectEventKind.WorldResult;
            Report("举矛风伤结算", contact, stopAt, facing, target, result.HealthLost, result.ShieldAbsorbed,
                kind, strength: result.HealthLost > 0 ? result.HealthLost : result.ShieldAbsorbed, height: contact.z);
            if (result.HealthLost > 0)
                ReportResult(SpellResultKind.Damage, contact, facing, target, result.HealthLost, height: contact.z);
        });
    }

    /// <summary>核对脚下或实际接触处属于本次许可的地图格。</summary>
    /// <param name="map">当前世界。</param>
    /// <param name="request">携带地块许可的请求。</param>
    /// <param name="point">需要核对的平面位置。</param>
    private static bool Allows(MapBox map, in ActiveAbilityTarget request, Vector2 point)
    {
        WorldTile tile = map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && request.WorldScope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>出手前沿同一固定目标张开矛芯，把矛尖抬到实际掌位前。</summary>
    /// <param name="at">当前起手秒数。</param>
    private void DrawGather(float at)
    {
        float progress = Mathf.Clamp01(at / Windup);
        AimFrom(Hand(Mathf.Sin(progress * Mathf.PI), progress * progress), out Vector3 direction, out tip);
        drawing.Gather(tip, direction, progress, facing.y > .16f, at);
    }

    /// <summary>让原版整身贴图收肩、送肩和回正，脚点留在原始位置。</summary>
    /// <param name="actor">正在绘制的人物。</param>
    /// <param name="renderer">原版整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !SourceAlive || !stance.IsHeld || renderer.sprite == null) return false;
        float progress = Mathf.Clamp01(time / Windup);
        float load = releaseAt < 0f ? Mathf.Sin(progress * Mathf.PI) : 0f;
        float drive = releaseAt < 0f ? progress * progress : 1f - Mathf.SmoothStep(0f, 1f, (time - releaseAt) / Recovery);
        return PaintPose(actor, renderer, facing, load, drive);
    }

    internal static bool PaintPose(Actor actor, SpriteRenderer renderer, Vector2 facing, float load, float drive)
    {
        if (renderer.sprite == null) return false;
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, Shoulder(facing, load, drive),
            renderer.sprite.bounds.size.y * scale * .62f, renderer.transform.position,
            scale, null, Vector2.zero, flipX: Mathf.Abs(facing.x) > .01f ? facing.x > 0f : actor.flip);
        return true;
    }

    /// <summary>退出时随共用入口释放画布和身体，停止记录后续伤害回报。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (Finished || drawing == null || Map != World.world) return;
        Vector3 point = stopAt >= 0f ? stop : tip;
        Report("举矛中止", point, time, facing, kind: EffectEventKind.Interrupted, height: point.z);
    }
}
