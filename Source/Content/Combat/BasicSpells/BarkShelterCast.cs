using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.Libraries;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Usage;
using Cultiway.Core.SkillLibV3.Effects;
using Friflo.Engine.ECS;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一枚带叶木梭送给另一名友方，抵达时只施加一次护甲祝福。</summary>
internal sealed class BarkShelterCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.BarkShelter", "element_root/wood",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Guard,
        Pattern = new("#DB9B5E")
        {
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Release = GatherTime,
            Effect = GatherTime + TravelTime,
            Results = [SpellResultKind.Arrived],
            Create = (input, target, _, look, _) => Build(input, target, look),
        },
    };

    /// <summary>公共登记和实录使用的编号。</summary>
    internal const string AbilityId = "basic.bark_shelter";

    /// <summary>灵力消耗、最远点选距离、护甲点数与状态的世界秒数。</summary>
    internal const float Cost = 4f, Range = 3.2f, ArmorBonus = 6f, Duration = 1f;

    /// <summary>聚梭、飞行、拆片和落空收势的世界秒数。</summary>
    internal const float GatherTime = .10f, TravelTime = .24f, SplitTime = .20f, MissTime = .13f;

    /// <summary>只有巨叶需要更长时间落完，实际护甲仍按原来时限到期。</summary>
    private float SplitDuration => appearance.Target > 1f ? .46f : SplitTime;

    /// <summary>本次点选请求、人物和身份，用于识别原版对象回收。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly Actor recipient;
    private readonly ActorData recipientData;
    private readonly long recipientId;

    /// <summary>这一阵位的冠幅和生长时间，仅供绘画使用。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>出手时的来源编号，施术者离场后仍用于识别这份祝福。</summary>
    private long sourceId;

    /// <summary>本次成功挂上的祝福以及受术者身前的画层。</summary>
    private Entity blessing;
    private BarkShelterDrawing drawing;

    /// <summary>实际掌前、受术者脚位、身前触点和飞梭位置。</summary>
    private Vector3 hand, foot, landing, shuttle;

    /// <summary>原版的步跳和抖动，只用于把画面贴到人物身上。</summary>
    private Vector2 handOffset, bodyOffset, shuttleOffset;

    /// <summary>木梭来向、受术者体型和最后一次跟随时的贴身一侧。</summary>
    private Vector2 incoming;
    private float bodyHeight, side, travel;

    /// <summary>本次推进、出手、抵达、真实结束的时点与回读的状态计时。</summary>
    private float time, releasedAt = -1f, settledAt = -1f, splitAt = -1f;
    private float statusAge, statusDuration;

    /// <summary>是否已经确认挂上本次祝福。</summary>
    private bool applied;

    /// <summary>本次实际施加的护甲点数。</summary>
    private float ArmorStrength => ArmorBonus * order.RuntimeData.ResolveEffectScale();

    /// <summary>施术者倒下时，失败余片和已成功挂上的祝福仍按各自结果结束。</summary>
    protected override bool SurvivesSource => true;

    /// <summary>固定目标身份和本次使用的世界边界。</summary>
    /// <param name="order">本次点选目标的请求。</param>
    /// <param name="recipient">通过受理检查的人物。</param>
    /// <param name="appearance">阵位约定的外观变化。</param>
    private BarkShelterCast(in ActiveAbilityTarget order, Actor recipient, SpellAppearance appearance)
    {
        this.order = order;
        this.recipient = recipient;
        recipientData = recipient.data;
        recipientId = recipientData.id;
        this.appearance = appearance;
    }

    /// <summary>供支付前检查，只接受附近一名仍能受护的其他友方。</summary>
    /// <param name="caster">实际施术者。</param>
    /// <param name="target">点选目标以及任务附带的阵营和边界。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        target.Object is Actor receiver && CanReach(caster, receiver, target) && CanReceiveArmor(receiver);

    /// <summary>供基础法术表登记，用完整的受理条件建立本次施放。</summary>
    /// <param name="input">实际施术者与世界入口资料。</param>
    /// <param name="target">点选目标与施放边界。</param>
    internal static BarkShelterCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        Build(input, target, new SpellAppearance(1f, 0f));

    /// <summary>普通施放和阵位施放经过同一套友军及护甲检查。</summary>
    /// <param name="input">实际施术者与世界入口资料。</param>
    /// <param name="target">点选目标与施放边界。</param>
    /// <param name="look">阵位约定的冠幅和生长时间。</param>
    private static BarkShelterCast Build(PixelWorldCastInput input, ActiveAbilityTarget target, SpellAppearance look) =>
        CanTarget(input.Source, target) ? new BarkShelterCast(target, (Actor)target.Object, look) : null;

    /// <summary>确认活着的另一名友方仍在射程及允许作用的格内。</summary>
    /// <param name="caster">本次实际施术者。</param>
    /// <param name="receiver">选定的受术者。</param>
    /// <param name="target">本次任务的阵营和边界。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        caster?.data != null && !caster.isRekt() && caster.isAlive() &&
        receiver?.data != null && receiver != caster && !receiver.isRekt() && receiver.isAlive() &&
        receiver.hasHealth() && SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (target.WorldScope is not { } scope || scope.IsValid() && scope.Allows(AbilityId, tile));

    /// <summary>荫护以原版满甲数值为拒绝线，仍挂着的同类祝福交给原状态自行结束。</summary>
    /// <param name="receiver">已经确认有效的受术者。</param>
    internal static bool CanReceiveArmor(Actor receiver) =>
        receiver.stats[S.armor] < WorldboxGame.BaseStats.Armor.normalize_max &&
        !CombatStatusEffects.HasStatus(receiver, StatusEffects.GuardBlessing);

    /// <summary>确认原版人物对象还是本次选中的活人。</summary>
    private bool RecipientAlive =>
        recipient.data == recipientData && recipientData.id == recipientId && !recipient.isRekt() && recipient.isAlive();

    /// <summary>读取起手的掌前与脚位，只画一枚小梭。</summary>
    /// <param name="input">世界入口已经受理的施放资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        sourceId = Source.id;
        TrackRecipient();
        AimHand();
        drawing = Own(new BarkShelterDrawing(Root, appearance.Target > 1f));
        Note("荫护聚梭", EffectEventKind.Preparing, hand);
        Draw();
    }

    /// <summary>先推进送梭，再读取已经挂上的祝福，最后回收拆开的木叶。</summary>
    /// <param name="elapsed">受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (settledAt < 0f) AdvanceDelivery();
        else if (applied && splitAt < 0f)
        {
            if (ReadBlessing()) TrackRecipient();
            else
            {
                splitAt = time;
                Note("荫护解片", EffectEventKind.Recovering, landing);
            }
        }

        if (splitAt >= 0f && time - splitAt >= (applied ? SplitDuration : MissTime))
        {
            Note("荫护收尽", EffectEventKind.Completed, applied ? landing : shuttle);
            Complete();
            return;
        }

        Draw();
    }

    /// <summary>出手前跟随掌前，出手后从固定起点飞向实时脚前。</summary>
    private void AdvanceDelivery()
    {
        if (!SourceAlive || !RecipientAlive || !CanReach(Source, recipient, order))
        {
            settledAt = splitAt = time;
            Note("荫护失去目标", EffectEventKind.Interrupted, shuttle);
            return;
        }

        TrackRecipient();
        if (releasedAt < 0f)
        {
            AimHand();
            if (time < GatherTime) return;
            releasedAt = time;
            Note("荫护送梭", EffectEventKind.Released, hand);
        }

        travel = Mathf.Clamp01((time - releasedAt) / TravelTime);
        shuttle = FlightPoint(travel);
        shuttleOffset = Vector2.Lerp(handOffset, bodyOffset, travel);
        if (travel >= 1f) Settle();
    }

    /// <summary>读取原版脚位、朝向、离地高度和步跳偏移，确定身体前下的接触点。</summary>
    private void TrackRecipient()
    {
        side = RecipientSide(recipient);
        foot = SpatialActorPose.Foot(recipient);
        bodyOffset = recipient.move_jump_offset + recipient.shake_offset;
        bodyHeight = RecipientHeight(recipient);
        landing = Landing(foot, side, bodyHeight);
    }

    internal static float RecipientSide(Actor recipient) => recipient.flip ? 1f : -1f;
    internal static float RecipientHeight(Actor recipient) =>
        Mathf.Clamp(SpatialActorPose.Height(recipient), .55f, 2.20f);
    internal static Vector3 Landing(Vector3 foot, float side, float height) =>
        foot + new Vector3(side * .19f, -.19f, .27f) * height;

    /// <summary>取实际掌前出手点，目标重合时沿用人物朝向。</summary>
    private void AimHand()
    {
        Vector2 offset = (Vector2)(landing - SpatialActorPose.Foot(Source));
        incoming = offset.sqrMagnitude > .0001f ? offset.normalized : Source.flip ? Vector2.right : Vector2.left;
        hand = SpatialActorPose.Hand(Source, incoming, Mathf.Min(.30f, offset.magnitude * .35f));
        handOffset = Source.move_jump_offset + Source.shake_offset;
        shuttle = hand;
        shuttleOffset = handOffset;
    }

    /// <summary>木梭沿一段低弧前进，最后一拍明确往身体前下落。</summary>
    /// <param name="progress">从掌前到身前的飞行进度。</param>
    private Vector3 FlightPoint(float progress) =>
        Vector3.Lerp(hand, landing, progress) +
        Vector3.forward * (.84f * progress * (1f - progress));

    /// <summary>抵达时重查满甲和现存祝福，回读成功后才给树皮合拢的信号。</summary>
    private void Settle()
    {
        settledAt = time;
        Note("荫护抵达", EffectEventKind.Contact, landing);
        var effect = StatusEffects.GuardBlessing;
        float armor = ArmorStrength;
        if (ApplyGuard(Source, recipient, armor) &&
            CombatStatusEffects.TryGetActiveStatus(recipient, effect, out blessing) &&
            ReadBlessing())
        {
            applied = true;
            Note("荫护生效", EffectEventKind.WorldResult, landing, statusDuration - statusAge);
            // 从真正挂上祝福的友方脚下接续，途中失去目标或空收时不接续。
            ReportResult(SpellResultKind.Arrived, foot, incoming, recipientId, statusDuration - statusAge);
            return;
        }

        splitAt = time;
        Note("荫护空收", EffectEventKind.WorldResult, landing);
    }

    internal static bool ApplyGuard(Actor source, Actor recipient, float armor) =>
        CanReceiveArmor(recipient) &&
        CombatStatusEffects.ApplyStrongestStatus(recipient, StatusEffects.GuardBlessing, Duration, armor, source,
            new BaseStats { [S.armor] = armor });

    /// <summary>读取本次挂上的实例，发现到期、被移除或被后来施法接管后立即转入拆片。</summary>
    private bool ReadBlessing()
    {
        if (!RecipientAlive ||
            !CombatStatusEffects.TryGetActiveStatus(recipient, StatusEffects.GuardBlessing, out Entity current) ||
            current != blessing ||
            current.GetComponent<StatusComponent>().SourceActorId != sourceId ||
            current.GetComponent<StatusPotency>().Value != ArmorStrength)
            return false;

        float age = current.GetComponent<AliveTimer>().value;
        float duration = current.GetComponent<AliveTimeLimit>().value;
        if (applied && (age < statusAge || duration != statusDuration)) return false;
        statusAge = age;
        statusDuration = duration;
        return true;
    }

    /// <summary>将实际脚位和确认结果交给画层，落空只留下木梭的短余势。</summary>
    private void Draw()
    {
        if (applied)
        {
            float foldAge = (splitAt < 0f ? time : splitAt) - settledAt;
            float split = splitAt < 0f ? 0f : (time - splitAt) / SplitDuration;
            drawing.DrawShelter(foot, landing, bodyOffset, bodyHeight, side, foldAge, split, incoming,
                appearance.At(foldAge, appearance.Seconds));
            return;
        }

        Vector2 bearing = incoming;
        if (travel > 0f)
        {
            float before = Mathf.Max(0f, travel - .045f);
            Vector3 motion = shuttle - FlightPoint(before);
            Vector2 projected = (Vector2)motion + Vector2.up * motion.z + shuttleOffset -
                Vector2.Lerp(handOffset, bodyOffset, before);
            if (projected.sqrMagnitude > .00001f) bearing = projected.normalized;
        }
        float miss = splitAt < 0f ? 0f : (time - splitAt) / MissTime;
        drawing.DrawShuttle(shuttle, shuttleOffset, bearing, Mathf.Clamp01(time / GatherTime), travel, miss);
    }

    /// <summary>按真实世界位置、离地高度和目标编号记录本次施放阶段。</summary>
    /// <param name="phase">在实录中显示的阶段名。</param>
    /// <param name="kind">实录阶段类别。</param>
    /// <param name="point">本次动作或结算的位置。</param>
    /// <param name="value">成功时回读的状态剩余秒数。</param>
    private void Note(string phase, EffectEventKind kind, Vector3 point, float value = 0f) =>
        Report(phase, point, time, incoming, recipientId, kind: kind, strength: value, height: point.z);
}
