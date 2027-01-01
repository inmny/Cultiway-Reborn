using System.Globalization;
using Cultiway.Abstract;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Artifacts.ActiveAbilities;
using Cultiway.Content.Artifacts.Baibao;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Content.YaoBeasts;
using Cultiway.Content.Sects;
using Cultiway.Content.UI.CreatureInfoPages;
using Cultiway.Content.UI.Railways;
using Cultiway.Content.UI.Atlas;
using Cultiway.Content.UI.Territories;
using Cultiway.Content.UI.VillageDuties;
using Cultiway.Content.UI.KingdomPolicies;
using Cultiway.Content.VillageDuties;
using Cultiway.Content.Utils;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.WorldTools;
using Cultiway.Patch;
using Cultiway.UI;
using Cultiway.UI.CreatureInfoPages;
using Cultiway.UI.Components;
using Cultiway.Content.Const;
using Cultiway.UI.Prefab;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using NeoModLoader.General;
using UnityEngine;

namespace Cultiway.Content.UI;

[Dependency(typeof(GodPowers), typeof(BaseStatses))]
public class Manager : ICanInit
{
    private const string WanfaPavilionIcon = "cultiway/icons/world_tools/iconWanfaPavilion";
    private const string DiliujiangIcon = "cultiway/icons/world_tools/iconDiliujiang";
    private const string ElementRootRainIcon = "cultiway/icons/world_tools/iconElementRootRain";
    private const string CharacterPanelStaminaTitle = "Cultiway.UI.CharacterPanel.Stamina";
    private const string CharacterPanelStaminaDescription = "Cultiway.UI.CharacterPanel.Stamina Description";
    private const string CharacterPanelWakanTitle = "Cultiway.UI.CharacterPanel.Wakan";
    private const string CharacterPanelWakanDescription = "Cultiway.UI.CharacterPanel.Wakan Description";
    private const string CharacterPanelSpiritTitle = "Cultiway.UI.CharacterPanel.Spirit";
    private const string CharacterPanelSpiritDescription = "Cultiway.UI.CharacterPanel.Spirit Description";
    private const string CharacterPanelVigorTitle = "Cultiway.UI.CharacterPanel.Vigor";
    private const string CharacterPanelVigorDescription = "Cultiway.UI.CharacterPanel.Vigor Description";

    public static Manager Instance { get; private set; }
    public PowerButton BaibaoArchiveButton { get; private set; }
    public PowerButton BaibaoGrantButton { get; private set; }
    public PowerButton UpgradeRainButton { get; private set; }
    public PowerButton ElementRootRainButton { get; private set; }

    private PowerButton _magicWebButton;
    private PowerButton _wanfaPavilionButton;

    public void Init()
    {
        Instance = this;
        Cultiway.UI.Manager.BindPowerTitles();
        WindowRegionName.CreateAndInit(WindowRegionName.Id, WindowRegionName.WindowSize);
        TerritoryNameLayer.Initialize();
        ConversationLayer.Initialize();
        PatchMapBox.RegisterActionOnClearWorld(WorldAtlas.ClearWorldState);
        var atlas = PowerButtonCreator.CreateSimpleButton("Cultiway.Atlas.Title", WorldAtlas.Toggle,
            SpriteTextureLoader.getSprite("ui/icons/iconZones"));
        UiTooltip.Set(atlas.gameObject, LocalizedTextManager.getText("Cultiway.Atlas.Title"),
            LocalizedTextManager.getText("Cultiway.Atlas.Help"));
        Cultiway.UI.Manager.AddButton(TabButtonType.OTHERS, PowerTabSections.WorldTools, 150, "world.tools.atlas", atlas);
        PatchMapBox.RegisterActionOnClearWorld(WindowRegionName.ClearWorldState);
        PatchMapBox.RegisterActionOnClearWorld(TerritoryNameLayer.ClearWorldState);
        PatchMapBox.RegisterActionOnClearWorld(WindowRailwayInfo.ClearWorldState);
        WindowRailwayInfo.CreateAndInit(WindowRailwayInfo.Id, WindowRailwayInfo.WindowSize);
        WindowNewCreatureInfo.RegisterPage(CreatureInfoSection.Relations, nameof(RailwayPage), a => a.asset == Actors.Train,
            RailwayPage.Setup, RailwayPage.Show, _ => LocalizedTextManager.getText("Cultiway.Railways.Title"));
        WindowVillageDuties.CreateAndInit(WindowVillageDuties.Id, WindowVillageDuties.WindowSize);
        Organizations.WindowAssociations.CreateAndInit(Organizations.WindowAssociations.Id, CivicBook.Size);
        PatchMapBox.RegisterActionOnClearWorld(Organizations.WindowAssociations.ClearWorldState);
        PatchMapBox.RegisterActionOnClearWorld(WindowVillageDuties.ClearWorldState);
        WindowSimulationLab.CreateAndInit(WindowSimulationLab.Id, new Vector2(500, 288));
        var laboratory = PowerButtonCreator.CreateSimpleButton("Cultiway.Lab.Title",
            () => ScrollWindow.showWindow(WindowSimulationLab.Id), CivicArt.Icon("clock"));
        Cultiway.UI.Manager.AddButton(TabButtonType.DEBUG, PowerTabSections.DebugMain, 50, "debug.simulation", laboratory);
        WindowMemorial.CreateAndInit(WindowMemorial.Id, UiInk.Size(UiVolume.Portrait));
        WindowChronicle.CreateAndInit(WindowChronicle.Id, new Vector2(566, 322));
        var chronicle = PowerButtonCreator.CreateSimpleButton("Cultiway.Chronicle.Title", () => WindowChronicle.Open(),
            CivicArt.Icon("book"));
        Cultiway.UI.Manager.AddButton(TabButtonType.WORLD, PowerTabSections.WorldTools, 165, "world.tools.history", chronicle);
        WindowPotionSocieties.CreateAndInit(WindowPotionSocieties.Id, new Vector2(566, 322));
        var societies = PowerButtonCreator.CreateSimpleButton("Cultiway.Potion.Directory", () => WindowPotionSocieties.Open(),
            UiResources.GetSprite(Cultiway.Content.Systems.Render.PotionDropRenderSystem.Flask));
        Cultiway.UI.Manager.AddButton(TabButtonType.WORLD, PowerTabSections.WorldTools, 166, "world.tools.potions", societies);
        WindowDayLength.CreateAndInit(WindowDayLength.Id, new Vector2(320, 240));
        var clock = PowerButtonCreator.CreateSimpleButton("Cultiway.Civic.Clock", () => ScrollWindow.showWindow(WindowDayLength.Id),
            CivicArt.Icon("clock"));
        UiTooltip.Set(clock.gameObject, CivicArt.T("Clock"), WindowKingdomPolicies.T("DayHint"));
        Cultiway.UI.Manager.AddButton(TabButtonType.WORLD, PowerTabSections.WorldTools, 160, "world.tools.clock", clock);
        WindowKingdomPolicies.CreateAndInit(WindowKingdomPolicies.Id, WindowKingdomPolicies.WindowSize);
        PatchMapBox.RegisterActionOnClearWorld(WindowKingdomPolicies.ClearWorldState);
        WindowNewCreatureInfo.RegisterPage(CreatureInfoSection.Relations, nameof(VillageMilitaryPage), VillageDutyService.IsResident,
            VillageMilitaryPage.Setup, VillageMilitaryPage.Show, _ => WindowVillageDuties.T("Personnel"));
        WindowNewCreatureInfo.ReadProfile = ActorProfileReader.Read;
        ActorPortraitStage.ReadAttendants = ActorProfileReader.ReadAttendants;
        ActorPortraitStage.CarrierFrame = (body, owner, phase) => CreationInspection.CarrierFrame(body, owner, phase);
        ActorJournal.Register();
        PatchMapBox.RegisterActionOnClearWorld(WindowNewCreatureInfo.ClearWorldState);
        WindowNewCreatureInfo.RegisterPage(CreatureInfoSection.Practice, nameof(PotionPage),
            a => a.asset.civ && !a.isBaby() || ExternalPotions.PotionWorld.Get(a)?.Wild == true, PotionPage.Setup, PotionPage.Show, _ => "Cultiway.Potion.Title".Localize());
        WindowNewCreatureInfo.RegisterPage(CreatureInfoSection.Practice, nameof(CultisysOverviewPage),
            a => Cultisyses.HasAnyCultisys(ResolveDisplayActor(a).GetExtend()),
            CultisysOverviewPage.Setup, CultisysOverviewPage.Show);
        JournalInspection.RegisterRealm(nameof(Xian), XianLevels.QiRefinement, nameof(QiRefinementPage),
            "cultiway/ui/realm_pages/qi_refinement_base", a => a.HasComponent<QiRefinementState>(), QiRefinementPage.Setup, QiRefinementPage.Show);
        JournalInspection.RegisterRealm(nameof(Xian), XianLevels.XianBase, nameof(XianBasePage),
            "cultiway/ui/realm_pages/foundation_base", a => a.HasComponent<XianBase>(), XianBasePage.Setup, XianBasePage.Show);
        JournalInspection.RegisterRealm(nameof(Xian), XianLevels.Jindan, nameof(JindanPage),
            "cultiway/ui/realm_pages/jindan_base", a => a.HasComponent<Jindan>(), JindanPage.Setup, JindanPage.Show);
        JournalInspection.RegisterRealm(nameof(Xian), XianLevels.Yuanying, nameof(YuanyingPage),
            "cultiway/ui/realm_pages/yuanying_base", a => a.HasComponent<Yuanying>() || a.HasComponent<YuanyingSeed>(), YuanyingPage.Setup, YuanyingPage.Show);
        JournalInspection.RegisterRealm(nameof(Xian), XianLevels.Huashen, nameof(YuanshenPage),
            "cultiway/ui/realm_pages/yuanying_base", a => a.HasComponent<Yuanshen>(), YuanshenPage.Setup, YuanshenPage.Show);
        WindowNewCreatureInfo.RegisterPage(CreatureInfoSection.Practice, nameof(YaoPage), a => a.GetExtend().HasCultisys<Yao>(),
            YaoPage.Setup, YaoPage.Show, _ => "Cultiway.YaoPage.Title".Localize());
        PatchMapBox.RegisterActionOnClearWorld(WindowYaoOrganEditor.ClearWorldState);
        WindowYaoOrganEditor.CreateAndInit(WindowYaoOrganEditor.Id, WindowYaoOrganEditor.WindowSize);
        WindowNewCreatureInfo.RegisterPage(CreatureInfoSection.Practice, nameof(CultibookPage), a => a.GetExtend().HasCultibook(), CultibookPage.Setup, CultibookPage.Show, layout: CreaturePageLayout.Spread);
        WindowNewCreatureInfo.RegisterPage(CreatureInfoSection.Items, nameof(ElixirPage), a => a.GetExtend().HasMaster<ElixirAsset>(), ElixirPage.Setup, ElixirPage.Show);
        WindowNewCreatureInfo.RegisterPage(CreatureInfoSection.Relations, nameof(SectPage), a => a.GetExtend().sect != null, SectPage.Setup, SectPage.Show);
        WindowNewCreatureInfo.RegisterPage(CreatureInfoSection.Items, nameof(ArtifactPage),
            a => a.GetExtend().HasEquippedArtifacts(),
            ArtifactPage.Setup, ArtifactPage.Show, ArtifactPage.GetTitle);
        CharacterPanelExtensions.RegisterProgressBar("cultiway_stamina",
            a => !a.asset.force_hide_stamina,
            ReadStaminaPanelValue);
        CharacterPanelExtensions.RegisterProgressBar("cultiway_wakan",
            a => ResolveDisplayActor(a).GetExtend().HasCultisys<Xian>(),
            ReadWakanPanelValue);
        CharacterPanelExtensions.RegisterProgressBar("cultiway_spirit",
            a => a.GetExtend().HasCultisys<Magic>(),
            ReadSpiritPanelValue);
        CharacterPanelExtensions.RegisterProgressBar("cultiway_vigor",
            a => a.GetExtend().HasCultisys<Knight>(),
            ReadVigorPanelValue);
        ControlledTaskCommandPalette.NearbyWeapon = Combat.GroundWeaponService.Nearest;
        ControlledTaskCommandPalette.PickUp = Combat.GroundWeaponService.Exchange;
        ControlledActiveAbilityBar.ReadEffect = Combat.SkillV4.WorldSpellCast.RemainingEffect;
        ControlledQuickChoice.Classify = handle => handle.ProviderId switch
        {
            ArtifactActiveAbilityProvider.ProviderId => ControlledQuickChoice.Group.Artifact,
            KnightCombat.KnightTechniqueAbilityProvider.ProviderId => ControlledQuickChoice.Group.Weapon,
            TalismanActiveAbilityProvider.ProviderId or MagicScrollActiveAbilityProvider.ProviderId => ControlledQuickChoice.Group.Paper,
            _ => ControlledQuickChoice.Group.None,
        };
        ControlledQuickChoice.SourceImage = (actor, handle) =>
            handle.ProviderId == KnightCombat.KnightTechniqueAbilityProvider.ProviderId && actor.getWeaponAsset() is { } weapon
                ? Combat.EquippedWeaponVisualService.ResolveSprite(actor, weapon)
                : handle.Source.TryGetComponent(out SpecialItem item) ? item.GetSprite() : null;
        CharacterPanelExtensions.Realm = ActorProfileReader.Realm;
        CharacterPanelExtensions.Shield = ActorProfileReader.Shield;
        CharacterPanelExtensions.RegisterProgressBar("cultiway_mana",
            a => a.GetExtend().HasCultisys<Magic>(),
            a => new CharacterPanelProgressBarState(a.getMana(), a.getMaxMana(), "ui/icons/iconMana",
                "Cultiway.CultisysTooltip.Resource.Mana", fillColor: UiTheme.Current.Journal.Mana));

        var wakan = PowerButtonCreator.CreateSimpleButton("Cultiway.Atlas.Wakan",
            () => WorldAtlas.Open(WorldAtlas.Layer.Wakan), SpriteTextureLoader.getSprite("cultiway/icons/iconWakan"));
        UiTooltip.Set(wakan.gameObject, LocalizedTextManager.getText("Cultiway.Atlas.Wakan"), LocalizedTextManager.getText("Cultiway.Atlas.WakanHint"));
        Cultiway.UI.Manager.AddButton(TabButtonType.WORLD, PowerTabSections.WorldWakan, 100, "Cultiway.UI.WindowWorldWakan", wakan);
        Cultiway.UI.Manager.AddButton(TabButtonType.RACE, PowerTabSections.RaceMain, 100,
            GodPowers.EasternHuman.id,
            PowerButtonCreator.CreateGodPowerButton(
                GodPowers.EasternHuman.id,
                SpriteTextureLoader.getSprite("cultiway/icons/races/iconEasternHuman")
            )
        );
        Cultiway.UI.Manager.AddButton(TabButtonType.RACE, PowerTabSections.RaceMain, 200,
            GodPowers.Gui.id,
            PowerButtonCreator.CreateGodPowerButton(
                GodPowers.Gui.id,
                SpriteTextureLoader.getSprite("cultiway/icons/races/iconGui")
            )
        );
        Cultiway.UI.Manager.AddButton(TabButtonType.RACE, PowerTabSections.RaceMain, 300,
            GodPowers.EasternHumanSkin.id,
            PowerButtonCreator.CreateGodPowerButton(
                GodPowers.EasternHumanSkin.id,
                SpriteTextureLoader.getSprite("cultiway/icons/traits/iconCultureSkin")
            )
        );
        Cultiway.UI.Manager.InsertWallButton(
            GodPowers.EasternHumanWall,
            "ui/Icons/iconWallEasternHuman"
        );

        SpecialItemTooltip.RegisterSetupAction((tooltip, type, entity) =>
        {
            if (entity.TryGetComponent(out CraftWaste waste))
            {
                string reasonKey = waste.reason == CraftFailureReason.IngredientsMissing
                    ? "Cultiway.CraftWaste.Tooltip.Reason.IngredientsMissing"
                    : "Cultiway.CraftWaste.Tooltip.Reason.Interrupted";
                tooltip.Tooltip.addDescription("\n");
                tooltip.Tooltip.addLineText(
                    "Cultiway.CraftWaste.Tooltip.State".Localize(),
                    "Cultiway.CraftWaste.Tooltip.Failed".Localize(),
                    pLocalize: false);
                tooltip.Tooltip.addDescription($"\n{reasonKey.Localize()}");
                return;
            }

            if (entity.TryGetComponent(out Elixir elixir))
            {
                var desc = elixir.Type.description_key;
                if (elixir.Parts is { Length: > 0 } parts)
                {
                    string layers = Crafting.DosePlan.Describe(parts);
                    desc = elixir.Type.Weave == null ? desc + "\n" + layers : layers;
                }
                if (LM.Has(desc))
                {
                    desc = LM.Get(desc);
                }
                tooltip.Tooltip.addDescription($"\n{desc}");
            }
            if (SealedSpellDescription.Read(entity) is { Spell: not null } seal)
            {
                void Line(string key, string value)
                {
                    if (!string.IsNullOrWhiteSpace(value))
                        tooltip.Tooltip.addLineText((SealedSpellDescription.Prefix + key).Localize(), value, pLocalize: false);
                }
                if (Combat.SkillV4.SpellReadingSource.Inscription(entity, seal) is { } reading)
                    tooltip.Tooltip.addDescription("\n" + reading.Method + "\n" + reading.Detail);
                Line("sealed_spell", seal.Spell);
                Line("element", seal.ElementName);
                Line("talisman_power", seal.Power.ToString("0.##", CultureInfo.InvariantCulture));
                Line(entity.HasComponent<MagicScroll>() ? "mana_cost" : "talisman_strength",
                    seal.Cost?.ToString("0.##", CultureInfo.InvariantCulture));
                if (seal.Affixes != null) Line("affixes", string.Join("、", seal.Affixes.Values));
                Line("follow", seal.Follow);
            }
            if (entity.TryGetComponent(out Artifact _))
            {
                AppendArtifactControlDetails(tooltip, entity);
            }

            Sect ownerSect = SectTreasureInventory.FindOwner(entity);
            if (ownerSect != null)
            {
                string ownerLabel = "Cultiway.Sect.Treasure.Owner".Localize();
                tooltip.Tooltip.addDescription($"\n{ownerLabel}: {ownerSect.data.name}");
                Actor borrower = SectTreasureService.GetBorrower(entity);
                if (borrower != null)
                {
                    string borrowerLabel = "Cultiway.Sect.Treasure.Borrower".Localize();
                    tooltip.Tooltip.addDescription($"\n{borrowerLabel}: {borrower.getName()}");
                }
            }
        });
    }

    public void InitWanfa()
    {
        WindowActorTargetFilter.CreateAndInit(WindowActorTargetFilter.Id, WindowActorTargetFilter.WindowSize);
        WindowNewCreatureInfo.RegisterPage(CreatureInfoSection.Spells, nameof(Cultiway.UI.CreatureInfoPages.SkillPage),
            actor => actor.GetExtend().GetLearnedSkillsInOrder().Count > 0 ||
                     SourceGrantedSkillService.HasAny(actor.GetExtend()),
            Cultiway.UI.CreatureInfoPages.SkillPage.Setup, Cultiway.UI.CreatureInfoPages.SkillPage.Show,
            _ => "Cultiway.Profile.SkillPage".Localize(), CreaturePageLayout.Catalog);

        WindowWanfaPavilion.CreateAndInit(WindowWanfaPavilion.Id, WindowWanfaPavilion.WindowSize);
        WindowSpellWorkshop.CreateAndInit(WindowSpellWorkshop.Id, WindowSpellWorkshop.WindowSize);
        PatchMapBox.RegisterActionOnClearWorld(Combat.SkillV4.SkillIcons.Clear);
        PatchMapBox.RegisterActionOnClearWorld(Visuals.BookArt.Clear);
        PatchMapBox.RegisterActionOnClearWorld(WindowSpellWorkshop.ClearWorldState);
        WindowMagicWebBrowser.CreateAndInit(WindowMagicWebBrowser.Id, WindowMagicWebBrowser.WindowSize);
        PatchMapBox.RegisterActionOnClearWorld(WindowMagicWebBrowser.ClearWorldState);

        _magicWebButton = PowerButtonCreator.CreateWindowButton(
            $"{WindowMagicWebBrowser.Id} Title", WindowMagicWebBrowser.Id,
            SpriteTextureLoader.getSprite("ui/icons/iconMana"));
        _wanfaPavilionButton = PowerButtonCreator.CreateWindowButton(
            $"{WindowWanfaPavilion.Id} Title", WindowWanfaPavilion.Id,
            SpriteTextureLoader.getSprite(WanfaPavilionIcon));
    }

    /// <summary>初始化百宝阁目录、炼制、收录窗口与两种地图交互工具。</summary>
    public void InitBaibao(BaibaoPavilionService service)
    {
        WindowBaibaoPavilion.CreateAndInit(WindowBaibaoPavilion.Id, WindowBaibaoPavilion.WindowSize);
        WindowBaibaoForge.CreateAndInit(WindowBaibaoForge.Id, WindowBaibaoForge.WindowSize);
        WindowBaibaoArchive.CreateAndInit(WindowBaibaoArchive.Id, WindowBaibaoArchive.WindowSize);
        PatchMapBox.RegisterActionOnClearWorld(WindowBaibaoArchive.ClearWorldState);
        PatchMapBox.RegisterActionOnClearWorld(WindowBaibaoForge.ClearWorldState);

        PowerButton pavilionButton = PowerButtonCreator.CreateWindowButton(
            $"{WindowBaibaoPavilion.Id} Title", WindowBaibaoPavilion.Id,
            SpriteTextureLoader.getSprite(BaibaoUiIcons.Pavilion));
        UiPowerButtonAdapter.ApplyWorldToolConfigStyle(pavilionButton);
        BaibaoGrantButton = PowerButtonCreator.CreateGodPowerButton(
            WorldboxGame.GodPowers.BaibaoGrant.id, SpriteTextureLoader.getSprite(BaibaoUiIcons.Pavilion));
        BaibaoArchiveButton = PowerButtonCreator.CreateGodPowerButton(
            WorldboxGame.GodPowers.BaibaoArchive.id, SpriteTextureLoader.getSprite(BaibaoUiIcons.Archive));

        Cultiway.UI.Manager.AddButtonPair(TabButtonType.OVERWORLD, PowerTabSections.WorldPavilionsAndRains, 50,
            "world.tools.magic_web_archive", _magicWebButton, BaibaoArchiveButton);
        Cultiway.UI.Manager.AddButton(TabButtonType.OVERWORLD, PowerTabSections.WorldPavilionsAndRains, 100,
            "world.pavilions_and_rains.wanfa", _wanfaPavilionButton);
        Cultiway.UI.Manager.AddButtonPair(TabButtonType.OVERWORLD, PowerTabSections.WorldPavilionsAndRains, 200,
            "world.pavilions_and_rains.baibao", pavilionButton, BaibaoGrantButton);
        service.ArchiveRequested += WindowBaibaoArchive.Open;
    }

    /// <summary>初始化帝流浆配置窗口，并在世界页加入成对的配置和投放按钮。</summary>
    public void InitUpgradeRain()
    {
        UpgradeRainService.Initialize();
        WindowUpgradeRainConfig.CreateAndInit(WindowUpgradeRainConfig.Id, WindowUpgradeRainConfig.WindowSize);
        PowerButton configButton = PowerButtonCreator.CreateWindowButton(
            $"{WindowUpgradeRainConfig.Id} Title", WindowUpgradeRainConfig.Id,
            SpriteTextureLoader.getSprite(DiliujiangIcon));
        UiPowerButtonAdapter.ApplyWorldToolConfigStyle(configButton);
        UpgradeRainButton = PowerButtonCreator.CreateGodPowerButton(
            WorldboxGame.GodPowers.UpgradeRain.id, SpriteTextureLoader.getSprite(DiliujiangIcon));
        Cultiway.UI.Manager.AddButtonPair(TabButtonType.OVERWORLD, PowerTabSections.WorldPavilionsAndRains, 300,
            WorldboxGame.GodPowers.UpgradeRain.id, configButton, UpgradeRainButton);
    }

    /// <summary>初始化启灵雨按钮，加入世界页的雨水区。</summary>
    public void InitYaoAwakeningRain()
    {
        YaoBeasts.YaoAwakeningRainService.Initialize();
        Cultiway.UI.Manager.AddButton(TabButtonType.OVERWORLD, PowerTabSections.WorldPavilionsAndRains, 500,
            WorldboxGame.GodPowers.YaoAwakeningRain.id,
            PowerButtonCreator.CreateGodPowerButton(WorldboxGame.GodPowers.YaoAwakeningRain.id,
                SpriteTextureLoader.getSprite("cultiway/icons/world_tools/iconYaoAwakeningRain")));
    }

    /// <summary>初始化灵根雨配置窗口，并在世界页加入成对的配置和投放按钮。</summary>
    public void InitElementRootRain()
    {
        ElementRootRainService.Initialize();
        WindowElementRootRainConfig.CreateAndInit(WindowElementRootRainConfig.Id,
            WindowElementRootRainConfig.WindowSize);
        PowerButton configButton = PowerButtonCreator.CreateWindowButton(
            $"{WindowElementRootRainConfig.Id} Title", WindowElementRootRainConfig.Id,
            SpriteTextureLoader.getSprite(ElementRootRainIcon));
        UiPowerButtonAdapter.ApplyWorldToolConfigStyle(configButton);
        ElementRootRainButton = PowerButtonCreator.CreateGodPowerButton(
            WorldboxGame.GodPowers.ElementRootRain.id, SpriteTextureLoader.getSprite(ElementRootRainIcon));
        Cultiway.UI.Manager.AddButtonPair(TabButtonType.OVERWORLD, PowerTabSections.WorldPavilionsAndRains, 400,
            WorldboxGame.GodPowers.ElementRootRain.id, configButton, ElementRootRainButton);
    }

    private static void AppendArtifactControlDetails(SpecialItemTooltip tooltip, Entity artifact)
    {
        if (artifact.TryGetComponent(out SpellPledge pledge))
            tooltip.Tooltip.addDescription(ManualLeaf.Describe(pledge));
        Entity owner = default;
        foreach (Entity candidate in artifact.GetIncomingLinks<EquippedArtifactRelation>().Entities)
        {
            owner = candidate;
            break;
        }

        long ownerId = 0;
        float preparedLoad;
        float operatingLoad;
        if (!owner.IsNull)
        {
            ActorExtend actor = owner.GetComponent<ActorBinder>().AE;
            ownerId = actor.Base.data.id;
            EquippedArtifactRelation relation = owner.GetRelation<EquippedArtifactRelation, Entity>(artifact);
            ArtifactLoadoutState loadout = actor.GetArtifactLoadoutState();
            var divineSense = actor.Base.stats[WorldboxGame.BaseStats.DivineSense.id];
            tooltip.Tooltip.addDescription("\n");
            tooltip.Tooltip.addLineText("状态", relation.state.GetName(), pLocalize: false);
            tooltip.Tooltip.addLineText(
                "控制",
                relation.mode.GetName() + (relation.locked ? "（锁定）" : string.Empty),
                pLocalize: false);
            tooltip.Tooltip.addLineText(
                "驾驭",
                $"{loadout.prepared_load + loadout.operating_load:0.#}/{divineSense:0.#}",
                pLocalize: false);
            tooltip.Tooltip.addLineText(
                "分念",
                $"{loadout.used_threads}/{ArtifactControlRules.GetThreadCapacity(divineSense)}",
                pLocalize: false);
        }
        else
        {
            if (artifact.TryGetComponent(out ArtifactAttunement attunement)) ownerId = attunement.owner_actor_id;
            tooltip.Tooltip.addDescription("\n");
            tooltip.Tooltip.addLineText("状态", "未装备", pLocalize: false);
        }

        ArtifactControlRules.ResolveLoads(artifact, ownerId, out preparedLoad, out operatingLoad, out _);
        tooltip.Tooltip.addLineText(
            "神识负荷",
            $"准备 {preparedLoad:0.#} / 运转 {operatingLoad:0.#}",
            pLocalize: false);
        ArtifactMaterialData materialData = artifact.GetComponent<ArtifactMaterialData>();
        tooltip.Tooltip.addLineText("炼材", materialData.ingredient_count.ToString(), pLocalize: false);
        tooltip.Tooltip.addLineText("稳定", $"{materialData.stability * 100f:0.#}%", pLocalize: false);
        ArtifactAtomData atomData = artifact.GetComponent<ArtifactAtomData>();
        ArtifactAtomEntry[] atoms = atomData.entries ?? [];
        for (int i = 0; i < atoms.Length; i++)
        {
            ArtifactAtomAsset atom = Libraries.Manager.ArtifactAtomLibrary.get(atoms[i].atom_id);
            string name = atom.name_stems.Length > 0 ? atom.name_stems[0] : atom.id;
            tooltip.Tooltip.addLineText(name, $"{atoms[i].strength:0.##}", pLocalize: false);
        }
        if (artifact.TryGetComponent(out ArtifactAttunement currentAttunement))
        {
            tooltip.Tooltip.addLineText("祭炼", $"{currentAttunement.mastery:0.#}%", pLocalize: false);
        }
        ArtifactAbilitySet abilitySet = artifact.GetComponent<ArtifactAbilitySet>();
        for (int i = 0; i < abilitySet.abilities.Length; i++)
        {
            ArtifactAbilityInstance ability = abilitySet.abilities[i];
            ArtifactAbilityAsset asset = Libraries.Manager.ArtifactAbilityLibrary.get(ability.ability_id);
            if (asset == null) continue;
            tooltip.Tooltip.addLineText(asset.GetName(), asset.GetDescription(ability), pLocalize: false);
        }
    }

    /// <summary>临时命魂人物的修炼和资源展示始终读取唯一原人物。</summary>
    private static Actor ResolveDisplayActor(Actor actor)
    {
        if (actor == null || actor.isRekt()) return actor;
        SkillCasterContext context = SkillCasterContextService.Resolve(actor.GetExtend());
        return context.IsValid ? context.Owner.Base : actor;
    }

    private static CharacterPanelProgressBarState ReadStaminaPanelValue(Actor actor)
    {
        float max = Mathf.Max(0f, actor.getMaxStamina());
        float current = Mathf.Clamp(actor.getStamina(), 0f, max);

        return new CharacterPanelProgressBarState(
            current,
            max,
            "ui/icons/iconStamina",
            CharacterPanelStaminaTitle,
            CharacterPanelStaminaDescription,
            $"{FormatWholeNumber(current)} / {FormatWholeNumber(max)}",
            new Color(0.01f, 0.585f, 0f, 1f)
        );
    }

    private static CharacterPanelProgressBarState ReadWakanPanelValue(Actor actor)
    {
        actor = ResolveDisplayActor(actor);
        var ae = actor.GetExtend();
        ref var xian = ref ae.GetCultisys<Xian>();
        float current = Mathf.Max(0f, xian.wakan);
        float max = Mathf.Max(0f, actor.stats[BaseStatses.MaxWakan.id]);

        return new CharacterPanelProgressBarState(
            current,
            max,
            "cultiway/icons/iconWakan",
            CharacterPanelWakanTitle,
            CharacterPanelWakanDescription,
            $"{FormatWholeNumber(current)} / {FormatWholeNumber(max)}",
            new Color(0f, 0.62f, 0.78f, 1f)
        );
    }

    private static CharacterPanelProgressBarState ReadSpiritPanelValue(Actor actor)
    {
        var ae = actor.GetExtend();
        ref var magic = ref ae.GetCultisys<Magic>();
        float current = Mathf.Max(0f, magic.spirit);
        float max = Mathf.Max(0f, actor.stats[BaseStatses.MaxSpirit.id]);

        return new CharacterPanelProgressBarState(
            current,
            max,
            "cultiway/icons/iconMagic",
            CharacterPanelSpiritTitle,
            CharacterPanelSpiritDescription,
            $"{FormatWholeNumber(current)} / {FormatWholeNumber(max)}",
            new Color(0.55f, 0.35f, 0.85f, 1f)
        );
    }

    private static CharacterPanelProgressBarState ReadVigorPanelValue(Actor actor)
    {
        ActorExtend actorExtend = actor.GetExtend();
        ref Knight knight = ref actorExtend.GetCultisys<Knight>();
        float current = Mathf.Max(0f, knight.vigor);
        float max = Mathf.Max(0f, actor.stats[BaseStatses.MaxVigor.id]);

        return new CharacterPanelProgressBarState(
            current,
            max,
            Cultisyses.Knight.IconPath,
            CharacterPanelVigorTitle,
            CharacterPanelVigorDescription,
            $"{FormatWholeNumber(current)} / {FormatWholeNumber(max)}",
            new Color(0.953f, 0.588f, 0.122f, 1f)
        );
    }

    private static string FormatWholeNumber(float value)
    {
        return Mathf.FloorToInt(value).ToString(CultureInfo.InvariantCulture);
    }
}
