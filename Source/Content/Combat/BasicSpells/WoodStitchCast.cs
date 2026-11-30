using System;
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

/// <summary>把叶丝送到一名受伤友方脚边，在接触时恢复一次实际生命。</summary>
internal sealed class WoodStitchCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WoodStitch", "element_root/wood",
        Cost, Range, 0f, (input, target) => Create(input, target), ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
        Pattern = new("#A3B850")
        {
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            PayOnEffect = true,
            Release = Windup,
            Effect = Windup + Travel,
            Results = [SpellResultKind.Healed],
            Create = (input, aim, part, look, _) => Create(input, aim, Cost * part.Slot.Power, look),
        },
    };

    /// <summary>登记和实录使用的编号。</summary>
    internal const string AbilityId = "basic.wood_stitch";

    /// <summary>受理时消耗的灵力与两人之间的最大地面距离。</summary>
    internal const float Cost = 4f, Range = 3f;

    /// <summary>缺足生命时，一次可恢复的点数。</summary>
    internal const int Heal = 12;

    /// <summary>起手、送丝、开瓣和余丝分别持续的世界秒数。</summary>
    internal const float Windup = .10f, Travel = .24f, PetalTime = .27f, ScatterTime = .16f;

    /// <summary>巨相的两层大瓣铺开和收拢时需要的额外时间。</summary>
    internal const float GrandPetalSlowdown = 2.25f;

    /// <summary>两处折点在整条叶丝路径上的位置。</summary>
    internal const float FirstBendAt = .31f, SecondBendAt = .64f;

    /// <summary>受理时的请求和选定人物，保留数据身份以识别原版对象回收。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly Actor recipient;
    private readonly ActorData recipientData;
    private readonly long recipientId;

    /// <summary>本阵位在实际恢复生命后应支付的灵力。</summary>
    private readonly float paymentCost;

    /// <summary>本阵位的叶丝与脚瓣画法倍率。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>当前来向、掌前、两处折点、实际脚点和上一次有效的丝尖位置。</summary>
    private Vector2 forward = Vector2.right;
    private Vector3 hand, firstFold, secondFold, foot, tip;

    /// <summary>受术者的显示尺度，用来限制脚边小瓣的大小。</summary>
    private float footScale;

    /// <summary>当前动作、实际出手和结算的时点，以及实际增加的生命。</summary>
    private float time, releasedAt = -1f, settledAt = -1f;
    private int restored;
    private WoodStitchDrawing drawing;
    private readonly Func<float, Vector3> sample;

    /// <summary>施术者倒下时，已经画出的叶丝仍可散尽。</summary>
    protected override bool SurvivesSource => true;

    /// <summary>保留本次指定的人物和任务边界。</summary>
    /// <param name="order">正式受理的点选请求。</param>
    /// <param name="recipient">通过检查的受术者。</param>
    /// <param name="paymentCost">配方在实际恢复后应支付的灵力，普通施放已预付。</param>
    /// <param name="appearance">叶丝长高的时长和最终画法倍率。</param>
    private WoodStitchCast(in ActiveAbilityTarget order, Actor recipient, float paymentCost, SpellAppearance appearance)
    {
        this.order = order;
        this.recipient = recipient;
        this.paymentCost = paymentCost;
        this.appearance = appearance;
        recipientData = recipient.data;
        recipientId = recipientData.id;
        sample = ThreadPoint;
    }

    /// <summary>支付前确认点选了可达、存活且受伤的另一名友方。</summary>
    /// <param name="caster">准备施法的人物。</param>
    /// <param name="target">本次点选的人物、阵营和区域。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        CanReach(caster, target) && !((Actor)target.Object).hasMaxHealth();

    /// <summary>叶丝的目标本身必须是另一名可达的友方；是否受伤由治疗规则决定。</summary>
    internal static bool CanReach(Actor caster, in ActiveAbilityTarget target) =>
        caster?.data != null && !caster.isRekt() && caster.isAlive() && caster.hasHealth() &&
        target.Object is Actor receiver && receiver != caster &&
        receiver.data != null && !receiver.isRekt() && receiver.isAlive() &&
        receiver.hasHealth() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (target.WorldScope == null || target.WorldScope.IsValid() && target.WorldScope.Allows(AbilityId, tile));

    /// <summary>检查通过后为普通施放或配方阵位建立一次缝春。</summary>
    /// <param name="input">当前世界的实际施法输入。</param>
    /// <param name="target">本次受理的目标请求。</param>
    /// <param name="paymentCost">配方实际恢复时的消耗。</param>
    /// <param name="appearance">叶丝长高的时长和最终画法倍率。</param>
    internal static WoodStitchCast Create(PixelWorldCastInput input, ActiveAbilityTarget target, float paymentCost = 0f,
        SpellAppearance appearance = default) =>
        CanTarget(input.Source, target) ? new WoodStitchCast(target, (Actor)target.Object, paymentCost, appearance) : null;

    /// <summary>以两人的当前位置定位掌前和脚点，开始聚丝。</summary>
    /// <param name="input">共用世界入口交来的施法输入。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        forward = Source.flip ? Vector2.right : Vector2.left;
        TrackActors();
        tip = hand;
        drawing = Own(new WoodStitchDrawing(Root, unchecked((int)Id), appearance));
        Note("缝春聚丝", hand, EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>先检查原目标，再更新折线和结算。失效时留在上一帧的丝尖收尾。</summary>
    /// <param name="elapsed">自受理经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (settledAt < 0f)
        {
            if (!SourceAlive || recipient.data != recipientData || recipientData.id != recipientId ||
                !CanTarget(Source, order))
            {
                settledAt = time;
                Note("缝春余散", tip, EffectEventKind.Interrupted);
            }
            else
            {
                TrackActors();
                if (releasedAt < 0f && time >= Windup)
                {
                    releasedAt = time;
                    Note("缝春送丝", hand, EffectEventKind.Released);
                }
                tip = releasedAt < 0f ? hand : ThreadPoint(Mathf.Clamp01((time - releasedAt) / Travel));
                if (releasedAt >= 0f && time - releasedAt >= Travel) Settle();
            }
        }

        float bloomTime = appearance.Target > 1f ? PetalTime * GrandPetalSlowdown : PetalTime;
        if (settledAt >= 0f && time - settledAt >= (restored > 0 ? bloomTime : ScatterTime))
        {
            Note("缝春收尽", tip, EffectEventKind.Completed);
            Complete();
            return;
        }

        Draw();
    }

    /// <summary>沿实时的两人连线取得掌前起点和目标脚点，两处折点交错向侧边偏。</summary>
    private void TrackActors()
    {
        Vector3 sourceFoot = SpatialActorPose.Foot(Source);
        foot = SpatialActorPose.Foot(recipient);
        Vector2 separation = (Vector2)(foot - sourceFoot);
        float distance = separation.magnitude;
        if (distance > .001f) forward = separation / distance;
        float reach = Mathf.Min(Mathf.Min(SpatialActorPose.Height(Source) * .24f, .38f), distance * .38f);
        hand = SpatialActorPose.Hand(Source, forward, reach);
        Vector3 side = new(-forward.y, forward.x, 0f);
        float bend = Mathf.Min(.38f, distance * .15f);
        firstFold = Vector3.Lerp(hand, foot, FirstBendAt) + side * bend;
        secondFold = Vector3.Lerp(hand, foot, SecondBendAt) - side * (bend * .67f);
    }

    /// <summary>给丝尖和各段叶丝取同一条折线上的位置。</summary>
    /// <param name="progress">从掌前到脚点的进度。</param>
    private Vector3 ThreadPoint(float progress) => ReadThread(hand, firstFold, secondFold, foot, progress);

    /// <summary>在三段原叶丝路径中读取一个给定进度。</summary>
    internal static Vector3 ReadThread(Vector3 hand, Vector3 firstFold, Vector3 secondFold, Vector3 foot, float progress)
    {
        if (progress < FirstBendAt) return Vector3.Lerp(hand, firstFold, progress / FirstBendAt);
        if (progress < SecondBendAt)
            return Vector3.Lerp(firstFold, secondFold, (progress - FirstBendAt) / (SecondBendAt - FirstBendAt));
        return Vector3.Lerp(secondFold, foot, (progress - SecondBendAt) / (1f - SecondBendAt));
    }

    /// <summary>把原版实时掌位、叶丝路径和实收结果交给画稿。</summary>
    private void Draw() =>
        drawing.Draw(hand, foot, tip, forward, time, releasedAt, settledAt, restored, footScale, sample);

    /// <summary>只在抵达的一帧调用原版生命恢复，用增量确认成功画面。</summary>
    private void Settle()
    {
        settledAt = time;
        tip = foot;
        Note("缝春触脚", foot, EffectEventKind.Contact);
        using var payment = paymentCost > 0f
            ? ConstructionResources.TryBegin(Source.GetExtend(), "wakan", paymentCost) : null;
        if (paymentCost == 0f || payment != null)
        {
            int before = recipient.getHealth();
            recipient.restoreHealth(Mathf.Max(1, Mathf.RoundToInt(Heal * order.RuntimeData.ResolveEffectScale())));
            restored = recipient.getHealth() - before;
        }

        if (restored > 0)
        {
            payment?.Commit();
            footScale = Mathf.Clamp(SpatialActorPose.Height(recipient) * .75f, .68f, 1.15f);
            Note("缝春实际恢复", foot, EffectEventKind.WorldResult, restored);
            ReportResult(SpellResultKind.Healed, foot, forward, recipientId, restored, height: foot.z);
        }
        else
        {
            Note("缝春余散", foot, EffectEventKind.WorldResult);
        }
    }

    /// <summary>记录实际位置、目标和本次恢复量，供实录对照。</summary>
    /// <param name="phase">阶段名称。</param>
    /// <param name="point">阶段发生的地图位置和高度。</param>
    /// <param name="kind">阶段类别。</param>
    /// <param name="strength">实际恢复的生命点数。</param>
    private void Note(string phase, Vector3 point, EffectEventKind kind, int strength = 0) =>
        Report(phase, point, time, forward, recipientId, kind: kind, strength: strength, height: point.z);
}
