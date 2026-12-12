using System;
using System.Collections.Generic;
using Cultiway.Core.Libraries;
using Cultiway.Core.Skills.Components;
using Cultiway.UI.Prefab;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.UI.CreatureInfoPages;

/// <summary>一次打开时的只读展示数据，不保留地图单位或物品实体。</summary>
internal sealed class ActorProfile
{
    internal const int MaxArtifacts = 3;
    internal readonly List<Sprite> Artifacts = new(MaxArtifacts);
    internal string Realm, Path, Emblem, Progress;
    internal CultisysDisplayLine? Resource;
    internal readonly List<CultisysDisplayLine> Facts = new(2);
}

/// <summary>人物首屏从当前单位、修炼主体和真实所学中读取摘要，不生成新技能。</summary>
internal sealed class ActorOverview
{
    internal readonly RectTransform Root;
    private readonly Text realm, identity, age, caption, empty;
    private readonly Image emblem;
    private readonly UiResourceMeter health, reserve;
    private readonly Text[] keys = new Text[4], values = new Text[4];
    private readonly Image[] slots = new Image[6];
    private readonly Button more;
    private readonly Text moreLabel;

    /// <summary>人物卷册独有的本地化键。</summary>
    internal static string T(string key) => ("Cultiway.Profile." + key).Localize();

    /// <summary>复用卷册字号、分隔线与资源条，创建一次后反复绑定。</summary>
    internal ActorOverview(Transform host, Action openSpells)
    {
        Root = Block(host, "Overview", 0, 0, UiJournalStyle.DetailWidth, host.GetComponent<RectTransform>().rect.height,
            Color.clear).rectTransform;
        emblem = Block(Root, "Path", 15, 13, 33, 33, Color.white);
        emblem.preserveAspect = true;
        realm = Label(Root, "Realm", 56, 10, 138, 22, UiJournalStyle.Title, Style.Gold);
        age = Label(Root, "Age", 193, 10, 51, 22, UiJournalStyle.Body, Style.Ivory, TextAnchor.MiddleRight);
        identity = Label(Root, "Origin", 56, 32, 188, 15, UiJournalStyle.Caption, Style.Muted);
        Rule(Root, 15, 54, 230);
        health = new UiResourceMeter(Root, 16, 61, 228);
        reserve = new UiResourceMeter(Root, 16, 82, 228);
        Rule(Root, 15, 107, 230);
        for (int i = 0; i < keys.Length; i++)
        {
            float y = 113 + 19 * i;
            keys[i] = Label(Root, "Key", 16, y, 65, 18, UiJournalStyle.Caption, Style.Muted);
            values[i] = Label(Root, "Value", 82, y, 162, 18, UiJournalStyle.Body, i == 0 ? Style.Jade : Style.Ivory,
                TextAnchor.MiddleRight);
        }
        Rule(Root, 15, 193, 230);
        caption = Label(Root, "Learned", 16, 197, 143, 17, UiJournalStyle.Body, Style.Gold);
        var button = Block(Root, "OpenSpells", 175, 196, 70, 18, Style.Paper);
        more = Action(button, () => openSpells());
        moreLabel = Label(button.transform, "All", 0, 0, 69, 18, UiJournalStyle.Caption, Style.Jade, TextAnchor.MiddleRight);
        empty = Label(Root, "NoSpells", 16, 215, 226, 28, UiJournalStyle.Caption, Style.Muted);
        for (int i = 0; i < slots.Length; i++)
        {
            var slot = Block(Root, "Spell" + i, 16 + i * 39, 216, 31, 30, Style.Divider);
            Block(slot.transform, "Inset", 1, 1, 29, 28, Style.Ink);
            slots[i] = Block(slot.transform, "Icon", 3, 3, 25, 24, Color.white);
            slots[i].preserveAspect = true;
            slots[i].raycastTarget = true;
        }
    }

    /// <summary>被附体时修为归属原主人，生命、装备与已学目录沿用对应页面的读取方式。</summary>
    internal void Bind(Actor actor, ActorProfile profile)
    {
        var ae = actor.GetExtend();
        Clear();
        realm.text = profile.Realm ?? actor.asset.getLocalizedName();
        age.text = string.Format(T("Years"), actor.getAge());
        emblem.sprite = UiResources.GetSprite(profile.Emblem ?? "cultiway/icons/iconTab") ??
                        UiResources.GetSprite("cultiway/icons/iconCultivation");
        string place = ae.sect?.name ?? actor.city?.name ?? ForcePage.Civilization(actor);
        identity.text = string.Join("  ·  ", profile.Path ?? T("Origin"), string.IsNullOrWhiteSpace(place) ? T("Wild") : place);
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
        else reserve.Set(T("Stamina"), actor.getStamina(), actor.getMaxStamina(), Style.Energy);

        Line(0, "Activity", actor.hasTask() ? actor.ai.task.getLocalizedText() : T("Idle"));
        if (profile.Path != null)
        {
            Line(1, "Progress", profile.Progress);
            for (int i = 0; i < 2; i++)
            {
                if (i >= profile.Facts.Count)
                {
                    Line(i + 2, i == 0 ? "Damage" : "Armor", actor.stats[i == 0 ? "damage" : "armor"].ToString("0.#"));
                    continue;
                }
                var fact = profile.Facts[i];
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

        var learned = ae.GetLearnedSkillsInOrder();
        caption.text = string.Format(T("Learned"), learned.Count);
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
            icon.sprite = ActorSkillRow.DisplayIcon(container);
            UiTooltip.Set(icon.gameObject, () => { if (!skill.IsNull) SkillTooltip.Show(icon.gameObject, skill); });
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
        foreach (var icon in slots)
        {
            UiTooltip.Clear(icon.gameObject);
            icon.sprite = null;
        }
    }
}
