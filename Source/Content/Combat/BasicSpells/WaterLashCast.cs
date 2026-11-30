using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从身前卷起水带，只用鞭梢打一次指定的敌人。</summary>
internal sealed class WaterLashCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WaterLash", "element_root/water",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#9be8e7")
        {
            Release = Windup,
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Damage],
            Create = (input, aim, _, look, _) => Create(input, aim, look),
        },
    };

    /// <summary>基础法术编号、灵力费用、最远脚距及减伤前的水伤。</summary>
    internal const string AbilityId = "basic.water_lash";
    internal const float Cost = 4f, Range = 2.9f, BaseDamage = 18f;

    /// <summary>收带、甩鞭、收梢和水珠消失的世界秒数。</summary>
    internal const float Windup = .16f, Swing = .18f, Recoil = .16f, Fade = .28f;

    /// <summary>把弯曲运动切成短段，段内连续检查鞭梢、墙和人物的位移。</summary>
    private const float SampleStep = 1f / 90f;

    /// <summary>正式施放请求与当时指定的人物身份。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly ActorData targetData;
    private readonly long targetId;
    /// <summary>系列法术指定的水带巨相。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>上一小段与下一小段的鞭形，以及上一帧取得的双方脚位和身体边界。</summary>
    private WaterLashPath path = new(), nextPath = new();
    private Vector3 sampledFoot;
    private AbilityCapsule sampledBody;
    private float sampledAt;

    /// <summary>出手朝向、放出长度和水带离施术者脚底的高度。</summary>
    private Vector2 direction;
    private float reach, lift;

    /// <summary>正式伤害、当前敌我判断与本次画层。</summary>
    private GetHitEvent damage;
    private CombatTargeting.CastEnemies enemies;
    private WaterLashDrawing drawing;

    /// <summary>收势冻结的触点和时间，以及会晚一帧返回的伤害回执状态。</summary>
    private Vector3 contact;
    private Vector2 contactDirection;
    private double started;
    private float recoveredAt = -1f;
    private bool released, touched, waitingForDamage, cancelled;

    /// <summary>保留原选敌和任务许可。</summary>
    /// <param name="order">正式入口的对象选择。</param>
    /// <param name="appearance">水带的外观和长成所需的时间。</param>
    private WaterLashCast(in ActiveAbilityTarget order, SpellAppearance appearance)
    {
        this.order = order;
        this.appearance = appearance;
        targetData = order.Object.a.data;
        targetId = targetData.id;
    }

    /// <summary>墙和高度留到挥鞭时判断，让受理后的空挥也能正常收势。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="order">指定敌人和可选任务边界。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget order) =>
        source?.isAlive() == true && order.Object?.isActor() == true &&
        SkillTargetRelationResolver.IsHostile(source, order.Object, order.AttackKingdom) &&
        InReach(source, order.Object.a, order.WorldScope);

    /// <summary>供基础法术登记使用的静态入口。</summary>
    /// <param name="input">正式入口给出的施术者与攻击阵营。</param>
    /// <param name="order">选定目标及任务限制。</param>
    internal static WaterLashCast Create(PixelWorldCastInput input, ActiveAbilityTarget order) =>
        Create(input, order, default);

    /// <summary>普通水鞭和巨相共享选敌与距离检查。</summary>
    /// <param name="input">正式施放时的来源。</param>
    /// <param name="order">指定目标及任务限制。</param>
    /// <param name="appearance">词条选中的外观和生长节奏。</param>
    private static WaterLashCast Create(PixelWorldCastInput input, ActiveAbilityTarget order, SpellAppearance appearance) =>
        CanTarget(input.Source, order) ? new WaterLashCast(order, appearance) : null;

    /// <summary>真实接触后的水珠留在原位散尽。</summary>
    protected override bool SurvivesSource => touched;

    /// <summary>按当前双方脚位对准水带，记录结算来源并建立画层。</summary>
    /// <param name="input">这次正式受理的施术者、朝向和阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        started = Map.getCurWorldTime();
        sampledFoot = SpatialActorPose.Foot(Source);
        Actor target = order.Object.a;
        sampledBody = BodyOf(target);
        Vector2 offset = target.current_position - (Vector2)sampledFoot;
        direction = offset.sqrMagnitude > .00001f ? offset.normalized : input.Right ? Vector2.right : Vector2.left;
        reach = Mathf.Max(.09f, offset.magnitude);
        lift = SpatialActorPose.Height(Source) * .52f;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? order.AttackKingdom ?? Source.kingdom, targetId);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Water, damageOrigin: order.RuntimeData.DamageOrigin);
        drawing = Own(new WaterLashDrawing(Root, unchecked((int)Id), direction, appearance));
        path.Sample(sampledFoot, lift, direction, reach, 0f);
        Note("水鞭收带", path.Tip, 0f, direction, EffectEventKind.Preparing, targetId);
        if (path.TryBlock(path, Map, order.WorldScope, 1f, out var block))
            StopAtBlock(block, 0f);
        Draw(0f);
    }

    /// <summary>先核对指定敌人，再推进水带和连续碰撞，最后按真实结果收势。</summary>
    /// <param name="elapsed">经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (recoveredAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false)
            {
                Cancel();
                return;
            }

            Actor target = Map.units.get(targetId);
            if (target?.data != targetData || !enemies.Matches(target) || !InReach(Source, target, order.WorldScope))
                Miss(elapsed);
            else
                Sweep(elapsed, SpatialActorPose.Foot(Source), BodyOf(target));
        }

        if (recoveredAt >= 0f && elapsed - recoveredAt >= (touched ? Fade : Recoil) && !waitingForDamage)
        {
            Note("水鞭收尽", touched ? contact : path.Points[0], elapsed, direction, EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw(elapsed);
    }

    /// <summary>在同一小段内比较鞭梢触身和整根水带遇墙的先后。</summary>
    /// <param name="elapsed">当前世界时间换算成施放秒数。</param>
    /// <param name="foot">施术者当前实际脚位。</param>
    /// <param name="body">指定敌人当前的三维身体边界。</param>
    private void Sweep(float elapsed, Vector3 foot, in AbilityCapsule body)
    {
        float end = Mathf.Min(elapsed, Windup + Swing);
        if (end <= sampledAt) return;

        float from = sampledAt;
        var previousBody = sampledBody;
        while (from < end)
        {
            bool striking = from >= Windup;
            float to = Mathf.Min(end, Mathf.Min(from + SampleStep, striking ? Windup + Swing : Windup));
            float towardCurrent = Mathf.InverseLerp(sampledAt, elapsed, to);
            var nextBody = sampledBody.At(body, towardCurrent);
            nextPath.Sample(Vector3.Lerp(sampledFoot, foot, towardCurrent), lift, direction, reach, to);
            if (striking && !released)
            {
                released = true;
                Note("水鞭甩出", path.Tip, from, direction, EffectEventKind.Released, targetId);
            }

            WaterLashPath.Touch hit = default;
            bool hasHit = striking && path.TryHit(nextPath, previousBody, nextBody, out hit);
            if (path.TryBlock(nextPath, Map, order.WorldScope, hasHit ? hit.Fraction : 1f, out var block))
            {
                StopAtBlock(block, Mathf.Lerp(from, to, block.Fraction));
                return;
            }
            if (hasHit)
            {
                path.StopAt(nextPath, hit);
                Hit(hit.Point, Mathf.Lerp(from, to, hit.Fraction));
                return;
            }

            (path, nextPath) = (nextPath, path);
            previousBody = nextBody;
            from = to;
        }

        sampledAt = end;
        sampledFoot = foot;
        sampledBody = body;
        if (end >= Windup + Swing) Miss(end);
    }

    /// <summary>仅将一次真实鞭梢触点交给共用水伤队列。</summary>
    /// <param name="point">鞭梢与原目标身体相交的表面。</param>
    /// <param name="at">首次相交的经过时间。</param>
    private void Hit(Vector3 point, float at)
    {
        touched = true;
        recoveredAt = at;
        contact = point;
        Vector2 tangent = path.Tip - path.Points[path.Last - 1];
        contactDirection = tangent.sqrMagnitude > .00001f ? tangent.normalized : direction;
        Note("水鞭触身", contact, at, contactDirection, EffectEventKind.Contact, targetId);
        waitingForDamage = CombatDamageEffects.QueueContact(damage, targetId, contact, 1f, Resolve);
        if (!waitingForDamage) Resolve(default);
    }

    /// <summary>只用原版受击回执报告扣血和护盾吸收。</summary>
    /// <param name="settlement">受击队列交回的实际生命与护盾变化。</param>
    private void Resolve(DamageSettlement settlement)
    {
        if (cancelled || Map != World.world) return;
        waitingForDamage = false;
        float at = (float)(Map.getCurWorldTime() - started);
        if (settlement.HealthLost > 0)
        {
            Report("水鞭受伤", contact, at, contactDirection, targetId, settlement.HealthLost,
                settlement.ShieldAbsorbed, EffectEventKind.Damage, height: contact.z);
            ReportResult(SpellResultKind.Damage, contact, contactDirection, targetId, settlement.HealthLost,
                height: contact.z);
        }
        else if (settlement.ShieldAbsorbed > 0f)
            Report("水鞭护盾吸收", contact, at, contactDirection, targetId, shield: settlement.ShieldAbsorbed,
                kind: EffectEventKind.Clash, strength: settlement.ShieldAbsorbed, height: contact.z);
        else
            Note(settlement.SettledCount > 0 ? "水鞭触而未伤" : "水鞭未结算", contact, at, contactDirection,
                EffectEventKind.WorldResult, targetId);
    }

    /// <summary>在真实障碍前截住水带，沿原路空收。</summary>
    /// <param name="block">挡住水带的地格边缘。</param>
    /// <param name="at">水带首次遇阻的经过时间。</param>
    private void StopAtBlock(in WaterLashPath.Touch block, float at)
    {
        path.StopAt(at == 0f ? path : nextPath, block);
        recoveredAt = at;
        Note("水鞭路径受阻", block.Point, at, direction, EffectEventKind.WorldResult);
    }

    /// <summary>指定目标已离开近程或鞭梢全程未够到，空收本次最后的水形。</summary>
    /// <param name="at">确认落空的经过时间。</param>
    private void Miss(float at)
    {
        recoveredAt = at;
        Note("水鞭落空", path.Tip, at, direction, EffectEventKind.WorldResult, targetId);
    }

    /// <summary>把实际鞭形、阶段与已确认的接触交给画层。</summary>
    /// <param name="elapsed">经过的世界秒数。</param>
    private void Draw(float elapsed) =>
        drawing.Draw(path, elapsed, recoveredAt, touched, contact, contactDirection);

    /// <summary>退出时由原版施放宿主回收画布。</summary>
    protected override void OnCancel()
    {
        cancelled = true;
        if (!Finished && drawing != null && Map == World.world)
            Note("水鞭中断", path.Tip, (float)(Map.getCurWorldTime() - started), direction, EffectEventKind.Interrupted);
    }

    /// <summary>记录实际地图位置和高度。</summary>
    /// <param name="phase">已经发生的阶段。</param>
    /// <param name="point">地图位置及离地高度。</param>
    /// <param name="at">经过的世界秒数。</param>
    /// <param name="axis">这一拍的来向。</param>
    /// <param name="kind">导出事件种类。</param>
    /// <param name="target">实际涉及的人物编号。</param>
    private void Note(string phase, Vector3 point, float at, Vector2 axis, EffectEventKind kind, long target = 0) =>
        Report(phase, point, at, axis, target, kind: kind, height: point.z);

    /// <summary>取原版脚位和体型构成的三维身体边界。</summary>
    /// <param name="target">本次原选敌。</param>
    internal static AbilityCapsule BodyOf(Actor target) =>
        ActorHitBoundary.Create(SpatialActorPose.Foot(target), SpatialActorPose.Height(target), Vector3.zero);

    /// <summary>双方脚距要在受理范围内，指定敌人脚下也要落在任务许可内。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="target">原选敌。</param>
    /// <param name="scope">可选的任务边界。</param>
    private static bool InReach(Actor source, Actor target, ConstructionWorldScope scope) =>
        (target.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        target.current_tile != null && (scope == null || scope.IsValid() && scope.Allows(AbilityId, target.current_tile));
}
