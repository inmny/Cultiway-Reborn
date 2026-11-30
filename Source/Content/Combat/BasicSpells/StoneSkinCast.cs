using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从脚边聚拢碎石，短时加固施术者本人的护甲。</summary>
/// <param name="order">正式受理后的自身施放请求。</param>
/// <param name="extend">是否沿用剩余护甲时间。</param>
/// <param name="sharedTargets">整阵共用的受术限制。</param>
/// <param name="transferTo">转施的友军。</param>
/// <param name="armorScale">这份护甲的强度倍率。</param>
/// <param name="appearance">构成岩铠的巨相尺寸与增长时间。</param>
internal sealed class StoneSkinCast(ActiveAbilityTarget order, bool extend = false,
    SpellPatternTargets sharedTargets = null, Actor transferTo = null, float armorScale = 1f,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>石肤阵位允许起巨相，只有成功扣上的巨铠能够送出碎岩接续。</summary>
    internal static readonly BasicSpellPattern Affixes = new("#d0ae78")
    {
        Power = true,
        Once = true,
        VisualScale = true,
        VisualGrowth = true,
        GroundContact = true,
        Results = [SpellResultKind.GroundContact],
    };

    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.StoneSkin", "skills/guard_blessing",
        Cost, 0f, 0f, target => new StoneSkinCast(target), ActiveAbilityTargetMode.Self)
    {
        Mobility = ActiveAbilityCastMobility.Mobile,
        Ready = CanStart,
        AiWeight = static (_, _) => 8,
        Role = BasicSpellRole.Guard,
    };

    /// <summary>基础法术登记使用的编号和灵力消耗。</summary>
    internal const string AbilityId = "basic.stone_skin";
    internal const float Cost = 5f, TransferRange = 6f;

    /// <summary>给予的固定护甲点数和状态持续的世界秒数。</summary>
    internal const float ArmorBonus = 8f, Duration = 1.8f;

    /// <summary>聚砾、生效后的收势、未生效时碎砾回落的世界秒数。</summary>
    internal const float GatherTime = .18f;
    internal const float FinishTime = .22f, DropTime = .11f;

    /// <summary>巨铠起到足以扣合才加甲，碎岩收尽前保留独立画层。</summary>
    internal const float GrandGather = .62f, GrandFinish = 1.38f, GrandDrop = .46f;
    private const float GrandDebrisAt = 1.04f;

    /// <summary>连脊先让三拍岩面扣齐，再落余砾，最后各自收尽。</summary>
    internal const float MantleFinish = 1.48f;
    private const float MantleDebrisAt = 1.12f;

    /// <summary>普通石肤保持原来的节奏。</summary>
    private bool IsGrand => appearance.Target > 1f;

    /// <summary>超过旧式巨铠大小时，取石槽长成可重叠的铺地岩面。</summary>
    private bool IsMantle => appearance.Target > 5f;

    /// <summary>余砾沿各自扣甲的节拍落地。</summary>
    private float DebrisDelay => IsMantle ? MantleDebrisAt : GrandDebrisAt;

    /// <summary>上次推进时间、实际结算时点和本次是否成功加入状态。</summary>
    private float time, settledAt = -1f;
    private bool applied;

    /// <summary>这次转施成功补强了已有护甲，可以显示旧甲被接合的细节。</summary>
    private bool reinforced;
    private Actor recipient;
    /// <summary>是否已检查余砾触地，以及触点是否能承接砂沿。</summary>
    private bool debrisChecked, debrisLanded;
    private StoneSkinDrawing drawing;
    private Vector2 grandForward, debrisPoint;

    /// <summary>受理时可以直接拒绝；结算时也检查，保留聚砾途中获得的同类状态。</summary>
    /// <param name="actor">准备施法的人物。</param>
    internal static bool CanStart(Actor actor) => !CombatStatusEffects.HasStatus(actor, StatusEffects.GuardBlessing);

    /// <summary>转施只接受仍在术者身边的友军。</summary>
    internal static bool CanTransfer(Actor caster, Actor actor) =>
        actor != null && actor != caster && actor.isAlive() && SkillTargetRelationResolver.IsFriendly(caster, actor) &&
        (actor.current_position - caster.current_position).sqrMagnitude <= TransferRange * TransferRange;

    /// <summary>先在真实脚边露出暗土碎砾，人物沿用原版行动。</summary>
    /// <param name="input">共用入口确认的施放资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        recipient = transferTo ?? Source;
        Vector2 origin = recipient.current_position;
        drawing = Own(new StoneSkinDrawing(Root, origin, SpatialActorPose.Height(recipient), recipient.flip, unchecked((int)Id)));
        grandForward = (origin - (Vector2)Source.current_position).normalized;
        if (grandForward == Vector2.zero) grandForward = Source.flip ? Vector2.right : Vector2.left;
        Note("石肤聚砾", EffectEventKind.Preparing);
        Draw(0f);
    }

    /// <summary>聚砾到点结算一次，按实际结果收回短动画，护甲交给已有状态继续计时。</summary>
    /// <param name="elapsed">本次施放经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (settledAt < 0f)
        {
            if ((recipient != Source && !CanTransfer(Source, recipient)) || order.WorldScope is { } scope &&
                (!scope.IsValid() || recipient.current_tile == null || !scope.Allows(AbilityId, recipient.current_tile)))
            {
                Note("石肤中止", EffectEventKind.Interrupted);
                Cancel();
                return;
            }

            if (time >= (IsGrand ? GrandGather : GatherTime))
            {
                settledAt = time;
                ApplyArmor();
            }
        }

        float after = settledAt < 0f ? 0f : time - settledAt;
        if (IsGrand && applied && !debrisChecked && after >= DebrisDelay)
            LandGrandDebris();
        float finish = IsGrand ? (applied ? (IsMantle ? MantleFinish : GrandFinish) : GrandDrop)
            : (applied ? FinishTime : DropTime);
        if (settledAt >= 0f && after >= finish)
        {
            Note("石肤收势", EffectEventKind.Completed);
            Complete();
            return;
        }

        Draw(after);
    }

    /// <summary>使用同类护甲祝福的正式入口，仅在成功加入时确认亮石面。</summary>
    private void ApplyArmor()
    {
        if (sharedTargets?.CanAffect(recipient.id) == false) return;
        if (!extend && !CanStart(recipient))
        {
            Note("石肤保留原护甲状态", EffectEventKind.WorldResult);
            return;
        }

        float remaining = extend ? CombatStatusEffects.GetStatusRemaining(recipient, StatusEffects.GuardBlessing) : 0f;
        float duration = Duration + remaining;
        float armor = ArmorBonus * armorScale;
        bool upgradable = recipient != Source && remaining > 0f &&
            !CombatStatusEffects.HasEqualOrStrongerStatus(recipient, StatusEffects.GuardBlessing, armor);
        applied = GiveArmor(Source, recipient, duration, armor);
        if (applied)
        {
            sharedTargets?.Mark(recipient.id);
            reinforced = upgradable;
            if (IsGrand) debrisPoint = (Vector2)recipient.current_position + grandForward * 1.65f;
            float appliedDuration = CombatStatusEffects.GetStatusRemaining(recipient, StatusEffects.GuardBlessing);
            Note("石肤生效", EffectEventKind.WorldResult, appliedDuration);
            if (IsMantle) Note("石肤连脊扣合", EffectEventKind.WorldResult, appliedDuration);
            if (reinforced) Note("石肤补甲", EffectEventKind.WorldResult, appliedDuration);
        }
        else
            Note("石肤未生效", EffectEventKind.WorldResult);
    }

    internal static bool GiveArmor(Actor source, Actor target, float duration, float armor) =>
        CombatStatusEffects.ApplyStrongestStatus(target, StatusEffects.GuardBlessing, duration,
            armor, source, new BaseStats { [S.armor] = armor });

    private void Draw(float after)
    {
        bool settled = settledAt >= 0f;
        drawing.Draw(SpatialActorPose.Foot(recipient), recipient.move_jump_offset + recipient.shake_offset, time, after,
            IsGrand ? GrandGather : GatherTime, settled, applied, reinforced);
        if (IsGrand)
            drawing.DrawGrand(recipient.current_position, grandForward, debrisPoint, time, after, settled, applied,
                debrisLanded, IsMantle, DebrisDelay, armorScale, appearance);
    }

    private void LandGrandDebris()
    {
        debrisChecked = true;
        if (!SourceAlive || !recipient.isAlive()) return;
        WorldTile ground = SpellPatternPlanner.Tile(debrisPoint);
        if (ground == null || !DistrictSpellCast.OpenGround(ground) ||
            order.WorldScope is { } scope && (!scope.IsValid() || !scope.Allows(AbilityId, ground))) return;
        debrisLanded = true;
        Report("石肤余砾落地", debrisPoint, time, grandForward, recipient.id, kind: EffectEventKind.WorldResult);
        ReportResult(SpellResultKind.GroundContact, debrisPoint, grandForward, recipient.id);
    }

    /// <summary>以实际脚位和世界时钟记录演出和状态时点。</summary>
    /// <param name="phase">实录事件名。</param>
    /// <param name="kind">事件所属阶段。</param>
    /// <param name="duration">成功施加的状态剩余秒数。</param>
    private void Note(string phase, EffectEventKind kind, float? duration = null) =>
        Report(phase, recipient.current_position, time, Vector2.zero, recipient.id,
            kind: kind, strength: duration, height: recipient.position_height);
}
