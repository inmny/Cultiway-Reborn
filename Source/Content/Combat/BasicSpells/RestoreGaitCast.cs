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

/// <summary>在近处友方的脚跟合拢两片暖金折带，解除一次原版旧伤。</summary>
internal sealed partial class RestoreGaitCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.RestoreGait", "element_root/pos",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#F1D286")
        {
            Effect = ContactTime,
            PayOnEffect = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Healed],
            Create = (_, aim, part, look, _) =>
                new RestoreGaitCast(aim, (Actor)aim.Object, AssetManager.traits.get("crippled"), Cost,
                    part.Slot.Primary, look),
        },
    };

    /// <summary>能力登记和实录使用的编号。</summary>
    internal const string AbilityId = "basic.restore_gait";

    /// <summary>一次施放的灵力花费和最远点选距离。</summary>
    internal const float Cost = 4f, Range = 4.5f;

    /// <summary>成形到接触、亮后收带和空收分别用的世界秒数。</summary>
    internal const float ContactTime = .30f, FoldTime = .27f, EmptyTime = .14f;

    /// <summary>远景折带压合或空收后沿折痕分节卷回。</summary>
    private const float GrandFold = .88f, GrandEmpty = .32f;

    /// <summary>主阵位为刚恢复脚力的友方提供的短暂疾行。</summary>
    private const float HasteTime = 2f, MoveBonus = .20f;

    /// <summary>受理时的点选请求、原人物身份和游戏自带的旧伤。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly Actor recipient;
    private readonly ActorData recipientData;
    private readonly long recipientId;
    private readonly ActorTrait injury;
    /// <summary>阵法在实际去除旧伤时支付的灵力。</summary>
    private readonly float paymentCost;

    /// <summary>主阵位可在旧伤确实移除后接一拍疾行。</summary>
    private readonly bool hastenAfterRestore;

    /// <summary>本次外观倍率和长成时间。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>大阵使用两条多节巨型折带。</summary>
    private bool IsGrand => appearance.NeedsScaleDrawing;

    /// <summary>按当前画法和实际结果给出收带时间。</summary>
    private float RetreatTime => IsGrand ? (restored ? GrandFold : GrandEmpty) : (restored ? FoldTime : EmptyTime);

    /// <summary>最近一次有效的脚跟、人物尺寸和脚尖朝向。</summary>
    private Vector3 heel;
    private float scale, facing;

    /// <summary>经过的时间、结算时点和实际合拢的进度。</summary>
    private float time, settledAt = -1f, closing;

    /// <summary>旧伤是否移除，以及是否已回读原版刷新的步速。</summary>
    private bool restored, readSpeed;

    /// <summary>是否实际给受术者加上疾行，用来决定能否画踏步亮边。</summary>
    private bool hastened;

    /// <summary>锁定本次受理的人物，避免游戏复用对象时触及另一人。</summary>
    /// <param name="order">点选请求及其阵营和区域。</param>
    /// <param name="recipient">实际受术者。</param>
    /// <param name="injury">原版特质库里的旧伤。</param>
    /// <param name="paymentCost">分位应付的灵力，原术已预付。</param>
    /// <param name="hastenAfterRestore">是否在成功解除旧伤后附上短暂疾行。</param>
    /// <param name="appearance">本次折带的倍率和生长时间。</param>
    private RestoreGaitCast(in ActiveAbilityTarget order, Actor recipient, ActorTrait injury, float paymentCost = 0f,
        bool hastenAfterRestore = false, SpellAppearance appearance = default)
    {
        this.paymentCost = paymentCost;
        this.hastenAfterRestore = hastenAfterRestore;
        this.appearance = appearance;
        this.order = order;
        this.recipient = recipient;
        this.injury = injury;
        recipientData = recipient.data;
        recipientId = recipientData.id;
    }

    /// <summary>支付前检查点选者是否为附近仍带旧伤的友人。</summary>
    /// <param name="caster">准备施术的人物。</param>
    /// <param name="target">正式入口交来的点选请求。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        target.Object is Actor receiver && CanReach(caster, receiver, target) && receiver.hasTrait("crippled");

    /// <summary>为通过受理检查的点选建立施放。</summary>
    /// <param name="input">正式入口传来的施术资料。</param>
    /// <param name="target">本次点选请求。</param>
    internal static RestoreGaitCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanTarget(input.Source, target)
            ? new RestoreGaitCast(target, (Actor)target.Object, AssetManager.traits.get("crippled"))
            : null;

    /// <summary>检查存活、当前友方关系、实际距离和区域许可。</summary>
    /// <param name="caster">实际施术者。</param>
    /// <param name="receiver">受术者。</param>
    /// <param name="target">点选时采用的阵营和区域。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        caster?.data != null && caster.isAlive() && receiver?.data != null && receiver != caster && receiver.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (target.WorldScope is not { } scope || scope.IsValid() && scope.Allows(AbilityId, tile));

    /// <summary>确认仍是世界里的原人物。</summary>
    private bool IsOriginalRecipient =>
        recipient.data == recipientData && recipientData.id == recipientId && Map.units.get(recipientId) == recipient;

    /// <summary>按原版脚跟开出两片短折面。</summary>
    /// <param name="input">正式入口交来的施放资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        TrackHeel();
        if (IsGrand) CreateGrandDrawing();
        else CreateDrawing();
        Note("续步起带", EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>根据当前脚位和旧伤推进合带，结算后按实际结果收回。</summary>
    /// <param name="elapsed">从受理经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (settledAt < 0f)
        {
            if (!IsOriginalRecipient || !CanReach(Source, recipient, order) || !recipient.hasTrait(injury))
                Settle(false);
            else
            {
                TrackHeel();
                closing = Mathf.Clamp01(time / ContactTime);
                if (time >= ContactTime) Settle(true);
            }
        }

        if (restored && !readSpeed && IsOriginalRecipient && recipient.isAlive() &&
            recipient.current_tile != null && !recipient.isStatsDirty())
        {
            recipient.precalcMovementSpeed(true);
            readSpeed = true;
            Note("续步属性步速", EffectEventKind.Active, recipient.stats["speed"]);
            Note("续步实际步速", EffectEventKind.Active, recipient._current_combined_movement_speed);
        }

        if (settledAt >= 0f && time - settledAt >= RetreatTime)
        {
            Note("续步收尽", EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>用原版当前画面里的脚底和地影定折带的位置与高度。</summary>
    private void TrackHeel() => heel = ReadHeel(recipient, out scale, out facing);

    internal static Vector3 ReadHeel(Actor recipient, out float scale, out float facing)
    {
        scale = Mathf.Clamp(SpatialActorPose.Height(recipient), .60f, 1.45f);
        facing = recipient.flip ? 1f : -1f;
        if (!recipient.is_visible)
            return SpatialActorPose.Foot(recipient) - Vector3.right * (facing * scale * .12f);

        Vector3 body = recipient.cur_transform_position;
        float shadowY = recipient.current_shadow_position.y;
        return new Vector3(body.x - facing * scale * .12f, shadowY, Mathf.Max(0f, body.y - shadowY));
    }

    /// <summary>实际合上时只调用一次原版移除入口，由原版按现有属性重算。</summary>
    /// <param name="reached">折带是否在有效脚位合拢。</param>
    private void Settle(bool reached)
    {
        settledAt = time;
        if (reached)
        {
            using var payment = paymentCost > 0f
                ? ConstructionResources.TryBegin(Source.GetExtend(), "wakan", paymentCost) : null;
            restored = (paymentCost == 0f || payment != null) &&
                RemoveInjury(recipient, injury);
            if (restored)
            {
                payment?.Commit();
                Note("续步触跟", EffectEventKind.Contact);
            }
        }
        Note(restored ? "续步去旧伤" : "续步空收", EffectEventKind.WorldResult, restored ? 1f : 0f);
        if (restored)
        {
            Vector2 direction = ((Vector2)heel - (Vector2)Source.current_position).normalized;
            ReportResult(SpellResultKind.Healed, heel, direction, recipientId, 1f, height: heel.z);
        }
        if (restored && hastenAfterRestore) ApplyHaste();
    }

    internal static bool RemoveInjury(Actor recipient, ActorTrait injury) =>
        injury != null && recipient.removeTrait(injury) && !recipient.hasTrait(injury);

    /// <summary>给已经恢复脚力的友人加一拍疾行，保留已有疾行。</summary>
    private void ApplyHaste()
    {
        var blessing = StatusEffects.HasteBlessing;
        if (CombatStatusEffects.HasStatus(recipient, blessing)) return;
        hastened = CombatStatusEffects.ApplyStrongestStatus(recipient, blessing, HasteTime, MoveBonus, Source,
            new BaseStats { [strings.S.multiplier_speed] = MoveBonus });
        if (hastened)
            Note("续步疾行", EffectEventKind.WorldResult, CombatStatusEffects.GetStatusRemaining(recipient, blessing));
    }

    /// <summary>施放中止时记录最后的脚位，画层由共用入口回收。</summary>
    protected override void OnCancel()
    {
        if (!Finished && Map == World.world && SourceAlive) Note("续步中止", EffectEventKind.Interrupted);
    }

    /// <summary>记录实际脚跟位置、高度和这次动作的结果。</summary>
    /// <param name="phase">实录事件名。</param>
    /// <param name="kind">事件所属阶段。</param>
    /// <param name="value">阶段对应的结果或数值。</param>
    private void Note(string phase, EffectEventKind kind, float value = 0f) =>
        Report(phase, heel, time, Vector2.right * facing, recipientId, kind: kind, strength: value, height: heel.z);
}
