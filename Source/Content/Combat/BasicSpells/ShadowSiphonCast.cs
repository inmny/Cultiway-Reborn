using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>汲影触及一个敌人后，等实际扣血确认，再把一团残影送回施术者。</summary>
/// <param name="order">正式入口传来的点选人物和任务范围。</param>
/// <param name="appearance">巨相折影的生长尺寸与时间。</param>
internal sealed class ShadowSiphonCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ShadowSiphon", "element_root/neg",
        Cost, Range, 0f, target => new ShadowSiphonCast(target), ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#c88de9")
        {
            Release = GatherTime,
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Create = (_, aim, _, look, _) => new ShadowSiphonCast(aim, look),
            Results = [SpellResultKind.Damage, SpellResultKind.Healed],
        },
    };

    /// <summary>供基础法术栏和实录共用的编号。</summary>
    internal const string AbilityId = "basic.shadow_siphon";

    /// <summary>固定灵力消耗和最大点选距离。</summary>
    internal const float Cost = 5f, Range = 3.8f;

    /// <summary>基础阴伤与单次回血上限。</summary>
    internal const float BaseDamage = 10f;
    internal const int MaxRestore = 6;

    /// <summary>聚影、送影、触点凝结和最后收影的时间，单位为世界秒。</summary>
    internal const float GatherTime = .14f, ReachTime = .13f, CondenseTime = .05f, FadeTime = .16f;

    /// <summary>巨相让断棱落回地面时保留一拍可辨的余势。</summary>
    private float FadeDuration => appearance.Target > 1f ? .74f : FadeTime;

    /// <summary>伤害入队后，由实际回执决定收回残影还是原地散开。</summary>
    private enum Phase { Gathering, Reaching, AwaitingDamage, Returning, Recovering }

    /// <summary>原目标的对象与身份，用于识别失效或被回收的目标。</summary>
    private readonly Actor target = order.Object as Actor;
    private ActorData targetData;

    /// <summary>施术者身份、世界时钟和当前阶段的起点。</summary>
    private long sourceId;
    private double startedAt;
    private float time, phaseAt;
    private Phase phase;
    private bool stopped;

    /// <summary>向外的朝向、影尖来向，以及局部画面使用的真实位置。</summary>
    private Vector2 outward, heading;
    private Vector3 launch, touch, head;

    /// <summary>扣血后才能确定的回血量、回程时长和实收回血。</summary>
    private int recoverable;
    private float flightTime, restored;

    /// <summary>随本次施放一同回收的绘制层。</summary>
    private ShadowSiphonDrawing drawing;

    /// <summary>检查点选对象的敌我、活跃状态、射程及脚下格子的许可。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="request">点选人物和任务限制。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget request) =>
        request.Object is Actor { data: not null } receiver &&
        SkillTargetRelationResolver.IsHostile(source, receiver, request.AttackKingdom) &&
        (receiver.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        request.WorldScope?.IsValid() != false && Allows(World.world, receiver.current_position, request);

    /// <summary>检查真正发生作用的地图格。</summary>
    /// <param name="map">施放所属世界。</param>
    /// <param name="point">目标脚点、触点或回血位置。</param>
    /// <param name="request">正式入口交来的任务限制。</param>
    private static bool Allows(MapBox map, Vector2 point, in ActiveAbilityTarget request) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)) is { } tile &&
        request.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>记住本次施放的双方身份，在施术者脚边开始聚影。</summary>
    /// <param name="input">共用入口交来的实际施放位置。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        startedAt = Map.getCurWorldTime();
        sourceId = Source.id;
        if (!CanTarget(Source, order))
        {
            Report("汲影目标无效", input.Target, 0f, Vector2.zero, kind: EffectEventKind.Interrupted);
            return;
        }

        targetData = target.data;
        outward = Source.flip ? Vector2.right : Vector2.left;
        ReadAim();
        head = launch;
        heading = outward;
        drawing = Own(new ShadowSiphonDrawing(Root, appearance.Target > 1f));
        Note("汲影聚影", head, EffectEventKind.Preparing, targetData.id);
        Draw();
    }

    /// <summary>推进聚影和送影，等待一次伤害回执，再按返回或落空收尾。</summary>
    /// <param name="elapsed">从受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (drawing == null)
        {
            Complete();
            return;
        }
        if (Map.units.get(sourceId) != Source || order.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }

        switch (phase)
        {
            case Phase.Gathering:
            case Phase.Reaching:
                ReachTarget();
                break;
            case Phase.Returning:
                ReturnToSource();
                break;
            case Phase.Recovering when time - phaseAt >= FadeDuration:
                Note("汲影收尽", head, EffectEventKind.Completed);
                Complete();
                return;
        }
        Draw();
    }

    /// <summary>在接触前跟踪原人，移出射程、转为友方或失效时收影。</summary>
    private void ReachTarget()
    {
        if (target.data != targetData || Map.units.get(targetData.id) != target || !CanTarget(Source, order))
        {
            Recover("汲影落空");
            return;
        }

        ReadAim();
        if (phase == Phase.Gathering)
        {
            head = launch;
            heading = outward;
            if (time < GatherTime) return;
            phase = Phase.Reaching;
            phaseAt = time;
            Note("汲影送影", launch, EffectEventKind.Released, targetData.id);
        }

        float progress = Mathf.Clamp01((time - phaseAt) / ReachTime);
        head = Vector3.Lerp(launch, touch, progress * (.76f + .24f * progress));
        heading = outward;
        if (progress < 1f) return;
        if (!Allows(Map, touch, order))
        {
            Recover("汲影落空");
            return;
        }

        var damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Neg, damageOrigin: order.RuntimeData.DamageOrigin);
        if (!CombatDamageEffects.QueueContact(damage, targetData.id, touch, 1f, OnDamage))
        {
            Recover("汲影落空");
            return;
        }

        phase = Phase.AwaitingDamage;
        phaseAt = time;
        Note("汲影触及", touch, EffectEventKind.Contact, targetData.id);
    }

    /// <summary>把两端落在原版人物近脚处。触点取敌人面向来影的一侧。</summary>
    private void ReadAim()
    {
        Vector2 step = target.current_position - Source.current_position;
        if (step.sqrMagnitude > .0001f) outward = step.normalized;
        float separation = step.magnitude;
        launch = LaunchPoint(Source, outward, separation);
        touch = TouchPoint(target, outward, separation);
    }

    internal static Vector3 LaunchPoint(Actor actor, Vector2 axis, float distance) =>
        SpatialActorPose.Foot(actor) + Vector3.forward * .08f + (Vector3)(axis * Mathf.Min(.27f, distance * .25f));

    internal static Vector3 TouchPoint(Actor actor, Vector2 axis, float distance)
    {
        float height = SpatialActorPose.Height(actor);
        return SpatialActorPose.Foot(actor) + Vector3.forward * (height * .30f) -
            (Vector3)(axis * Mathf.Min(height * .24f, distance * .25f));
    }

    internal static Vector3 ReturnPoint(Actor actor) =>
        SpatialActorPose.Foot(actor) + Vector3.forward * (SpatialActorPose.Height(actor) * .32f);

    internal static Vector3 ReturnPath(Vector3 start, Vector3 end, Vector2 axis, float progress)
    {
        float travel = progress * (.38f + .62f * progress);
        Vector2 across = new(-axis.y, axis.x);
        return Vector3.Lerp(start, end, travel) + ((Vector3)across * .18f + Vector3.forward * .17f) *
            (4f * travel * (1f - travel));
    }

    /// <summary>以队列交回的实际扣血决定本次能带回多少生命。</summary>
    /// <param name="result">实际减少的生命和实际被盾吸收的量。</param>
    private void OnDamage(DamageSettlement result)
    {
        if (stopped || Map != World.world) return;
        time = (float)(Map.getCurWorldTime() - startedAt);
        if (result.HealthLost <= 0)
        {
            if (result.ShieldAbsorbed > 0f)
                Report("汲影被挡", touch, time, outward, targetData.id, shield: result.ShieldAbsorbed,
                    kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: touch.z);
            Recover(result.ShieldAbsorbed > 0f ? "汲影散影" : "汲影未扣血");
            Draw();
            return;
        }

        Report("汲影扣血", touch, time, outward, targetData.id, result.HealthLost, result.ShieldAbsorbed,
            EffectEventKind.Damage, height: touch.z);
        ReportResult(SpellResultKind.Damage, touch, outward, targetData.id, result.HealthLost, height: touch.z);
        if (!SourceAlive || Map.units.get(sourceId) != Source || order.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }

        recoverable = Mathf.Min(MaxRestore, result.HealthLost);
        flightTime = Mathf.Clamp(Vector2.Distance(touch, Source.current_position) / 14f, .16f, .28f);
        phase = Phase.Returning;
        phaseAt = time;
        heading = -outward;
        Note("汲影抽回", touch, EffectEventKind.Recovering, targetData.id);
        Draw();
    }

    /// <summary>从实际触点折回原人身侧，抵达时才用共同入口补血。</summary>
    private void ReturnToSource()
    {
        Vector3 receiver = ReturnPoint(Source);
        float progress = Mathf.Clamp01((time - phaseAt - CondenseTime) / flightTime);
        Vector3 next = ReturnPath(touch, receiver, outward, progress);
        Vector2 step = next - head;
        if (step.sqrMagnitude > .0001f) heading = step.normalized;
        head = next;
        if (progress < 1f) return;
        if (!Allows(Map, receiver, order))
        {
            Recover("汲影散影");
            return;
        }

        float before = SpringHealCast.ReadLife(Source).Current;
        CombatResourceEffects.RestoreHealth(Source, recoverable);
        restored = Mathf.Max(0f, SpringHealCast.ReadLife(Source).Current - before);
        Report(restored > 0f ? "汲影实际恢复" : "汲影未恢复", head, time, heading, sourceId,
            kind: EffectEventKind.WorldResult, strength: restored, height: head.z);
        if (restored > 0f)
            ReportResult(SpellResultKind.Healed, head, heading, sourceId, restored, height: head.z);
        Recover("汲影收影");
    }

    /// <summary>在当时的影尖位置收势。</summary>
    /// <param name="name">供实录识别的收势原因。</param>
    private void Recover(string name)
    {
        phase = Phase.Recovering;
        phaseAt = time;
        Note(name, head, EffectEventKind.Recovering);
    }

    /// <summary>依据这一帧实际阶段提交像素。</summary>
    private void Draw()
    {
        float age = time - phaseAt;
        drawing.BeginFrame(head);
        if (appearance.Target > 1f)
        {
            float size = appearance.At(time, appearance.Seconds);
            float gather = Mathf.Clamp01(age / GatherTime);
            float retreat = Mathf.Clamp01(age / FadeDuration);
            switch (phase)
            {
                case Phase.Gathering:
                    drawing.GrandFold(launch, head, outward, Mathf.Max(size, 1f + gather * 3f),
                        gather * .87f, 0f, false);
                    break;
                case Phase.Reaching:
                case Phase.AwaitingDamage:
                    drawing.GrandFold(launch, head, outward, size, 1f, 0f, false);
                    break;
                case Phase.Returning:
                    float returning = Mathf.Clamp01((age - CondenseTime) / flightTime);
                    drawing.GrandFold(touch, head, heading, size, 1f, returning * .24f, true);
                    break;
                case Phase.Recovering:
                    drawing.GrandFold(head, head, heading, size, 1f, retreat, restored > 0f);
                    break;
            }
        }
        switch (phase)
        {
            case Phase.Gathering:
                drawing.Gather(head, outward, Mathf.Clamp01(age / GatherTime));
                break;
            case Phase.Reaching:
                drawing.Reach(head, launch, heading, Mathf.Clamp01(age / ReachTime));
                break;
            case Phase.AwaitingDamage:
                drawing.Contact(touch, outward, 0f, false);
                break;
            case Phase.Returning:
                drawing.Contact(touch, outward, Mathf.Clamp01(age / .10f), true);
                drawing.Return(head, heading, Mathf.Clamp01(age / CondenseTime),
                    Mathf.Clamp01((age - CondenseTime) / flightTime));
                break;
            case Phase.Recovering:
                drawing.Contact(head, heading, Mathf.Clamp01(age / FadeTime), restored > 0f);
                break;
        }
        drawing.Publish();
    }

    /// <summary>提前离开或换世界时关闭本次施放，忽略迟到的回执。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && drawing != null && Map == World.world)
            Note("汲影中止", head, EffectEventKind.Interrupted);
    }

    /// <summary>按真实坐标、离地高度和世界时钟记录实录事件。</summary>
    /// <param name="name">事件名。</param>
    /// <param name="point">当时的世界位置。</param>
    /// <param name="kind">事件类别。</param>
    /// <param name="actor">事件涉及的人物编号。</param>
    private void Note(string name, Vector3 point, EffectEventKind kind, long actor = 0) =>
        Report(name, point, time, heading, actor, kind: kind, height: point.z);
}
