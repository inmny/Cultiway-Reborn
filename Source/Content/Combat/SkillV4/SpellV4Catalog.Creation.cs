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
    /// <summary>聚势沿用原有的两个词条编号，作用部分由法体决定。</summary>
    internal const string GatherForce = "gather_force", DeepGatherForce = "gather_force_deep";

    /// <summary>成长方式按当前法体和能交付的结果提供。</summary>
    internal const string Growth = "scale_growth", Intake = "scale_intake", Storage = "scale_store", Division = "scale_divide";

    internal const string OrbitRelease = "orbit_release", DeepOrbitRelease = "orbit_release_deep";
    internal const string FlankFlight = "flank_flight", DiveFlight = "dive_flight", ReturnSweep = "return_sweep";

    /// <summary>缩短起手换取先机，或延长准备以增力。两种呼吸不能同拍使用。</summary>
    internal const string Quick = "swift_hand", Wind = "full_breath";

    /// <summary>只调整手上快慢或蓄力，不改成员、阵形、投送与后招。</summary>
    internal static bool IsExertion(string word) => word is Quick or Wind or GatherForce or DeepGatherForce;

    /// <summary>只改法体自身的尺度和蓄力，或让离阵的母锋分出子锋。起手站位不受影响。</summary>
    internal static bool IsBodyChange(string word) => affixRules.TryGetValue(word, out var rule) && rule.Changes != ScaleChange.None;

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
        [Growth] = new() { Changes = ScaleChange.Grow },
        [Intake] = new() { Changes = ScaleChange.Absorb },
        [Storage] = new() { Changes = ScaleChange.Store },
        [Division] = new() { Changes = ScaleChange.Divide },
        [Quick] = new(),
        [Wind] = new(),
        [GatherForce] = new(),
        [DeepGatherForce] = new(),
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
            RecipeFor(id) is not { } recipe || ArtRoot.For(recipe)?.Voluntary == true) return null;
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
        // 贴身后招沿用本人的手、脚与武器，不能在被打中的人脚下凭空再生一个施术者。
        // 格挡报告来袭者，实伤报告受击者。只以该场中仍有效的同一人为目标。
        if(recipe.Shape is BeatShape { Attached:true } && !recipe.SingleActivation)
        {
            if(on is SpellEventKind.Damage or SpellEventKind.Blocked or SpellEventKind.Pulled or SpellEventKind.Braked)
                return new SpellV4Follow { Spell=id,On=on,Origin=FollowPoint.Caster,Aim=FollowPoint.Target,
                    Direction=FollowDirection.ToAim,Target=FollowTarget.ResultObject,CheckAim=true };
            if(on is SpellEventKind.Arrived or SpellEventKind.Ground or SpellEventKind.Obstacle)
                return new SpellV4Follow { Spell=id,On=on,Origin=FollowPoint.Caster,Aim=FollowPoint.Forward,
                    Direction=FollowDirection.Result,Distance=definition.Range,RequireDirection=true,CheckAim=true };
        }
        // 状态回执记录受术者，未必带有飞行方向。追击只认这名仍可瞄准的受术者。
        if ((recipe.Shape is IWorldSpellDirectionalFollow or BeatShape { Attached:true }) && !recipe.SingleActivation &&
            on is SpellEventKind.StatusApplied or SpellEventKind.StatusCleared)
            return new SpellV4Follow { Spell = id, On = on, Origin = FollowPoint.Caster, Aim = FollowPoint.Target,
                Direction = FollowDirection.ToAim, Target = FollowTarget.ResultObject, CheckAim = true };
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

    /// <summary>按实际运动、受力和作用形态提供可用词条。</summary>
    internal static string[] AffixOptions(string basis)
    {
        if (bound.TryGetValue(basis, out var owned)) return owned.Options.ToArray();
        if (!scores.TryGetValue(basis,out var score)) return IndependentOptions(basis);
        var options=new List<string> { GatherForce,DeepGatherForce,Quick,Wind };
        options.AddRange(score.Options.Where(t=>t!=Manifest));
        if (score.Original.Recipe.Contact.Barrier>0) options.Add(Storage);
        return options.ToArray();
    }

    /// <summary>有明确轨迹、阵位或出口的独立成品继续核对原始离体规则。</summary>
    private static string[] IndependentOptions(string basis)
    {
        if (!bases.TryGetValue(basis, out var entry)) return [];
        var recipe = entry.Recipe;
        var result = new List<string> { GatherForce, DeepGatherForce };
        if (recipe.Illustration != null) { result.Add(Quick); result.Add(Wind); }
        SpellDelivery delivery = DeliveryFor(entry.Definition, recipe);
        if (recipe.Contact.Barrier > 0f) result.Add(Storage);
        var group = GroupFor(entry.Definition, recipe);
        if (recipe.TerrainOperation == null && group is GroupMode.NativeFlight or GroupMode.RoutedFlight or GroupMode.Surface)
        {
            result.Add(Growth);
            result.Add(Intake);
            // 分化要求能从余程重新排位，原生追踪和内置分裂保留原运动。
            var events = RecipeComposer.AvailableEvents(recipe);
            if (recipe.Count == 1 && group == GroupMode.RoutedFlight && !recipe.NeedsMotion &&
                (events & (SpellEventKind.Damage | SpellEventKind.Split)) == SpellEventKind.Damage)
                result.Add(Division);
        }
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
        if (recipe.Shape is IWorldSpellReturningProjectile) result.Add(ReturnSweep);
        // 能从新起点沿给定方向离手，且在任意场地自行扫掠的法体可以使用同一候发轨迹。
        if (recipe.Shape is IWorldSpellOpeningProjectile ||
            recipe.Shape is ISceneContacts and IWorldSpellDirectionalFollow && Launches(recipe))
            result.AddRange([OrbitRelease, DeepOrbitRelease]);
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
    internal enum GroupMode { None, Ground, Surface, NativeFlight, RoutedFlight }

    /// <summary>法体可以自行改向，无需因此占用施术者的身体。</summary>
    internal static GroupMode GroupFor(BasicSpellDefinition definition, SpellRecipe recipe)
    {
        if (!AllowsSlots(definition) || recipe.SingleActivation || definition.PayOnEffect || recipe.NeedsMotion ||
            recipe.Shape is IWorldSpellBody || (recipe.Arrangement?.VolleySize ?? recipe.Count) > SpellSwarm.MaxParts / 2) return GroupMode.None;
        if (recipe.Contact.Barrier > 0f && !recipe.WornProtection && recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still)
            return GroupMode.Ground;
        if (recipe.Shape is IWorldSpellReturningProjectile) return GroupMode.NativeFlight;
        var delivery = recipe.Source?.Delivery ?? DeliveryFor(definition, recipe);
        if (delivery == SpellDelivery.Surface) return GroupMode.Surface;
        if (delivery is SpellDelivery.Drop or SpellDelivery.Overhead or SpellDelivery.Site) return GroupMode.Ground;
        if (delivery is not (SpellDelivery.Flight or SpellDelivery.Directed)) return GroupMode.None;
        return recipe.Shape is IWorldSpellMotion || recipe.DurationByStep != null
            ? GroupMode.NativeFlight : GroupMode.RoutedFlight;
    }

    /// <summary>投射物只占用自己的运动，人物、坐骑和牵引控制仍需独占。</summary>
    internal static bool OwnsMotion(BasicSpellDefinition definition, SpellRecipe recipe) =>
        recipe.NeedsMotion || recipe.Shape is IWorldSpellMotion && GroupFor(definition, recipe) == GroupMode.None;

    /// <summary>离手后参与墙面与屏障的相交、停止和回执，保留原始接触强度。</summary>
    private static void EnableFlightBarriers(SpellRecipe recipe)
    {
        var contact = recipe.Contact;
        const SpellEventKind barriers = SpellEventKind.Obstacle | SpellEventKind.Blocked;
        recipe.Contact = new ContactRule(contact.Query | barriers, contact.Stop | barriers,
            contact.Barrier, contact.RepeatContacts, contact.Force);
    }

    /// <summary>共用阵位使用实际离手位置，原术接管的运动和按路程计时的轨迹继续生效。</summary>
    private static void FormProjectiles(BasicSpellDefinition definition, SpellRecipe basis, SpellRecipe recipe)
    {
        if (recipe.Source == null) recipe.Origin = SpellOrigins.AboveSource(1.12f);
        EnableFlightBarriers(recipe);
        if (recipe.FlightRoute != SpellFlightRoute.Native || recipe.Trajectory != basis.Trajectory) return;
        if (basis.ElevatedTrajectory != null) recipe.Trajectory = basis.ElevatedTrajectory;
        else if (GroupFor(definition, basis) == GroupMode.RoutedFlight &&
                 DeliveryFor(definition, basis) == SpellDelivery.Directed)
            recipe.Trajectory = SpellTrajectories.ToAim(recipe.Duration);
    }

    internal static bool IsOpening(string id) => id is OrbitRelease or DeepOrbitRelease || IsSource(id);
    internal static bool IsFlight(string id) => id is "arc" or "low_arc" or "sky_fall" or FlankFlight or DiveFlight or ReturnSweep;

    /// <summary>出手和弹道各占一项。空降出手有自己的起点。</summary>
    internal static bool CanAddFlightAffix(IEnumerable<string> known, string next) =>
        known.All(id => FitsFlight(id, next));

    internal static bool FitsFlight(string id, string next) =>
        !(IsOpening(id) && (IsOpening(next) || next == "sky_fall") ||
          IsOpening(next) && id == "sky_fall" || IsFlight(id) && IsFlight(next));

    /// <summary>单换打法不临时添一件依托，不直接获得深层起势或卷中显化。</summary>
    internal static bool IsStroke(string word) => IsFlight(word) || word is OrbitRelease or Growth or Intake or
        Division or Storage or SpellProjectileOptions.Pierce or SpellProjectileOptions.Guard or
        Crossing or Answer or Widen or Bide or Returning or Rake;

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
    internal static CompiledSpellV4 CompileDesign(SpellV4Design design) => CompileMember(design, design.Companions != null);

    /// <summary>编译各自的投送和词条。混编只在所有实际组数确定后展开一次。</summary>
    private static CompiledSpellV4 CompileMember(SpellV4Design design, bool mixed)
    {
        design.Validate();
        if (design.IsKnight) return KnightCombat.KnightSpellV4.Compile(design);
        if (!bases.TryGetValue(design.Basis, out var main))
            throw new InvalidDataException("主术尚未开放自行变式");

        bool performing=SelectPerformance(design,mixed,out var action);
        if (performing) main.Recipe=action;
        bool gathered = design.Affixes.Contains(GatherForce), deepGathered = design.Affixes.Contains(DeepGatherForce);
        if (gathered && deepGathered) throw new InvalidDataException("同一术式只能选择一个聚势等级");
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
        string[] options = design.Rules == 1 || design.Affixes.Length == 0 && design.MemberTraits == null ? null : performing ? AffixOptions(design.Basis) : IndependentOptions(design.Basis);
        var selected = design.MemberTraits is { } traits && traits[0] != ""
            ? design.Affixes.Append(traits[0]).Distinct() : design.Affixes;
        foreach (string affixId in selected)
        {
            if (IsSource(affixId) || performing && scores[design.Basis].Options.Contains(affixId)) continue;
            if (!affixRules.TryGetValue(affixId, out var affix) || options != null && !options.Contains(affixId))
                throw new InvalidDataException("主术不支持词条「" + affixId + "」");
            affixes.Add(affix);
        }

        SpellRecipe recipe = RecipeComposer.Compose(main.Recipe, affixes.ToArray());
        bool quick = design.Affixes.Contains(Quick), full = design.Affixes.Contains(Wind);
        if (quick && full) throw new InvalidDataException("抢先和蓄息只能选一种起手");
        if (quick || full)
        {
            recipe.Tension = quick ? -1 : 1;
            recipe.Windup = quick ? recipe.Windup * .54f : recipe.Windup * 1.42f + .18f;
            recipe.Potency *= quick ? .91f : 1.24f;
            if (full && recipe.Contact.Barrier > 0f)
                recipe.Contact = new ContactRule(recipe.Contact.Query,recipe.Contact.Stop,recipe.Contact.Barrier*1.24f,recipe.Contact.RepeatContacts,recipe.Contact.Force);
        }
        if (gathered || deepGathered)
            recipe.Concentration = deepGathered ? new Vector3(4.2f, 4.2f, 4.6f) : new Vector3(2.8f, 2.8f, 3.1f);
        if (design.Arrangement != null) recipe = ApplySavedArrangement(design.Basis, recipe, design.Arrangement);
        if (design.Cadence is { } cadence) recipe = ApplyCadence(design.Basis, recipe, cadence);
        if (source != null) ApplySource(source, main.Definition, main.Recipe, recipe);
        if (design.Swarm is { } swarm)
        {
            var mode = GroupFor(main.Definition, main.Recipe);
            if (mode == GroupMode.None || recipe.Arrangement != null || recipe.Opening.Seconds > 0 ||
                design.Affixes.Contains("sky_fall"))
                throw new InvalidDataException("本术不能在现有起势上再次布阵");
            if (swarm.Path.Length > 0)
            {
                if (mode != GroupMode.RoutedFlight || design.Affixes.Any(IsFlight))
                    throw new InvalidDataException("当前法体已有自己的运动或指定路径");
                recipe.Duration = Mathf.Max(recipe.Duration, .38f * swarm.Path.Length);
            }
            if (swarm.Returns is < 0 or > 3 || (uint)swarm.Bond > (uint)SwarmBond.Wheel ||
                swarm.Guided && (!mixed && !CanGuide(design.Basis) ||
                    design.Affixes.Any(IsFlight) || swarm.Path.Contains(SpellFlightRoute.Return)))
                throw new InvalidDataException("回阵需要可自行改道、从本人离手的独立法体");
            recipe.Arrangement = swarm.Arrange(mode is GroupMode.Ground or GroupMode.Surface);
            if (!mixed) recipe.Arrangement.ExpandVolleys(main.Recipe);
            recipe.NativeMotion = !CanGuide(design.Basis) || recipe.DurationByStep != null;
            recipe.Count = recipe.Arrangement.Slots.Length;
            recipe.Swarm = swarm.Copy();
            // 换阵要赶得上离手。只改本次编成的副本，原谱、阵位数、分批间隔和后招仍照旧。
            if (quick || full)
                recipe.Swarm.Shift = Mathf.Clamp(Mathf.RoundToInt(swarm.Shift * (quick ? .7f : 1.32f)), 240, 2200);
            recipe.Swarm.PrepareSlots(recipe.Count, recipe.Count >= 64);
            if (main.Definition.Role is not (BasicSpellRole.Attack or BasicSpellRole.Control))
                recipe.Swarm.Distribute = false;
            recipe.Windup = Mathf.Max(recipe.Windup, .15f + recipe.Swarm.Shift * .001f);
            if (mode is GroupMode.NativeFlight or GroupMode.RoutedFlight) FormProjectiles(main.Definition, main.Recipe, recipe);
        }
        if (recipe.Penetrations > 0 || recipe.Opening.Seconds > 0f && Launches(recipe)) EnableFlightBarriers(recipe);
        int intrinsicRules = recipe.Effects.Count;
        SpellRecipe followRecipe = null;
        float followCost = 0f;
        if (design.Follow != null)
        {
            var actualResults = FormationEvents(design, recipe);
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
            CheckResource(recipe, followRecipe);
            if (design.Imprint != ImprintTiming.Default)
            {
                if (followRecipe.Source?.Kind != SpellSourceKind.Imprint)
                    throw new InvalidDataException("这门后招没有寄印出口");
                followRecipe = followRecipe.Copy();
                followRecipe.Source = followRecipe.Source.WithTiming(design.Imprint);
            }
            recipe = RecipeComposer.ComposeGroup(recipe, actualResults, rule.Build(followRecipe, follow,
                oncePerCast: true, finalRoutePart: onFinalArrival,
                payOnSchedule: main.Definition.PayOnEffect || design.DamageFrequency != SpellDamageFrequency.Legacy,
                frequency: design.DamageFrequency));
            followCost = follow.Cost;
        }

        if ((recipe.Changes & ScaleChange.Divide) != 0 && (recipe.Swarm?.Guided == true ||
            recipe.FlightRoute == SpellFlightRoute.Return || recipe.Swarm?.Path.Contains(SpellFlightRoute.Return) == true))
            throw new InvalidDataException("分化后的法体不能再占用原来的归阵位置");
        if (recipe.GuardsOpening && !recipe.FormsRing)
            throw new InvalidDataException("待发拦截需要实际成形的环阵");
        if (recipe.Shape is IWorldSpellBody body && !body.CanSchedule(recipe))
            throw new InvalidDataException("人物只能沿可通行的实际路线施法");
        float spread = recipe.Arrangement?.Mode == SpellArrangementMode.Pulse ? 0f :
            mixed ? (recipe.Count - 1) * .65f : Mathf.Max(0, recipe.Count - main.Recipe.Count) * .65f / (recipe.Arrangement?.VolleySize ?? 1);
        int components = selected.Count() + (design.Arrangement != null || design.Cadence.HasValue ? 1 : 0);
        float concentration = deepGathered ? 1.25f : gathered ? .65f : 0f;
        if (IsExpanded(source)) concentration += recipe.Source.Adaptive ? .30f : .15f;
        float ownCost = Mathf.Ceil(main.Definition.Cost * (1f + spread + .15f * components + concentration));
        if (!recipe.NativeMotion && recipe.Swarm is { Guided: true } flight)
        {
            float leg = Mathf.Max(flight.Bond == SwarmBond.Wheel ? 1.35f : .58f, recipe.Duration);
            recipe.Duration = leg * (flight.Returns + 1) + SpellSortie.ReformSeconds * flight.Returns;
        }
        if (!recipe.NativeMotion && recipe.Swarm is { Returns: > 0 } guided)
            ownCost = Mathf.Ceil(ownCost * (1f + .35f * guided.Returns));
        float cost = ownCost + followCost;
        recipe.HasEffectPayment |= followRecipe?.HasEffectPayment == true;
        recipe.EffectCost = main.Definition.PayOnEffect ? ownCost : 0f;
        recipe.UpfrontCost = main.Definition.PayOnEffect ? 0f : ownCost +
            (design.DamageFrequency == SpellDamageFrequency.Legacy ? followRecipe?.UpfrontCost ?? 0f : 0f);
        if (design.Stages != null) recipe = CompileStages(design, recipe, ref cost);
        if (design.Companions != null) CompileCompanions(design, recipe, intrinsicRules, ownCost, ref cost);
        string id = design.Identity();
        var definition = WithRecipe(id, main.Definition, recipe, HeavenScrolls.Title(id) ?? main.Definition.Label, cost: cost,
            basisId: design.Basis, follow: design.Follow);
        return new CompiledSpellV4(design, definition, recipe);
    }

    /// <summary>只有无自带运动、无延迟落地或周期作用的飞行段能交给阵势直接改道。</summary>
    /// <summary>只有已登记的独立运动才允许在自主创法时改道。仍可主动学习原有飞行编法。</summary>
    internal static bool Independent(string id) => id!=null && !scores.ContainsKey(id);

    internal static bool CanGuide(string id) => CanJoin(id) && bases[id].Recipe is { AfterTravel: 0f, PulseInterval: 0f } recipe &&
        GroupFor(bases[id].Definition, recipe) == GroupMode.RoutedFlight;

    /// <summary>能形成阵位即可分配。额外瞄准条件由真实目标与出手位置决定。</summary>
    internal static bool CanJoin(string id) => id != null && bases.TryGetValue(id, out var entry) &&
        GroupFor(entry.Definition, entry.Recipe) != GroupMode.None;
}
