using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>短暂藏起自己，隐匿的实际作用由已有状态处理。</summary>
/// <param name="order">本次自身施放的作用倍率和任务范围。</param>
/// <param name="appearance">藏影巨相的大小与生长时间。</param>
internal sealed class VeilSelfCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.VeilSelf", "element_root/neg",
        Cost, 0f, 0f, Create, ActiveAbilityTargetMode.Self)
    {
        Mobility = ActiveAbilityCastMobility.Mobile,
        Ready = CanStart,
        AiWeight = static (_, _) => 5,
        Role = BasicSpellRole.Guard,
        Pattern = new("#A897C9")
        {
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Release = 0f,
            Effect = 0f,
            Results = [SpellResultKind.Arrived],
            Create = (input, aim, _, look, _) =>
                CanStart(input.Source) ? new VeilSelfCast(aim, look) : null,
        },
    };

    /// <summary>登记编号、灵力费用和持续的世界秒数。</summary>
    internal const string AbilityId = "basic.veil_self";
    internal const float Cost = 5f, Duration = 2.4f;

    /// <summary>记录本次隐匿和起步位置，只在这一次隐匿里确认移动。</summary>
    private Entity concealment;
    private Vector2 entry;

    /// <summary>支付前检查人物及任意来源的现有隐匿。</summary>
    /// <param name="source">实际施术者。</param>
    internal static bool CanStart(Actor source) =>
        source?.data != null && source.isAlive() &&
        !CombatStatusEffects.TryGetActiveStatus(source, StatusEffects.Concealed, out _);

    /// <summary>从基础法术的自身入口创建施放。</summary>
    /// <param name="input">正式受理的施术者。</param>
    /// <param name="order">自身请求及地图任务范围。</param>
    internal static VeilSelfCast Create(PixelWorldCastInput input, ActiveAbilityTarget order) =>
        CanStart(input.Source) ? new VeilSelfCast(order) : null;

    /// <summary>当场提交一份已有隐匿。只停掉本次状态自带的跟随浮光。</summary>
    /// <param name="input">正式入口确认的施放资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        Entity status = ConcealSelf(Source, order.RuntimeData.ResolveEffectScale());
        if (status.IsNull) return;

        concealment = status;
        entry = Source.current_position;
        VeilSelfPresentation.Play(Root, Map, Source, Note, appearance);
        Note("藏影生效", 0f, SpatialActorPose.Foot(Source), EffectEventKind.WorldResult,
            status.GetComponent<AliveTimeLimit>().value);
    }

    internal static Entity ConcealSelf(Actor source, float scale)
    {
        Entity status = CombatStatusEffects.ApplyConfirmedStatus(source, StatusEffects.Concealed, Duration * scale,
            source, source.GetExtend().GetPowerLevel());
        if (status.IsNull) return status;
        status.RemoveComponent<StatusParticleState>();
        source.updateStats();
        return status;
    }

    /// <summary>普通藏影即时收势。带接续的藏影取半格后的第一个实际落脚点。</summary>
    /// <param name="elapsed">从施放开始经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (!ObservesResults || order.WorldScope?.IsValid() == false ||
            !CombatStatusEffects.TryGetActiveStatus(Source, StatusEffects.Concealed, out var active) ||
            active != concealment)
        {
            Complete();
            return;
        }

        Vector3 foot = SpatialActorPose.Foot(Source);
        var ground = Map.GetTileSimple(Mathf.FloorToInt(foot.x), Mathf.FloorToInt(foot.y));
        if (Source.under_forces || Source.isInAir() || Source.isFlying() || Source.isInsideSomething() ||
            foot.z > .05f || !DistrictSpellCast.OpenGround(ground) ||
            order.WorldScope?.Allows(AbilityId, ground) == false)
        {
            entry = foot;
            return;
        }

        Vector2 advance = (Vector2)foot - entry;
        if (advance.sqrMagnitude < .25f || elapsed < VeilSelfPresentation.SinkTime) return;

        Vector2 direction = advance.normalized;
        Report("藏影换位落脚", foot, elapsed, direction, Source.id, kind: EffectEventKind.WorldResult,
            strength: advance.magnitude, height: foot.z);
        ReportResult(SpellResultKind.Arrived, foot, direction, Source.id, advance.magnitude, height: foot.z);
        Complete();
    }

    /// <summary>保留实际世界脚点以及状态生效、隐没、回现和收尾的时点。</summary>
    /// <param name="phase">实录中的事件名称。</param>
    /// <param name="elapsed">本次施放经过的世界秒数。</param>
    /// <param name="foot">人物当时的实际脚点。</param>
    /// <param name="kind">事件类别。</param>
    /// <param name="duration">确认生效时写入的实际持续时间。</param>
    private void Note(string phase, float elapsed, Vector3 foot, EffectEventKind kind, float? duration) =>
        Report(phase, foot, elapsed, Vector2.zero, Source.id, kind: kind, strength: duration, height: foot.z);
}
