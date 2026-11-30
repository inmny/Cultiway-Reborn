using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Usage;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一片叶送过指定友方的肩前，以原版人物的瘟疫特征为唯一结算对象。</summary>
internal sealed partial class ClearBlightCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ClearBlight", "element_root/pos",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#87C77C")
        {
            Release = ReleaseAt,
            Effect = ContactAt,
            PayOnEffect = true,
            // 两份作用量表示最多清除两人的瘟疫，每人仍按原价独立支付。
            Power = true,
            Once = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.StatusCleared],
            Create = (_, aim, part, appearance, targets) => new ClearBlightCast(aim, (Actor)aim.Object, Cost,
                relay: part.Slot.Power == 2f, appearance: appearance, targets: targets),
        },
    };

    /// <summary>登记编号、灵力消耗和点选距离。</summary>
    internal const string AbilityId = "basic.clear_blight";
    internal const float Cost = 4f, Range = 7f;

    /// <summary>原版瘟疫特征编号。</summary>
    internal const string Plague = "plague";

    /// <summary>离手、到达肩后、翻到肩前及两种收势的世界秒数。</summary>
    internal const float ReleaseAt = .12f, TurnAt = .34f, ContactAt = .47f, ClearFor = .28f, EmptyFor = .14f;
    internal const float GrandClear = .62f;

    /// <summary>完成头一份净疫后，只能在这一小段距离内从实际触点转递。</summary>
    private const float RelayRange = 2.4f;

    /// <summary>受理时的点选、当前受术人及其资料编号。</summary>
    private readonly ActiveAbilityTarget request;
    private Actor recipient;
    private ActorData recipientData;
    private long recipientId;
    /// <summary>阵法在实际清除瘟疫时支付的灵力。</summary>
    private readonly float paymentCost;

    /// <summary>是否给第二次净疫留有费用，以及第二叶的起手时点。</summary>
    private readonly bool relay;
    private float relayAt = -1f;
    /// <summary>巨叶的增长曲线和需要由其他阵位处理的病人。</summary>
    private readonly SpellAppearance appearance;
    private readonly SpellPatternTargets targets;

    /// <summary>远景里的巨叶需要留出一拍，才能看清碎叶从实际触点回落。</summary>
    private float SettleFor => cleared ? appearance.Target > 1f ? GrandClear : ClearFor : EmptyFor;

    /// <summary>离手点、当前叶心、出手方向和受术者朝向。</summary>
    private Vector3 launch, leaf;
    private Vector2 direction, facing;
    private ClearBlightDrawing drawing;

    /// <summary>送叶和收势的实际时点，以及回读确认的结算结果。</summary>
    private bool released, cleared;
    private float poseAt, resolvedAt = -1f;

    /// <summary>固定唯一的受术者，便于发现人物被回收或换用。</summary>
    /// <param name="request">正式入口交来的对象点选。</param>
    /// <param name="recipient">通过检查的原版人物。</param>
    /// <param name="paymentCost">分位应付的灵力，原术已预付。</param>
    /// <param name="relay">本阵位是否预留另一份净疫，只在前一次成功后接出。</param>
    /// <param name="appearance">巨叶的大小和增长速度。</param>
    /// <param name="targets">需要留给其余阵位的病人。</param>
    private ClearBlightCast(in ActiveAbilityTarget request, Actor recipient, float paymentCost = 0f, bool relay = false,
        SpellAppearance appearance = default, SpellPatternTargets targets = null)
    {
        this.paymentCost = paymentCost;
        this.request = request;
        this.relay = relay;
        this.appearance = appearance;
        this.targets = targets;
        FixRecipient(recipient);
    }

    /// <summary>记下这一叶实际跟随的人物身份。</summary>
    /// <param name="recipient">通过检查的原版人物。</param>
    private void FixRecipient(Actor recipient)
    {
        this.recipient = recipient;
        recipientData = recipient.data;
        recipientId = recipientData.id;
    }

    /// <summary>在付费前检查人物身上的原版瘟疫、友方关系、距离和世界许可。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="target">人物点选和可选的世界许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) =>
        target.Object is Actor actor && CanReach(source, actor, target) && actor.hasTrait(Plague);

    /// <summary>共用施法入口在受理时建立一次净疫。</summary>
    /// <param name="input">实际施放来源。</param>
    /// <param name="target">原来的点选。</param>
    internal static ClearBlightCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanTarget(input.Source, target) ? new ClearBlightCast(target, (Actor)target.Object) : null;

    /// <summary>沿用共用的友方判定，用人物当前位置量点选距离。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="actor">指定受术者。</param>
    /// <param name="target">点选时的阵营和世界许可。</param>
    internal static bool CanReach(Actor source, Actor actor, in ActiveAbilityTarget target) =>
        source?.data != null && source.isAlive() && actor.data != null && actor.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(source, actor, target.AttackKingdom) &&
        (actor.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        actor.current_tile is { } tile &&
        (target.WorldScope == null || target.WorldScope.IsValid() && target.WorldScope.Allows(AbilityId, tile));

    /// <summary>取原版人物身前的出手点，建立背面与前面两张画布。</summary>
    /// <param name="input">正式入口交来的备用朝向。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        direction = (recipient.current_position - Source.current_position).normalized;
        if (direction == Vector2.zero) direction = input.Right ? Vector2.right : Vector2.left;
        facing = recipient.flip ? Vector2.right : Vector2.left;
        leaf = launch = SpatialActorPose.Hand(Source, direction, SpatialActorPose.Height(Source) * .32f);
        drawing = Own(new ClearBlightDrawing(Root, appearance));
        Note("净疫聚叶", 0f, EffectEventKind.Preparing);
    }

    /// <summary>跟随原受术者，叶面翻到其肩前时结算，随后收去画层。</summary>
    /// <param name="elapsed">受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        float age = relayAt < 0f ? elapsed : elapsed - relayAt;
        if (resolvedAt < 0f)
        {
            if (recipient.data != recipientData || recipientData.id != recipientId ||
                !CanReach(Source, recipient, request) || !recipient.hasTrait(Plague) ||
                relayAt >= 0f && (recipient.current_position - (Vector2)launch).sqrMagnitude > RelayRange * RelayRange)
                Resolve(elapsed);
            else
            {
                MoveLeaf(age, elapsed);
                if (age >= ContactAt)
                {
                    Note("净疫触肩", elapsed, EffectEventKind.Contact);
                    cleared = RemovePlague();
                    Resolve(elapsed);
                }
            }
        }

        if (resolvedAt >= 0f && elapsed - resolvedAt >= SettleFor)
        {
            if (relay && relayAt < 0f && cleared && TryRelay(elapsed))
            {
                Draw(elapsed);
                return;
            }
            Note("净疫收尽", elapsed, EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw(elapsed);
    }

    /// <summary>从第一叶的真实触点找最近的带疫友方，第二叶继续由原施术者支付。</summary>
    /// <param name="elapsed">整招经过的世界秒数。</param>
    private bool TryRelay(float elapsed)
    {
        Vector2 contact = leaf;
        var next = CombatTargeting.CandidateChunks(contact, RelayRange)
            .Where(actor => actor != null && actor != recipient && CanReach(Source, actor, request) &&
                actor.hasTrait(Plague) && (actor.current_position - contact).sqrMagnitude <= RelayRange * RelayRange &&
                targets?.CanAffect(actor.id, branch: true) != false)
            .OrderBy(actor => (actor.current_position - contact).sqrMagnitude)
            .ThenBy(actor => actor.id)
            .FirstOrDefault();
        if (next == null) return false;

        FixRecipient(next);
        relayAt = elapsed;
        launch = leaf;
        Vector2 step = recipient.current_position - contact;
        if (step != Vector2.zero) direction = step.normalized;
        facing = recipient.flip ? Vector2.right : Vector2.left;
        resolvedAt = -1f;
        poseAt = 0f;
        released = cleared = false;
        Note("净疫转递", elapsed, EffectEventKind.Preparing);
        return true;
    }

    /// <summary>先送到背肩外侧，再由上向下翻过受术者肩前。</summary>
    /// <param name="age">这一叶起手后经过的世界秒数。</param>
    /// <param name="elapsed">受理后经过的世界秒数。</param>
    private void MoveLeaf(float age, float elapsed)
    {
        poseAt = Mathf.Min(age, ContactAt);
        if (!released)
        {
            if (relayAt < 0f) launch = SpatialActorPose.Hand(Source, direction, SpatialActorPose.Height(Source) * .32f);
            leaf = launch;
            if (age < ReleaseAt) return;
            released = true;
            Note("净疫送叶", elapsed, EffectEventKind.Released);
            if (appearance.Target > 1f) Note("净疫巨叶离手", elapsed, EffectEventKind.Released);
        }

        leaf = LeafAt(launch, recipient, age, out facing);
    }

    internal static Vector3 LeafAt(Vector3 launch, Actor recipient, float age, out Vector2 facing)
    {
        Vector3 foot = SpatialActorPose.Foot(recipient);
        float height = SpatialActorPose.Height(recipient);
        facing = recipient.flip ? Vector2.right : Vector2.left;
        Vector3 back = foot - (Vector3)facing * (.46f * height) + Vector3.forward * (.78f * height);
        Vector3 front = foot + (Vector3)facing * (.22f * height) + Vector3.forward * (.61f * height) -
                        Vector3.up * (.08f * height);
        if (age < TurnAt)
        {
            float flight = Mathf.InverseLerp(ReleaseAt, TurnAt, age);
            return Vector3.Lerp(launch, back, flight) + Vector3.forward * (.25f * Mathf.Sin(Mathf.PI * flight));
        }

        float turn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(TurnAt, ContactAt, age));
        return Vector3.Lerp(back, front, turn) + Vector3.forward * (.13f * Mathf.Sin(Mathf.PI * turn));
    }

    private void Draw(float elapsed) =>
        drawing.Draw(launch, leaf, direction, facing, poseAt, resolvedAt < 0f ? -1f : elapsed - resolvedAt,
            SettleFor, released, cleared);

    /// <summary>回读原版移除结果，保留此前已有的回满请求，撤掉原版因移除瘟疫新增的回满请求。</summary>
    private bool RemovePlague()
    {
        if (targets?.CanAffect(recipientId) == false) return false;
        using var payment = paymentCost > 0f
            ? ConstructionResources.TryBegin(Source.GetExtend(), "wakan", paymentCost) : null;
        if (paymentCost > 0f && payment == null) return false;

        if (!ClearPlague(recipient)) return false;
        payment?.Commit();
        targets?.Mark(recipientId);
        return true;
    }

    internal static bool ClearPlague(Actor recipient)
    {
        if (!recipient.hasTrait(Plague)) return false;
        bool pendingRefill = recipient.event_full_stats;
        recipient.removeTrait(Plague);
        recipient.event_full_stats = pendingRefill;
        return !recipient.hasTrait(Plague);
    }

    /// <summary>记录一次确认清除或空收。</summary>
    /// <param name="elapsed">实际结算时的世界秒数。</param>
    private void Resolve(float elapsed)
    {
        resolvedAt = elapsed;
        Note(cleared ? "净疫清除" : "净疫空收", elapsed, EffectEventKind.WorldResult, cleared ? 1f : 0f);
        if (cleared) ReportResult(SpellResultKind.StatusCleared, leaf, direction, recipientId, 1f, height: leaf.z);
    }

    /// <summary>把同一人物编号和真实叶心交给游戏事件与实录。</summary>
    /// <param name="phase">可观察的动作阶段。</param>
    /// <param name="elapsed">实际经过的世界秒数。</param>
    /// <param name="kind">事件类型。</param>
    /// <param name="strength">经原版接口确认的清除数量。</param>
    private void Note(string phase, float elapsed, EffectEventKind kind, float strength = 0f) =>
        Report(phase, leaf, elapsed, poseAt < TurnAt ? direction : facing, recipientId,
            kind: kind, strength: strength, height: leaf.z);
}
