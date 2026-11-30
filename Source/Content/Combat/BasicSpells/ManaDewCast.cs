using System;
using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Usage;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一滴水送给附近的另一名友方，触身时补一次原版法力。</summary>
internal sealed class ManaDewCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ManaDew", "element_root/water",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#85DFE1")
        {
            Release = GatherTime,
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            PayOnEffect = true,
            Results = [SpellResultKind.Healed],
            Create = (input, aim, part, appearance, _) => CanTarget(input.Source, aim)
                ? new ManaDewCast(aim, (Actor)aim.Object, Cost * part.Slot.Power,
                    Mathf.RoundToInt(ManaGain * part.Slot.Power), part.Slot.Primary && part.Slot.Power == 1f,
                    appearance: appearance)
                : null,
        },
    };

    /// <summary>基础法术表和实录使用的编号。</summary>
    internal const string AbilityId = "basic.mana_dew";

    /// <summary>本次施放的灵力消耗与最远点选距离。</summary>
    internal const float Cost = 4f, Range = 4f;

    /// <summary>一次最多补充的原版法力。</summary>
    internal const int ManaGain = 6;

    /// <summary>余露只从触身处跳给两格内仍在原术距离内的友方。</summary>
    private const float RelayRange = 2f;

    /// <summary>聚露、飞行、有增量时的水膜与空收各自用的世界秒数。</summary>
    internal const float GatherTime = .12f, TravelTime = .36f, FilmTime = .29f, FadeTime = .15f;

    /// <summary>本次点选以及受术者的原始身份。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly Actor recipient;
    private readonly ActorData recipientData;
    private readonly long recipientId;

    /// <summary>触身时最多补的法力及阵法应付的灵力。</summary>
    private readonly int manaGain;
    private readonly float paymentCost;

    /// <summary>是否允许第一次触身后送走余露，以及余露的起点和已发出的接续。</summary>
    private readonly bool shareRemainder;
    private readonly Vector3? relayOrigin;
    private readonly Vector2 relayOffset;
    private PixelWorldCast relay;

    /// <summary>巨相只改变水滴、水膜和收势的画法。</summary>
    private readonly SpellAppearance appearance;
    /// <summary>是否按远景水幕绘制。</summary>
    private bool Grand => appearance.Target > 1f;
    /// <summary>巨相需要多留一拍给水幕翻卷和退尽。</summary>
    private float ContactTime => Grand ? relayOrigin.HasValue ? .64f : 1.16f : FilmTime;

    /// <summary>掌前出手点、当前露尖、两者各自的原版显示偏移。</summary>
    private Vector3 hand, tip;
    private Vector2 handOffset, offset;

    /// <summary>实际来向、画面中露滴指向，以及水膜贴向人物的那一侧。</summary>
    private Vector2 direction, heading;
    private float side;

    /// <summary>上一拍的身体边界和原版显示偏移，用来与露尖一起扫过相邻两拍。</summary>
    private AbilityCapsule previousBody;
    private Vector2 previousBodyOffset;

    /// <summary>当前经过的时间、离手和结算时点，以及结算前的飞行进度。</summary>
    private float time, releasedAt = -1f, settledAt = -1f, travel;

    /// <summary>原版回读的增量和本次两层水滴画布。</summary>
    private int gained;
    private ManaDewDrawing drawing;

    /// <summary>锁定通过检查的原目标和本次点选许可。</summary>
    /// <param name="order">本次点选。</param>
    /// <param name="recipient">实际受术者。</param>
    /// <param name="paymentCost">分位应付的灵力，原术已预付。</param>
    /// <param name="manaGain">这滴露最多可补多少法力。</param>
    /// <param name="shareRemainder">触身后是否把尚未用完的法力送给附近友方。</param>
    /// <param name="relayOrigin">余露从首次触身的地图位置及高度出发。</param>
    /// <param name="relayOffset">首次触身的原版显示偏移。</param>
    /// <param name="appearance">水滴从起手到放大的目标尺寸及时间。</param>
    private ManaDewCast(in ActiveAbilityTarget order, Actor recipient, float paymentCost = 0f,
        int manaGain = ManaGain, bool shareRemainder = false, Vector3? relayOrigin = null,
        Vector2 relayOffset = default, SpellAppearance appearance = default)
    {
        this.order = order;
        this.recipient = recipient;
        recipientData = recipient.data;
        recipientId = recipientData.id;
        this.manaGain = manaGain;
        this.paymentCost = paymentCost;
        this.shareRemainder = shareRemainder;
        this.relayOrigin = relayOrigin;
        this.relayOffset = relayOffset;
        this.appearance = appearance;
    }

    /// <summary>付费前检查人物身份、距离、友方关系和原版法力缺口。</summary>
    /// <param name="caster">准备施放的人物。</param>
    /// <param name="target">选中的对象和本次许可。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        caster?.data != null && !caster.isRekt() && caster.isAlive() &&
        target.Object is Actor receiver && receiver.data != null &&
        World.world?.units.get(receiver.data.id) == receiver && CanReach(caster, receiver, target);

    /// <summary>供基础法术表登记，受理时再次检查。</summary>
    /// <param name="input">正式入口交来的施术资料。</param>
    /// <param name="target">本次点选。</param>
    internal static ManaDewCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanTarget(input.Source, target) ? new ManaDewCast(target, (Actor)target.Object) : null;

    /// <summary>检查另一个活着的真实友方是否仍可触及、可受术且确实缺少法力。</summary>
    /// <param name="caster">本次施术者。</param>
    /// <param name="receiver">本次受术者。</param>
    /// <param name="target">本次点选的阵营及世界许可。</param>
    private static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        CanReachBody(caster, receiver, target) &&
        receiver.getMaxMana() is > 0 and var maximum && receiver.getMana() < maximum;

    internal static bool CanReachBody(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        receiver != caster && !receiver.isRekt() && receiver.isAlive() &&
        !receiver.isInsideSomething() && !receiver.isInMagnet() &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver) &&
        (target.AttackKingdom == null || SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom)) &&
        receiver.current_tile is { } tile &&
        (target.WorldScope is not { } scope || scope.IsValid() && scope.Allows(AbilityId, tile));

    /// <summary>来源失效时也让已经出现的露滴原地收走。</summary>
    protected override bool SurvivesSource => true;

    /// <summary>从实际掌前开始聚水，沿用原版人物的整身与动作。</summary>
    /// <param name="input">正式入口交来的施术资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        AimHand();
        drawing = Own(new ManaDewDrawing(Root, Grand));
        Note("润息聚露", EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>依次检查目标、推进飞行和触身，再用确认的结果收尾。</summary>
    /// <param name="elapsed">从受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        relay?.TickPart();
        if (settledAt < 0f)
        {
            if (SourceAlive && !Source.isRekt() && recipient.data == recipientData &&
                Map.units.get(recipientId) == recipient && CanReach(Source, recipient, order))
                Deliver();
            else
                Settle(false);
        }

        if (settledAt >= 0f && time - settledAt >= (gained > 0 ? ContactTime : FadeTime))
        {
            if (relay is { Ended: false })
            {
                Draw();
                return;
            }
            Note("润息收尽", EffectEventKind.Completed);
            Complete();
            return;
        }

        Draw();
    }

    /// <summary>读取实际掌前位置，令露尖沿点选方向聚拢。</summary>
    private void AimHand()
    {
        Vector2 origin = relayOrigin.HasValue ? (Vector2)relayOrigin.Value : Source.current_position;
        Vector2 toward = recipient.current_position - origin;
        direction = toward.sqrMagnitude > .0001f ? toward.normalized : Source.flip ? Vector2.right : Vector2.left;
        tip = hand = relayOrigin ?? SpatialActorPose.Hand(Source, direction, Mathf.Min(.26f, toward.magnitude * .28f));
        offset = handOffset = relayOrigin.HasValue ? relayOffset : DisplayOffset(Source);
        heading = new Vector2(direction.x, -direction.y);
    }

    /// <summary>取两拍的实际身体和露尖，沿共用的接触计算找首次触身的位置。</summary>
    private void Deliver()
    {
        float height = SpatialActorPose.Height(recipient);
        Vector3 foot = SpatialActorPose.Foot(recipient);
        AbilityCapsule body = ActorHitBoundary.Create(foot, height, Vector3.zero);
        Vector2 bodyOffset = DisplayOffset(recipient);
        if (releasedAt < 0f)
        {
            AimHand();
            if (time < GatherTime) return;
            releasedAt = time;
            previousBody = body;
            previousBodyOffset = bodyOffset;
            Note("润息送露", EffectEventKind.Released);
        }

        travel = Mathf.Clamp01((time - releasedAt) / TravelTime);
        Vector3 chest = Vector3.Lerp(body.A, body.B, .5f);
        float advance = travel * (.75f + .25f * travel);
        Vector3 next = Vector3.Lerp(hand, chest, advance) + Vector3.forward * (2.6f * travel * (1f - travel));
        Vector2 nextOffset = Vector2.Lerp(handOffset, bodyOffset, advance);
        Vector2 slope = Project(next, nextOffset) - Project(tip, offset);
        if (slope.sqrMagnitude > .000001f) heading = new Vector2(slope.x, -slope.y).normalized;

        var from = new AbilityCapsule(0, tip, tip, 0f, null);
        var to = new AbilityCapsule(0, next, next, 0f, null);
        if (AbilityPairSweep.Find(from, to, previousBody, body, out float fraction, out Vector3 touch, out Vector3 normal))
        {
            tip = touch;
            offset = Vector2.Lerp(previousBodyOffset, bodyOffset, fraction);
            Vector2 incoming = normal;
            if (incoming.sqrMagnitude > .0001f) direction = incoming.normalized;
            side = Mathf.Abs(direction.x) > .12f ? Mathf.Sign(direction.x) : recipient.flip ? 1f : -1f;
            Settle(true);
            return;
        }

        tip = next;
        offset = nextOffset;
        previousBody = body;
        previousBodyOffset = bodyOffset;
        if (travel >= 1f) Settle(false);
    }

    /// <summary>标记作用已结束，实际触身才写一次原版法力，再回读增量。</summary>
    /// <param name="touched">露尖是否确实碰到选中的身体。</param>
    private void Settle(bool touched)
    {
        settledAt = time;
        if (touched)
        {
            Note("润息触身", EffectEventKind.Contact);
            using var payment = paymentCost > 0f
                ? ConstructionResources.TryBegin(Source.GetExtend(), "wakan", paymentCost) : null;
            if (paymentCost == 0f || payment != null)
            {
                int before = recipient.getMana();
                recipient.setMana((int)Math.Min((long)before + manaGain, int.MaxValue));
                gained = recipient.getMana() - before;
                if (gained > 0) payment?.Commit();
            }
        }

        Note(gained > 0 ? "润息实际恢复" : "润息空收", EffectEventKind.WorldResult, gained);
        if (gained <= 0) return;

        // 接续沿露滴的投送方向走，触身法线仍只用于水膜。
        Vector2 forward = ((Vector2)recipient.current_position - (Vector2)hand).normalized;
        ReportResult(SpellResultKind.Healed, tip, forward, recipientId, gained, height: tip.z);
        if (shareRemainder && gained < manaGain) SendRemainder(manaGain - gained);
        if (relayOrigin.HasValue) Note("润息余露补足", EffectEventKind.WorldResult, gained);
    }

    /// <summary>从真实触点把剩余法力交给最近的另一名合法友方。只转一次，沿用原术飞行和结算。</summary>
    /// <param name="remainder">首次实补后剩下的法力。</param>
    private void SendRemainder(int remainder)
    {
        var point = (Vector2)tip;
        Actor next = CombatTargeting.CandidateChunks(point, RelayRange)
            .Where(actor => actor?.data != null && actor != recipient &&
                ((Vector2)actor.current_position - point).sqrMagnitude <= RelayRange * RelayRange &&
                CanReach(Source, actor, order))
            .OrderBy(actor => ((Vector2)actor.current_position - point).sqrMagnitude)
            .ThenBy(actor => actor.id)
            .FirstOrDefault();
        if (next == null) return;
        var aim = new ActiveAbilityTarget(next, next.current_position, attackKingdom: order.AttackKingdom,
            worldScope: order.WorldScope);
        if (!CanTarget(Source, aim)) return;

        Note("润息余露分流", EffectEventKind.Released, remainder);
        relay = StartPart(AbilityId, new ManaDewCast(aim, next, manaGain: remainder, relayOrigin: tip, relayOffset: offset,
                appearance: appearance),
            new PixelWorldCastInput(Source, next.current_position, opponents: order.AttackKingdom, options: aim));
    }

    /// <summary>整阵结束或换世界时一并收回余露。</summary>
    protected override void OnCancel() => relay?.Cancel();

    /// <summary>取原版身体的步跳和抖动偏移，让水滴与真实人物画面对齐。</summary>
    /// <param name="actor">当前原版人物。</param>
    private static Vector2 DisplayOffset(Actor actor) => actor.move_jump_offset + actor.shake_offset;

    /// <summary>沿用原版人物把离地高度加到画面纵向的摆放方式。</summary>
    /// <param name="point">地图位置和离地高度。</param>
    /// <param name="displayOffset">原版步跳和抖动偏移。</param>
    private static Vector2 Project(Vector3 point, Vector2 displayOffset) =>
        (Vector2)point + displayOffset + Vector2.up * point.z;

    /// <summary>只在确认原版法力增加后，才从实际触点展开透亮水膜。</summary>
    private void Draw()
    {
        Vector2 projected = Project(tip, offset);
        float size = Grand ? Mathf.Min(24f, appearance.At(time, appearance.Seconds)) : 1f;
        if (Grand && relayOrigin.HasValue) size = Mathf.Lerp(1f, size, .32f);
        if (gained > 0)
        {
            float progress = Mathf.Clamp01((time - settledAt) / ContactTime);
            if (Grand) drawing.DrawCanopy(tip, projected, side, size, progress);
            else drawing.DrawContact(projected, side, progress);
        }
        else
            drawing.DrawDew(tip, projected, heading, Mathf.Clamp01(time / GatherTime), travel,
                settledAt < 0f ? 0f : (time - settledAt) / FadeTime, size);
    }

    /// <summary>记录露尖的真实地图位置、高度、来向、人物编号和实际增量。</summary>
    /// <param name="phase">实录里的阶段名称。</param>
    /// <param name="kind">实录的事件类别。</param>
    /// <param name="amount">原版实际补上的法力。</param>
    private void Note(string phase, EffectEventKind kind, int amount = 0) =>
        Report(phase, tip, time, direction, recipientId, kind: kind, strength: amount, height: tip.z);
}
