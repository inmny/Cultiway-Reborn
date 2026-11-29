using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Usage;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把两片短钢送到指定友方脚边，解除此刻仍有效的破甲。</summary>
internal sealed partial class MendArmorCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.MendArmor", "element_root/iron",
        Cost, Range, 0f, (input, target) => Create(input, target), ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
        Pattern = new("#A9C2C3")
        {
            PayOnEffect = true,
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Arrived],
            Release = GatherTime,
            Effect = GatherTime + TravelTime,
            Create = (input, aim, part, appearance, _) => Create(input, aim, Cost * part.Slot.Power,
                part.Slot.Primary && part.Slot.Power >= 2f, appearance),
        },
    };

    /// <summary>正式施放和实录共用的编号。</summary>
    internal const string AbilityId = "basic.mend_armor";

    /// <summary>消耗的灵力和允许点选的最远格数。</summary>
    internal const float Cost = 3f, Range = 3f;

    /// <summary>起片、送出、合缝后收势和空收各用的世界秒数。</summary>
    private const float GatherTime = .12f, TravelTime = .24f, FinishTime = .29f, EmptyTime = .16f;

    /// <summary>原始点选、受术者及其身份，用于认出被游戏复用的对象。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly Actor recipient;
    private readonly ActorData recipientData;
    private readonly long recipientId;

    /// <summary>本阵位在实际解除破甲后应支付的灵力。</summary>
    private readonly float paymentCost;

    /// <summary>是否在解除破甲时压上一片短时护甲，以及护甲是否已经生效。</summary>
    private readonly bool reinforce;
    private bool reinforced;

    /// <summary>本阵位的巨相尺寸、增长速度和成功合缝后的停留时间。</summary>
    private readonly SpellAppearance appearance;
    private float SettleTime => appearance.NeedsScaleDrawing ? .74f : FinishTime;

    /// <summary>出手脚点、受术者脚点和两片钢之间的中心，均含离地高度。</summary>
    private Vector3 origin, foot, focus;

    /// <summary>从施术者指向受术者的地图方向和受术者的身体比例。</summary>
    private Vector2 direction;
    private float bodyScale;

    /// <summary>本次经过的世界时间、实际出手和实际结算的时点。</summary>
    private float time, releasedAt = -1f, resolvedAt = -1f;

    /// <summary>是否触到脚边，以及实际解除的有效破甲层数。</summary>
    private bool reached;
    private int removed;

    /// <summary>固定通过检查的点选对象。</summary>
    /// <param name="order">正式入口交来的点选请求。</param>
    /// <param name="recipient">已经通过点选检查的人物。</param>
    /// <param name="paymentCost">配方在实际解除破甲后应支付的灵力，普通施放已预付。</param>
    /// <param name="reinforce">主位是否用额外灵力压上护甲。</param>
    /// <param name="appearance">本阵位巨相外观。</param>
    private MendArmorCast(in ActiveAbilityTarget order, Actor recipient, float paymentCost, bool reinforce,
        SpellAppearance appearance)
    {
        this.order = order;
        this.recipient = recipient;
        this.paymentCost = paymentCost;
        this.reinforce = reinforce;
        this.appearance = appearance;
        recipientData = recipient.data;
        recipientId = recipientData.id;
    }

    /// <summary>在支付前确认点选的是可达且仍有有效破甲的友方。</summary>
    /// <param name="caster">准备施法的人物。</param>
    /// <param name="target">点选的对象、阵营与作用区域。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        target.Object is Actor receiver && CanReach(caster, receiver, target) && StatusEffects.ArmorBreak != null &&
        CombatStatusEffects.TryGetActiveStatus(receiver, StatusEffects.ArmorBreak, out _);

    /// <summary>供基础法术表建立本次施放。</summary>
    /// <param name="input">共用入口传入的施术者和世界位置。</param>
    /// <param name="target">本次点选请求。</param>
    /// <param name="paymentCost">配方实际解除破甲时的消耗。</param>
    /// <param name="reinforce">主位是否在真实解除破甲后压上护甲。</param>
    /// <param name="appearance">本阵位巨相外观。</param>
    internal static MendArmorCast Create(PixelWorldCastInput input, ActiveAbilityTarget target, float paymentCost = 0f,
        bool reinforce = false, SpellAppearance appearance = default) =>
        CanTarget(input.Source, target) ? new MendArmorCast(target, (Actor)target.Object, paymentCost, reinforce, appearance) : null;

    /// <summary>受理和抵达时使用同一套敌我、距离和任务区域约束。</summary>
    /// <param name="caster">施术者。</param>
    /// <param name="receiver">指定的受术者。</param>
    /// <param name="target">本次施放的阵营和区域约束。</param>
    private static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        caster?.data != null && !caster.isRekt() && caster.isAlive() &&
        receiver.data != null && !receiver.isRekt() && receiver.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (target.WorldScope == null || target.WorldScope.IsValid() && target.WorldScope.Allows(AbilityId, tile));

    /// <summary>确认目标仍是这次选中的活人。</summary>
    private bool SameRecipient => recipient.data == recipientData && recipientData.id == recipientId &&
        !recipient.isRekt() && recipient.isAlive();

    /// <summary>从施术者脚边起片，保留原版人物姿态。</summary>
    /// <param name="input">正式世界入口交来的施放输入。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        direction = Source.flip ? Vector2.right : Vector2.left;
        origin = focus = SpatialActorPose.Foot(Source);
        TrackRecipient();
        CreateDrawing();
        if (appearance.NeedsScaleDrawing) CreateGrandDrawing();
        Note("补甲起片", focus, EffectEventKind.Preparing);
    }

    /// <summary>依次更新脚点、推进短片、在抵达时结算，再按实际结果收尾。</summary>
    /// <param name="elapsed">从受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (resolvedAt < 0f)
        {
            if (!SameRecipient || !CanReach(Source, recipient, order))
            {
                Resolve(false);
            }
            else
            {
                if (releasedAt < 0f) origin = SpatialActorPose.Foot(Source);
                TrackRecipient();
                if (releasedAt < 0f && time >= GatherTime)
                {
                    releasedAt = time;
                    Note("补甲送出", origin, EffectEventKind.Released);
                }
                float progress = TravelProgress;
                focus = Vector3.Lerp(origin, foot, progress) + Vector3.forward * (.56f * progress * (1f - progress));
                if (progress >= 1f) Resolve(true);
            }
        }

        else if (reached && SameRecipient)
        {
            TrackRecipient();
            focus = foot;
        }
        if (resolvedAt >= 0f && time - resolvedAt >= (removed > 0 ? SettleTime : EmptyTime))
        {
            Note("补甲收尽", focus, EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
        if (grand != null) DrawGrand();
    }

    /// <summary>读取实际脚点、离地高度和身体大小，贴近时保留已有来向。</summary>
    private void TrackRecipient()
    {
        foot = SpatialActorPose.Foot(recipient);
        bodyScale = Mathf.Clamp(SpatialActorPose.Height(recipient) * .67f, .75f, 1.25f);
        Vector2 offset = (Vector2)(foot - origin);
        if (offset.sqrMagnitude > .0001f) direction = offset.normalized;
    }

    /// <summary>从送出时点计算短片的飞行进度。</summary>
    private float TravelProgress => releasedAt < 0f ? 0f : Mathf.Clamp01((time - releasedAt) / TravelTime);

    /// <summary>只摘下仍在生效的破甲，留下已到期状态走自然回收。</summary>
    /// <param name="arrived">短片是否抵达原目标的脚边。</param>
    private void Resolve(bool arrived)
    {
        resolvedAt = time;
        reached = arrived;
        if (reached)
        {
            Note("补甲触脚", foot, EffectEventKind.Contact);
            using var payment = paymentCost > 0f &&
                                CombatStatusEffects.TryGetActiveStatus(recipient, StatusEffects.ArmorBreak, out _)
                ? ConstructionResources.TryBegin(Source.GetExtend(), "wakan", paymentCost) : null;
            if (paymentCost == 0f || payment != null)
            {
                var receiver = recipient.GetExtend();
                while (CombatStatusEffects.TryGetActiveStatus(recipient, StatusEffects.ArmorBreak, out var status))
                {
                    receiver.RemoveSharedStatus(status);
                    if (status.GetIncomingLinks<StatusRelation>().Count == 0)
                        ModClass.I.CommandBuffer.AddTag<TagRecycle>(status.Id);
                    removed++;
                }
                if (removed > 0) payment?.Commit();
            }
        }

        Note(removed > 0 ? "补甲解除破甲" : "补甲空收", focus, EffectEventKind.WorldResult, removed);
        if (removed > 0)
            ReportResult(SpellResultKind.Arrived, foot, direction, recipientId, removed, height: foot.z);
        if (removed > 0 && reinforce && StoneSkinCast.CanStart(recipient))
        {
            const float armor = 4f, duration = 1.2f;
            reinforced = CombatStatusEffects.ApplyStrongestStatus(recipient, StatusEffects.GuardBlessing, duration,
                armor, Source, new BaseStats { [strings.S.armor] = armor });
            if (reinforced) Note("补甲压上护片", focus, EffectEventKind.WorldResult, armor);
        }
    }

    /// <summary>本次动作在原世界被打断时写下最后位置。</summary>
    protected override void OnCancel()
    {
        if (!Finished && Map == World.world && SourceAlive)
            Note("补甲中止", focus, EffectEventKind.Interrupted);
    }

    /// <summary>写入实际受术者、位置、离地高度和结算数。</summary>
    /// <param name="phase">实录中显示的事件名。</param>
    /// <param name="point">记录时的世界位置与高度。</param>
    /// <param name="kind">动作或结算所属阶段。</param>
    /// <param name="strength">真正解除的破甲层数。</param>
    private void Note(string phase, Vector3 point, EffectEventKind kind, float strength = 0f) =>
        Report(phase, point, time, direction, recipientId, kind: kind, strength: strength, height: point.z);
}
