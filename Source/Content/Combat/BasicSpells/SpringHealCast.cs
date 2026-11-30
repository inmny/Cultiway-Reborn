using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Components;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>收息后为自己或已锁定的伤员恢复一次生命，根据实收结果展开或收拢春息。</summary>
/// <param name="order">正式受理时确认的作用倍率与任务边界。</param>
/// <param name="payOnEffect">是否由配方的一拍在实际恢复时付款。</param>
/// <param name="paymentPower">这一拍费用使用的作用量倍率。</param>
/// <param name="appearance">春叶的外观倍率与生长时间。</param>
internal sealed partial class SpringHealCast(ActiveAbilityTarget order, bool payOnEffect = false, float paymentPower = 1f,
    SpellAppearance appearance = default)
    : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SpringHeal", "skills/healing_light",
        Cost, 0f, 0f, target => new SpringHealCast(target), ActiveAbilityTargetMode.Self)
    {
        Ready = caster =>
        {
            var life = ReadLife(caster);
            return !(life.Current >= life.Maximum);
        },
        AiWeight = static (caster, _) =>
        {
            var life = ReadLife(caster);
            return life.Current < life.Maximum * .75f ? 14 : 0;
        },
        Role = BasicSpellRole.Support,
        Pattern = new("#ABD45C")
        {
            RepeatSelf = true,
            PayOnEffect = true,
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Release = GatherTime,
            Effect = GatherTime,
            Results = [SpellResultKind.Healed],
            TransferReach = TransferRange,
            CanTransfer = CanTransfer,
            Create = (_, aim, part, look, _) => new SpringHealCast(aim, true, part.Slot.Power, look),
        },
    };

    /// <summary>供上游登记和任务边界使用的编号。</summary>
    internal const string AbilityId = "basic.spring_heal";

    /// <summary>施术者脚下至伤员脚下允许转施的最远距离。</summary>
    internal const float TransferRange = 5f;

    /// <summary>单次施放的基础灵力消耗。</summary>
    private const float Cost = 5f;

    /// <summary>收息时长，以及结算后升亮与收尾各自占用的时间，单位为世界秒。</summary>
    internal const float GatherTime = .28f, RiseTime = .26f, FinishAfter = .62f, EmptyAfter = .22f;

    /// <summary>倍率为一时，请求恢复生命或命魂完整度上限的比例。</summary>
    private const float HealRatio = .12f;

    /// <summary>当前动作和实际结算的时点，以及本次实际增加量。</summary>
    private float time, settledAt = -1f, restored;

    /// <summary>记录收势是否已经开始。</summary>
    private bool recovering;

    /// <summary>巨相是否已经长成，首次长成时留下可与画面对照的时点。</summary>
    private bool crownOpened;

    /// <summary>本拍锁定的人物及其身份；人物回收后仍可在最后位置收掉余势。</summary>
    private Actor recipient;
    private ActorData recipientData;
    private Vector3 recipientFoot;
    private float recipientHeight;

    /// <summary>本拍是否由施术者向另一人送出春息。</summary>
    private bool Transferred => recipient != Source;

    /// <summary>读取恢复入口对应的当前值与上限，供受理和结算使用。</summary>
    /// <param name="actor">实际受术人物。</param>
    internal static (float Current, float Maximum) ReadLife(Actor actor) =>
        actor.GetExtend().TryGetComponent(out YuanshenSoulCarrierState soul)
            ? (soul.current_integrity, soul.maximum_integrity)
            : (actor.getHealth(), actor.getMaxHealth());

    /// <summary>求这一次最多能补回多少生命或命魂完整度。</summary>
    /// <param name="life">恢复前的当前值和上限。</param>
    /// <param name="scale">受理时确认的作用倍率。</param>
    internal static float RequestRecovery((float Current, float Maximum) life, float scale) =>
        Mathf.Clamp(life.Maximum * HealRatio * scale, 0f, Mathf.Max(0f, life.Maximum - life.Current));

    /// <summary>转施选位和临场结算共用距离、阵营和地块许可。</summary>
    /// <param name="source">付费并发出春息的施术者。</param>
    /// <param name="target">候选友军。</param>
    /// <param name="aim">本次施放的阵营及地块限制。</param>
    internal static bool CanTransfer(Actor source, Actor target, ActiveAbilityTarget aim)
    {
        if (aim.WorldScope?.IsValid() == false || !CanReachRecipient(source, target, aim)) return false;
        var life = ReadLife(target);
        return life.Current < life.Maximum;
    }

    /// <summary>已锁定的人即使回满仍可接到叶束，实际恢复在接触时另行确认。</summary>
    private static bool CanReachRecipient(Actor source, Actor target, ActiveAbilityTarget aim) =>
        target != source && target?.data != null && target.isAlive() &&
        ((Vector2)target.current_position - (Vector2)source.current_position).sqrMagnitude <= TransferRange * TransferRange &&
        SkillTargetRelationResolver.IsFriendly(source, target, aim.AttackKingdom) &&
        target.current_tile is { } tile && aim.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>读取已锁定的人物仍可用于作画和结算的位置。</summary>
    private bool TrackRecipient()
    {
        if (!Transferred) return true;
        if (recipient.data != recipientData || !CanReachRecipient(Source, recipient, order))
            return false;
        recipientFoot = SpatialActorPose.Foot(recipient);
        recipientHeight = SpatialActorPose.Height(recipient);
        return true;
    }

    /// <summary>创建贴地、身后和身前三层画面，开始收息。</summary>
    /// <param name="input">上游已确认的实际施放请求。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        recipient = payOnEffect && order.Object is Actor target ? target : Source;
        recipientData = recipient.data;
        if (!TrackRecipient())
        {
            Cancel();
            return;
        }
        CreateDrawing();
        if (UsesGrove) CreateGrove();
        Draw(0f, -1f);
        if (Transferred)
        {
            Vector3 sourceFoot = SpatialActorPose.Foot(Source);
            Vector2 direction = ((Vector2)recipientFoot - (Vector2)sourceFoot).normalized;
            Report("回春递叶起手", sourceFoot, 0f, direction, recipientData.id,
                kind: EffectEventKind.Preparing, height: sourceFoot.z);
        }
        else
            Note("回春收息", EffectEventKind.Preparing);
    }

    /// <summary>收息结束时结算一次，结束时交还所有画层。</summary>
    /// <param name="elapsed">从施放开始经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        bool recipientPresent = TrackRecipient();
        if (settledAt < 0f)
        {
            if (order.WorldScope is { } scope &&
                (!scope.IsValid() || Source.current_tile == null || !scope.Allows(AbilityId, Source.current_tile)))
            {
                Cancel();
                return;
            }

            if (!recipientPresent)
            {
                Cancel();
                return;
            }
            if (time >= GatherTime)
            {
                settledAt = time;
                Heal();
            }
        }

        float age = settledAt < 0f ? -1f : time - settledAt;
        if (UsesGrove && restored > 0f && !crownOpened && age >= GroveGrowthTime)
        {
            crownOpened = true;
            Report("回春春冠长成", groveFoot, time, groveDirection, recipientData.id,
                kind: EffectEventKind.Active, strength: GroveScale(age) * CrownSpan * 2f,
                height: groveFoot.z + GroveScale(age) * CrownHeight);
        }
        float retreatAt = restored <= 0f ? 0f : UsesGrove ? GroveGrowthTime + GroveHold : RiseTime;
        if (!recovering && age >= retreatAt)
        {
            recovering = true;
            Note(restored > 0f ? "回春余息回落" : "回春空收", EffectEventKind.Recovering);
        }

        float endAt = restored <= 0f ? EmptyAfter : UsesGrove ? retreatAt + GroveFade : FinishAfter;
        if (age >= endAt)
        {
            Note("回春收尽", EffectEventKind.Completed);
            Complete();
            return;
        }

        Draw(Mathf.Clamp01(time / GatherTime), age);
    }

    /// <summary>配方有缺口时才预留灵力，以实际增加量确认扣费和接续；普通施放已在起手时付费。</summary>
    private void Heal()
    {
        Actor target = recipient;
        var before = ReadLife(target);
        float scale = order.RuntimeData.ResolveEffectScale();
        using var payment = payOnEffect && before.Current < before.Maximum && scale > 0f
            ? ConstructionResources.TryBegin(Source.GetExtend(), "wakan", Cost * paymentPower) : null;
        if (payment != null) before = ReadLife(target);
        float requested = RequestRecovery(before, scale);
        Note("回春恢复前", EffectEventKind.Active, before.Current);
        Note("回春请求恢复", EffectEventKind.Active, requested);
        if (requested > 0f && (!payOnEffect || payment != null))
            CombatResourceEffects.RestoreHealth(target, requested);

        var after = ReadLife(target);
        restored = Mathf.Max(0f, after.Current - before.Current);
        Note("回春恢复后", EffectEventKind.WorldResult, after.Current);
        Note(restored > 0f ? "回春实际恢复" : "回春未恢复", EffectEventKind.WorldResult, restored);
        if (restored <= 0f) return;

        Vector2 point = Transferred ? recipientFoot : (Vector2)Source.current_position;
        float height = Transferred ? recipientFoot.z : Source.position_height;
        Vector2 direction = Transferred ? (point - (Vector2)SpatialActorPose.Foot(Source)).normalized : Vector2.zero;
        payment?.Commit();
        if (UsesGrove)
        {
            groveFoot = new Vector3(point.x, point.y, height);
            groveDirection = direction;
        }
        ReportResult(SpellResultKind.Healed, point, direction, recipientData.id, restored, height: height);
    }

    /// <summary>施放提前结束时留下当时的位置和时点。</summary>
    protected override void OnCancel()
    {
        if (!Finished && leaves != null && Map == World.world && SourceAlive)
            Note(Transferred ? "回春转施中止" : "回春中止", EffectEventKind.Interrupted);
    }

    /// <summary>以受术者脚下位置记录本拍作用，数值随该条事件的含义填写。</summary>
    /// <param name="phase">本条记录的含义。</param>
    /// <param name="kind">事件发生的阶段。</param>
    /// <param name="amount">本条记录的实际读数或请求量。</param>
    private void Note(string phase, EffectEventKind kind, float amount = 0f) =>
        Report(phase, Transferred ? recipientFoot : (Vector2)Source.current_position, time, Vector2.zero,
            recipientData.id, kind: kind, strength: amount, height: Transferred ? recipientFoot.z : Source.position_height);
}
