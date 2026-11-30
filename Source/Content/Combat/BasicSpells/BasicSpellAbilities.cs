using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Core.Skills;
using strings;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.BasicSpellCatalog;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>基础术的技能栏入口，统一检查来源、接受目标并受理施放。</summary>
internal sealed class BasicSpellAbilities : ICanInit, IActiveAbilityProvider
{
    /// <summary>正式技能句柄的共用来源。</summary>
    internal const string Provider = "content.basic_spells";

    /// <summary>供战斗和玩家能力栏识别。</summary>
    public string Id => Provider;

    /// <summary>登记技能栏来源以及按稳定编号创建实际施放的入口。</summary>
    public void Init()
    {
        SpellV4Catalog.Register();
        ActiveAbilityService.Register(this);
        foreach (BasicSpellDefinition spell in Entries.Values)
            PixelWorldCast.Algorithms.Register(spell.Id,
                input => input.Options is ActiveAbilityTarget target ? spell.Start(input, target) : null);
    }

    /// <summary>已入门修士可选择这批基础法术。</summary>
    internal static bool Available(ActorExtend caster) => GeneralSettings.EnableSkillSystems &&
        caster?.Base?.data != null && caster.Base.isAlive() && caster.HasCultisys<Xian>();

    /// <summary>通过技能栏公开每一种基础施放。</summary>
    public void Collect(ActorExtend caster, ICollection<ActiveAbilityHandle> output)
    {
        if (!Available(caster)) return;
        foreach (string id in Entries.Keys)
            output.Add(new ActiveAbilityHandle(Provider, caster.E, id));
    }

    /// <summary>读取法术本身登记的操作入口。</summary>
    public ActiveAbilityChannel GetChannels(ActorExtend caster, ActiveAbilityHandle handle) => Entries[handle.EntryId].Channel;

    /// <summary>将本招的目标方式、移动限制及敌友关系交给技能栏。</summary>
    public ActiveAbilityDescriptor Describe(ActorExtend caster, ActiveAbilityHandle handle)
    {
        BasicSpellDefinition spell = Entries[handle.EntryId];
        return new ActiveAbilityDescriptor(spell.Label.Localize(), SpriteTextureLoader.getSprite("cultiway/icons/" + spell.Icon),
            spell.Channel, spell.TargetMode, ActiveAbilityActivationMode.Instant,
            castMobility: spell.Mobility, targetRelation: spell.Relation);
    }

    /// <summary>检查人物当前动作、本招的自身条件和灵力余额。</summary>
    public ActiveAbilityControlState ResolveControlState(ActorExtend caster, ActiveAbilityHandle handle)
    {
        if (!Available(caster) || handle.Source != caster.E || !Entries.TryGetValue(handle.EntryId, out var spell) ||
            PixelWorldCast.IsBusy(caster.Base) || BodyControlState.IsBusy(caster.Base.id) || spell.Ready?.Invoke(caster.Base) == false)
            return new(ActiveAbilityControlBlockReason.Unavailable);
        return ConstructionResources.CanPay(caster, "wakan", spell.Cost)
            ? ActiveAbilityControlState.Ready : new(ActiveAbilityControlBlockReason.InsufficientResource);
    }

    /// <summary>选中对象时先用法术专有条件，否则按通用的目标方式检查。</summary>
    public bool CanPrepare(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target)
        => ResolveControlState(caster, handle).CanUse && Entries[handle.EntryId].CanPrepareTarget(caster.Base, target);

    /// <summary>先确认目标和任务仍有效，再按本招登记的条件核对实际瞄准。</summary>
    public bool CanUse(ActorExtend caster, ActiveAbilityHandle handle, in ActiveAbilityTarget target)
        => ResolveControlState(caster, handle).CanUse && target.WorldScope?.IsValid() != false &&
            Entries[handle.EntryId].CanPrepareTarget(caster.Base, target.Object, target.AttackKingdom) &&
            Entries[handle.EntryId].CanAim(caster.Base, target);

    /// <summary>正常受理时支付灵力，登记为生效时支付的法术在自己的动作中结算。</summary>
    public bool TryUse(ActorExtend caster, ActiveAbilityHandle handle, in ActiveAbilityTarget target, ActiveAbilityUseOrigin origin)
    {
        if (!CanUse(caster, handle, target)) return false;
        BasicSpellDefinition spell = Entries[handle.EntryId];
        var input = new PixelWorldCastInput(caster.Base, spell.AimPoint(caster.Base, target), opponents: target.AttackKingdom, options: target);
        if (spell.PayOnEffect) return PixelWorldCast.Start(handle.EntryId, input) != null;
        using var payment = ConstructionResources.TryBegin(caster, "wakan", spell.Cost);
        if (payment == null || PixelWorldCast.Start(handle.EntryId, input) == null) return false;
        payment.Commit();
        return true;
    }

    /// <summary>有明确战斗目标时使用法术登记的选招权重。</summary>
    public int ResolveAiWeight(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target) =>
        target == null ? 0 : Entries[handle.EntryId].AiWeight(caster.Base, target);

    /// <summary>读取基础术的战斗用途与实际消耗。</summary>
    public ActiveAbilityTacticalProfile ResolveTacticalProfile(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target) =>
        Entries[handle.EntryId].TacticalProfile;

    /// <summary>实际可接受的瞄准距离。</summary>
    public float ResolveRange(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target = null) =>
        Entries[handle.EntryId].Range;

    /// <summary>仅以圆形落点作用的法术提供圆形范围预览。</summary>
    public float ResolveEffectRadius(ActorExtend caster, ActiveAbilityHandle handle) => Entries[handle.EntryId].Radius;
}
