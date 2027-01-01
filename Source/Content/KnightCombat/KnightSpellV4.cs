using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Libraries;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.KnightCombat;

/// <summary>四代成品的持械前招，按实际装备组保留一份已核对的动作。</summary>
internal sealed class KnightSpellV4(KnightTechniqueAsset technique, AbilityDefinition motion, float cost,
    ActiveAbilityTacticalProfile followTactics)
{
    /// <summary>同步放箭沿用一次拉弓的安全出箭上限。</summary>
    private const int MaxFanArrows = 5;
    /// <summary>原战技继续负责正式受理。</summary>
    internal KnightTechniqueAsset Technique { get; } = technique;
    /// <summary>本次领悟产生的完整动作资料。</summary>
    internal AbilityDefinition Motion { get; } = motion;
    /// <summary>整招一次消耗的斗气。</summary>
    internal float Cost { get; } = cost;
    /// <summary>沿用四代后招公开的用途，供战斗决策评估已付代价的回报。</summary>
    internal ActiveAbilityTacticalProfile FollowTactics { get; } = followTactics;

    /// <summary>从真实伤害窗口、盾面、地面接触和离手物推导前招能报告的结果。</summary>
    internal static SpellEventKind Results(KnightTechniqueAsset technique, AbilityDefinition motion) =>
        Results(technique, motion, out _);

    internal static SpellEventKind Results(KnightTechniqueAsset technique, AbilityDefinition motion, out bool lifts)
    {
        var plan = AbilityCompiler.Compile(motion);
        var body = plan.Body;
        var attacks = plan.Nodes.Where(part => part.ContactRole == ConstructionContactRole.Attack)
            .Select(part => part.Impact ?? plan.Impact);
        var strikes = body.Strike.HasValue || body.Construction.HasTouchRelations
            ? body.Stages.Where(stage => stage.Attacks).Select(stage => stage.Impact ?? plan.Impact)
            : Enumerable.Empty<CompiledConstructionImpact>();
        var impacts = strikes.Concat(attacks).ToArray();
        lifts = impacts.Any(impact => impact.DamageScale > 0f && (impact.Impulse?.z > .04f ||
            (impact.Launch || impact.Force != 0f) && impact.SlideSeconds == 0f && impact.Lift > .04f));
        SpellEventKind result = SpellEventKind.None;
        if (body.Guard.Enabled) result |= SpellEventKind.Blocked;
        if (body.WeaponGround) result |= SpellEventKind.Ground | SpellEventKind.Obstacle;
        if (plan.Use.SelfStatus != null || impacts.Any(impact => impact.Statuses.Count > 0))
            result |= SpellEventKind.StatusApplied;
        if (impacts.Any(impact => impact.Restoration is { } restore &&
            (restore.CleanseCount > 0 || restore.RemovedStatus != null))) result |= SpellEventKind.StatusCleared;
        if (body.Construction.FootworkTravel > .01f) result |= SpellEventKind.Arrived;
        if (technique.ActiveUse.Release != null || technique.ActiveUse.GroundImpact != null ||
            impacts.Any(impact => impact.DamageScale > 0f))
            result |= SpellEventKind.Damage;
        return result;
    }

    /// <summary>只给能完整同步自身时间的动作开放共用起手词条。</summary>
    internal static int TempoLimit(AbilityDefinition source)
    {
        var body = source.Body;
        if (source.Root != null || source.Steps is { Length: > 0 } || body.Strike != null ||
            body.Hold != null || body.Construction?.Footwork is { Additions.Length: > 0 } or
                { Loop: true } or { DistancePerSecond: > 0 })
            return 0;
        float release = body.ReleaseAt ?? body.ActiveFrom;
        int limit=Math.Min(SpellV4Catalog.TempoLimit(release),Mathf.FloorToInt(release*420f));
        if(limit<20)return limit;
        return AbilityCompiler.Compile(source).Body.LimitAdvance(release,limit);
    }

    /// <summary>学习或升级时沿用当前动作和投射物能实际执行的编排。</summary>
    internal static IEnumerable<SpellV4Cadence> Cadences(KnightTechniqueAsset technique, AbilityDefinition source,
        SpellV4Cadence? previous)
    {
        int limit = TempoLimit(source);
        if (!previous.HasValue)
        {
            if (limit >= 20)
            {
                var opening = SpellV4Catalog.OpeningTempo(source.Body.ReleaseAt ?? source.Body.ActiveFrom, limit);
                if (opening.Extent == limit && limit >= 40) opening.Extent -= 20;
                yield return opening;
            }
            if (technique.ActiveUse.ReleasesInFan)
                yield return new SpellV4Cadence { Layout = SpellV4Layout.Fan, Interval = 280, Duration = 600, Extent = 12, Together = true };
            yield break;
        }

        var value = previous.Value;
        if (value.Layout == SpellV4Layout.Tempo)
        {
            var faster = SpellV4Catalog.ImproveTempo(value, limit);
            if (faster.Extent > value.Extent) yield return faster;
        }
        else if (value.Layout == SpellV4Layout.Fan && technique.ActiveUse.ReleasesInFan)
        {
            var longer = value;
            longer.Duration += value.Interval;
            if (ValidFan(longer)) yield return longer;
            var wider = value;
            wider.Extent += 4;
            if (ValidFan(wider)) yield return wider;
        }
    }

    /// <summary>扇射用原版一次拉弓并齐发，数量仍由节拍与窗口决定。</summary>
    private static bool ValidFan(SpellV4Cadence value) => value.Together && value.Interval is >= 180 and <= 600 &&
        value.Duration is >= 180 and <= 2600 && value.Count is >= 2 and <= MaxFanArrows &&
        value.Extent is >= 6 and <= 25;

    /// <summary>核对实际武器、动作节拍和交接方式，一次组合出正式战技。</summary>
    internal static CompiledSpellV4 Compile(SpellV4Design design)
    {
        if (!KnightTechniqueCatalog.TryGet(design.Basis, out var technique) ||
            !KnightTechniqueCatalog.GetByWeaponGroup(design.WeaponGroup).Contains(technique) ||
            technique.ActiveUse?.ConstructionFor(design.WeaponGroup) is not { Body: not null } source)
            throw new InvalidDataException("找不到这门变式所用的武器招式");

        SpellRecipe recipe = null;
        float cost = technique.VigorCost;
        ActiveAbilityTacticalProfile tactics = default;
        if (design.Follow is { } follow)
        {
            SpellEventKind results = Results(technique, source);
            var rule = design.AutoFollow
                ? SpellV4Catalog.CanReference(design) ? SpellV4Catalog.ResultFollow(follow, design.On) : null
                : SpellV4Catalog.ContactFollow(follow, design.On, design.DirectionalFollow);
            if ((results & design.On) != design.On || design.On == SpellEventKind.None ||
                (((int)design.On & ((int)design.On - 1)) != 0) || rule == null ||
                (design.DirectionalFollow || rule.RequireDirection) && !HasDirection(design.On))
                throw new InvalidDataException("战技结果无法交给这门后招");
            SpellV4Catalog.TryGet(follow, out var definition);
            recipe = ExternalSpellFollow.Build(results, rule, resource: SkillCastResources.Vigor.id,
                frequency: design.DamageFrequency);
            if (design.DamageFrequency == SpellDamageFrequency.Legacy)
                cost += SpellV4Catalog.RecipeFor(follow).UpfrontCost;
            tactics = definition.TacticalProfile;
        }

        if (design.Affixes.Contains(SpellMaterialEffects.ConductionId))
        {
            if (!CanConduct(technique, source)) throw new InvalidDataException("只有真实触地的战技才能沿水传导");
            recipe = ExternalSpellFollow.WithConduction(recipe);
            cost += Mathf.Ceil(technique.VigorCost * .15f);
        }

        if (design.Stages != null)
        {
            var available = Results(technique, source, out bool lifts);
            if (!lifts && design.Stages.Any(stage => stage.Condition is StageCondition.Lifted or StageCondition.Grounded))
                throw new InvalidDataException("该战技没有能挑飞目标的实伤动作");
            recipe ??= ExternalSpellFollow.FromResults(available, SkillCastResources.Vigor.id);
            recipe.ExternalResults = available;
            recipe.PaymentResource = SkillCastResources.Vigor.id;
            float estimate = 0f;
            recipe = SpellV4Catalog.CompileStages(design, recipe, ref estimate);
        }
        AbilityDefinition motion = source;
        if (design.Cadence is { } cadence)
        {
            if (cadence.Layout == SpellV4Layout.Tempo && cadence.Interval == 0 && cadence.Duration == 0 &&
                !cadence.Together && cadence.Extent >= 20 && cadence.Extent <= TempoLimit(source))
            {
                motion = Retime(source, cadence.Extent * .001f);
                cost += Mathf.Ceil(technique.VigorCost * .15f);
            }
            else if (cadence.Layout == SpellV4Layout.Fan && technique.ActiveUse.ReleasesInFan && ValidFan(cadence))
                cost += Mathf.Ceil(technique.VigorCost * .35f * Mathf.Max(0, cadence.Count - technique.AiAttackSegments));
            else
                throw new InvalidDataException("战技无法采用这个起手节拍");
        }
        return new CompiledSpellV4(design, null, recipe, new KnightSpellV4(technique, motion, cost, tactics));
    }

    internal static bool CanConduct(KnightTechniqueAsset technique, AbilityDefinition motion) =>
        (Results(technique, motion) & SpellEventKind.Ground) != 0;

    /// <summary>这些真实接触带有可供后招继续使用的朝向。</summary>
    internal static bool HasDirection(SpellEventKind result) =>
        result is SpellEventKind.Damage or SpellEventKind.Ground or SpellEventKind.Blocked or SpellEventKind.Arrived or
            SpellEventKind.Obstacle or SpellEventKind.StatusApplied or SpellEventKind.StatusCleared;

    /// <summary>只压缩准备段，后续接触、移动和收势一起前移，时长保持一致。</summary>
    private static AbilityDefinition Retime(AbilityDefinition source, float shorter)
    {
        var motion = AbilityDefinition.Copy(source);
        var body = motion.Body;
        float release = body.ReleaseAt ?? body.ActiveFrom;
        float Move(float time) => time >= release ? time - shorter : time * (release - shorter) / release;
        body.ReleaseAt = Move(release);
        body.ActiveFrom = Move(body.ActiveFrom);
        body.ActiveUntil = Move(body.ActiveUntil);
        foreach (var key in body.Keys) key.At = Move(key.At);
        if (body.Construction?.Footwork?.Keys is { } path)
            foreach (var key in path) key.At = Move(key.At);
        if (body.Stages is { } stages)
            foreach (var stage in stages)
            {
                stage.From = Move(stage.From);
                stage.Until = Move(stage.Until);
            }
        motion.Lifetime = Move(motion.Lifetime);
        AbilityCompiler.Compile(motion);
        return motion;
    }

    /// <summary>同一次前招的接触共用四代的接续额度，收招后才到的箭也沿用这份记录。</summary>
    internal static Action<SpellEvent, Vector2> ForCast(CompiledSpellV4 spell, Actor caster, ActiveAbilityTarget order,
        out string[] decorations, out Action finished, out Action<float> flight)
    {
        finished = null;
        flight = null;
        var recipe = spell?.Recipe;
        decorations = recipe?.PreparedTraits;
        if (recipe == null) return null;
        SpellEventKind triggers = spell.Design.On;
        if (spell.Design.Stages != null)
            foreach (var stage in spell.Design.Stages) triggers |= stage.On;
        if (spell.Design.Affixes.Contains(SpellMaterialEffects.ConductionId)) triggers |= SpellEventKind.Ground;
        var follow = new ExternalSpellFollow(spell.Id, caster, order, recipe, triggers,
            spell.Design.Basis, spell.Design.Follow);
        finished = follow.Finish;
        flight = follow.ExpectFlight;
        return follow.Submit;
    }
}
