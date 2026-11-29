using System;
using System.Linq;
using Cultiway.Content.Combat.BasicSpells;

namespace Cultiway.Content.Combat.Affixes;

/// <summary>选用结果所在的位置、反向发出，或取实际触点旁的干地。</summary>
public enum SpellTriggerOrigin { AtResult, Reverse, DryBank, NearGround }

/// <summary>一条接续规则按哪种单位取第一次结果。</summary>
public enum SpellTriggerGroup { Cast, Slot, Side, Target, Cell }

/// <summary>在一次施放的真实结果出现之后，从结果位置发出另一份配方。</summary>
public sealed class SpellTrigger
{
    /// <summary>结果类型、后续配方编号、发端、去重办法和触发次数。</summary>
    public SpellResultKind Result;
    public string Recipe;
    public SpellTriggerOrigin Origin;
    public SpellTriggerGroup Group;
    public int Limit = 1;

    /// <summary>只取来源配方中已标明的主阵位。</summary>
    public bool PrimaryOnly;

    /// <summary>炎柱的各个柱脚等到来源前沿实际抵达后才起手。</summary>
    public bool FollowFront;

    /// <summary>同一招里的多份来源共用这条规则已接续过的目标。</summary>
    public bool ShareTargets;

    /// <summary>在确认后续可以起手时才支付这一组的费用。</summary>
    public bool PayOnStart;

    /// <summary>最小实际结果量、后续锚点相对发端的距离，以及出手延迟。</summary>
    public float Minimum, Advance, Delay = .2f;

    /// <summary>冻结登记的规则。</summary>
    internal SpellTrigger Copy() => (SpellTrigger)MemberwiseClone();

    /// <summary>首轮接续允许两层，并控制一招内实际能发出的份数。</summary>
    internal const int MaxDepth = 2, MaxReleases = 8;

    /// <summary>按目前基础术实际交付的结果、配方深度和发端方式核对规则。</summary>
    internal static string Validate(SpellPattern source)
    {
        if (source.Triggers is not { Length: > 0 }) return null;
        if (source.Triggers.Length > 4)
            return "每套配方最多可登记四条接续规则。";

        foreach (var rule in source.Triggers)
        {
            if (rule == null || string.IsNullOrWhiteSpace(rule.Recipe) || rule.Limit is < 1 or > MaxReleases ||
                !(rule.Minimum is >= 0f and <= 200f && rule.Advance is >= 0f and <= 40f && rule.Delay is >= 0f and <= 3f) ||
                !Enum.IsDefined(typeof(SpellTriggerOrigin), rule.Origin) ||
                !Enum.IsDefined(typeof(SpellTriggerGroup), rule.Group))
                return "接续的后续配方、次数、距离或延迟超出范围。";
            if (rule.Recipe == source.Id) return "接续不能循环引用自己。";
            if (!SpellPatternCatalog.TryGetRecipe(rule.Recipe, out var next))
                return "请先登记后续配方「" + rule.Recipe + "」。";
            if (next.Delivery != SpellPatternDelivery.District || Depth(next) >= MaxDepth)
                return "后续需要能从实际位置发出的城区术，且最多接两层。";
            if (next.Front == SpellPatternFront.Radial && next.Origin == SpellPatternOrigin.Caster && rule.Advance != 0f)
                return "脚下起环的后续以触发位置为圆心，沿向距离应为零。";
            if (!Provides(source, rule.Result) ||
                rule.Origin == SpellTriggerOrigin.DryBank && rule.Result != SpellResultKind.WaterReached)
                return "基础术还不能提供该接续需要的战斗结果。";
            if (rule.FollowFront && (source.Front == SpellPatternFront.None ||
                rule.Result != SpellResultKind.Damage || next.Spell != FirePillarCast.AbilityId))
                return "跟着前沿拔柱需要由实际扫过地面的法术击中目标。";
            if (rule.ShareTargets && rule.Group != SpellTriggerGroup.Target)
                return "共用目标需要按目标去重。";
            if (rule.PrimaryOnly && source.Primary is not { Length: > 0 })
                return "仅由主阵位接续时，来源配方至少需要一个主阵位。";
            if (rule.Group == SpellTriggerGroup.Side &&
                (source.Spell != CopperHookCast.AbilityId || source.Origin != SpellPatternOrigin.Flanks) ||
                rule.Group == SpellTriggerGroup.Target && rule.Result is not
                    (SpellResultKind.Damage or SpellResultKind.PullFinished or SpellResultKind.Healed or
                        SpellResultKind.StatusCleared or SpellResultKind.SpiritDrained or SpellResultKind.Frozen))
                return "当前战斗结果缺少按侧锚或人物去重所需的信息。";
        }

        return ReleaseCount(source) > MaxReleases ? "一次施法最多发出八组后续。" : null;
    }

    private static bool Provides(SpellPattern source, SpellResultKind result)
    {
        if (source.Spell == SpellPatternCatalog.WindStep && result == SpellResultKind.Damage)
            return source.Followup == SpellPatternFollowup.WindTrace;
        if (SpellPatternCatalog.GetCarrier(source.Spell).Pattern is { } pattern)
            return pattern.Results.Contains(result);
        if (source.Delivery != SpellPatternDelivery.District) return false;
        return result switch
        {
            SpellResultKind.Damage => source.Front != SpellPatternFront.None ||
                source.Spell is DistrictSpellCast.Fireball or DistrictSpellCast.Lightning or FirePillarCast.AbilityId,
            SpellResultKind.GroundContact => source.Spell is DistrictSpellCast.Fireball or DistrictSpellCast.Lightning,
            SpellResultKind.PullFinished => source.Spell == CopperHookCast.AbilityId,
            SpellResultKind.WaterReached => source.Spell == DistrictSpellCast.Lightning && source.Conduct,
            _ => false
        };
    }

    private static int Depth(SpellPattern recipe) => recipe.Triggers is { Length: > 0 }
        ? 1 + recipe.Triggers.Max(rule => Depth(SpellPatternCatalog.GetRecipe(rule.Recipe))) : 0;

    private static int ReleaseCount(SpellPattern recipe) => recipe.Triggers?.Sum(rule =>
        rule.Limit * (1 + ReleaseCount(SpellPatternCatalog.GetRecipe(rule.Recipe)))) ?? 0;
}
