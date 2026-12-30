using System;
using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Combat;
using Cultiway.Content.Skills;
using Cultiway.Content.Const;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Content.Semantics;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Semantics;
using Cultiway.Patch;
using Cultiway.Utils.Extension;
using NeoModLoader.api.attributes;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>修炼方式集合。</summary>
[Dependency(typeof(CultivationSemantics), typeof(CultivationResources))]
public class CultivateMethods : ExtendLibrary<CultivateMethodAsset, CultivateMethods>
{
    private const float BattleOutgoingWakanRatio = 0.10f;
    private const float BattleIncomingWakanRatio = 0.05f;
    private const float KillMonthlyWakanRatio = 0.20f;
    private const float FortuneMonthlyWakanRatio = 0.15f;
    private const float EarthFireMonthlyDamageRatio = 0.08f;
    private const float ColdMonthlyDamageRatio = 0.05f;
    private const float DesolateDirtyWakanResidueRatio = 0.15f;
    private const float ThunderWakanRewardRatio = 0.30f;
    private const float ThunderBaseRate = 0.16f;
    private const float ThunderMaximumRate = 1f / 15f;

    private static readonly ElementComposition EarthFireTarget =
        new(fire: 0.5f, earth: 0.5f, normalize: true);
    private static readonly ElementComposition DesolateTarget =
        new(neg: 0.5f, entropy: 0.5f, normalize: true);
    private static readonly ElementComposition SolarTarget =
        new(fire: 0.35f, pos: 0.65f, normalize: true);
    private static readonly ElementComposition LunarTarget =
        new(water: 0.35f, neg: 0.65f, normalize: true);
    private static readonly HashSet<string> DesolateBiomeIds = new(StringComparer.Ordinal)
    {
        "biome_corrupted",
        "biome_infernal",
        "biome_wasteland",
        "biome_dark",
        "biome_fleshblood"
    };

    /// <summary>标准闭关修炼方式。</summary>
    public static CultivateMethodAsset Standard { get; private set; }

    /// <summary>水中修炼方式。</summary>
    public static CultivateMethodAsset WaterMeditation { get; private set; }

    /// <summary>借草木生机温养自身的环境修炼方式。</summary>
    public static CultivateMethodAsset GrassWoodNourishing { get; private set; }

    /// <summary>借山岳厚重之势稳定灵气的环境修炼方式。</summary>
    public static CultivateMethodAsset MountainStabilization { get; private set; }

    /// <summary>在地火附近承受火力淬炼的危险修炼方式。</summary>
    public static CultivateMethodAsset EarthFireTempering { get; private set; }

    /// <summary>在寒冷环境中凝练神意的危险修炼方式。</summary>
    public static CultivateMethodAsset ColdMeditation { get; private set; }

    /// <summary>吞纳荒芜地带浊气并留下个人浊气的修炼方式。</summary>
    public static CultivateMethodAsset DesolateDevouring { get; private set; }

    /// <summary>在太阳时代吸收日精的露天修炼方式。</summary>
    public static CultivateMethodAsset SolarEssence { get; private set; }

    /// <summary>在月亮时代吸收月华的露天修炼方式。</summary>
    public static CultivateMethodAsset LunarEssence { get; private set; }

    /// <summary>修炼时主动引来真实天雷淬体的危险修炼方式。</summary>
    public static CultivateMethodAsset ThunderTempering { get; private set; }

    /// <summary>按实际伤害磨炼战意的战斗修炼方式。</summary>
    public static CultivateMethodAsset BattleCultivate { get; private set; }

    /// <summary>夺取死亡浊气并缓慢炼化的杀戮修炼方式。</summary>
    public static CultivateMethodAsset KillAbsorb { get; private set; }

    /// <summary>消耗城市或国家国运的帝道修炼方式。</summary>
    public static CultivateMethodAsset KingdomFortune { get; private set; }

    /// <summary>松风引以草木、寺钟或自己的弦声为应，不借旧法代练。</summary>
    public static CultivateMethodAsset PineChord { get; private set; }

    /// <summary>由残局、行脚和亲身取舍入道。</summary>
    public static CultivateMethodAsset Endgame { get; private set; }
    public static CultivateMethodAsset Pilgrimage { get; private set; }
    public static CultivateMethodAsset Weighing { get; private set; }
    /// <summary>候火与听脉的两种入门法。</summary>
    public static CultivateMethodAsset ForgeWay { get; private set; }
    public static CultivateMethodAsset SealWay { get; private set; }
    public static CultivateMethodAsset FieldWay { get; private set; }
    /// <summary>山泽间的两条入道之路。</summary>
    /// <summary>以虫授粉、以茶会友，各有独立的手记和师承。</summary>
    public static CultivateMethodAsset SwarmWay { get; private set; }
    public static CultivateMethodAsset TeaWay { get; private set; }
    public static CultivateMethodAsset SpringWay { get; private set; }
    /// <summary>人事、山川和星辰各取在场征兆。</summary>
    public static CultivateMethodAsset LotsWay { get; private set; }
    public static CultivateMethodAsset SurveyWay { get; private set; }
    public static CultivateMethodAsset StarWay { get; private set; }
    /// <summary>工坊三门，从矿料、纤维和草木入道。</summary>
    public static CultivateMethodAsset OreWay { get; private set; }
    public static CultivateMethodAsset PaperWay { get; private set; }
    public static CultivateMethodAsset StillWay { get; private set; }
    public static CultivateMethodAsset HearthWay { get; private set; }
    public static CultivateMethodAsset VintageWay { get; private set; }
    public static CultivateMethodAsset LoomWay { get; private set; }
    public static CultivateMethodAsset WildWay { get; private set; }
    public static CultivateMethodAsset ThreadWay { get; private set; }
    public static CultivateMethodAsset Furnace { get; private set; }
    public static CultivateMethodAsset Healing { get; private set; }
    /// <summary>运笔和写生既可独练，也能落成原件。</summary>
    public static CultivateMethodAsset LastStroke { get; private set; }
    public static CultivateMethodAsset PaintedHills { get; private set; }

    /// <summary>按登记次序只读，未取得功法时也可选择的行功途径。</summary>
    internal static CultivateMethodAsset[] Openings { get; private set; } = [];

    /// <summary>先尊重正式主修，再查本人能够尝试的入门方式。</summary>
    internal static CultivateMethodAsset Active(ActorExtend person) =>
        Ways.Lesson.Of(person) ?? person.GetMainCultibook()?.GetCultivateMethod() ?? PracticeCourse.First(person) ?? Standard;

    /// <summary>解析角色当前修炼方式，并在其支持触发且满足前置条件时执行对应规则。</summary>
    public static bool TryDispatch(in CultivationTriggerContext context)
    {
        ActorExtend actor = context.Practitioner;
        if (actor?.Base == null || !actor.Base.isAlive()) return false;
        CultibookAsset cultibook = actor.GetMainCultibook();
        CultivateMethodAsset method = cultibook?.GetCultivateMethod() ?? Standard;
        bool sitting = context.Trigger == CultivationTriggerKind.ActiveTick &&
            context.Activity is CultivationActivityKind.Meditation or CultivationActivityKind.EnvironmentalMeditation;
        PracticeQuote quote = default;
        if (sitting)
        {
            if (ModClass.I.SubWorldManager?.IsAway(actor.Base) == true) return false;
            quote = new PracticeQuote.Comparison(actor, cultibook, CultivationField.Radius(actor), true)
                .Evaluate(actor.Base.current_tile, context.ElapsedSeconds / TimeScales.SecPerDay);
            method = quote.Method;
        }
        if (method == null || !method.Handles(context.Trigger) || method.Execute == null) return false;
        if (method.CanCultivate != null && !method.CanCultivate(actor)) return false;
        Testing.SimulationLab.Active?.Session.Record("practice." + context.Trigger, actor.Base.id);
        float practiced = context.ElapsedSeconds;
        if (sitting)
        {
            float first = Math.Min(context.ElapsedSeconds, quote.FirstDays * TimeScales.SecPerDay);
            if (method.Course is { } course)
                first = Math.Min(first, course.Available(actor) * TimeScales.SecPerDay);
            if (first <= 0) return false;
            if (method.Course != null) practiced = first;
            float remaining = method.Course == null ? context.ElapsedSeconds - first : 0;
            if (remaining < .00001f && method.Course == null) { first = context.ElapsedSeconds; remaining = 0; }
            var selected = new CultivationTriggerContext(in context, quote, first);
            method.Execute(in selected);
            if (remaining > 0 && actor.Base.isAlive() && !Autonomy.TrainingPlan.Unsafe(actor.Base))
            {
                // 第二段必须重读现场。只允许原地吐纳，不递归调度，不重复触发炼器或技能研究。
                var plain = new PracticeQuote.Comparison(actor, cultibook, CultivationField.Radius(actor), false)
                    .Basic(actor.Base.current_tile, remaining / TimeScales.SecPerDay);
                var rest = new CultivationTriggerContext(in context, plain, remaining);
                plain.Method.Execute(in rest);
                Testing.SimulationLab.Active?.Session.Add("segments.remainder", remaining / TimeScales.SecPerDay);
            }
        }
        else method.Execute(in context);
        if (context.Trigger == CultivationTriggerKind.ActiveTick && context.ElapsedSeconds > 0)
            Crafting.Refining.Try(actor, Crafting.RefiningMode.Meditate, elapsed: practiced);
        Skills.SkillStudy.NotifyCultivation(actor);
        return true;
    }

    protected override bool AutoRegisterAssets() => true;

    protected override void OnInit()
    {
        ConfigureStandard();
        ConfigureWaterMeditation();
        ConfigureGrassWoodNourishing();
        ConfigureMountainStabilization();
        ConfigureEarthFireTempering();
        ConfigureColdMeditation();
        ConfigureDesolateDevouring();
        ConfigureSolarEssence();
        ConfigureLunarEssence();
        ConfigureThunderTempering();
        ConfigureBattleCultivation();
        ConfigureKillAbsorption();
        ConfigureKingdomFortune();
        var response = new PracticeRhythm(() => ActorTraits.StringHeart, 6, "Cultiway.PineChord",
            SiteAspect.Vegetation, PracticeLine.Strings, new PracticeResponse(2, 4, .2f));
        PineChord.Course = response;
        Endgame.Course = new EndgameCourse();
        Pilgrimage.Course = new JourneyCourse();
        Weighing.Course = new ReflectionCourse();
        LastStroke.Course = new BrushCourse("Cultiway.LastStroke",PracticeLine.Script,()=>ActorTraits.PenHeart,
            ()=>Buildings.SkyStele,MaterialStructure.Mineral,BrushPower.Shelter);
        PaintedHills.Course = new BrushCourse("Cultiway.PaintedHills",PracticeLine.Landscape,()=>ActorTraits.Painter,
            ()=>Buildings.MirrorHall,MaterialStructure.Fibre,BrushPower.Passage|BrushPower.Interior);
        foreach (var method in new[] { LastStroke, PaintedHills })
        {
            bool scene = (method.Course as BrushCourse).Power.HasFlag(BrushPower.Interior);
            ConfigureEnvironmentalMethod(method,
                SemanticDescriptor.Of(CultivationSemantics.Role.Cultivation, CultivationSemantics.Theme.Spirit),
                new CultivationEnvironmentRule
                {
                    TargetComposition = scene ? ElementComposition.Static.Water : ElementComposition.Static.Earth,
                    Landscape = scene ? SiteAspect.Vegetation | SiteAspect.Water : SiteAspect.Rock | SiteAspect.Water,
                    GetMultiplier = CultivationEnvironmentRule.Linear(1, .65f),
                    Resource = CultivationResources.WorldWakan
                });
        }
        Furnace.Course = new ArtCourse(Furnace.id,PracticeLine.Elixir,()=>ActorTraits.FireStudent,-.45f,PracticeArt.Kindle,Crafting.Dispensary.Fire);
        Healing.Course = new ArtCourse(Healing.id,PracticeLine.Healing,()=>ActorTraits.Physician,.35f,PracticeArt.ListenPulse,Crafting.Clinic.Attend);
        void Craft(CultivateMethodAsset method, PracticeLine line, Func<ActorTrait> interest,float cycle,PracticeArt.Hand cue,
            Crafting.CraftTradition.Apply use, Func<ArtifactShapeAsset> mold=null,bool mobile=false,bool needsSpell=true, Crafting.CraftTradition.Supply stock=null)
        {
            var craft=new Crafting.CraftTradition(mold,mobile,needsSpell,cue,use,stock);
            method.Course=new ArtCourse(method.id,line,interest,cycle,cue,craft.Work,craft);
        }
        Craft(ForgeWay,PracticeLine.Forging,()=>ActorTraits.SmithHeart,-.55f,PracticeArt.ForgeWay,
            Crafting.CraftTradition.Temper,()=>ItemShapes.Sword,needsSpell:false);
        Craft(SealWay,PracticeLine.Printing,()=>ActorTraits.SealHeart,.55f,PracticeArt.SealWay,
            Crafting.CraftTradition.Print,()=>ItemShapes.Seal);
        Craft(FieldWay,PracticeLine.Pattern,()=>ActorTraits.ArrayHeart,-.25f,PracticeArt.FieldWay,
            Crafting.CraftTradition.ReturnFlow);
        Craft(ThreadWay,PracticeLine.StringsOfFate,()=>ActorTraits.DollHeart,.25f,PracticeArt.ThreadWay,
            Crafting.CraftTradition.Wind,mobile:true);
        Craft(LoomWay,PracticeLine.Loom,()=>ActorTraits.SilkHeart,-.32f,PracticeArt.Weft,
            Crafting.CraftTradition.Stitch,()=>ItemShapes.Robe,needsSpell:false,stock:Crafting.CraftTradition.Textile);
        void Table(CultivateMethodAsset method,PracticeLine line,Func<ActorTrait> interest,float cycle,
            PracticeArt.Hand cue,Crafting.TableRecipe recipe)
        {
            var table=new Crafting.TableArt(recipe,cue);
            method.Course=new ArtCourse(method.id,line,interest,cycle,cue,table.Work,table);
        }
        Table(TeaWay,PracticeLine.Kitchen,()=>ActorTraits.TeaHeart,.32f,PracticeArt.Tea,Crafting.TableRecipe.Tea);
        Table(HearthWay,PracticeLine.Kitchen,()=>ActorTraits.HearthHeart,.48f,PracticeArt.Hearth,Crafting.TableRecipe.Supper);
        Table(VintageWay,PracticeLine.Cellar,()=>ActorTraits.MaltHeart,-.6f,PracticeArt.Pour,Crafting.TableRecipe.Vintage);
        void ReadSky(CultivateMethodAsset method, PracticeLine line, Func<ActorTrait> interest,
            float cycle, PracticeArt.Hand cue, OracleArt art)
        {
            method.Course = new ArtCourse(method.id,line,interest,cycle,cue,art.Work,art);
        }
        ReadSky(LotsWay,PracticeLine.Oracle,()=>ActorTraits.LotsHeart,-.36f,PracticeArt.CastLots,OracleArt.Lots);
        ReadSky(SurveyWay,PracticeLine.Compass,()=>ActorTraits.SurveyHeart,.29f,PracticeArt.FindVein,OracleArt.Terrain);
        ReadSky(StarWay,PracticeLine.Dipper,()=>ActorTraits.StarHeart,-.52f,PracticeArt.TraceStars,OracleArt.Stars);
        void Shop(CultivateMethodAsset method, PracticeLine line, Func<ActorTrait> interest, float cycle,
            PracticeArt.Hand cue, Crafting.TradePractice art)
        {
            method.Course = new ArtCourse(method.id, line, interest, cycle, cue, art.Work, art);
        }
        Shop(OreWay, PracticeLine.Smelting, () => ActorTraits.OreHeart, .54f, PracticeArt.Hammer, Crafting.TradePractice.Metal);
        Shop(PaperWay, PracticeLine.Papermaking, () => ActorTraits.PaperHeart, -.38f, PracticeArt.Pulp, Crafting.TradePractice.Pulp);
        Shop(StillWay, PracticeLine.Distilling, () => ActorTraits.StillHeart, -.65f, PracticeArt.Dew, Crafting.TradePractice.Sap);
        var roots = new OrchardPractice();
        var hive = new SwarmPractice();
        SwarmWay.Course = new ArtCourse(SwarmWay.id, PracticeLine.Grove, () => ActorTraits.HiveHeart, -.29f,
            PracticeArt.Pollinate, hive.Work, hive);
        var herd = new CompanionPractice();
        SpringWay.Course = new ArtCourse(SpringWay.id, PracticeLine.Grove, () => ActorTraits.SeedHeart, .42f,
            PracticeArt.Sprout, roots.Work, roots);
        WildWay.Course = new ArtCourse(WildWay.id, PracticeLine.Beast, () => ActorTraits.BeastHeart, -.42f,
            PracticeArt.Answer, herd.Work, herd);
        Openings = [PineChord, Endgame, Pilgrimage, LastStroke, PaintedHills, Furnace, Healing, ForgeWay, SealWay, FieldWay, ThreadWay, SpringWay, WildWay, SwarmWay, TeaWay, HearthWay, VintageWay, LoomWay, LotsWay, SurveyWay, StarWay, OreWay, PaperWay, StillWay, Weighing];
        foreach(var (art,element,ground) in new[]{
            (ForgeWay,ElementComposition.Static.Fire,SiteAspect.Heat|SiteAspect.Rock),
            (SealWay,ElementComposition.Static.Water,SiteAspect.Water|SiteAspect.Rock),
            (FieldWay,ElementComposition.Static.Earth,SiteAspect.Rock),
            (HearthWay,ElementComposition.Static.Fire,SiteAspect.Heat|SiteAspect.Vegetation),
            (VintageWay,ElementComposition.Static.Water,SiteAspect.Water|SiteAspect.Rock),
            (LoomWay,ElementComposition.Static.Wood,SiteAspect.Vegetation|SiteAspect.Water),
            (OreWay,ElementComposition.Static.Fire,SiteAspect.Heat|SiteAspect.Rock),
            (PaperWay,ElementComposition.Static.Water,SiteAspect.Water|SiteAspect.Vegetation),
            (StillWay,ElementComposition.Static.Wood,SiteAspect.Water|SiteAspect.Vegetation),
            (LotsWay,ElementComposition.Static.Water,SiteAspect.Water|SiteAspect.Vegetation),
            (SurveyWay,ElementComposition.Static.Earth,SiteAspect.Rock|SiteAspect.Water),
            (StarWay,ElementComposition.Static.Ice,SiteAspect.Rock|SiteAspect.Vegetation),
            (SwarmWay,ElementComposition.Static.Wood,SiteAspect.Vegetation),
            (TeaWay,ElementComposition.Static.Water,SiteAspect.Water|SiteAspect.Vegetation),
            (SpringWay,ElementComposition.Static.Wood,SiteAspect.Vegetation | SiteAspect.Water),
            (WildWay,ElementComposition.Static.Earth,SiteAspect.Vegetation | SiteAspect.Rock),
            (ThreadWay,ElementComposition.Static.Wood,SiteAspect.Vegetation|SiteAspect.Rock),
            (Furnace,ElementComposition.Static.Fire,SiteAspect.Heat|SiteAspect.Rock),
            (Healing,ElementComposition.Static.Wood,SiteAspect.Vegetation|SiteAspect.Water)})
            ConfigureEnvironmentalMethod(art,
                SemanticDescriptor.Of(CultivationSemantics.Role.Cultivation,CultivationSemantics.Theme.Spirit),
                new CultivationEnvironmentRule
                {
                    TargetComposition=element,Landscape=ground,
                    GetMultiplier=CultivationEnvironmentRule.Linear(1,.55f),Resource=CultivationResources.WorldWakan
                });
        foreach (var method in new[] { Endgame, Pilgrimage, Weighing })
            ConfigureEnvironmentalMethod(method,
                SemanticDescriptor.Of(CultivationSemantics.Role.Cultivation, CultivationSemantics.Theme.Spirit),
                new CultivationEnvironmentRule
                {
                    TargetComposition = ElementComposition.Static.Earth,
                    Landscape = SiteAspect.Rock | SiteAspect.Vegetation,
                    GetMultiplier = CultivationEnvironmentRule.Linear(1, .45f),
                    Resource = CultivationResources.WorldWakan
                });
        ConfigureEnvironmentalMethod(PineChord,
            SemanticDescriptor.Of(CultivationSemantics.Role.Cultivation, CultivationSemantics.Theme.Sound,
                CultivationSemantics.Effect.Resonance, SkillSemantics.Element.Wood),
            new CultivationEnvironmentRule
            {
                TargetComposition = ElementComposition.Static.Wood,
                Landscape = response.Landscape,
                GetTileQuality = response.Overtone,
                GetMultiplier = response.Rate,
                Resource = CultivationResources.WorldWakan
            });
    }

    /// <summary>城镇居民能在地表吐纳。野生生物与灵植继续走长期净化工序。</summary>
    private static bool UsesMeditation(Actor actor) => actor.hasHouse() || actor.isSapient() && actor.city != null;

    private static void ConfigureStandard()
    {
        Standard.Semantics = SemanticDescriptor.Of(
            CultivationSemantics.Role.Cultivation,
            CultivationSemantics.Path.Meditation);
        Standard.TriggerKinds = CultivationTriggerKind.ActiveTick;
        Standard.CanCultivate = HasXianCultisys;
        Standard.ResourceInputs = [CultivationResources.WorldWakan, CultivationResources.TileDirtyWakan];
        Standard.GetContextualResourceInputs = actor => UsesMeditation(actor.Base)
            ? [CultivationResources.WorldWakan]
            : [CultivationResources.TileDirtyWakan];
        Standard.GetMethodMultiplier = _ => 1f;
        Standard.GetSelectionScore = _ => 5f;
        Standard.GetBehaviourJobId = actor => UsesMeditation(actor.Base)
            ? ActorJobs.XianCultivator.id
            : ActorJobs.PlantXianCultivator.id;
        Standard.Execute = ExecuteActiveMeditation;
        Standard.Teaching = (new PracticeClause
        {
            Version = 1, Chapter = 1, Source = CultivationResources.WorldWakan.id,
            Fraction = .2f, Use = PracticeUse.Charge, Pledge = PledgeRight.Teach
        }, "Cultiway.Practice.Spring");
        var covenant = Standard.Teaching.Value.Clause;
        Standard.Variants =
        [
            (covenant with { Pledge = PledgeRight.Tithe }, "Cultiway.Practice.Wedding"),
            (covenant with { Pledge = PledgeRight.Assure }, "Cultiway.Practice.Warrant")
        ];
    }

    private static void ConfigureWaterMeditation()
    {
        ConfigureEnvironmentalMethod(
            WaterMeditation,
            SemanticDescriptor.Of(
                CultivationSemantics.Role.Cultivation,
                CultivationSemantics.Path.NaturalCultivation,
                SkillSemantics.Element.Water),
            new CultivationEnvironmentRule
            {
                TargetComposition = ElementComposition.Static.Water,
                Landscape = SiteAspect.Water,
                GetMultiplier = CultivationEnvironmentRule.Linear(.5f, 1),
                Resource = CultivationResources.WorldWakan,
                WalkOnWater = true
            });
    }

    /// <summary>配置草木养息的植被环境规则。</summary>
    private static void ConfigureGrassWoodNourishing()
    {
        ConfigureEnvironmentalMethod(
            GrassWoodNourishing,
            SemanticDescriptor.Of(
                CultivationSemantics.Role.Cultivation,
                CultivationSemantics.Path.NaturalCultivation,
                CultivationSemantics.Effect.Recovery,
                SkillSemantics.Element.Wood),
            new CultivationEnvironmentRule
            {
                TargetComposition = ElementComposition.Static.Wood,
                Landscape = SiteAspect.Vegetation,
                Benefit = SpiritVeins.SiteBenefit.Growth,
                GetMultiplier = CultivationEnvironmentRule.Linear(.6f, .9f),
                Resource = CultivationResources.WorldWakan
            });
    }

    /// <summary>配置山岳镇元的山地层级与阻挡地块通行规则。</summary>
    private static void ConfigureMountainStabilization()
    {
        ConfigureEnvironmentalMethod(
            MountainStabilization,
            SemanticDescriptor.Of(
                CultivationSemantics.Role.Cultivation,
                CultivationSemantics.Path.NaturalCultivation,
                CultivationSemantics.Material.Stability,
                SkillSemantics.Element.Earth),
            new CultivationEnvironmentRule
            {
                TargetComposition = ElementComposition.Static.Earth,
                Landscape = SiteAspect.Rock,
                Benefit = SpiritVeins.SiteBenefit.Mountain,
                GetMultiplier = CultivationEnvironmentRule.Linear(.6f, 1),
                Resource = CultivationResources.WorldWakan,
                WalkOnBlocks = true,
                AllowDamagingTerrain = true
            });
    }

    /// <summary>配置地火淬体的地火环境、通行方式和逐月火焰伤害。</summary>
    private static void ConfigureEarthFireTempering()
    {
        ConfigureEnvironmentalMethod(
            EarthFireTempering,
            SemanticDescriptor.Of(
                CultivationSemantics.Role.Cultivation,
                CultivationSemantics.Path.NaturalCultivation,
                CultivationSemantics.Form.Body,
                SkillSemantics.Element.Fire,
                SkillSemantics.Element.Earth),
            new CultivationEnvironmentRule
            {
                TargetComposition = EarthFireTarget,
                Landscape = SiteAspect.Heat,
                Benefit = SpiritVeins.SiteBenefit.Heat,
                GetMultiplier = CultivationEnvironmentRule.Linear(.5f, 1.2f),
                Resource = CultivationResources.WorldWakan,
                WalkOnLava = true,
                AllowDamagingTerrain = true,
                AfterSettlement = ApplyEarthFireRisk
            });
    }

    /// <summary>配置寒域凝神的冰雪环境和逐月寒冷伤害。</summary>
    private static void ConfigureColdMeditation()
    {
        ConfigureEnvironmentalMethod(
            ColdMeditation,
            SemanticDescriptor.Of(
                CultivationSemantics.Role.Cultivation,
                CultivationSemantics.Path.NaturalCultivation,
                CultivationSemantics.Theme.Spirit,
                SkillSemantics.Element.Ice),
            new CultivationEnvironmentRule
            {
                TargetComposition = ElementComposition.Static.Ice,
                Landscape = SiteAspect.Cold,
                GetMultiplier = CultivationEnvironmentRule.Linear(.6f, .9f),
                Resource = CultivationResources.WorldWakan,
                AllowDamagingTerrain = true,
                AfterSettlement = ApplyColdRisk
            });
    }

    /// <summary>配置荒煞吞元对荒芜生物群系和地块浊气的连续评分。</summary>
    private static void ConfigureDesolateDevouring()
    {
        DesolateDevouring.Teaching = (new PracticeClause
        {
            Version = 1, Chapter = 1, Source = CultivationResources.TileDirtyWakan.id,
            Fraction = .25f, Residue = 2, Use = PracticeUse.Guard, Pledge = PledgeRight.Capture
        }, "Cultiway.Practice.Burial");
        ConfigureEnvironmentalMethod(
            DesolateDevouring,
            SemanticDescriptor.Of(
                CultivationSemantics.Role.Cultivation,
                CultivationSemantics.Path.NaturalCultivation,
                CultivationSemantics.Effect.Devouring,
                CultivationSemantics.Resource.DirtyWakan,
                SkillSemantics.Element.Neg,
                SkillSemantics.Element.Entropy),
            new CultivationEnvironmentRule
            {
                TargetComposition = DesolateTarget,
                GetTileQuality = (_, tile) => DesolateBiomeIds.Contains(tile.getBiome()?.id ?? string.Empty) ? .8f : 0,
                Concentration = CultivationResources.TileDirtyWakan.Signal,
                Load = owner => CultivationResources.GetPersonalDirtyWakan(owner) /
                    Mathf.Max(1, CultivationResources.GetPersonalDirtyWakanCapacity(owner)),
                GetMultiplier = CultivationEnvironmentRule.Linear(.5f, 1.35f),
                Resource = CultivationResources.TileDirtyWakan,
                ResourcePerWakan = ContentSetting.DirtyWakanToWakanRatio,
                Reserve = CultivationResources.PersonalDirtyWakan,
                GatherPerDay = CultivationResources.TileDirtyWakan.Signal / (float)WorldCalendar.ShiftDays,
                Recovery = .85f,
                ProcessingShare = .2f,
                Retain = DesolateDirtyWakanResidueRatio
            });
    }

    /// <summary>配置日精炼形在太阳时代增强的露天规则。</summary>
    private static void ConfigureSolarEssence()
    {
        ConfigureEnvironmentalMethod(
            SolarEssence,
            SemanticDescriptor.Of(
                CultivationSemantics.Role.Cultivation,
                CultivationSemantics.Path.NaturalCultivation,
                CultivationSemantics.Form.Body,
                SkillSemantics.Element.Fire,
                SkillSemantics.Element.Pos),
            new CultivationEnvironmentRule
            {
                TargetComposition = SolarTarget,
                GetTileQuality = ResolveOutdoorQuality,
                Light = 1,
                GetMultiplier = (_, quality) => ResolveEraMultiplier("age_sun") * ResolveOutdoorFallback(quality),
                GetEraMatch = _ => IsCurrentEra("age_sun") ? 1f : 0f,
                Resource = CultivationResources.WorldWakan,
                PreferOutdoors = true
            });
    }

    /// <summary>配置月华养神在月亮时代增强的露天规则。</summary>
    private static void ConfigureLunarEssence()
    {
        ConfigureEnvironmentalMethod(
            LunarEssence,
            SemanticDescriptor.Of(
                CultivationSemantics.Role.Cultivation,
                CultivationSemantics.Path.NaturalCultivation,
                CultivationSemantics.Theme.Spirit,
                SkillSemantics.Element.Water,
                SkillSemantics.Element.Neg),
            new CultivationEnvironmentRule
            {
                TargetComposition = LunarTarget,
                GetTileQuality = ResolveOutdoorQuality,
                Light = -1,
                GetMultiplier = (_, quality) => ResolveEraMultiplier("age_moon") * ResolveOutdoorFallback(quality),
                GetEraMatch = _ => IsCurrentEra("age_moon") ? 1f : 0f,
                Resource = CultivationResources.WorldWakan,
                PreferOutdoors = true
            });
    }

    /// <summary>配置雷霆淬体恒定一倍的普通修炼部分；引雷与额外奖励由独立流程处理。</summary>
    private static void ConfigureThunderTempering()
    {
        ConfigureEnvironmentalMethod(
            ThunderTempering,
            SemanticDescriptor.Of(
                CultivationSemantics.Role.Cultivation,
                CultivationSemantics.Path.NaturalCultivation,
                CultivationSemantics.Form.Body,
                SkillSemantics.Element.Lightning),
            new CultivationEnvironmentRule
            {
                TargetComposition = ElementComposition.Static.Lightning,
                GetTileQuality = ResolveOutdoorQuality,
                GetMultiplier = CultivationEnvironmentRule.Linear(1, 0),
                Resource = CultivationResources.WorldWakan,
                PreferOutdoors = true
            });
        ThunderTempering.GetSelectionScore = ResolveThunderSelectionScore;
        ThunderTempering.TriggerKinds = CultivationTriggerKind.ActiveTick |
                                        CultivationTriggerKind.HeavenlyLightningDamage;
        ThunderTempering.Execute = ExecuteThunderTempering;
    }

    private static void ConfigureBattleCultivation()
    {
        BattleCultivate.Semantics = SemanticDescriptor.Of(
            CultivationSemantics.Role.Cultivation,
            CultivationSemantics.Path.BattleCultivation,
            CultivationSemantics.Resource.BattleIntent,
            SkillSemantics.Role.Offensive);
        BattleCultivate.TriggerKinds = CultivationTriggerKind.DamageDealt | CultivationTriggerKind.DamageTaken;
        BattleCultivate.CanCultivate = HasXianCultisys;
        BattleCultivate.ResourceInputs = Array.Empty<CultivationResourceAsset>();
        BattleCultivate.GetMethodMultiplier = _ => 1f;
        BattleCultivate.GetSelectionScore = actor => Mathf.Min(actor.all_skills.Count, 5) * 0.7f;
        BattleCultivate.Execute = ExecuteBattleCultivation;
    }

    private static void ConfigureKillAbsorption()
    {
        KillAbsorb.Semantics = SemanticDescriptor.Of(
            CultivationSemantics.Role.Cultivation,
            CultivationSemantics.Path.SlaughterCultivation,
            CultivationSemantics.Effect.Devouring,
            CultivationSemantics.Resource.DirtyWakan,
            SkillSemantics.Element.Neg,
            SkillSemantics.Element.Entropy);
        KillAbsorb.TriggerKinds = CultivationTriggerKind.Kill | CultivationTriggerKind.TimedTick;
        KillAbsorb.CanCultivate = HasXianCultisys;
        KillAbsorb.ResourceInputs =
            [CultivationResources.PersonalDirtyWakan, CultivationResources.TileDirtyWakan];
        KillAbsorb.GetMethodMultiplier = _ => 1f;
        KillAbsorb.GetSelectionScore = actor =>
        {
            float score = Mathf.Log(actor.Base.data.kills + 1f) * 0.8f;
            if (actor.HasElementRoot())
            {
                ref ElementRoot root = ref actor.GetElementRoot();
                score += root.Neg + root.Entropy;
            }
            return score;
        };
        KillAbsorb.Execute = ExecuteKillAbsorption;
        KillAbsorb.Teaching = (new PracticeClause
        {
            Version = 1, Chapter = 1, Source = PracticeClause.Whole, Use = PracticeUse.Vitality,
            Fraction = .5f, Residue = 2
        }, "Cultiway.Practice.Vitality");
        var whole = KillAbsorb.Teaching.Value.Clause;
        KillAbsorb.Variants =
        [
            (whole with { Use = PracticeUse.Incubate, Species = "skeleton", Brood = 1 }, "Cultiway.Practice.Ossuary"),
            (whole with { Use = PracticeUse.Incubate, Species = "beetle", Brood = 4, SharedHarm = .4f }, "Cultiway.Practice.Nest"),
            (whole with { Use = PracticeUse.Digest }, "Cultiway.Practice.Devour")
        ];
    }

    private static void ConfigureKingdomFortune()
    {
        KingdomFortune.Semantics = SemanticDescriptor.Of(
            CultivationSemantics.Role.Cultivation,
            CultivationSemantics.Path.FortuneCultivation,
            CultivationSemantics.Resource.Fortune,
            SkillSemantics.Element.Pos);
        KingdomFortune.TriggerKinds = CultivationTriggerKind.TimedTick;
        KingdomFortune.ResourceInputs = [CultivationResources.RoleFortune];
        KingdomFortune.CanCultivate = actor =>
        {
            if (!actor.HasCultisys<Xian>()) return false;
            Actor unit = actor.Base;
            return unit.kingdom != null && unit.kingdom.king == unit ||
                   unit.city != null && unit.city.leader == unit;
        };
        KingdomFortune.GetMethodMultiplier = actor =>
        {
            Actor unit = actor.Base;
            if (unit.kingdom != null && unit.kingdom.king == unit) return 1f;
            return unit.city != null && unit.city.leader == unit ? 0.5f : 0f;
        };
        KingdomFortune.GetSelectionScore = _ => 8f;
        KingdomFortune.Execute = ExecuteKingdomFortune;
    }

    /// <summary>把共同的主动触发、选址 Job、倍率和结算入口写入一个环境修炼资产。</summary>
    private static void ConfigureEnvironmentalMethod(
        CultivateMethodAsset method,
        SemanticDescriptor semantics,
        CultivationEnvironmentRule rule)
    {
        method.Semantics = semantics;
        method.TriggerKinds = CultivationTriggerKind.ActiveTick;
        method.CanCultivate = HasXianCultisys;
        method.EnvironmentRule = rule;
        method.ResourceInputs = rule.Resource == null
            ? Array.Empty<CultivationResourceAsset>()
            : [rule.Resource];
        method.GetMethodMultiplier = rule.ResolveMultiplier;
        method.GetSelectionScore = actor => ResolveEnvironmentalSelectionScore(actor, rule);
        method.GetBehaviourJobId = _ => ActorJobs.EnvironmentalCultivator.id;
        method.Execute = ExecuteEnvironmentalCultivation;
    }

    /// <summary>按灵根组成、附近最佳地点和时代匹配计算自然修炼方式的生成分数。</summary>
    internal static float ResolveEnvironmentalSelectionScore(
        ActorExtend actor,
        CultivationEnvironmentRule rule, float? surveyed = null)
    {
        float similarity = 0f;
        if (actor.HasElementRoot())
        {
            ref ElementRoot root = ref actor.GetElementRoot();
            similarity = ElementRootAffinityResolver.ResolveCompositionSimilarity(root, rule.TargetComposition);
        }

        float quality = surveyed ?? CultivationEnvironmentService.ResolveBestNearbyQuality(actor, rule);
        float eraMatch = Mathf.Clamp01(rule.GetEraMatch?.Invoke(actor) ?? 0f);
        return 0.5f + similarity * 4f + quality * 5f + eraMatch * 2f;
    }

    /// <summary>雷霆淬体只按雷灵根组成相似度和综合强度选择，不受附近环境或时代影响。</summary>
    private static float ResolveThunderSelectionScore(ActorExtend actor)
    {
        if (!actor.HasElementRoot()) return 0.5f;
        ref ElementRoot root = ref actor.GetElementRoot();
        float similarity = ElementRootAffinityResolver.ResolveCompositionSimilarity(
            root,
            ElementComposition.Static.Lightning);
        float strength = ElementRootAffinityResolver.ResolveStrengthFactor(root);
        return 0.5f + similarity * 4f + strength * 2f;
    }

    /// <summary>无建筑地块视为露天地点。</summary>
    private static float ResolveOutdoorQuality(ActorExtend _, WorldTile tile)
    {
        return tile.hasBuilding() ? 0f : 1f;
    }

    /// <summary>相合时代增强日月光照，其他时代仍有自然昼夜和月相。</summary>
    private static float ResolveEraMultiplier(string eraId)
    {
        return IsCurrentEra(eraId) ? 1.45f : 1f;
    }

    /// <summary>角色无法抵达露天地点时再施加一次 0.35 的室内回退系数。</summary>
    private static float ResolveOutdoorFallback(float quality)
    {
        return quality > 0f ? 1f : 0.35f;
    }

    /// <summary>判断当前 WorldBox 时代是否与指定资产 ID 相同。</summary>
    private static bool IsCurrentEra(string eraId)
    {
        return World.world?.era_manager?.getCurrentAge()?.id == eraId;
    }

    private static bool HasXianCultisys(ActorExtend actor)
    {
        return actor.HasCultisys<Xian>();
    }

    /// <summary>按环境规则的修炼资源、倍率和当前地块完成一次环境修炼。</summary>
    [Hotfixable]
    private static void ExecuteEnvironmentalCultivation(in CultivationTriggerContext context)
    {
        ActorExtend actor = context.Practitioner;
        var book = actor.GetMainCultibook();
        var method = context.Plan.Method ?? book.GetCultivateMethod();
        Meditate(in context, method, context.Plan.Method != null
            ? context.Plan.Efficiency : CultivationEfficiencyResolver.Resolve(actor, book, method));
    }

    /// <summary>执行一次选定的途径，支取一次，按实际途径记录实践和环境代价。</summary>
    private static void Meditate(in CultivationTriggerContext context, CultivateMethodAsset method,
        CultivationEfficiencyResult efficiency)
    {
        var rule = method.EnvironmentRule;
        var price = context.Plan.Method == method ? context.Plan.Price : rule?.ResourcePerWakan ?? 1f;
        var resource = context.Plan.Source ?? rule?.Resource ?? CultivationResources.WorldWakan;
        var result = SettleMeditation(in context, efficiency, resource, price, out float requested);
        Testing.SimulationLab.Active?.PracticeTime(context.Practitioner, method, context.ElapsedSeconds / TimeScales.SecPerDay,
            result.WakanGained, context.Plan.Book);
        GrowthOutlook.Record(context.Practitioner, method, result.WakanGained,
            context.ElapsedSeconds / TimeScales.SecPerDay);
        RecordSettledPractice(in context, method, efficiency, requested, result);
        if (result.WakanGained <= 0) return;
        var actor = context.Practitioner;
        if (actor.Base.asset.civ && method == actor.GetMainCultibook()?.GetCultivateMethod())
            Autonomy.WorkClock.Remember(actor.Base, method);
        if (rule?.Reserve is { } reserve)
        {
            if (resource == reserve)
                Testing.SimulationLab.Active?.Session.Add("segments.refined", result.ResourceSpent);
            else if (reserve.Store != null)
            {
                float retained = reserve.Store(actor, Math.Min(result.ResourceSpent * Math.Clamp(rule.Retain, 0, 1),
                    Math.Max(0, result.ResourceSpent - result.WakanGained - result.Shared)));
                Testing.SimulationLab.Active?.Session.Add("segments.held", retained);
            }
        }
        rule?.AfterSettlement?.Invoke(in context, rule.ResolveQuality(actor,actor.Base.current_tile),result);
        if (method.Handles(CultivationTriggerKind.HeavenlyLightningDamage)) TrySummonHeavenlyLightning(in context);
    }

    /// <summary>普通吐纳固定按一倍方式倍率结算，并在主动修炼时按灵根资质尝试引来天雷。</summary>
    [Hotfixable]
    private static void ExecuteThunderTempering(in CultivationTriggerContext context)
    {
        if (context.Trigger == CultivationTriggerKind.HeavenlyLightningDamage)
        {
            ApplyHeavenlyLightningReward(in context);
            return;
        }

        ExecuteEnvironmentalCultivation(in context);
    }

    /// <summary>按灵根综合强度和雷元素八维相似度计算泊松引雷概率，并生成真实原版天雷。</summary>
    private static void TrySummonHeavenlyLightning(in CultivationTriggerContext context)
    {
        ActorExtend actor = context.Practitioner;
        if (context.ElapsedSeconds <= 0f || actor?.Base?.current_tile == null || !actor.HasElementRoot()) return;

        ref ElementRoot root = ref actor.GetElementRoot();
        float strengthFactor = ElementRootAffinityResolver.ResolveStrengthFactor(root);
        float similarity = ElementRootAffinityResolver.ResolveCompositionSimilarity(
            root,
            ElementComposition.Static.Lightning);
        float rate = Mathf.Min(
            ThunderMaximumRate,
            ThunderBaseRate * strengthFactor * Mathf.Pow(similarity, 4f));
        // 原版一年六十秒，保留其每月暴露量。实际落雷仍按原版物理推进。
        float probability = 1f - Mathf.Exp(-rate * context.ElapsedSeconds / TimeScales.CalendarRatio);
        if (probability <= 0f || !Fortune.Chance(actor, FortuneUse.Practice, probability)) return;

        PatchLightning.ExecuteTrackedSkyLightning(
            actor.Base.data.id,
            () => MapBox.spawnLightningSmall(actor.Base.current_tile, 0.25f, null));
    }

    /// <summary>只按实际雷击伤害占生命上限的比例奖励灵气，并始终记录幸存淬体实践。</summary>
    private static void ApplyHeavenlyLightningReward(in CultivationTriggerContext context)
    {
        ActorExtend actor = context.Practitioner;
        if (actor?.Base == null || !actor.Base.isAlive() || context.ActualDamage <= 0f ||
            context.ReferenceMaxHealth <= 0f) return;

        CultibookAsset cultibook = actor.GetMainCultibook();
        CultivationEfficiencyResult efficiency =
            CultivationEfficiencyResolver.Resolve(actor, cultibook, ThunderTempering);
        float damageRatio = Mathf.Clamp01(context.ActualDamage / context.ReferenceMaxHealth);
        float maximum = Mathf.Max(0f, actor.Base.stats[BaseStatses.MaxWakan.id]);
        float requested = maximum * ThunderWakanRewardRatio * damageRatio * efficiency.AptitudeMultiplier;
        float gain = CultivationSettlementService.GainWakan(actor, requested);
        RecordExternal(actor, cultibook?.GetCultivateMethod(), gain);

        // 天雷淬体的事实不依赖当前灵气是否已满；一次等生命上限的有效雷伤折算为一月实践。
        RecordPractice(actor, ThunderTempering, damageRatio * efficiency.AptitudeMultiplier);
    }

    /// <summary>按当前环境质量施加地火淬体的真实火焰伤害。</summary>
    private static void ApplyEarthFireRisk(
        in CultivationTriggerContext context,
        float quality,
        CultivationSettlementResult _)
    {
        ApplyEnvironmentalDamage(in context, quality, EarthFireMonthlyDamageRatio,
            ElementComposition.Static.Fire);
    }

    /// <summary>按当前环境质量施加寒域凝神的真实寒冷伤害。</summary>
    private static void ApplyColdRisk(
        in CultivationTriggerContext context,
        float quality,
        CultivationSettlementResult _)
    {
        ApplyEnvironmentalDamage(in context, quality, ColdMonthlyDamageRatio,
            ElementComposition.Static.Ice);
    }

    /// <summary>把逐月危险按本次经过时间折算后送入统一元素伤害结算。</summary>
    private static void ApplyEnvironmentalDamage(
        in CultivationTriggerContext context,
        float quality,
        float monthlyRatio,
        ElementComposition composition)
    {
        if (quality <= 0f || context.ElapsedSeconds <= 0f || !context.Practitioner.Base.isAlive()) return;
        float maximum = Mathf.Max(0f, context.Practitioner.Base.getMaxHealth());
        float damage = maximum * monthlyRatio * quality * context.ElapsedSeconds / TimeScales.SecPerMonth;
        if (damage <= 0f) return;
        context.Practitioner.GetHit(damage, ref composition, null, AttackType.Other);
    }

    [Hotfixable]
    private static void ExecuteActiveMeditation(in CultivationTriggerContext context)
    {
        if (context.Plan.Method != null)
        {
            Meditate(in context,context.Plan.Method,context.Plan.Efficiency);
            return;
        }
        ActorExtend actor = context.Practitioner;
        CultibookAsset cultibook = actor.GetMainCultibook();
        CultivateMethodAsset method = cultibook?.GetCultivateMethod() ?? Standard;
        CultivationEfficiencyResult efficiency = CultivationEfficiencyResolver.Resolve(actor, cultibook, method);
        bool purification = context.Activity == CultivationActivityKind.PlantPurification;
        CultivationSettlementResult result = SettleMeditation(in context, efficiency,
            purification ? CultivationResources.TileDirtyWakan : CultivationResources.WorldWakan,
            purification ? ContentSetting.DirtyWakanToWakanRatio : 1f, out float requested);

        RecordSettledPractice(in context, method, efficiency, requested, result);
    }

    /// <summary>按实际地块、经过时间和原兑换率结算，凝神只提高主动吐纳的速率。</summary>
    /// <param name="context">本次实际修炼触发。</param>
    /// <param name="efficiency">原功法和灵根的效率。</param>
    /// <param name="resource">本次使用的实际地块资源。</param>
    /// <param name="resourcePerWakan">兑换一点灵气所消耗的地块资源量。</param>
    /// <param name="requested">本次受容量和供给限制之前的请求量。</param>
    private static CultivationSettlementResult SettleMeditation(in CultivationTriggerContext context,
        CultivationEfficiencyResult efficiency, CultivationResourceAsset resource, float resourcePerWakan, out float requested)
    {
        ActorExtend actor = context.Practitioner;
        WorldTile tile = actor.Base.current_tile;
        var resourceContext = new CultivationResourceContext(actor, tile.x, tile.y, CultivationField.Radius(actor));
        if (Testing.SimulationLab.Active != null)
            Testing.SimulationLab.Active.Supply(actor.Base, resource);
        float available = resource.GetAvailable(in resourceContext);

        bool active = context.Trigger == CultivationTriggerKind.ActiveTick &&
            context.Activity is CultivationActivityKind.Meditation or CultivationActivityKind.EnvironmentalMeditation;
        float bonus = 0f;
        bool focused = false;
        if (active && CombatStatusEffects.TryGetActiveStatus(actor.Base, StatusEffects.CultivationFocus, out var focus))
        {
            focused = true;
            if (focus.TryGetComponent(out StatusOverwriteStats stats) && stats.stats != null)
                bonus = Mathf.Clamp01(stats.stats[BaseStatses.MeditationFocus.id]);
        }
        // 标准与环境主动修炼均按每月六份吐纳折算。植物净化、战斗等触发仍沿用自己的计量。
        var rule = context.Plan.Method?.EnvironmentRule;
        float baseline = PracticeQuote.Flow(available, resourcePerWakan, efficiency.FinalMultiplier,
            active ? context.ElapsedSeconds / TimeScales.SecPerMonth : 1f / 6,
            rule?.Concentration > 0 && resource == rule.Resource);
        requested = baseline * (1f + bonus);
        // 只改变本次兑换率和可得上限。原料预算、真实余量和人物容量仍由结算服务决定。
        if (Testing.SimulationLab.Active != null)
        {
            float factor = Testing.SimulationLab.Rate("gain", actor.Base);
            requested *= factor;
            resourcePerWakan /= factor;
        }
        var result = CultivationSettlementService.ConvertToWakan(actor, resource, requested, resourcePerWakan,
            tile.x, tile.y, resourceContext.Radius, active ? context.ElapsedSeconds / TimeScales.SecPerDay : 0,
            active ? context.Plan.Book : null);
        if (active) CultivationField.Draw(tile, resource, result.ResourceSpent);
        if (result.WakanGained > 0) Autonomy.PersonalPlans.Main.Advanced(actor.Base, Autonomy.GrowthPath.Xian);
        Testing.SimulationLab.Active?.Settled(actor, resource, available, requested, result);
        if (active && !focused && context.RemainingActivitySeconds > 0f && result.WakanGained > 0f)
            ActionSimulation.TryMeditationFocus(in context, tile, (available - result.ResourceSpent) / resourcePerWakan, baseline);
        return result;
    }


    [Hotfixable]
    private static void ExecuteBattleCultivation(in CultivationTriggerContext context)
    {
        if (context.ActualDamage <= 0f || context.ReferenceMaxHealth <= 0f) return;
        ActorExtend actor = context.Practitioner;
        CultibookAsset cultibook = actor.GetMainCultibook();
        CultivationEfficiencyResult efficiency =
            CultivationEfficiencyResolver.Resolve(actor, cultibook, BattleCultivate);
        float threat = ResolveThreat(context.PractitionerPower, context.OpponentPower);
        float damageRatio = Mathf.Max(0f, context.ActualDamage / context.ReferenceMaxHealth);
        float gainRatio = context.Trigger == CultivationTriggerKind.DamageDealt
            ? BattleOutgoingWakanRatio
            : BattleIncomingWakanRatio;
        float maximum = Mathf.Max(0f, actor.Base.stats[BaseStatses.MaxWakan.id]);
        float requested = maximum * gainRatio * damageRatio * threat * efficiency.FinalMultiplier;
        float gain = CultivationSettlementService.GainWakan(actor, requested);
        RecordExternal(actor, cultibook?.GetCultivateMethod(), gain);

        // 一次对同战力目标造成其生命上限总量的实际伤害，折算为一月有效战斗修炼。
        float effectiveMonths = damageRatio * threat * efficiency.FinalMultiplier;
        RecordPractice(actor, BattleCultivate, effectiveMonths);
    }

    [Hotfixable]
    private static void ExecuteKillAbsorption(in CultivationTriggerContext context)
    {
        if (context.Trigger == CultivationTriggerKind.Kill)
        {
            ExecuteKillClaim(in context);
            return;
        }

        ActorExtend actor = context.Practitioner;
        CultibookAsset cultibook = actor.GetMainCultibook();
        CultivationEfficiencyResult efficiency = CultivationEfficiencyResolver.Resolve(actor, cultibook, KillAbsorb);
        float maximum = Mathf.Max(0f, actor.Base.stats[BaseStatses.MaxWakan.id]);
        float monthlyLimit = maximum * KillMonthlyWakanRatio * efficiency.FinalMultiplier;
        float requested = monthlyLimit * context.ElapsedSeconds / TimeScales.SecPerMonth;
        CultivationSettlementResult result = CultivationSettlementService.ConvertToWakan(
            actor,
            CultivationResources.PersonalDirtyWakan,
            requested,
            ContentSetting.DirtyWakanToWakanRatio);
        RecordSettledPractice(in context, KillAbsorb, efficiency, requested, result);
    }

    private static void ExecuteKillClaim(in CultivationTriggerContext context)
    {
        ActorExtend actor = context.Practitioner;
        float claimFactor = Mathf.Min(1f, ResolveThreat(context.PractitionerPower, context.OpponentPower));
        float effectiveMonths = claimFactor;
        float personalCapacity = CultivationResources.GetPersonalDirtyWakanCapacity(actor);
        float room = Mathf.Max(0f, personalCapacity - CultivationResources.GetPersonalDirtyWakan(actor));
        float requested = Mathf.Min(CultivationResources.DeathDirtyWakanYield * claimFactor, room);
        if (requested > 0f)
        {
            var resourceContext = new CultivationResourceContext(actor, context.TileX, context.TileY);
            float claimed = CultivationResources.TileDirtyWakan.WithdrawUpTo(in resourceContext, requested);
            float absorbed = CultivationResources.AddPersonalDirtyWakan(actor, claimed);
            effectiveMonths += absorbed / CultivationResources.DeathDirtyWakanYield;
        }

        RecordPractice(actor, KillAbsorb, effectiveMonths);
    }

    [Hotfixable]
    private static void ExecuteKingdomFortune(in CultivationTriggerContext context)
    {
        ActorExtend actor = context.Practitioner;
        CultibookAsset cultibook = actor.GetMainCultibook();
        CultivationEfficiencyResult efficiency =
            CultivationEfficiencyResolver.Resolve(actor, cultibook, KingdomFortune);
        float maximum = Mathf.Max(0f, actor.Base.stats[BaseStatses.MaxWakan.id]);
        float monthlyLimit = maximum * FortuneMonthlyWakanRatio * efficiency.FinalMultiplier;
        float requested = monthlyLimit * context.ElapsedSeconds / TimeScales.SecPerMonth;
        CultivationSettlementResult result = CultivationSettlementService.ConvertToWakan(
            actor,
            CultivationResources.RoleFortune,
            requested,
            1f);
        RecordSettledPractice(in context, KingdomFortune, efficiency, requested, result);
    }

    private static float ResolveThreat(float practitionerPower, float opponentPower)
    {
        return Mathf.Clamp(Mathf.Pow(2f, (opponentPower - practitionerPower) * 0.5f), 0.25f, 4f);
    }

    /// <summary>按经过时间、修炼效率和实际灵气结算完成率换算标准有效修炼月数。</summary>
    private static void RecordSettledPractice(
        in CultivationTriggerContext context,
        CultivateMethodAsset method,
        CultivationEfficiencyResult efficiency,
        float requestedWakan,
        CultivationSettlementResult settlement)
    {
        if (context.ElapsedSeconds <= 0f) return;
        if (context.Trigger == CultivationTriggerKind.TimedTick)
            RecordExternal(context.Practitioner, method, settlement.WakanGained);
        if (settlement.WakanGained <= 0f || requestedWakan <= 0f)
        {
            if (method.Course == null && context.Trigger == CultivationTriggerKind.ActiveTick && ManualTraining.CanStudy(context.Practitioner))
                ManualTraining.Practice(context.Practitioner, context.ElapsedSeconds / TimeScales.SecPerMonth, method, context.Plan.Book);
            return;
        }
        float completion = Mathf.Clamp01(settlement.WakanGained / requestedWakan);
        if (method.Course is { } rhythm)
        {
            using var lesson=new Ways.Lesson(context.Practitioner,method);
            rhythm.Receive(context.Practitioner, method, context.ElapsedSeconds / TimeScales.SecPerDay * completion,
                settlement.WakanGained, rhythm.Source(context.Practitioner.Base.current_tile));
        }
        float effectiveMonths = context.ElapsedSeconds / TimeScales.SecPerMonth *
                                efficiency.FinalMultiplier * completion;
        if (context.Activity == CultivationActivityKind.PlantPurification)
            Crafting.PlantEvolution.Record(context.Practitioner.Base,
                effectiveMonths * Testing.SimulationLab.Rate("growth", context.Practitioner.Base));
        RecordPractice(context.Practitioner, method, effectiveMonths, context.Plan.Book);
    }

    /// <summary>非静坐只记录实得，不生成额外工时或二次入账。</summary>
    internal static void RecordExternal(ActorExtend actor, CultivateMethodAsset method, float gained)
    {
        if (gained <= 0 || method == null) return;
        GrowthOutlook.Record(actor, method, gained, 0);
        Testing.SimulationLab.Active?.Session.Add("training.external." + method.id, gained);
    }

    /// <summary>把统一量纲的实践归入修炼方式，并冻结本次实践对应的元素暴露。</summary>
    internal static void RecordPractice(
        ActorExtend actor,
        CultivateMethodAsset method,
        float effectiveMonths, CultibookAsset operated = null)
    {
        if (actor == null || method == null || effectiveMonths <= 0f) return;
        ElementComposition? exposure = TryResolvePracticeExposure(method, out ElementComposition composition)
            ? composition
            : null;
        // 旧人物可能先进入冥想，再补齐修炼记录。仅在确有收益时创建。
        ref CultivationPracticeState state = ref actor.GetOrAddComponent<CultivationPracticeState>();
        float credit = effectiveMonths * Testing.SimulationLab.Rate("practice", actor.Base);
        state.Record(method.id, credit, exposure);
        ManualTraining.Practice(actor, credit, method, operated);
        actor.MarkSemanticProfileDirty();
    }

    /// <summary>优先使用环境规则的精确组成，否则从修炼方式语义解析八维元素暴露。</summary>
    private static bool TryResolvePracticeExposure(
        CultivateMethodAsset method,
        out ElementComposition composition)
    {
        composition = method.EnvironmentRule?.TargetComposition ?? default;
        float total = 0f;
        for (var i = 0; i < ElementIndex.Count; i++) total += Mathf.Max(0f, composition[i]);
        if (total > 0.0001f) return true;
        return ElementSemanticProfileService.TryResolveComposition(method.Semantics, out composition);
    }
}
