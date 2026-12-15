using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SpellV4Catalog
{
    /// <summary>聚势由可放大实际柱脚的地面术领悟，也能在原来的词条上精进。</summary>
    internal const string GatherForce = "gather_force", DeepGatherForce = "gather_force_deep";

    internal const string OrbitRelease = "orbit_release", DeepOrbitRelease = "orbit_release_deep";
    internal const string FlankFlight = "flank_flight", DiveFlight = "dive_flight", ReturnSweep = "return_sweep";

    /// <summary>已保存的旧词条及通用的飞行轨迹。</summary>
    private static readonly Dictionary<string, SpellAffix> affixRules = new(StringComparer.Ordinal)
    {
        ["two_beats"] = new() { Count = 2, Spacing = 0f, Interval = .30f },
        ["three_beats"] = new() { Count = 3, Spacing = 0f, Interval = .48f },
        ["row_three"] = new() { Layout = SpellLayout.Line, Count = 3, Spacing = 3.4f, Interval = .23f },
        ["column_three"] = new() { Layout = SpellLayout.Column, Count = 3, Spacing = 1.6f, Interval = .20f },
        ["arc"] = new() { Trajectory = SpellTrajectories.ArcToAim(.54f, 2.6f), Duration = .60f },
        ["low_arc"] = new() { Trajectory = SpellTrajectories.ArcToAim(.39f, .80f), Duration = .42f },
        ["sky_fall"] = new() { Origin = SpellOrigins.AboveSlot(5.5f), Trajectory = SpellTrajectories.ToAim(.72f), Duration = .78f },
        [OrbitRelease] = new() { Opening = SpellOpening.Orbit },
        [DeepOrbitRelease] = new() { Opening = SpellOpening.DeepOrbit },
        [FlankFlight] = new() { FlightRoute = SpellFlightRoute.Flank },
        [DiveFlight] = new() { FlightRoute = SpellFlightRoute.Dive },
        [ReturnSweep] = new() { FlightRoute = SpellFlightRoute.Return },
        [GatherForce] = new() { SizeMultiplier = new Vector3(2.8f, 2.8f, 3.1f) },
        [DeepGatherForce] = new() { SizeMultiplier = new Vector3(4.2f, 4.2f, 4.6f) },
        ["wave_line"] = new() { Trajectory = SpellTrajectories.ToAim(.48f), Duration = .54f },
        [SpellProjectileOptions.Guard] = new() { GuardsOpening = true },
        [SpellProjectileOptions.Pierce] = new() { Penetrations = 2 },
        [SpellMaterialEffects.ConductionId] = new() { AddEffects = [SpellMaterialEffects.Conduct] },
    };

    /// <summary>能向地面后招交接真实位置的效果，顺序用于稳定选取。</summary>
    private static readonly SpellEventKind[] followResults =
        [SpellEventKind.Damage, SpellEventKind.Intercepted, SpellEventKind.Arrived, SpellEventKind.Ground, SpellEventKind.Healed];

    /// <summary>已确认的接触或生效结果可用于领悟。生命周期和探测时点由配方自己使用。</summary>
    internal const SpellEventKind ConfirmedResults = SpellEventKind.Damage | SpellEventKind.Intercepted |
        SpellEventKind.Arrived | SpellEventKind.Ground | SpellEventKind.Healed | SpellEventKind.Blocked |
        SpellEventKind.Obstacle | SpellEventKind.Pulled | SpellEventKind.Braked | SpellEventKind.Reflected |
        SpellEventKind.Split | SpellEventKind.StatusApplied | SpellEventKind.StatusCleared | SpellEventKind.WaterReached |
        SpellEventKind.Repaired | SpellEventKind.TileChanged | SpellEventKind.TileBatch | SpellEventKind.Extinguished |
        SpellEventKind.Ignited | SpellEventKind.ResourceRestored | SpellEventKind.ResourceDrained | SpellEventKind.Grown;

    /// <summary>在已登记术式中按实际配方读取能提供的接续结果。</summary>
    internal static IEnumerable<SpellEventKind> ResultsOf(string id) =>
        RecipeFor(id) is { } recipe ? IndividualResults(RecipeComposer.AvailableEvents(recipe)) : [];

    /// <summary>每条接续词条只订阅一个明确的结果。</summary>
    internal static IEnumerable<SpellEventKind> IndividualResults(SpellEventKind mask)
    {
        uint available = unchecked((uint)(mask & ConfirmedResults));
        while (available != 0)
        {
            uint next = available & unchecked(0u - available);
            yield return (SpellEventKind)next;
            available ^= next;
        }
    }

    /// <summary>用后招自身的目标和形体选择入口，供领悟和实战共用。</summary>
    internal static SpellV4Follow ResultFollow(string id, SpellEventKind on)
    {
        uint flag = unchecked((uint)on);
        if ((on & ConfirmedResults) == 0 || (flag & (flag - 1)) != 0 ||
            !TryGet(id, out var definition) ||
            RecipeFor(id) is not { } recipe) return null;
        bool person = on is SpellEventKind.Damage or SpellEventKind.Healed or SpellEventKind.Arrived or
            SpellEventKind.Pulled or SpellEventKind.Braked or SpellEventKind.StatusApplied or SpellEventKind.StatusCleared or
            SpellEventKind.ResourceRestored or SpellEventKind.ResourceDrained or SpellEventKind.Blocked;
        if (recipe.Arrangement?.GroundPattern == SpellGroundPattern.HitSites && !person) return null;
        if (definition.TargetMode == ActiveAbilityTargetMode.Object || definition.PrepareTarget != null || definition.PrepareWithAim)
        {
            if (!person && on != SpellEventKind.Repaired) return null;
            if ((on is SpellEventKind.Healed or SpellEventKind.ResourceRestored) &&
                definition.Role is BasicSpellRole.Attack or BasicSpellRole.Control) return null;
            if (on == SpellEventKind.Damage && definition.Role == BasicSpellRole.Support) return null;
            return new SpellV4Follow { Spell = id, On = on, Origin = FollowPoint.Caster, Aim = FollowPoint.Target,
                Direction = FollowDirection.ToAim, Target = FollowTarget.ResultObject, CheckAim = true };
        }
        if (recipe.Shape is IWorldSpellResolvedAim)
            return new SpellV4Follow { Spell = id, On = on, Origin = FollowPoint.Result, Aim = FollowPoint.Result,
                CheckAim = true };
        if (recipe.Shape is IWorldSpellBody and not IWorldSpellContactFollow)
        {
            if (recipe.Shape is not IWorldSpellRoute || on is not (SpellEventKind.Arrived or SpellEventKind.Ground or
                SpellEventKind.Damage or SpellEventKind.Pulled or SpellEventKind.Blocked)) return null;
            return new SpellV4Follow { Spell = id, On = on, Origin = FollowPoint.Caster, Aim = FollowPoint.Forward,
                Direction = FollowDirection.Result, Distance = definition.Range, CheckAim = true, RequireDirection = true };
        }
        if (definition.TargetMode == ActiveAbilityTargetMode.Self && recipe.Shape is not IWorldSpellContactFollow)
        {
            if (recipe.Shape is IWorldSpellLaunch or IWorldSpellMotion && recipe.Shape is not IWorldSpellSelfFollow)
                return null;
            return new SpellV4Follow { Spell = id, On = on, Origin = FollowPoint.Caster, Aim = FollowPoint.Caster,
                Target = FollowTarget.Caster, CheckAim = true };
        }
        if (recipe.Source != null || recipe.Shape is IWorldSpellGroundBurst || SupportsGroundFollow(definition, recipe))
            return SpellV4Follow.AtGround(id, on);
        if (recipe.Shape is IWorldSpellDirectionalFollow && !recipe.SingleActivation)
            return new SpellV4Follow { Spell = id, On = on, Origin = FollowPoint.Result, Aim = FollowPoint.Forward,
                Direction = FollowDirection.Result, Distance = definition.Range, RequireDirection = true };
        var directed = ContactFollow(id, on, directional: true);
        if (directed != null) directed.RequireDirection = true;
        return directed;
    }

    /// <summary>沿已登记引用检查深度和循环，实例运行时仍受共用总额度约束。</summary>
    internal static bool CanReference(SpellV4Design design)
    {
        var path = new HashSet<string>(StringComparer.Ordinal) { design.Identity() };
        int remaining = 128;
        return Visit(design, 0);

        bool Visit(SpellV4Design node, int depth)
        {
            if (node.Follow != null && !Child(node.Follow, depth)) return false;
            if (node.Stages != null)
                foreach (var stage in node.Stages)
                    if (!Child(stage.Spell, depth)) return false;
            return true;
        }

        bool Child(string id, int depth)
        {
            if (--remaining < 0 || depth >= 8 || !path.Add(id)) return false;
            bool valid = IsBasis(id) || SpellV4Creations.Find(id) is { Knight: null } entry && Visit(entry.Design, depth + 1);
            path.Remove(id);
            return valid;
        }
    }

    internal static bool IsBasis(string id) => id != null && bases.ContainsKey(id);

    /// <summary>按实际运动与柱脚大小提供可用词条。</summary>
    internal static string[] AffixOptions(string basis)
    {
        if (!bases.TryGetValue(basis, out var entry)) return [];
        var recipe = entry.Recipe;
        var result = new List<string>();
        SpellDelivery delivery = DeliveryFor(entry.Definition, recipe);
        foreach (var source in sources)
            if (Supports(source.Value, delivery, recipe.Material))
            {
                result.AddRange([source.Key, ExpandedSource(source.Key)]);
                if (HasThird(source.Value)) result.Add(source.Key + "_master");
            }
        if (GroupFor(entry.Definition, recipe) is GroupMode.NativeFlight or GroupMode.RoutedFlight)
            result.Add(SpellProjectileOptions.Guard);
        if (recipe.Count != 1 || recipe.SingleActivation || entry.Definition.PayOnEffect || !AllowsSlots(entry.Definition))
            return result.ToArray();
        if (recipe.Shape is IWorldSpellGroundBurst) result.AddRange([GatherForce, DeepGatherForce]);
        if (recipe.Shape is IWorldSpellReturningProjectile) result.Add(ReturnSweep);
        if (recipe.Shape is IWorldSpellOpeningProjectile) result.AddRange([OrbitRelease, DeepOrbitRelease]);
        bool standardFlight = Launches(recipe) && recipe.DurationByStep == null &&
            recipe.Shape is not (IWorldSpellContacts or IWorldSpellLaunch);
        if (standardFlight)
        {
            if (!result.Contains(OrbitRelease)) result.AddRange([OrbitRelease, DeepOrbitRelease]);
            result.AddRange(["arc", "low_arc", "sky_fall", FlankFlight, DiveFlight]);
            if (!result.Contains(SpellProjectileOptions.Guard)) result.Add(SpellProjectileOptions.Guard);
        }
        if (SpellProjectileOptions.CanPierce(recipe)) result.Add(SpellProjectileOptions.Pierce);
        if ((RecipeComposer.AvailableEvents(recipe) & SpellEventKind.Ground) != 0)
            result.Add(SpellMaterialEffects.ConductionId);
        return result.ToArray();
    }

    /// <summary>候发和离手分开判断。运动由法体接管时，保留追踪、弹跳和折返。</summary>
    internal enum GroupMode { None, Ground, NativeFlight, RoutedFlight }

    /// <summary>法体可以自行改向，无需因此占用施术者的身体。</summary>
    internal static GroupMode GroupFor(BasicSpellDefinition definition, SpellRecipe recipe)
    {
        if (!AllowsSlots(definition) || recipe.SingleActivation || definition.PayOnEffect || recipe.NeedsMotion ||
            recipe.Shape is IWorldSpellBody || (recipe.Arrangement?.VolleySize ?? recipe.Count) > SpellSwarm.MaxParts / 2) return GroupMode.None;
        if (recipe.Shape is IWorldSpellReturningProjectile) return GroupMode.NativeFlight;
        var delivery = recipe.Source?.Delivery ?? DeliveryFor(definition, recipe);
        if (delivery is SpellDelivery.Drop or SpellDelivery.Overhead or SpellDelivery.Site) return GroupMode.Ground;
        if (delivery is not (SpellDelivery.Flight or SpellDelivery.Directed)) return GroupMode.None;
        return recipe.Shape is IWorldSpellMotion || recipe.DurationByStep != null
            ? GroupMode.NativeFlight : GroupMode.RoutedFlight;
    }

    /// <summary>投射物只占用自己的运动，人物、坐骑和牵引控制仍需独占。</summary>
    internal static bool OwnsMotion(BasicSpellDefinition definition, SpellRecipe recipe) =>
        recipe.NeedsMotion || recipe.Shape is IWorldSpellMotion && GroupFor(definition, recipe) == GroupMode.None;

    /// <summary>共用阵位使用实际离手位置，原术接管的运动和按路程计时的轨迹继续生效。</summary>
    private static void FormProjectiles(BasicSpellDefinition definition, SpellRecipe basis, SpellRecipe recipe)
    {
        if (recipe.Source == null) recipe.Origin = SpellOrigins.AboveSource(1.12f);
        var contact = recipe.Contact;
        const SpellEventKind barriers = SpellEventKind.Obstacle | SpellEventKind.Blocked;
        recipe.Contact = new ContactRule(contact.Query | barriers, contact.Stop | barriers,
            contact.Barrier, contact.RepeatContacts, contact.Force);
        if (recipe.FlightRoute != SpellFlightRoute.Native || recipe.Trajectory != basis.Trajectory) return;
        if (basis.ElevatedTrajectory != null) recipe.Trajectory = basis.ElevatedTrajectory;
        else if (GroupFor(definition, basis) == GroupMode.RoutedFlight &&
                 DeliveryFor(definition, basis) == SpellDelivery.Directed)
            recipe.Trajectory = SpellTrajectories.ToAim(recipe.Duration);
    }

    internal static bool IsOpening(string id) => id is OrbitRelease or DeepOrbitRelease || IsSource(id);
    internal static bool IsFlight(string id) => id is "arc" or "low_arc" or "sky_fall" or FlankFlight or DiveFlight or ReturnSweep;

    /// <summary>出手和弹道各占一项。空降出手有自己的起点。</summary>
    internal static bool CanAddFlightAffix(IEnumerable<string> known, string next) => known.All(id =>
        !(IsOpening(id) && (IsOpening(next) || next == "sky_fall") ||
          IsOpening(next) && id == "sky_fall" || IsFlight(id) && IsFlight(next)));

    /// <summary>一个主位才能聚势，已有缩短起手的词条仍可并用。</summary>
    internal static bool CanGather(SpellV4Design design) => design?.Swarm == null && design?.Arrangement == null &&
        (design?.Cadence == null || design.Cadence.Value.Layout == SpellV4Layout.Tempo);

    /// <summary>以基础术实际产生的结果作为接续候选。</summary>
    internal static IEnumerable<SpellEventKind> FollowResults(string basis)
    {
        if (!bases.TryGetValue(basis, out var main)) yield break;
        SpellEventKind emitted = RecipeComposer.AvailableEvents(main.Recipe);
        foreach (SpellEventKind result in followResults)
            if ((emitted & result) != 0) yield return result;
    }

    /// <summary>后招须能脱离人物独立执行。</summary>
    internal static bool IsGroundFollow(string basis) =>
        basis != null && bases.TryGetValue(basis, out var entry) && SupportsGroundFollow(entry.Definition, entry.Recipe);

    /// <summary>地面交接沿用修士的规则，能从触点独立飞行的术也可按真实方向接出。</summary>
    internal static SpellV4Follow ContactFollow(string basis, SpellEventKind on, bool directional)
    {
        if (!TryGet(basis, out var definition) || definition.PayOnEffect) return null;
        var recipe = RecipeFor(basis);
        if (!directional)
            return SupportsGroundFollow(definition, recipe) ? SpellV4Follow.AtGround(basis, on) : null;
        if (GroupFor(definition, recipe) is GroupMode.NativeFlight or GroupMode.RoutedFlight)
            return new SpellV4Follow { Spell = basis, On = on, Origin = FollowPoint.Result, Aim = FollowPoint.Forward,
                Direction = FollowDirection.Result, Distance = definition.Range };
        if (!AllowsSlots(definition) || recipe.Count != 1 &&
            recipe.Arrangement?.Mode is not (SpellArrangementMode.Spread or SpellArrangementMode.Ring) ||
            recipe.SingleActivation || recipe.Shape is IWorldSpellLaunch or IWorldSpellContacts or IWorldSpellBody or IWorldSpellMotion)
            return null;
        bool travels = Launches(recipe);
        bool groundedFan = recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still &&
            recipe.Origin == (OriginRule)SpellOrigins.AtSource &&
            (RecipeComposer.AvailableEvents(recipe) & SpellEventKind.Actor) != 0;
        if (!travels && !groundedFan) return null;
        return new SpellV4Follow
        {
            Spell = basis, On = on, Origin = groundedFan ? FollowPoint.Ground : FollowPoint.Result, Aim = FollowPoint.Forward,
            Direction = FollowDirection.Result, Distance = definition.Range,
        };
    }

    /// <summary>常规后招由落点和运动方式判定。专有形体可以声明自己也能在触点独立运作。</summary>
    /// <param name="definition">后招的目标和支付规则。</param>
    /// <param name="recipe">后招实际使用的形体和运动资料。</param>
    /// <param name="savedFirstRules">是否按第一版约定读取已保存的接续。</param>
    private static bool SupportsGroundFollow(BasicSpellDefinition definition, SpellRecipe recipe, bool savedFirstRules = false)
    {
        if (definition.TargetMode == ActiveAbilityTargetMode.Object) return false;
        if (recipe.Shape is IWorldSpellContactFollow) return true;
        if (savedFirstRules)
            return definition.TargetMode is ActiveAbilityTargetMode.Point or ActiveAbilityTargetMode.ObjectOrPoint;
        return AllowsSlots(definition) && !recipe.SingleActivation &&
            recipe.Shape is not (IWorldSpellBody or IWorldSpellLaunch or IWorldSpellMotion) &&
            recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still && UsesSlot(recipe);
    }

    /// <summary>验证选定部件并一次性组成正式施放资料，临时草稿无需登记。</summary>
    internal static CompiledSpellV4 CompileDesign(SpellV4Design design)
    {
        design.Validate();
        if (design.IsKnight) return KnightCombat.KnightSpellV4.Compile(design);
        if (!bases.TryGetValue(design.Basis, out var main))
            throw new InvalidDataException("主术尚未开放自行变式");

        bool gathered = design.Affixes.Contains(GatherForce), deepGathered = design.Affixes.Contains(DeepGatherForce);
        if ((gathered || deepGathered) && (!CanGather(design) || gathered && deepGathered ||
            main.Recipe.Shape is not IWorldSpellGroundBurst))
            throw new InvalidDataException("聚势需要可独立放大的地面主位");
        if (design.Affixes.Any(IsOpening) && design.Affixes.Contains("sky_fall") ||
            design.Affixes.Count(IsOpening) > 1 || design.Affixes.Count(IsFlight) > 1)
            throw new InvalidDataException("每次出手只选一种起手和一种飞行弹道");
        if (design.Cadence is { Layout: SpellV4Layout.Ring } &&
            design.Affixes.Any(ConflictsWithRing))
            throw new InvalidDataException("环阵从已经成形的阵位离手");
        string source = design.Affixes.FirstOrDefault(IsSource);
        if (source != null && (design.Cadence?.Layout is SpellV4Layout.Ring or SpellV4Layout.Route ||
                       design.Arrangement?.Mode is SpellArrangementMode.Ring or SpellArrangementMode.Route))
            throw new InvalidDataException("施法源需要独立的出口和阵位");
        var affixes = new List<SpellAffix>(4);
        string[] options = design.Rules == 1 || design.Affixes.Length == 0 ? null : AffixOptions(design.Basis);
        foreach (string affixId in design.Affixes)
        {
            if (IsSource(affixId)) continue;
            if (!affixRules.TryGetValue(affixId, out var affix) || options != null && !options.Contains(affixId))
                throw new InvalidDataException("主术不支持词条「" + affixId + "」");
            affixes.Add(affix);
        }

        SpellRecipe recipe = RecipeComposer.Compose(main.Recipe, affixes.ToArray());
        if (design.Arrangement != null) recipe = ApplySavedArrangement(design.Basis, recipe, design.Arrangement);
        if (design.Cadence is { } cadence) recipe = ApplyCadence(design.Basis, recipe, cadence);
        if (source != null) ApplySource(source, main.Definition, main.Recipe, recipe);
        if (design.Swarm is { } swarm)
        {
            var mode = GroupFor(main.Definition, main.Recipe);
            if (mode == GroupMode.None || recipe.Arrangement != null || recipe.Opening.Seconds > 0 ||
                gathered || deepGathered || design.Affixes.Contains("sky_fall"))
                throw new InvalidDataException("本术不能在现有起势上再次布阵");
            if (swarm.Path.Length > 0)
            {
                if (mode != GroupMode.RoutedFlight || design.Affixes.Any(IsFlight))
                    throw new InvalidDataException("当前法体已有自己的运动或指定路径");
                recipe.Duration = Mathf.Max(recipe.Duration, .38f * swarm.Path.Length);
            }
            if (swarm.Returns is < 0 or > 3 || (uint)swarm.Bond > (uint)SwarmBond.Enclose ||
                swarm.Guided && (!CanGuide(design.Basis) || recipe.Source != null ||
                    design.Affixes.Any(IsFlight) || swarm.Path.Contains(SpellFlightRoute.Return)))
                throw new InvalidDataException("回阵需要可自行改道、从本人离手的独立法体");
            recipe.Arrangement = swarm.Arrange(mode == GroupMode.Ground);
            recipe.Arrangement.ExpandVolleys(main.Recipe);
            recipe.Count = recipe.Arrangement.Slots.Length;
            recipe.Swarm = swarm.Copy();
            recipe.Swarm.PrepareSlots(recipe.Count, recipe.Count >= 64);
            if (main.Definition.Role is not (BasicSpellRole.Attack or BasicSpellRole.Control))
                recipe.Swarm.Distribute = false;
            recipe.Windup = Mathf.Max(recipe.Windup, .15f + swarm.Shift * .001f);
            if (mode != GroupMode.Ground) FormProjectiles(main.Definition, main.Recipe, recipe);
        }
        int intrinsicRules = recipe.Effects.Count;
        SpellRecipe followRecipe = null;
        float followCost = 0f;
        if (design.Follow != null)
        {
            var actualResults = RecipeComposer.AvailableEvents(recipe);
            var rule = design.AutoFollow && (actualResults & design.On) == design.On && CanReference(design)
                ? ResultFollow(design.Follow, design.On) : null;
            if (!design.AutoFollow && design.Follow != design.Basis && bases.TryGetValue(design.Follow, out var legacy) &&
                SupportsGroundFollow(legacy.Definition, legacy.Recipe, design.Rules == 1) &&
                FollowResults(design.Basis).Contains(design.On))
                rule = SpellV4Follow.AtGround(design.Follow, design.On);
            if (rule == null || !TryGet(design.Follow, out var follow))
                throw new InvalidDataException("前一招的实际结果无法交给这门后招");
            bool onFinalArrival = (design.Cadence?.Mode ?? design.Arrangement?.Mode) == SpellArrangementMode.Route &&
                design.On == SpellEventKind.Arrived;
            followRecipe = RecipeFor(design.Follow);
            if (design.Imprint != ImprintTiming.Default)
            {
                if (followRecipe.Source?.Kind != SpellSourceKind.Imprint)
                    throw new InvalidDataException("这门后招没有寄印出口");
                followRecipe = followRecipe.Copy();
                followRecipe.Source = followRecipe.Source.WithTiming(design.Imprint);
            }
            recipe = RecipeComposer.Compose(recipe, rule.Build(followRecipe, follow,
                oncePerCast: true, finalRoutePart: onFinalArrival,
                payOnSchedule: main.Definition.PayOnEffect || design.DamageFrequency != SpellDamageFrequency.Legacy,
                frequency: design.DamageFrequency));
            followCost = follow.Cost;
        }

        if (recipe.Penetrations > 0)
        {
            var contact = recipe.Contact;
            const SpellEventKind barriers = SpellEventKind.Obstacle | SpellEventKind.Blocked;
            recipe.Contact = new ContactRule(contact.Query | barriers, contact.Stop | barriers,
                contact.Barrier, contact.RepeatContacts, contact.Force);
        }
        if (recipe.GuardsOpening && !recipe.FormsRing)
            throw new InvalidDataException("待发拦截需要实际成形的环阵");
        if (recipe.Shape is IWorldSpellBody body && !body.CanSchedule(recipe))
            throw new InvalidDataException("人物只能沿可通行的实际路线施法");
        float spread = recipe.Arrangement?.Mode == SpellArrangementMode.Pulse ? 0f :
            Mathf.Max(0, recipe.Count - main.Recipe.Count) * .65f / (recipe.Arrangement?.VolleySize ?? 1);
        int components = design.Affixes.Length + (design.Arrangement != null || design.Cadence.HasValue ? 1 : 0);
        float concentration = deepGathered ? 1.25f : gathered ? .65f : 0f;
        if (IsExpanded(source)) concentration += recipe.Source.Adaptive ? .30f : .15f;
        float ownCost = Mathf.Ceil(main.Definition.Cost * (1f + spread + .15f * components + concentration));
        if (recipe.Swarm is { Guided: true } flight)
        {
            float leg = Mathf.Max(.58f, recipe.Duration);
            recipe.Duration = leg * (flight.Returns + 1) + SpellSortie.ReformSeconds * flight.Returns;
        }
        if (recipe.Swarm is { Returns: > 0 } guided)
            ownCost = Mathf.Ceil(ownCost * (1f + .35f * guided.Returns));
        float cost = ownCost + followCost;
        recipe.HasEffectPayment |= followRecipe?.HasEffectPayment == true;
        recipe.EffectCost = main.Definition.PayOnEffect ? ownCost : 0f;
        recipe.UpfrontCost = main.Definition.PayOnEffect ? 0f : ownCost +
            (design.DamageFrequency == SpellDamageFrequency.Legacy ? followRecipe?.UpfrontCost ?? 0f : 0f);
        if (design.Stages != null) recipe = CompileStages(design, recipe, ref cost);
        if (design.Companions != null) CompileCompanions(design, recipe, intrinsicRules, ownCost, ref cost);
        string id = design.Identity();
        var definition = WithRecipe(id, main.Definition, recipe, main.Definition.Label, cost: cost,
            basisId: design.Basis, follow: design.Follow);
        return new CompiledSpellV4(design, definition, recipe);
    }

    /// <summary>同阵成员都要能独立离手，按同一套词条重新校验，整阵只交一次后招费用。</summary>
    private static void CompileCompanions(SpellV4Design design, SpellRecipe root, int intrinsicRules,
        float ownCost, ref float cost)
    {
        if (root.Count <= design.Companions.Length || !CanJoin(design.Basis) || root.Source != null)
            throw new InvalidDataException("混编需要足够的独立飞行阵位和同一个起点");
        var rules = root.Effects.Skip(intrinsicRules).ToArray();
        var members = new SpellRecipe[design.Companions.Length];
        float premium = 0f;
        for (int i = 0; i < members.Length; i++)
        {
            string basis = design.Companions[i];
            if (!CanJoin(basis)) throw new InvalidDataException("成员无法独立离阵");
            var draft = new SpellV4Design { Rules = 3, Basis = basis, Affixes = design.Affixes, Swarm = design.Swarm };
            var member = CompileDesign(draft).Recipe;
            var available = RecipeComposer.AvailableEvents(member);
            if (rules.Any(rule => (available & rule.Events) != rule.Events))
                throw new InvalidDataException("编队成员无法交出所需的真实结果");
            // 用同一条规则对象共享整阵限次、实伤分级和收束。原术的接触与伤害仍归各自所有。
            member.Effects = member.Effects.Concat(rules).ToArray();
            member.PreparedTraits = RecipeComposer.VisualTraits(member);
            member.Swarm = root.Swarm;
            member.FollowPermission = basis;
            member.Arrangement = root.Arrangement;
            root.Range = Mathf.Min(root.Range, member.Range);
            if (root.Swarm.Guided) root.Duration = Mathf.Max(root.Duration, member.Duration);
            root.Windup = Mathf.Max(root.Windup, member.Windup);
            int slots = 1 + (root.Count - i - 2) / (members.Length + 1);
            premium += (member.UpfrontCost - ownCost) * slots / root.Count;
            members[i] = member;
        }
        premium = Mathf.Ceil(premium);
        cost += premium;
        root.UpfrontCost += premium;
        foreach (var member in members)
        {
            if (root.Swarm.Guided) member.Duration = root.Duration;
            member.Windup = root.Windup;
            member.Range = root.Range;
        }
        root.Companions = members;
    }

    /// <summary>持续调遣占用原轨迹，带自身追踪、地面延时或定期作用的成员仍用原运动。</summary>
    internal static bool CanGuide(string id) => CanJoin(id) && bases[id].Recipe is { AfterTravel: 0f, PulseInterval: 0f } recipe &&
        GroupFor(bases[id].Definition, recipe) == GroupMode.RoutedFlight;

    /// <summary>按投送、受理、数量和用途决定是否可与其他法体共用阵位。</summary>
    internal static bool CanJoin(string id) => bases.TryGetValue(id, out var entry) && entry.Recipe.Count == 1 &&
        entry.Definition.Role is BasicSpellRole.Attack or BasicSpellRole.Control &&
        entry.Definition.Ready == null &&
        entry.Definition.AimRule == null && GroupFor(entry.Definition, entry.Recipe) is GroupMode.RoutedFlight or GroupMode.NativeFlight;
}
