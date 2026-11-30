using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>让一片短暮影只接触指定敌人一次，入睡与醒来均交给原版。</summary>
internal sealed partial class DuskLullCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.DuskLull", "element_root/entropy",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Control,
        Pattern = new("#a6afd1")
        {
            Release = GatherTime,
            Results = [SpellResultKind.Arrived],
            VisualScale = true,
            VisualGrowth = true,
            Create = (input, aim, _, look, _) => Create(input, aim, look),
        },
    };

    /// <summary>正式施放和实录共用的编号。</summary>
    internal const string AbilityId = "basic.dusk_lull";

    /// <summary>单次灵力消耗与从人物脚位量起的点选距离。</summary>
    internal const float Cost = 4f, Range = 4f;

    /// <summary>聚影、最长行进、落地、空收及原版睡眠的世界秒数。</summary>
    internal const float GatherTime = .13f, FlightLimit = .46f, SettleTime = .23f, FoldTime = .14f, SleepTime = .65f;

    /// <summary>命中后给巨幕留出翻落、贴地和抽回布角的时间。</summary>
    private float SettleDuration => appearance.Target > 1f ? .57f : SettleTime;

    /// <summary>影布前缘每世界秒的移动距离与实际接触半径。</summary>
    internal const float Speed = 12f, EdgeRadius = .07f;

    /// <summary>原版睡眠编号。</summary>
    internal const string SleepId = "sleeping";

    /// <summary>保留原点选、人物和编号，途中不换目标。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly Actor receiver;
    private readonly ActorData receiverData;
    private readonly long receiverId;

    /// <summary>巨相幕布的生长曲线，以及实际放出影布时的位置。</summary>
    private readonly SpellAppearance appearance;
    private Vector3 launch;

    /// <summary>前一拍的身体范围、本拍影布前缘和来向。</summary>
    private AbilityCapsule previousBody;
    private Vector3 edge;
    private Vector2 heading;

    /// <summary>施放时间、阶段起点和空收时保留的展开程度。</summary>
    private float time, releasedAt = -1f, resolvedAt = -1f, opening;

    /// <summary>是否已从同一个人物读回原版睡眠。</summary>
    private bool slept;

    /// <summary>只留住正式受理时点选的人物。</summary>
    /// <param name="order">带有阵营和任务范围的点选。</param>
    /// <param name="receiver">已经通过检查的目标。</param>
    /// <param name="appearance">阵位约定的外观大小和展开时间。</param>
    private DuskLullCast(in ActiveAbilityTarget order, Actor receiver, SpellAppearance appearance)
    {
        this.order = order;
        this.receiver = receiver;
        receiverData = receiver.data;
        receiverId = receiverData.id;
        this.appearance = appearance;
    }

    /// <summary>在支付前确认近处接地、清醒且可以进入原版睡眠的敌人。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="order">点选人物及本次施放的许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget order)
    {
        MapBox map = World.world;
        if (map == null || source?.data == null || order.Object is not Actor { data: not null } actor ||
            !SkillTargetRelationResolver.IsHostile(source, actor, order.AttackKingdom) ||
            (actor.current_position - source.current_position).sqrMagnitude > Range * Range ||
            !WallSparkContact.IsGrounded(map, actor) || actor.isLying() || actor.hasStatus(SleepId) ||
            order.WorldScope?.IsValid() == false ||
            order.WorldScope?.Allows(AbilityId, WallSparkContact.TileAt(map, actor.current_position)) == false)
            return false;

        StatusAsset sleep = AssetManager.status.get(SleepId);
        return sleep != null && actor.asset.allowed_status_tiers >= sleep.tier &&
            (!sleep.affects_mind || !actor.hasTag("strong_mind"));
    }

    /// <summary>从正式施放入口受理，失败时交由共用入口退回支付。</summary>
    /// <param name="input">共用施放入口交来的施术者。</param>
    /// <param name="order">原点选。</param>
    internal static DuskLullCast Create(PixelWorldCastInput input, ActiveAbilityTarget order) =>
        Create(input, order, default);

    /// <summary>普通招式和巨相共用同一个施放检查。</summary>
    /// <param name="input">本次施术者及出手资料。</param>
    /// <param name="order">原点选。</param>
    /// <param name="appearance">阵位约定的外观大小和展开时间。</param>
    private static DuskLullCast Create(PixelWorldCastInput input, ActiveAbilityTarget order, SpellAppearance appearance) =>
        CanTarget(input.Source, order) ? new DuskLullCast(order, (Actor)order.Object, appearance) : null;

    /// <summary>从实际脚边起影，记住原人物的第一拍位置。</summary>
    /// <param name="input">共用施放入口提供的初始方向。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        heading = input.Right ? Vector2.right : Vector2.left;
        Vector3 foot = SpatialActorPose.Foot(receiver);
        previousBody = ActorHitBoundary.Create(foot, SpatialActorPose.Height(receiver), Vector3.zero);
        Gather(foot);
        CreateDrawing();
        Note("暮眠聚影", EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>再次检查点选，再送影到首个真实接触点，最后折回或落地。</summary>
    /// <param name="elapsed">从受理开始经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        float stepTime = elapsed - time;
        time = elapsed;
        if (resolvedAt < 0f)
        {
            if (receiver.data != receiverData || Map.units.get(receiverId) != receiver ||
                !CanTarget(Source, order))
                Resolve(receiver.data == receiverData && receiver.hasStatus(SleepId) ?
                    "暮眠目标先睡" : "暮眠落空", EffectEventKind.Recovering);
            else
                AdvanceShadow(stepTime);
        }

        if (resolvedAt >= 0f && time - resolvedAt >= (slept ? SettleDuration : FoldTime))
        {
            Note("暮眠收尽", EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>聚影贴着施术者身侧，放出后以影布前缘为起点逐段掠行。</summary>
    /// <param name="stepTime">从上一拍至今的世界秒数。</param>
    private void AdvanceShadow(float stepTime)
    {
        Vector3 foot = SpatialActorPose.Foot(receiver);
        float height = SpatialActorPose.Height(receiver);
        var body = ActorHitBoundary.Create(foot, height, Vector3.zero);
        if (releasedAt < 0f)
        {
            Gather(foot);
            previousBody = body;
            if (time < GatherTime) return;
            releasedAt = time;
            launch = edge;
            Note("暮眠送影", EffectEventKind.Released);
            return;
        }

        Vector3 aim = foot + Vector3.forward * (height * .32f);
        Vector3 next = Vector3.MoveTowards(edge, aim, Speed * stepTime);
        Vector2 travel = (Vector2)(next - edge);
        if (travel.sqrMagnitude > .000001f) heading = travel.normalized;
        opening = Mathf.Clamp01((time - releasedAt) / .24f);

        var before = new AbilityCapsule(0, edge, edge, EdgeRadius, null);
        var after = new AbilityCapsule(0, next, next, EdgeRadius, null);
        bool touched = AbilityPairSweep.Find(before, after, previousBody, body, out float hit, out Vector3 point, out _);
        float stop = FirstStop(before, after, out bool wall);
        if (stop <= 1f && (!touched || stop <= hit + .00001f))
        {
            edge = Vector3.Lerp(edge, next, stop);
            Resolve(wall ? "暮眠受阻" : "暮眠失去许可", wall ? EffectEventKind.Clash : EffectEventKind.Recovering);
        }
        else if (touched)
        {
            edge = point;
            Note("暮眠触及", EffectEventKind.Contact);
            slept = TrySleep(receiver);
            Resolve(slept ? "暮眠入睡" : "暮眠未入睡", EffectEventKind.WorldResult, slept ? 1f : 0f);
            // 原版睡眠确实生效时，才允许从受术者脚下接出后招。
            if (slept) ReportResult(SpellResultKind.Arrived, foot, heading, receiverId, 1f);
        }
        else
        {
            edge = next;
            previousBody = body;
            if (time - releasedAt >= FlightLimit) Resolve("暮眠落空", EffectEventKind.Recovering);
        }
    }

    internal static bool TrySleep(Actor actor) => actor.makeSleep(SleepTime) &&
        actor.getStatusesDict().TryGetValue(SleepId, out Status sleep) &&
        sleep.sim_object == actor && !sleep.is_finished && sleep.getRemainingTime() > 0d;

    /// <summary>在施术者近脚处折出窄布，保持朝向原点选。</summary>
    /// <param name="foot">目标当前的脚下位置。</param>
    private void Gather(Vector3 foot)
    {
        Vector3 start = SpatialActorPose.Foot(Source);
        Vector2 offset = (Vector2)(foot - start);
        if (offset.sqrMagnitude > .000001f) heading = offset.normalized;
        edge = start + (Vector3)(heading * Mathf.Min(.29f, offset.magnitude * .25f)) + Vector3.forward * .18f;
    }

    /// <summary>在实际停下的位置开始折回，只在此处确认一次结果。</summary>
    /// <param name="name">实录用的结果名。</param>
    /// <param name="kind">经过的事件阶段。</param>
    /// <param name="strength">原版确实入睡时为一。</param>
    private void Resolve(string name, EffectEventKind kind, float strength = 0f)
    {
        resolvedAt = time;
        Note(name, kind, strength);
    }

    /// <summary>在原世界中途取消时记录最后一拍的位置。</summary>
    protected override void OnCancel()
    {
        if (!Finished && Map == World.world) Note("暮眠中止", EffectEventKind.Interrupted);
    }

    /// <summary>以影布前缘的实际位置和原目标编号记录事件。</summary>
    /// <param name="name">实录中的事件名。</param>
    /// <param name="kind">事件阶段。</param>
    /// <param name="strength">原版确认的结果。</param>
    private void Note(string name, EffectEventKind kind, float strength = 0f) =>
        Report(name, edge, time, heading, receiverId, kind: kind, strength: strength, height: edge.z);
}
