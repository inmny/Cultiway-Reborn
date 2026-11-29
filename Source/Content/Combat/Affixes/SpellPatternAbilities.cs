using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.BasicSpells.Fireball;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using NeoModLoader.General;
using static Cultiway.Content.Combat.Affixes.SpellPatternCatalog;
using static Cultiway.Content.Combat.Affixes.SpellPatternPlanner;

namespace Cultiway.Content.Combat.Affixes;

/// <summary>把词条配方登记到普通技能栏。沿用实际瞄准、施放和一次总支付。</summary>
public sealed class SpellPatternAbilities : ICanInit, IActiveAbilityProvider
{
    /// <summary>所有配方共用的主动能力来源。</summary>
    public const string Provider = "content.spell_patterns";

    /// <summary>供原版技能栏识别。</summary>
    public string Id => Provider;

    public void Init()
    {
        ActiveAbilityService.Register(this);
        SpellPatternCatalog.Load();
    }

    /// <summary>按基础术真实提供的能力检查配方，相同编号只登记一次。</summary>
    public static bool TryRegister(SpellPattern recipe, out string reason) =>
        SpellPatternCatalog.TryRegister(recipe, out reason);

    /// <summary>按正式施放规则预览配方，不结算耗费，也不创建施放。</summary>
    public static SpellPatternPreview Preview(ActorExtend caster, SpellPattern recipe, in ActiveAbilityTarget target) =>
        SpellPatternPlanner.Preview(caster, recipe, target);

    /// <summary>普通基础法术按既有门槛使用，火雨配方也要先掌握流星火雨。</summary>
    private static bool CanLearn(ActorExtend caster, SpellPattern recipe) =>
        GetCarrier(recipe.Spell).Definition is { } spell
            ? spell.Pattern.CanLearn?.Invoke(caster) ?? BasicSpellAbilities.Available(caster)
            : FireballSkills.Holds(caster, recipe.Spell == Rain ? 14 : 0, recipe.Spell == Rain ? 1 : 0);

    public void Collect(ActorExtend caster, ICollection<ActiveAbilityHandle> output)
    {
        foreach (SpellPattern recipe in All)
            if (!recipe.Hidden && CanLearn(caster, recipe)) output.Add(new ActiveAbilityHandle(Provider, caster.E, recipe.Id));
    }

    public ActiveAbilityChannel GetChannels(ActorExtend caster, ActiveAbilityHandle handle) => ActiveAbilityChannel.World;

    public ActiveAbilityDescriptor Describe(ActorExtend caster, ActiveAbilityHandle handle) =>
        TryGetRecipe(handle.EntryId, out SpellPattern recipe)
            ? new ActiveAbilityDescriptor(recipe.Name, SpriteTextureLoader.getSprite("cultiway/icons/" + GetCarrier(recipe.Spell).Icon),
                ActiveAbilityChannel.World, TargetMode(recipe),
                ActiveAbilityActivationMode.Instant,
                castMobility: GetCarrier(recipe.Spell).Definition?.Mobility ?? ActiveAbilityCastMobility.StationaryDuringRecovery)
            : default;

    public ActiveAbilityControlState ResolveControlState(ActorExtend caster, ActiveAbilityHandle handle)
    {
        if (!TryGetRecipe(handle.EntryId, out SpellPattern recipe) || recipe.Hidden || !CanLearn(caster, recipe) ||
            handle.Source != caster.E || PixelWorldCast.IsBusy(caster.Base) || BodyControlState.IsBusy(caster.Base.id) ||
            !recipe.Transfer && GetCarrier(recipe.Spell).Definition?.Ready?.Invoke(caster.Base) == false)
            return new(ActiveAbilityControlBlockReason.Unavailable);
        if (recipe.Spell == Rain && FireballSkills.PatternRainCooldown(caster) is > 0f and var seconds)
            return new(ActiveAbilityControlBlockReason.Cooldown, seconds);
        return ConstructionResources.CanPay(caster, "wakan", GetCarrier(recipe.Spell).Cost * .5f)
            ? ActiveAbilityControlState.Ready : new(ActiveAbilityControlBlockReason.InsufficientResource);
    }

    private static ActiveAbilityTargetMode TargetMode(SpellPattern recipe) => IsSelf(recipe)
        ? ActiveAbilityTargetMode.Self
        : GetCarrier(recipe.Spell).SelectsActors(recipe) || recipe.Transfer
            ? ActiveAbilityTargetMode.ObjectOrPoint : ActiveAbilityTargetMode.Point;

    public bool CanPrepare(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target)
    {
        if (!ResolveControlState(caster, handle).CanUse) return false;
        if (target == null) return true;
        return TargetMode(GetRecipe(handle.EntryId)) switch
        {
            ActiveAbilityTargetMode.Self => target == caster.Base,
            ActiveAbilityTargetMode.ObjectOrPoint => target is Actor,
            _ => false
        };
    }

    public bool CanUse(ActorExtend caster, ActiveAbilityHandle handle, in ActiveAbilityTarget target) =>
        CanPrepare(caster, handle, target.Object) && Plan(caster, GetRecipe(handle.EntryId), target) is { } plan &&
        ConstructionResources.CanPay(caster, "wakan", plan.Cost);

    public int ResolveAiWeight(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target) => 0;

    public ActiveAbilityTacticalProfile ResolveTacticalProfile(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target) =>
        default;

    public float ResolveRange(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target) =>
        TryGetRecipe(handle.EntryId, out SpellPattern recipe)
            ? IsSelf(recipe) ? 0f : Reach(recipe)
            : 0f;

    public float ResolveEffectRadius(ActorExtend caster, ActiveAbilityHandle handle) =>
        TryGetRecipe(handle.EntryId, out SpellPattern recipe) && recipe.Count == 1
            ? GetCarrier(recipe.Spell).Radius * recipe.Scale * (recipe.Primary?.Contains(1) == true ? recipe.PrimaryScale : 1f)
            : 0f;

    public bool TryUse(ActorExtend caster, ActiveAbilityHandle handle, in ActiveAbilityTarget target, ActiveAbilityUseOrigin origin)
    {
        if (!CanPrepare(caster, handle, target.Object) || Plan(caster, GetRecipe(handle.EntryId), target) is not { } plan)
            return false;
        if (plan.UpfrontCost < plan.Cost && !ConstructionResources.CanPay(caster, "wakan", plan.Cost)) return false;
        using var payment = plan.UpfrontCost > 0f ? ConstructionResources.TryBegin(caster, "wakan", plan.UpfrontCost) : null;
        if (plan.UpfrontCost > 0f && payment == null || PixelWorldCast.Start(Key(plan.Recipe.Id),
                new PixelWorldCastInput(caster.Base, plan.Anchor, opponents: target.AttackKingdom, options: plan)) == null)
            return false;
        payment?.Commit();
        return true;
    }
}
