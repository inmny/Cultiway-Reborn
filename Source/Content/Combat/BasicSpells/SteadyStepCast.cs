using Cultiway.Content.Skills;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Usage;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>短风片在友方实际脚边合拢，结束他当前这一次贴地横滑。</summary>
internal sealed class SteadyStepCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SteadyStep", "skills/haste_blessing",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        PayOnEffect = true,
        Role = BasicSpellRole.Support,
        Pattern = new("#82A6A1")
        {
            Effect = ContactTime,
            Results = [SpellResultKind.Arrived],
            VisualScale = true,
            VisualGrowth = true,
            Create = (input, target, _, appearance, _) => CreateWithAppearance(input, target, appearance),
        },
    };

    /// <summary>基础法术登记与实录使用的编号。</summary>
    internal const string AbilityId = "basic.steady_step";

    /// <summary>生效时的灵力花费与最远点选距离。</summary>
    internal const float Cost = 4f, Range = 4f;

    /// <summary>两片风合拢、触脚后退回以及中途空收所用的世界秒数。</summary>
    internal const float ContactTime = .16f, ReleaseTime = .29f, EmptyTime = .16f;

    /// <summary>点选请求、原人物和受理时读取的同一次推力。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly Actor recipient;
    private readonly long recipientId;
    private readonly ConstructedActorImpulse.Motion push;
    /// <summary>只改变风翎的画面尺寸，不改变止滑条件。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>最后一个有效的世界脚点、真实滑速和靴边的画面尺度。</summary>
    private Vector3 foot;
    private Vector2 slide;
    private float size;

    /// <summary>本次画层、施放时钟、收势起点以及是否实际止滑。</summary>
    private SteadyStepDrawing drawing;
    private float time, closing, releasedAt = -1f;
    private bool stoppedSlide;

    /// <summary>固定本次点选和受力记录。</summary>
    /// <param name="order">点选对象及其阵营、区域要求。</param>
    /// <param name="push">受理时尚未结束的贴地推力。</param>
    /// <param name="slide">该推力的世界横速。</param>
    /// <param name="appearance">风翎的外观尺寸与生长时间。</param>
    private SteadyStepCast(in ActiveAbilityTarget order, ConstructedActorImpulse.Motion push, Vector2 slide,
        SpellAppearance appearance)
    {
        this.order = order;
        this.push = push;
        this.slide = slide;
        this.appearance = appearance;
        recipient = (Actor)order.Object;
        recipientId = recipient.id;
    }

    /// <summary>受理前确认近处有符合条件且正在横滑的友方。</summary>
    /// <param name="caster">准备施术的人物。</param>
    /// <param name="target">本次点选请求。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        target.Object is Actor receiver && CanReach(caster, receiver, target) &&
        ConstructedActorImpulse.TryGetGroundPush(receiver, out _, out _);

    /// <summary>创建一次跟随该推力的施放，等触脚成功再支付。</summary>
    /// <param name="input">共用入口传入的施放资料。</param>
    /// <param name="target">本次点选请求。</param>
    internal static SteadyStepCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CreateWithAppearance(input, target, default);

    /// <summary>沿用同一推力准入，允许阵位指定风翎的画法。</summary>
    /// <param name="input">共用入口传入的施放资料。</param>
    /// <param name="target">本次点选请求。</param>
    /// <param name="appearance">风翎的外观尺寸与生长时间。</param>
    private static SteadyStepCast CreateWithAppearance(PixelWorldCastInput input, ActiveAbilityTarget target,
        SpellAppearance appearance) =>
        target.Object is Actor receiver && CanReach(input.Source, receiver, target) &&
        ConstructedActorImpulse.TryGetGroundPush(receiver, out var motion, out Vector2 velocity)
            ? new SteadyStepCast(target, motion, velocity, appearance)
            : null;

    /// <summary>按受术者此刻的阵营、实际脚下和任务区域检查距离与许可。</summary>
    /// <param name="caster">实际施术者。</param>
    /// <param name="receiver">实际受术者。</param>
    /// <param name="target">受理点选时的阵营、区域要求。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        caster?.data != null && caster.isAlive() && receiver.data != null && receiver != caster && receiver.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile && !tile.Type.liquid &&
        (target.WorldScope is not { } scope || scope.IsValid() && scope.Allows(AbilityId, tile));

    /// <summary>从真实横滑脚边展开两片风翎，人物沿用原版整身。</summary>
    /// <param name="input">共用入口传来的施放资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        foot = SpatialActorPose.Foot(recipient);
        size = Mathf.Clamp(SpatialActorPose.Height(recipient), .65f, 1.4f);
        drawing = Own(new SteadyStepDrawing(Root, appearance));
        Note("扶稳起势", EffectEventKind.Preparing);
        drawing.Draw(foot, slide, size, 0f, 0f, false, time);
    }

    /// <summary>先确认人物、许可和同一次推力，再从实际脚点合拢。推力提前结束就从最后一处空收。</summary>
    /// <param name="elapsed">受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (releasedAt < 0f)
        {
            if (recipient.data?.id != recipientId || Map.units.get(recipientId) != recipient ||
                !CanReach(Source, recipient, order) ||
                !ConstructedActorImpulse.TryGetGroundPush(recipient, out var motion, out Vector2 velocity) ||
                motion != push)
                Release(false);
            else
            {
                foot = SpatialActorPose.Foot(recipient);
                slide = velocity;
                if (time >= ContactTime) Release(StopSlide());
                else closing = time / ContactTime;
            }
        }

        float retreat = releasedAt < 0f ? 0f : (time - releasedAt) / (stoppedSlide ? ReleaseTime : EmptyTime);
        if (retreat >= 1f)
        {
            Note("扶稳收尽", EffectEventKind.Completed);
            Complete();
            return;
        }
        drawing.Draw(foot, slide, size, closing, retreat, stoppedSlide, releasedAt < 0f ? time : releasedAt);
    }

    /// <summary>触脚时归还原步进，只有成功结束原推力才扣费。</summary>
    private bool StopSlide() => StopSlide(Source, recipient, push);

    internal static bool StopSlide(Actor caster, Actor receiver, ConstructedActorImpulse.Motion original)
    {
        using var payment = ConstructionResources.TryBegin(caster.GetExtend(), "wakan", Cost);
        if (payment == null || !ConstructedActorImpulse.TryEndGroundPush(receiver, original)) return false;
        payment.Commit();
        return true;
    }

    /// <summary>固定收势位置，只有实际止滑才点亮贴脚亮边。</summary>
    /// <param name="stopped">这一次贴地推力是否已归还。</param>
    private void Release(bool stopped)
    {
        releasedAt = time;
        stoppedSlide = stopped;
        if (stopped)
        {
            closing = 1f;
            Note("扶稳触脚", EffectEventKind.Contact);
            Note("扶稳止滑", EffectEventKind.WorldResult, slide.magnitude);
            ReportResult(SpellResultKind.Arrived, foot, slide.normalized, recipientId, slide.magnitude);
        }
        else Note("扶稳空收", EffectEventKind.Recovering);
    }

    /// <summary>以实际世界脚点与横滑方向报告本拍的结果。</summary>
    /// <param name="phase">实录里的事件名。</param>
    /// <param name="kind">事件所属阶段。</param>
    /// <param name="strength">本次归还前的实际横速。</param>
    private void Note(string phase, EffectEventKind kind, float strength = 0f) =>
        Report(phase, foot, time, slide.normalized, recipientId, kind: kind, strength: strength, height: foot.z);
}
