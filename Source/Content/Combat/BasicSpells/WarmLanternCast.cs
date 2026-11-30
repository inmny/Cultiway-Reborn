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

/// <summary>送一盏薄灯到指定友方身前，在翻芯时解除一份仍生效的虚弱。</summary>
internal sealed partial class WarmLanternCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WarmLantern", "element_root/pos",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#F2BA73")
        {
            Release = GatherTime,
            Effect = GatherTime + TravelTime + HoldTime,
            PayOnEffect = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Healed],
            Create = (_, aim, part, appearance, _) =>
                new WarmLanternCast(aim, (Actor)aim.Object, Cost, part.Slot.Primary, appearance),
        },
    };

    /// <summary>基础法术登记和实录使用的编号。</summary>
    internal const string AbilityId = "basic.warm_lantern";

    /// <summary>消耗的灵力与点选距离上限，距离以地块计。</summary>
    internal const float Cost = 4f, Range = 4.5f;

    /// <summary>成灯、送灯、托灯、升散与空收分别经过的世界秒数。</summary>
    internal const float GatherTime = .12f, TravelTime = .28f, HoldTime = .10f, FadeTime = .37f, EmptyTime = .16f;

    /// <summary>回暖主灯解除虚弱后，最多补回的生命比例。</summary>
    private const float RecoveryRatio = .08f;

    /// <summary>保留原点选对象和身份，以排除已经被游戏复用的人物。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly Actor recipient;
    private readonly ActorData recipientData;
    private readonly long recipientId;
    /// <summary>阵法在实际解除虚弱时支付的灵力。</summary>
    private readonly float paymentCost;
    /// <summary>这盏灯是否兼顾解除虚弱后的伤势。</summary>
    private readonly bool warmAfterClear;
    /// <summary>巨灯的外观大小和展开时间。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>出手点、灯位、受术者头肩位置和灯托停的位置，含实际高度。</summary>
    private Vector3 origin, focus, head, shoulder, seat;

    /// <summary>记下送灯来向、人物身前的一侧与显示大小。</summary>
    private Vector2 direction;
    private float side, bodyHeight;

    /// <summary>本次经过的时间和三个实际阶段的起点。</summary>
    private float time, releasedAt = -1f, seatedAt = -1f, resolvedAt = -1f;

    /// <summary>只有确实解除了虚弱，灯芯才亮起。</summary>
    private bool cleared;
    /// <summary>主灯实际补回的生命，用于决定是否出现回暖火光。</summary>
    private float restored;

    /// <summary>锁定本次点选的人物。</summary>
    /// <param name="order">点选对象、阵营和允许作用的区域。</param>
    /// <param name="recipient">已经通过检查的受术者。</param>
    /// <param name="paymentCost">分位应付的灵力，原术已预付。</param>
    /// <param name="warmAfterClear">主灯实际解除虚弱后还可回暖。</param>
    /// <param name="appearance">灯的外观大小和生长曲线。</param>
    private WarmLanternCast(in ActiveAbilityTarget order, Actor recipient, float paymentCost = 0f,
        bool warmAfterClear = false, SpellAppearance appearance = default)
    {
        this.paymentCost = paymentCost;
        this.warmAfterClear = warmAfterClear;
        this.appearance = appearance;
        this.order = order;
        this.recipient = recipient;
        recipientData = recipient.data;
        recipientId = recipientData.id;
    }

    /// <summary>支付前确认点选的是近处另一名活友方，且身上确有模组虚弱。</summary>
    /// <param name="caster">准备施放温灯的人物。</param>
    /// <param name="target">正式入口交来的点选请求。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        target.Object is Actor receiver && CanReach(caster, receiver, target) &&
        CombatStatusEffects.TryGetActiveStatus(receiver, StatusEffects.Weaken, out _);

    /// <summary>由基础法术的共用入口建立本次施放。</summary>
    /// <param name="input">实际施术者及其世界输入。</param>
    /// <param name="target">本次点选请求。</param>
    internal static WarmLanternCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanTarget(input.Source, target) ? new WarmLanternCast(target, (Actor)target.Object) : null;

    /// <summary>受理和结算共用的存活、敌我、距离和区域检查。</summary>
    /// <param name="caster">施术者。</param>
    /// <param name="receiver">受术者。</param>
    /// <param name="target">点选采用的阵营和作用区域。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        caster?.data != null && caster.isAlive() && receiver?.data != null && receiver != caster &&
        receiver.isAlive() && SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (target.WorldScope == null || target.WorldScope.IsValid() && target.WorldScope.Allows(AbilityId, tile));

    /// <summary>检查受术者是否仍是原来那名活人。</summary>
    private bool SameRecipient => recipient.data == recipientData && recipientData.id == recipientId &&
        !recipient.isRekt() && recipient.isAlive();

    /// <summary>从施术者身前成灯，保留人物的原版绘制。</summary>
    /// <param name="input">正式入口交来的施放资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        direction = input.Right ? Vector2.right : Vector2.left;
        TrackRecipient();
        focus = origin = SpatialActorPose.Hand(Source, direction, SpatialActorPose.Height(Source) * .42f);
        CreateDrawing();
        Note("温灯起盏", focus, EffectEventKind.Preparing);
    }

    /// <summary>跟随原受术者送灯，托停后结算一次，再按实际结果收尾。</summary>
    /// <param name="elapsed">从受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;

        if (resolvedAt < 0f)
        {
            if (SameRecipient && CanReach(Source, recipient, order))
            {
                TrackRecipient();
                AdvanceLantern();
            }
            else
                Resolve(false);
        }
        else if (cleared && SameRecipient)
        {
            TrackRecipient();
            focus = seat;
        }

        if (resolvedAt >= 0f && time - resolvedAt >= (cleared ? FadeTime : EmptyTime))
        {
            Note("温灯收尽", focus, EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>推进一盏灯的出手、侧面弧线和托停。</summary>
    private void AdvanceLantern()
    {
        if (releasedAt < 0f)
        {
            focus = origin = SpatialActorPose.Hand(Source, direction, SpatialActorPose.Height(Source) * .42f);
            if (time < GatherTime) return;
            releasedAt = time;
            Note("温灯送出", origin, EffectEventKind.Released);
        }

        float travel = TravelProgress;
        float bow = 4f * travel * (1f - travel);
        focus = Vector3.Lerp(origin, seat, PixelMotion.EaseOut(travel)) +
                new Vector3(side * bodyHeight * .19f, -bodyHeight * .21f, bodyHeight * .28f) * bow;
        if (travel < 1f) return;
        if (seatedAt < 0f)
        {
            seatedAt = time;
            Note("温灯托住", seat, EffectEventKind.Contact);
        }
        if (time - seatedAt >= HoldTime) Resolve(true);
    }

    /// <summary>从实际送出时点计算行进进度。</summary>
    private float TravelProgress => releasedAt < 0f ? 0f : Mathf.Clamp01((time - releasedAt) / TravelTime);

    /// <summary>用原版的头部锚点、朝向及离地高度定位灯和余火。</summary>
    private void TrackRecipient()
    {
        var pose = ReadLanternPose(recipient);
        head = pose.Head;
        shoulder = pose.Shoulder;
        seat = pose.Seat;
        side = pose.Side;
        bodyHeight = pose.Height;
        Vector2 approach = recipient.current_position - Source.current_position;
        if (approach.sqrMagnitude > .0001f) direction = approach.normalized;
    }

    internal static LanternPose ReadLanternPose(Actor recipient)
    {
        Vector3 foot = SpatialActorPose.Foot(recipient);
        float bodyHeight = SpatialActorPose.Height(recipient);
        Vector3 head = foot + Vector3.forward * bodyHeight * .87f;
        if (recipient.getAnimationFrameData() != null)
        {
            Vector3 projectedHead = recipient.getHeadOffsetPositionForFunRendering();
            head = new Vector3(projectedHead.x, foot.y, projectedHead.y - foot.y);
        }
        float side = recipient.flip ? 1f : -1f;
        Vector3 shoulder = head + new Vector3(side * bodyHeight * .21f, 0f, -bodyHeight * .27f);
        Vector3 seat = shoulder + new Vector3(side * bodyHeight * .45f, -bodyHeight * .07f, 0f);
        return new LanternPose(head, shoulder, seat, side, bodyHeight);
    }

    internal readonly struct LanternPose(Vector3 head, Vector3 shoulder, Vector3 seat, float side, float height)
    {
        internal readonly Vector3 Head = head, Shoulder = shoulder, Seat = seat;
        internal readonly float Side = side, Height = height;
    }

    /// <summary>只摘下查询到的那份有效虚弱。无人继续持有时交给共用回收。</summary>
    /// <param name="arrived">灯是否已在原受术者身前托稳。</param>
    private void Resolve(bool arrived)
    {
        resolvedAt = time;
        if (arrived && CombatStatusEffects.TryGetActiveStatus(recipient, StatusEffects.Weaken, out var status))
        {
            using var payment = paymentCost > 0f
                ? ConstructionResources.TryBegin(Source.GetExtend(), "wakan", paymentCost) : null;
            if (paymentCost == 0f || payment != null)
            {
                cleared = CombatStatusEffects.DetachSharedStatus(recipient, status);
                if (cleared) payment?.Commit();
            }
        }

        Note(cleared ? "温灯解除虚弱" : "温灯空收", cleared ? shoulder : focus,
            EffectEventKind.WorldResult, cleared ? 1f : 0f);
        if (cleared && warmAfterClear) RestoreWarmth();
    }

    /// <summary>主灯确实解除虚弱后，才补回少量已损失的生命。</summary>
    private void RestoreWarmth()
    {
        var before = SpringHealCast.ReadLife(recipient);
        float requested = Mathf.Min(before.Maximum - before.Current, before.Maximum * RecoveryRatio);
        if (requested <= 0f) return;

        CombatResourceEffects.RestoreHealth(recipient, requested);
        restored = Mathf.Max(0f, SpringHealCast.ReadLife(recipient).Current - before.Current);
        if (restored > 0f)
        {
            Note("温灯回暖", shoulder, EffectEventKind.WorldResult, restored);
            Vector3 foot = SpatialActorPose.Foot(recipient);
            ReportResult(SpellResultKind.Healed, foot, direction, recipientId, restored, height: foot.z);
        }
    }

    /// <summary>施放被打断时写下实际灯位，画层随共用生命周期回收。</summary>
    protected override void OnCancel()
    {
        if (!Finished && Map == World.world && SourceAlive)
            Note("温灯中止", focus, EffectEventKind.Interrupted);
    }

    /// <summary>把动作或结果记在实际位置，并带上原受术者的编号。</summary>
    /// <param name="phase">实录事件名。</param>
    /// <param name="point">地图位置和离地高度。</param>
    /// <param name="kind">事件对应的阶段。</param>
    /// <param name="strength">实际清除的状态份数。</param>
    private void Note(string phase, Vector3 point, EffectEventKind kind, float strength = 0f) =>
        Report(phase, point, time, direction, recipientId, kind: kind, strength: strength, height: point.z);
}
