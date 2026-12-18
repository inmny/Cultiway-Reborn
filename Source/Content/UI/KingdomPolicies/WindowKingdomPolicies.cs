using System;
using System.Collections.Generic;
using System.Linq;
using NeoModLoader.api;
using Cultiway.Content.FamilyFarming;
using Cultiway.Content.KingdomPolicies;
using Cultiway.Content.UI.Atlas;
using Cultiway.Content.UI.VillageDuties;
using Cultiway.UI;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;
using Card = Cultiway.Content.KingdomPolicies.KingdomPolicyCard;
using ArtBook = Cultiway.Content.UI.Atlas.CivicArt;

namespace Cultiway.Content.UI.KingdomPolicies;

/// <summary>左侧选制度，右侧展示作用、村庄实况和待颁修改。世界日长由独立的历法窗口保存。</summary>
public sealed class WindowKingdomPolicies : AbstractWideWindow<WindowKingdomPolicies>
{
    public const string Id = "Cultiway.UI.KingdomPolicies";
    public static readonly Vector2 WindowSize = new(640, 380);
    private static WindowKingdomPolicies instance;
    private static long kingdomId, cityId;
    private static bool bindRequested;
    private KingdomPolicyData draft;
    private Text heading, scope, policyName, explanation, effect, feedback, schoolAgeLabel;
    private Image flag, cloth;
    private RawImage scene;
    private CivicFlow flow;
    private InputField schoolAge;
    private RectTransform ageRow, body;
    private UiOptionMenu menu;
    private Tab cityChoice, configure, apply, cancel, on, off, changes, map;
    private float nextRefresh;
    private Card selected = Card.GrainMilling;
    private string notice;
    private readonly Dictionary<Card, (Image row, Text name, Text mark)> rows = new();
    private readonly List<(Text title, string key)> groups = new();
    private readonly List<City> cities = new();
    private readonly List<Card> modified = new();
    private Kingdom Kingdom => World.world?.kingdoms?.get(kingdomId);
    private City SelectedCity => cities.FirstOrDefault(c => c.id == cityId) ?? cities.FirstOrDefault();
    public static string T(string key) => LocalizedTextManager.getText("Cultiway.Policies." + key);

    /// <summary>产权共用一个位置；其它制度一项对应一个选择。</summary>
    private static readonly (Card card, string icon, int scene, string product)[] entries =
    {
        (Card.PrivateFarms, "field", 1, "wheat"), (Card.SeasonalFarming, "wheat", 2, "wheat"),
        (Card.GrainMilling, "mill", 3, "rice"), (Card.FertilizerYield, "fertilizer", 4, "wheat"),
        (Card.ConstructionPriority, "build", 5, "town"), (Card.Education, "book", 6, "book"),
        (Card.ChildLabor, "fruit", 7, "store"), (Card.HomelessRelief, "home", 8, "home"),
        (Card.WorkCalendar, "calendar", 9, "clock"), (Card.OccupationPlanning, "people", 10, "build"),
        (Card.ArmyOrganization, "banner", 11, "banner")
    };

    public static void Open(Kingdom kingdom, City city = null)
    {
        bool resume = kingdom != null && WorldAtlas.ReturnToEditor(WorldAtlas.Layer.Kingdom, kingdom.id) &&
                      kingdomId == kingdom.id && instance?.draft != null && city == null;
        if (!resume)
        {
            kingdomId = kingdom?.id ?? 0;
            cityId = city?.id ?? 0;
            bindRequested = true;
        }
        ScrollWindow.showWindow(Id);
        if (bindRequested) instance?.ReloadDraft();
    }

    /// <summary>山河志的已颁制度与窗口共用图标和选中位置。</summary>
    internal static Sprite Symbol(Card card) => ArtBook.Icon(entries.First(entry => entry.card == Normalize(card)).icon);

    private static Card Normalize(Card card) => card == Card.PublicFarms ? Card.PrivateFarms : card;

    internal static void InspectPolicy(Kingdom kingdom, Card card)
    {
        if (kingdom == null || !kingdom.isAlive()) return;
        Open(kingdom);
        instance.selected = Normalize(card);
        instance.Refresh();
    }

    protected override void Init()
    {
        instance = this;
        var context = UiWindowContext.Bind(BackgroundTransform);
        UiMapSheet.Management(context);
        var host = ArtBook.Panel(BackgroundTransform, "KingdomPolicies", 582, 332);
        host.localPosition = Vector3.down * 6;
        var owner = host.gameObject.AddComponent<CanvasGroup>();
        Art(host, "BannerFrame", 0, 0, 34, 34, UiResources.Socket);
        cloth = Block(host, "Cloth", 3, 3, 28, 28, Color.white);
        cloth.preserveAspect = true;
        flag = Block(host, "Banner", 5, 5, 24, 24, Color.white);
        flag.preserveAspect = true;
        heading = Label(host, "Name", 42, 1, 176, 30, 16, Style.Gold);
        scope = Label(host, "Scope", 230, 3, 220, 25, 10, Style.Ivory);
        map = new Tab(host, "Map", 474, 3, 106, 24, UiIcons.World,
            () => WorldAtlas.FromEditor(WorldAtlas.Layer.Kingdom, kingdomId));
        Rule(host, 0, 34, 582);
        float y = 36;
        foreach (var entry in entries)
        {
            var card = entry.card;
            string group = card switch { Card.PrivateFarms => "Agriculture", Card.Education => "Welfare",
                Card.WorkCalendar => "Service", _ => null };
            if (group != null)
            {
                Art(host, group, 0, y, 148, 17, UiResources.Inscription);
                groups.Add((Label(host, "Group", 16, y, 116, 17, 10, Style.Gold, TextAnchor.MiddleCenter), group));
                y += 17;
            }
            var row = Art(host, card.ToString(), 2, y, 191, 19, UiResources.LitLeaf);
            Action(row, () => { selected = card; notice = null; Refresh(); });
            Art(row.transform, "Symbol", 8, 0, 19, 19, ArtBook.Folder + entry.icon);
            bool tenure = card == Card.PrivateFarms;
            var name = Label(row.transform, "Name", 32, 0, tenure ? 111 : 132, 19, 10, Style.Ivory);
            var mark = Label(row.transform, "State", tenure ? 145 : 165, 0, tenure ? 42 : 22, 19, 11,
                Style.Jade, TextAnchor.MiddleCenter);
            rows.Add(card, (row, name, mark));
            y += 19;
        }
        Block(host, "Divider", 200, 42, 1, 248, Style.Divider);
        body = ArtBook.Panel(host, "Policy", 369, 260);
        Place(body, 213, 37, 369, 260);
        policyName = Label(body, "Title", 0, 0, 369, 22, 14, Style.Gold, TextAnchor.MiddleCenter);
        scene = ArtBook.Picture(body, 0, 23, 369, 119, 3);
        flow = CivicFlow.Create(body, 0, 143, 369, 3);
        explanation = Label(body, "Rule", 0, 184, 369, 24, 10, Style.Ivory, TextAnchor.MiddleCenter);
        effect = Label(body, "Impact", 0, 210, 209, 22, 10, Style.Gold);
        ageRow = ArtBook.Panel(body, "Admission", 209, 24);
        Place(ageRow, 0, 209, 209, 24);
        schoolAgeLabel = Label(ageRow, "AgeLabel", 0, 0, 99, 24, 10, Style.Gold);
        schoolAge = UiElements.CreateInput(ageRow, "Age", "6", "6", 62, 22);
        schoolAge.contentType = InputField.ContentType.IntegerNumber;
        schoolAge.characterLimit = 3;
        UiNumberStep.Attach(schoolAge, 108, 1, 100);
        Place((RectTransform)schoolAge.transform.parent, 100, 0, 108, 24);
        schoolAge.onValueChanged.AddListener(_ => { notice = null; Refresh(); });
        on = new Tab(body, "On", 213, 208, 76, 24, null, () => Change(true));
        off = new Tab(body, "Off", 293, 208, 76, 24, null, () => Change(false));
        cityChoice = new Tab(body, "City", 0, 235, 209, 23, null, ShowCities);
        configure = new Tab(body, "Configure", 213, 235, 156, 23, null, OpenDetails);
        Rule(host, 0, 299, 582);
        changes = new Tab(host, "Changes", 0, 304, 112, 26, ArtBook.Folder + "book", ShowChanges);
        feedback = Label(host, "ChangesSummary", 120, 304, 247, 26, 10, Style.Ivory);
        cancel = new Tab(host, "Cancel", 369, 304, 92, 26, null, ReloadDraft);
        apply = new Tab(host, "Apply", 466, 304, 116, 26, null, ApplyDraft);
        menu = new UiOptionMenu(BackgroundTransform, owner, context.ScrollbarTemplate, new UiOptionMenuConfig
        {
            JournalDetails = body, PanelWidth = 358, MaxVisibleRows = 4, ColumnCount = 1,
            SearchPlaceholder = T("SearchCity"), EmptyText = T("NoCity"), CloseText = T("Close"),
            CloseTooltipTitle = T("Close"), CloseTooltipDescription = T("Close")
        });
    }

    private void Change(bool enabled)
    {
        if (draft == null) return;
        if (selected == Card.PrivateFarms) draft.Set(enabled ? Card.PrivateFarms : Card.PublicFarms, true);
        else draft.Set(selected, enabled);
        notice = null;
        Refresh();
    }

    private void OpenDetails()
    {
        var city = SelectedCity;
        if (city == null || !city.isAlive() || city.kingdom != Kingdom) { Refresh(); return; }
        int page = selected switch
        {
            Card.WorkCalendar => 1, Card.ArmyOrganization => 2, Card.OccupationPlanning => 4,
            Card.Education or Card.ChildLabor or Card.HomelessRelief => 3, _ => 5
        };
        WindowVillageDuties.Open(city, page);
    }

    private void ShowCities()
    {
        var chosen = SelectedCity;
        menu.SetLabels(T("SearchCity"), T("NoCity"), T("Close"));
        menu.Show(T("ChooseCity"), cities.Select(c => new UiOptionMenuOption
        {
            IconPath = ArtBook.Folder + "town",
            Label = c.name + (selected == Card.GrainMilling && !c.hasBuildingType("type_windmill") ? " · " + ArtBook.T("NoMill") : ""),
            SearchText = c.name, Selected = c == chosen, Select = () => { cityId = c.id; Refresh(); }
        }).ToArray(), true);
    }

    private void ShowChanges()
    {
        menu.SetLabels(T("SearchCity"), T("NoCity"), T("Close"));
        menu.Show(ArtBook.F("Pending", modified.Count), modified.Select(card => new UiOptionMenuOption
        {
            IconPath = ArtBook.Folder + entries.First(entry => entry.card == card).icon,
            Label = RowName(card) + "  ·  " + Choice(card, draft.Has(card)) +
                (card == Card.Education ? "  " + schoolAge.text : ""),
            Select = () => { selected = card; Refresh(); }
        }).ToArray(), false);
    }

    private static string RowName(Card card) => card == Card.PrivateFarms ? ArtBook.T("Tenure") : T(card + ".Name");
    private static string Choice(Card card, bool value) => card == Card.PrivateFarms
        ? ArtBook.T(value ? "Private" : "Public") : ArtBook.T(value ? "Enable" : "Disable");

    private void ReloadDraft()
    {
        bindRequested = false;
        var kingdom = Kingdom;
        draft = kingdom != null && kingdom.isAlive() ? KingdomPolicyService.Get(kingdom).Copy() : null;
        schoolAge.SetTextWithoutNotify(draft?.SchoolAdmissionAge.ToString() ?? "");
        notice = null;
        Refresh();
    }

    private void ApplyDraft()
    {
        var kingdom = Kingdom;
        if (kingdom == null || !kingdom.isAlive() || draft == null) return;
        var proposed = draft.Copy();
        if (!int.TryParse(schoolAge.text, out proposed.SchoolAdmissionAge) || !proposed.IsValid()) return;
        if (KingdomPolicyService.Apply(kingdom, proposed))
        {
            draft = KingdomPolicyService.Get(kingdom).Copy();
            notice = ArtBook.T("Enacted");
        }
        Refresh();
    }

    /// <summary>城市数据取现况，改制后的效果只预览制度自身的确定变化。</summary>
    private void Refresh()
    {
        nextRefresh = Time.unscaledTime + 1;
        cities.Clear();
        modified.Clear();
        var country = Kingdom;
        bool valid = country != null && country.isAlive() && draft != null;
        heading.text = valid ? country.name : T("InvalidKingdom");
        cloth.enabled = flag.enabled = valid;
        map.Select(false, valid);
        if (!valid)
        {
            menu.Hide();
            body.gameObject.SetActive(false);
            foreach (var item in rows.Values) item.row.gameObject.SetActive(false);
            scope.text = feedback.text = "";
            changes.Select(false, false);
            apply.Select(false, false);
            cancel.Select(false, false);
            return;
        }
        if (!menu.IsVisible) body.gameObject.SetActive(true);
        cloth.sprite = country.getElementBackground();
        cloth.color = country.getColor().getColorMainSecond();
        flag.sprite = country.getElementIcon();
        flag.color = country.getColor().getColorBanner();
        cities.AddRange(country.cities.Where(c => c.isAlive()));
        map.Text.text = LocalizedTextManager.getText("Cultiway.Atlas.Title");
        scope.text = ArtBook.F("Reach", cities.Count);
        foreach (var group in groups) group.title.text = ArtBook.T(group.key);
        var live = KingdomPolicyService.Get(country);
        bool legal = int.TryParse(schoolAge.text, out var age) && age is >= 1 and <= 100;
        foreach (var entry in entries)
        {
            var card = entry.card;
            var view = rows[card];
            bool active = draft.Has(card);
            bool dirty = active != live.Has(card) || card == Card.Education && (!legal || age != live.SchoolAdmissionAge);
            if (dirty) modified.Add(card);
            view.row.gameObject.SetActive(true);
            view.row.color = selected == card ? Color.white : Color.clear;
            view.name.text = RowName(card);
            view.name.color = selected == card ? Style.Gold : Style.Ivory;
            view.mark.text = dirty ? "◆" : card == Card.PrivateFarms ? Choice(card, active) : active ? "●" : "○";
            view.mark.color = dirty ? Style.Gold : active || card == Card.PrivateFarms ? Style.Jade : Style.Muted;
            if (selected != card) continue;
            var showing = card == Card.PrivateFarms && !active ? Card.PublicFarms : card;
            policyName.text = T(showing + ".Name");
            ArtBook.Scene(scene, showing == Card.PublicFarms ? 0 : entry.scene);
            explanation.text = ArtBook.T(showing + ".Summary");
            explanation.raycastTarget = true;
            UiTooltip.Set(explanation.gameObject, policyName.text, T(showing + ".Description"));
            string[] steps = ArtBook.T(showing + ".Steps").Split('|');
            string input = card == Card.GrainMilling ? "wheat" : entry.scene < 6 ? "field" : "people";
            flow.Set(0, input, steps[0]);
            flow.Set(1, entry.icon, steps[1]);
            flow.Set(2, entry.product, steps[2]);
            on.Text.text = Choice(card, true);
            off.Text.text = Choice(card, false);
            on.Select(active);
            off.Select(!active);
        }
        ageRow.gameObject.SetActive(selected == Card.Education);
        schoolAgeLabel.text = T("SchoolAdmissionAge");
        effect.enabled = selected != Card.Education;
        effect.text = selected == Card.GrainMilling ? ArtBook.F("Mills", cities.Sum(c => c.countBuildingsType("type_windmill")),
            cities.Count(c => !c.hasBuildingType("type_windmill")), cities.Sum(c => (long)c.getResourcesAmount(FamilyFarmService.RawGrainId))) :
            KingdomPolicyData.LoyaltyImpact(selected) != 0 ? string.Format(T("LoyaltyEffect"), KingdomPolicyData.LoyaltyImpact(selected)) :
            ArtBook.F("Residents", cities.Sum(c => (long)Cultiway.Content.Autonomy.PopulationRegister.Residents(c)));
        cityChoice.Text.text = SelectedCity == null ? T("NoCity") : ArtBook.F("Town", SelectedCity.name);
        cityChoice.Select(false, cities.Count > 0);
        SetKeySurface(cityChoice.Button.GetComponent<Image>(), false);
        configure.Text.text = ArtBook.T("OpenVillage");
        configure.Select(false, cities.Count > 0);
        SetKeySurface(configure.Button.GetComponent<Image>(), false);
        changes.Text.text = ArtBook.F("Pending", modified.Count);
        changes.Select(modified.Count > 0, modified.Count > 0);
        feedback.color = legal ? Style.Ivory : Style.Health;
        feedback.text = legal ? notice ?? ArtBook.F("Loyalty", live.LoyaltyTotal, draft.LoyaltyTotal) : T("InvalidAdmissionAge");
        cancel.Text.text = ArtBook.T("Revert");
        cancel.Select(false, modified.Count > 0);
        apply.Text.text = ArtBook.T("Issue");
        apply.Select(true, legal && modified.Count > 0);
    }

    public override void OnNormalEnable() { if (bindRequested || draft == null) ReloadDraft(); else Refresh(); }
    private void Update() { if (Time.unscaledTime >= nextRefresh && Config.game_loaded) Refresh(); }
    private void OnDisable() { menu?.Clear(); cities.Clear(); }
    public static void ClearWorldState()
    {
        kingdomId = cityId = 0;
        bindRequested = false;
        if (instance == null) return;
        instance.draft = null;
        instance.menu?.Clear();
        if (instance.gameObject.activeInHierarchy) instance.GetComponent<ScrollWindow>().clickHide();
    }
}
