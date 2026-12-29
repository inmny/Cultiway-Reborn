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
    public static readonly Vector2 WindowSize = UiInk.Size(UiVolume.Register);
    private static WindowKingdomPolicies instance;
    private static long kingdomId, cityId;
    private static bool bindRequested;
    private KingdomPolicyData draft;
    private Text heading, scope, policyName, explanation, effect, feedback, schoolAgeLabel;
    private UiKingdomBanner banner;
    private RawImage scene;
    private CivicFlow flow;
    private InputField schoolAge;
    private RectTransform ageRow, body;
    private UiInkVolume chapter;
    private UiOptionMenu menu;
    private Tab cityChoice, configure, apply, cancel, on, off, changes, map, sync;
    /// <summary>仅全图核阅时保存目标，取消后不再沿用。</summary>
    private Kingdom[] reviewedNations;
    /// <summary>核阅时固定草案，只有盖印会把已核阅的内容写入国家。</summary>
    private UiModal review;
    private KingdomPolicyData signedDraft, original;
    private Text reviewTitle, reviewEffect, stamp;
    private Tab revise, issue;
    private readonly List<Text> changeset = new();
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
        (Card.ArmyOrganization, "banner", 11, "banner"),
        (Card.CityLogistics, "cart", 5, "store"), (Card.OpenBorders, "guard", 11, "town")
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
        if (bindRequested && instance != null) instance.ReloadDraft();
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
        UiWideWindowFit.Attach(BackgroundTransform);
        var volume = UiInkVolume.Open(context, UiVolume.Register);
        var host = ArtBook.Panel(volume.Paper, "KingdomPolicies", 582, 332);
        var owner = host.gameObject.AddComponent<CanvasGroup>();
        banner = UiKingdomBanner.Create(host, 3, 0, 28);
        heading = Label(host, "Name", 35, 0, 118, 30, 17, Style.Ivory);
        scope = Label(host, "Scope", 153, 3, 110, 25, 10, Style.Muted, TextAnchor.MiddleRight);
        map = new Tab(host, "Map", 1, 304, 73, 25, UiIcons.World,
            () => WorldAtlas.FromEditor(WorldAtlas.Layer.Kingdom, kingdomId));
        Rule(host, 0, 32, 264);
        float y = 35;
        float line = (298 - y - 3 * 16) / entries.Length;
        foreach (var entry in entries)
        {
            var card = entry.card;
            string group = card switch { Card.PrivateFarms => "Agriculture", Card.Education => "Welfare",
                Card.WorkCalendar => "Service", _ => null };
            if (group != null)
            {
                groups.Add((Label(host, "Group", 2, y, 126, 17, 10, Style.Gold), group));
                Block(host, "Line", 89, y + 8, 175, 1, UiTheme.Current.Ink.Divider);
                y += 16;
            }
            var row = Art(host, card.ToString(), 0, y, 264, line, UiResources.LitLeaf);
            Action(row, () => { selected = card; notice = null; Refresh(); UiInkVolume.Turn(body); });
            Art(row.transform, "Symbol", 10, 0, 16, 16, ArtBook.Folder + entry.icon);
            var name = Label(row.transform, "Name", 34, 0, 150, line, 10, Style.Ivory);
            var mark = Label(row.transform, "State", 185, 0, 67, line, 9, Style.Jade, TextAnchor.MiddleRight);
            rows.Add(card, (row, name, mark));
            y += line;
        }
        body = ArtBook.Panel(host, "Policy", 267, 298);
        chapter = UiInkVolume.Scope(body, default);
        Place(body, 315, 0, 267, 298);
        policyName = Label(body, "Title", 0, 0, 192, 31, 16, Style.Ivory);
        var seal = Art(body, "Seal", 199, 1, 46, 23, UiInk.Seal);
        stamp = Label(seal.transform, "State", 4, 1, 38, 21, 9, Style.Ivory, TextAnchor.MiddleCenter);
        stamp.color = Style.Ivory;
        scene = ArtBook.Picture(body, 0, 36, 267, 95, 3);
        Rule(body, 0, 138, 267);
        flow = CivicFlow.Create(body, 0, 143, 267, 3);
        Rule(body, 0, 187, 267);
        explanation = Label(body, "Rule", 0, 191, 267, 36, 10, Style.Ivory);
        explanation.horizontalOverflow = HorizontalWrapMode.Wrap;
        effect = Label(body, "Impact", 0, 232, 149, 27, 9, Style.Gold);
        ageRow = ArtBook.Panel(body, "Admission", 154, 24);
        Place(ageRow, 0, 232, 154, 24);
        schoolAgeLabel = Label(ageRow, "AgeLabel", 0, 0, 59, 24, 9, Style.Gold);
        schoolAge = UiElements.CreateInput(ageRow, "Age", "6", "6", 62, 22);
        schoolAge.contentType = InputField.ContentType.IntegerNumber;
        schoolAge.characterLimit = 3;
        UiNumberStep.Attach(schoolAge, 91, 1, 100);
        Place((RectTransform)schoolAge.transform.parent, 60, 0, 91, 24);
        schoolAge.onValueChanged.AddListener(_ => { notice = null; Refresh(); });
        on = new Tab(body, "On", 155, 232, 54, 24, null, () => Change(true));
        off = new Tab(body, "Off", 213, 232, 54, 24, null, () => Change(false));
        cityChoice = new Tab(body, "City", 0, 266, 145, 23, null, ShowCities);
        configure = new Tab(body, "Configure", 151, 266, 116, 23, null, OpenDetails);
        Rule(host, 0, 299, 264);
        Rule(host, 315, 299, 267);
        changes = new Tab(host, "Changes", 315, 304, 90, 26, ArtBook.Folder + "book", ShowChanges);
        sync = new Tab(host, "Sync", 78, 304, 76, 26, null, () => Review(true));
        feedback = Label(host, "ChangesSummary", 157, 304, 107, 26, 9, Style.Ivory, TextAnchor.MiddleRight);
        cancel = new Tab(host, "Cancel", 411, 304, 60, 26, null, ReloadDraft);
        apply = new Tab(host, "Apply", 477, 304, 105, 26, null, () => Review(false));
        BuildReview(volume.Paper, owner);
        menu = new UiOptionMenu(BackgroundTransform, owner, context.ScrollbarTemplate, new UiOptionMenuConfig
        {
            JournalDetails = body, PanelWidth = 266, MaxVisibleRows = 4, ColumnCount = 1,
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
            Card.CityLogistics => 8, Card.OpenBorders => 7,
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
        CloseReview();
        bindRequested = false;
        var kingdom = Kingdom;
        draft = kingdom != null && kingdom.isAlive() ? KingdomPolicyService.Get(kingdom).Copy() : null;
        schoolAge.SetTextWithoutNotify(draft?.SchoolAdmissionAge.ToString() ?? "");
        notice = null;
        Refresh();
    }

    /// <summary>按政策目录分配行，核阅界面按实际修改数居中收拢。</summary>
    private void BuildReview(RectTransform paper, CanvasGroup owner)
    {
        var cover = Block(paper, "Review", 0, 0, paper.rect.width, paper.rect.height, Style.Dusk);
        cover.raycastTarget = true;
        var page = Art(cover.transform, "Sheet", 0, 0, 326, 300, UiInk.Sheet).rectTransform;
        reviewTitle = Label(page, "Title", 18, 10, 290, 23, 14, Style.Ivory);
        Rule(page, 18, 36, 290);
        for (int i = 0; i < entries.Length; i++)
            changeset.Add(Label(page, "Change", 18, 40 + i * 16, 290, 16, 10, Style.Ivory));
        reviewEffect = Label(page, "Loyalty", 18, 0, 290, 22, 10, Style.Gold);
        revise = new Tab(page, "Revise", 0, 0, 118, 26, null, CloseReview);
        issue = new Tab(page, "Issue", 0, 0, 118, 26, null, ApplyDraft);
        review = new UiModal(cover.gameObject, owner);
    }

    /// <summary>冻结核阅时的两份制度。即使有其他操作同时修改国策，也需重新核阅。</summary>
    private void Review(bool all)
    {
        if (draft == null || (!all && modified.Count == 0) || Kingdom == null || !Kingdom.isAlive()) return;
        if (!int.TryParse(schoolAge.text, out int age) || age is < 1 or > 100) return;
        original = KingdomPolicyService.Get(Kingdom).Copy();
        signedDraft = draft.Copy();
        signedDraft.SchoolAdmissionAge = age;
        reviewedNations = all ? KingdomPolicyService.Nations() : null;
        int count = all ? entries.Length : modified.Count;
        float bottom = 42 + count * 16;
        var page = (RectTransform)reviewTitle.transform.parent;
        Place(page, 157, (WindowSize.y - bottom - 66) / 2, 326, bottom + 66);
        reviewTitle.text = all ? string.Format(T("SyncReview"), reviewedNations.Length)
            : Kingdom.name + " · " + T("Review");
        for (int i = 0; i < changeset.Count; i++)
        {
            changeset[i].gameObject.SetActive(i < count);
            if (i >= count) continue;
            var card = all ? entries[i].card : modified[i];
            string Value(KingdomPolicyData data) => Choice(card, data.Has(card)) +
                (card == Card.Education ? "  " + data.SchoolAdmissionAge : "");
            changeset[i].text = RowName(card) + "      " + (all ? "" : Value(original) + "  →  ") + Value(signedDraft);
        }
        Place(reviewEffect.rectTransform, 18, bottom, 290, 22);
        reviewEffect.text = all ? T("SyncScope") : ArtBook.F("Loyalty", original.LoyaltyTotal, signedDraft.LoyaltyTotal);
        Place((RectTransform)revise.Button.transform, 18, bottom + 27, 118, 26);
        Place((RectTransform)issue.Button.transform, 190, bottom + 27, 118, 26);
        revise.Text.text = T("Revise");
        issue.Text.text = T(all ? "SyncConfirm" : "Seal");
        issue.Select(true);
        review.Show();
        UiInkVolume.Turn(page);
    }

    /// <summary>关窗或放弃核阅都丢弃暂存快照。</summary>
    private void CloseReview()
    {
        review?.Hide();
        original = signedDraft = null;
        reviewedNations = null;
    }

    private void ApplyDraft()
    {
        var kingdom = Kingdom;
        if (kingdom == null || !kingdom.isAlive() || draft == null) return;
        var live = KingdomPolicyService.Get(kingdom);
        var proposed = signedDraft;
        var nations = reviewedNations;
        if (proposed == null) return;
        bool changed = live.Cards != original.Cards || live.SchoolAdmissionAge != original.SchoolAdmissionAge;
        CloseReview();
        if (changed)
        {
            ReloadDraft();
            notice = T("Changed");
            Refresh();
            return;
        }
        if (nations != null)
        {
            int count = KingdomPolicyService.ApplyToNations(nations, proposed);
            ReloadDraft();
            notice = string.Format(T("SyncDone"), count);
        }
        else if (KingdomPolicyService.Apply(kingdom, proposed))
        {
            draft = KingdomPolicyService.Get(kingdom).Copy();
            notice = ArtBook.T("Enacted");
            UiInkVolume.Impress((RectTransform)stamp.transform.parent);
        }
        Refresh();
    }

    /// <summary>城市数据取现况，改制后的效果只预览制度自身的确定变化。</summary>
    private void Refresh()
    {
        nextRefresh = Time.unscaledTime + 1;
        bool military = selected == Card.ArmyOrganization;
        if (military != (chapter.Current.Theme == UiPresentations.Knight.Theme))
            chapter.Apply(military ? UiPresentations.Knight : default);
        cities.Clear();
        modified.Clear();
        var country = Kingdom;
        bool valid = country != null && country.isAlive() && draft != null;
        heading.text = valid ? country.name : T("InvalidKingdom");
        banner.Show(valid ? country : null);
        map.Select(false, valid);
        if (!valid)
        {
            CloseReview();
            menu.Hide();
            body.gameObject.SetActive(false);
            foreach (var item in rows.Values) item.row.gameObject.SetActive(false);
            scope.text = feedback.text = "";
            changes.Select(false, false);
            apply.Select(false, false);
            sync.Select(false, false);
            cancel.Select(false, false);
            return;
        }
        if (!menu.IsVisible) body.gameObject.SetActive(true);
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
            var palette = selected == card ? Style : UiTheme.Current.Ink;
            view.name.color = palette.Ivory;
            view.mark.text = (dirty ? "◆ " : "") + Choice(card, active);
            view.mark.color = dirty ? palette.Gold : active || card == Card.PrivateFarms ? palette.Jade : palette.Muted;
            if (selected != card) continue;
            stamp.text = dirty ? T("Proposed") : Choice(card, active);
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
        effect.text = selected == Card.OpenBorders ? ArtBook.F("Contacts", Exploration.SightSystem.For(country).Contacts.Count) :
            selected == Card.GrainMilling ? ArtBook.F("Mills", cities.Sum(c => c.countBuildingsType("type_windmill")),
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
        feedback.color = legal ? UiTheme.Current.Ink.Ivory : UiTheme.Current.Ink.Health;
        feedback.text = legal ? notice ?? ArtBook.F("Loyalty", live.LoyaltyTotal, draft.LoyaltyTotal) : T("InvalidAdmissionAge");
        cancel.Text.text = ArtBook.T("Revert");
        cancel.Select(false, modified.Count > 0);
        sync.Text.text = T("Sync");
        sync.Select(false, legal && country.isCiv());
        apply.Text.text = T("Review");
        apply.Select(true, legal && modified.Count > 0);
    }

    public override void OnNormalEnable()
    {
        if (bindRequested || draft == null) ReloadDraft();
        else Refresh();
        UiInkVolume.Turn(body);
    }
    private void Update() { if (Time.unscaledTime >= nextRefresh && Config.game_loaded) Refresh(); }
    private void OnDisable() { CloseReview(); menu?.Clear(); cities.Clear(); }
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
