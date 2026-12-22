using System;
using System.Collections.Generic;
using Cultiway.Core.Libraries;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.UI.Prefab;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.UI;
using Friflo.Engine.ECS;
using static Cultiway.UI.UiJournal;

namespace Cultiway.UI.CreatureInfoPages;

/// <summary>一次打开时的只读展示数据，不保留地图单位或物品实体。</summary>
internal sealed class ActorProfile
{
    internal const int MaxArtifacts = 3;
    internal readonly List<(Entity Item, Sprite Icon)> Artifacts = new(MaxArtifacts);
    internal BaseCultisysAsset PrimaryPath;
    internal string Realm, Path, Emblem, Progress, Requirement;
    internal Sprite EmblemImage;
    internal readonly List<(string Label, string Value, Func<bool> Run)> Harvest = new();
    internal readonly List<string> AdditionalRealms = new();
    internal CultisysDisplayLine? Resource;
    internal readonly List<(CultisysDisplayLine Fact, string Chapter)> Facts = new(2);
}

/// <summary>人物首屏从当前单位、修炼主体和真实所学中读取摘要，不生成新技能。</summary>
internal sealed class ActorOverview
{
    internal readonly RectTransform Root;
    private readonly Text fullName, realm, identity, age, empty;
    private readonly UiCountHeading caption;
    private readonly Image emblem;
    private readonly UiResourceMeter health, reserve;
    private readonly Text[] keys = new Text[4], values = new Text[4];
    private readonly UiFactRow[] rows = new UiFactRow[4];
    private readonly UiIconSeat[] seats = new UiIconSeat[6];
    private readonly Image[] slots = new Image[6];
    private readonly Button more, openPath, openProgress, openRealm;
    private readonly Button[] chapters = new Button[2];
    private readonly Action<string> openPractice;
    private readonly Text moreLabel;

    /// <summary>人物卷册独有的本地化键。</summary>
    internal static string T(string key) => ("Cultiway.Profile." + key).Localize();

    /// <summary>复用卷册字号、分隔线与资源条，创建一次后反复绑定。</summary>
    internal ActorOverview(Transform host, Action openSpells, Action<string> openPractice)
    {
        this.openPractice = openPractice;
        Root = Block(host, "Overview", 0, 0, UiJournalStyle.DetailWidth, host.GetComponent<RectTransform>().rect.height,
            Color.clear).rectTransform;
        fullName = Label(Root, "FullName", 12, 0, 124, 29, 21, Style.Ivory);
        Rule(Root, 15, 54, 230);
        emblem = Block(Root, "Path", 204, 9, 38, 38, Color.white);
        emblem.preserveAspect = true;
        realm = Label(Root, "Realm", 12, 29, 106, 22, 12, Style.Gold);
        age = Label(Root, "Age", 136, 6, 59, 18, UiJournalStyle.Body, Style.Ivory, TextAnchor.MiddleRight);
        identity = Label(Root, "Origin", 120, 27, 83, 25, UiJournalStyle.Caption, Style.Muted);
        identity.horizontalOverflow = HorizontalWrapMode.Wrap;

        health = UiResourceMeter.Create(Root, 16, 61, 228);
        reserve = UiResourceMeter.Create(Root, 16, 82, 228);
        Rule(Root, 15, 107, 230);
        for (int i = 0; i < keys.Length; i++)
        {
            float y = 113 + 19 * i;
            var row = Block(Root, "Stat", 12, y, 236, 18, Color.clear).rectTransform;
            keys[i] = Label(Root, "Key", 16, y, 65, 18, UiJournalStyle.Caption, Style.Muted);
            values[i] = Label(Root, "Value", 82, y, 162, 18, UiJournalStyle.Body, i == 0 ? Style.Jade : Style.Ivory,
                TextAnchor.MiddleRight);
            rows[i] = UiFactRow.Attach(row, keys[i], values[i], i);
        }
        for (int i = 0; i < chapters.Length; i++)
        {
            chapters[i] = values[i + 2].gameObject.AddComponent<Button>();
            chapters[i].targetGraphic = values[i + 2];
        }
        openPath = Action(emblem, null);
        openRealm = realm.gameObject.AddComponent<Button>();
        openRealm.targetGraphic = realm;
        openProgress = values[1].gameObject.AddComponent<Button>();
        openProgress.targetGraphic = values[1];
        Rule(Root, 15, 193, 230);
        caption = UiCountHeading.Create(Root, 14, 194, 148);
        var button = Art(Root, "OpenSpells", 175, 196, 70, 18, UiResources.Rest);
        more = Action(button, () => openSpells());
        moreLabel = Label(button.transform, "All", 0, 0, 69, 18, UiJournalStyle.Caption, Style.Jade, TextAnchor.MiddleCenter);
        empty = Label(Root, "NoSpells", 16, 215, 226, 28, UiJournalStyle.Caption, Style.Muted);
        for (int i = 0; i < slots.Length; i++)
        {
            var slot = Art(Root, "Spell" + i, 13 + i * 39, 215, 35, 35, UiResources.Socket);
            slots[i] = Block(slot.transform, "Icon", 6, 6, 23, 23, Color.white);
            seats[i] = UiIconSeat.Attach(slot, slots[i]);
            slots[i].preserveAspect = true;
            slots[i].gameObject.AddComponent<Button>().targetGraphic = slots[i];
            slots[i].raycastTarget = true;
        }
    }

    /// <summary>被附体时修为归属原主人，生命、装备与已学目录沿用对应页面的读取方式。</summary>
    internal void Bind(Actor actor, ActorProfile profile)
    {
        var ae = actor.GetExtend();
        Clear();
        fullName.text = actor.getName();
        realm.text = profile.Realm ?? actor.asset.getLocalizedName();
        age.text = string.Format(T("Years"), actor.getAge());
        emblem.sprite = profile.EmblemImage ?? UiResources.GetSprite(profile.Emblem ?? "cultiway/icons/iconTab") ??
                        UiResources.GetSprite("cultiway/icons/iconCultivation");
        string place = ae.sect?.name ?? actor.city?.name ?? ForcePage.Civilization(actor);
        identity.text = string.Join("  ·  ", profile.Path ?? T("Origin"), string.IsNullOrWhiteSpace(place) ? T("Wild") : place);
        if (profile.AdditionalRealms.Count > 0)
            identity.text += "  ·  " + string.Join("  ·  ", profile.AdditionalRealms);
        health.Set(T("Health"), actor.getHealth(), actor.getMaxHealth(), Style.Health);
        if (profile.Resource is { } resource)
        {
            Color color = resource.LabelKey switch
            {
                "Cultiway.CultisysTooltip.Resource.Mana" => Style.Mana,
                "Cultiway.CultisysTooltip.Resource.Vigor" => Style.Gold,
                _ => Style.Energy
            };
            reserve.Set(resource.LabelKey.Localize(), resource.ProgressValue, resource.ProgressMax, color);
        }
        else reserve.Set(T("Stamina"), actor.getStamina(), actor.getMaxStamina(), Style.Energy, template: UiNativeParts.Part.Stamina);

        Line(0, "Activity", actor.hasTask() ? actor.ai.task.getLocalizedText() : T("Idle"));
        if (profile.Harvest.Count > 0)
        {
            Line(1, "Progress", profile.Progress);
            for (int i = 0; i < profile.Harvest.Count; i++)
            {
                var action = profile.Harvest[i];
                Line(i + 2, action.Label, action.Value);
                if (action.Run == null) continue;
                values[i + 2].color = UiTheme.Current.Ink.Jade;
                values[i + 2].raycastTarget = true;
                chapters[i].onClick.AddListener(() =>
                {
                    if (actor.isRekt()) return;
                    if (!action.Run()) WorldTip.showNow(T("HarvestFailed"), false, "top", 2f);
                    Bind(actor, Content.UI.ActorProfileReader.Read(actor));
                });
            }
        }
        else if (profile.Path != null)
        {
            var primaryPath = profile.PrimaryPath;
            void ShowRoute()
            {
                if (actor.isRekt()) return;
                var context = SkillCasterContextService.Resolve(ae);
                WindowNewCreatureInfo.Inspection.ShowRoute(primaryPath, context.IsValid ? context.Owner : ae);
            }
            emblem.raycastTarget = realm.raycastTarget = values[1].raycastTarget = true;
            openPath.onClick.AddListener(ShowRoute);
            openRealm.onClick.AddListener(ShowRoute);
            openProgress.onClick.AddListener(ShowRoute);
            Line(1, "Progress", profile.Requirement ?? profile.Progress);
            if (profile.Requirement != null)
            {
                values[1].color = UiTheme.Current.Ink.Gold;
                UiTooltip.Set(values[1].gameObject, profile.Progress, profile.Requirement);
            }
            for (int i = 0; i < 2; i++)
            {
                if (i >= profile.Facts.Count)
                {
                    Line(i + 2, i == 0 ? "Damage" : "Armor", actor.stats[i == 0 ? "damage" : "armor"].ToString("0.#"));
                    continue;
                }
                var (fact, chapter) = profile.Facts[i];
                if (chapter != null)
                {
                    values[i + 2].color = UiTheme.Current.Ink.Jade;
                    values[i + 2].raycastTarget = true;
                    chapters[i].onClick.AddListener(() => openPractice(chapter));
                }
                keys[i + 2].text = fact.LabelKey.Localize();
                values[i + 2].text = fact.HasProgress
                    ? $"{fact.ProgressValue:0.#} / {fact.ProgressMax:0.#}"
                    : fact.Value ?? T("None");
            }
        }
        else
        {
            Line(1, "Damage", actor.stats["damage"].ToString("0.#"));
            Line(2, "Armor", actor.stats["armor"].ToString("0.#"));
            Line(3, "Speed", actor.stats["speed"].ToString("0.#"));
        }

        foreach (var row in rows) row.Refresh();
        var learned = ae.GetLearnedSkillsInOrder();
        caption.Set(T("LearnedSource"), learned.Count, UiResources.GetSprite("cultiway/icons/iconCraftMagicScroll"));
        more.gameObject.SetActive(learned.Count > 0);
        moreLabel.text = T("All");
        empty.text = T("NoSpells");
        empty.gameObject.SetActive(learned.Count == 0);
        for (int i = 0; i < slots.Length; i++)
        {
            var icon = slots[i];
            icon.transform.parent.gameObject.SetActive(i < learned.Count);
            if (i >= learned.Count) continue;
            var skill = learned[i];
            if (!skill.TryGetComponent(out SkillContainer container)) continue;
            seats[i].Set(SkillTooltip.DisplayIcon(container));
            icon.GetComponent<Button>().onClick.AddListener(() => WindowNewCreatureInfo.VisitSkill(skill.Id.ToString()));
            UiTooltip.Set(icon.gameObject, () => { if (!skill.IsNull) SkillTooltip.Show(icon.gameObject, skill); });
            icon.GetComponent<TipButton>().showOnClick = false;
        }
    }

    private void Line(int i, string key, string value)
    {
        keys[i].text = T(key);
        values[i].text = value;
    }

    /// <summary>主动释放悬停回调对原技能的引用。</summary>
    internal void Clear()
    {
        fullName.text = "";
        UiTooltip.Clear(values[1].gameObject);
        for (int i = 0; i < chapters.Length; i++)
        {
            chapters[i].onClick.RemoveAllListeners();
            values[i + 2].color = UiTheme.Current.Ink.Ivory;
            values[i + 2].raycastTarget = false;
        }
        openPath.onClick.RemoveAllListeners();
        openRealm.onClick.RemoveAllListeners();
        openProgress.onClick.RemoveAllListeners();
        emblem.raycastTarget = realm.raycastTarget = values[1].raycastTarget = false;
        values[1].color = UiTheme.Current.Ink.Ivory;
        foreach (var seat in seats) seat.Clear();
        foreach (var icon in slots)
        {
            icon.GetComponent<Button>().onClick.RemoveAllListeners();
            UiTooltip.Clear(icon.gameObject);
        }
    }
}
