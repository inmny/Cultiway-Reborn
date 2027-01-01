using Cultiway.Content.ExternalPotions;
using Cultiway.Content.Systems.Render;
using System.Collections.Generic;
using Cultiway.UI;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.Content.UI;

public sealed partial class PotionPage
{
    private readonly Tab[] tabs = new Tab[6];
    private UiScrollPane details;
    private Text heading, leftText, rightText;
    private RectTransform leftFill, rightFill;
    private GameObject directory;
    private bool resetScroll;
    private UiOptionMenu menu;
    private RectTransform reading;
    private PotionItem picked;

    /// <summary>未服药时一次列出六条途径，锁定后在此选择可交仓原件。选择本身不扣物资。</summary>
    private void Choose()
    {
        if (!Bound || tab != 0) return;
        menu ??= WindowNewCreatureInfo.PageMenu(reading);
        var options = new List<UiOptionMenuOption>();
        long owner = identity;
        var book = PotionWorld.Book;
        if (!PotionWorld.Has(actor))
        {
            foreach (Pathway path in System.Enum.GetValues(typeof(Pathway)))
                options.Add(new UiOptionMenuOption
                {
                    Label = T(path.ToString()) + " · " + T(path + "9.Name"),
                    IconPath = PotionDropRenderSystem.Flask,
                    Selected = selected == path,
                    Select = () =>
                    {
                        if (!Bound || owner != identity || book != PotionWorld.Book || PotionWorld.Has(actor)) return;
                        selected = path;
                        resetScroll = true;
                        Refresh();
                    }
                });
            menu.Show(T("ChoosePath"), options);
            return;
        }
        if (!book.Packs.TryGetValue(identity, out var bag)) return;
        foreach (var item in bag)
        {
            if (item.Key % 10 == 0) continue;
            options.Add(new UiOptionMenuOption
            {
                Label = ItemName(item) + " #" + item.Serial + (item.Keep ? T("Kept") : ""),
                IconPath = item.Bottled ? PotionDropRenderSystem.Flask : PotionDropRenderSystem.Crystal,
                Selected = item == shownItem,
                Select = () =>
                {
                    if (!Bound || owner != identity || book != PotionWorld.Book ||
                        !book.Packs.TryGetValue(owner, out var now) || !now.Contains(item)) return;
                    picked = item;
                    Refresh();
                }
            });
        }
        if (options.Count > 0) menu.Show(T("PickDeposit"), options, true);
    }

    private void OnDisable() => menu?.Clear();

    /// <summary>途径和两条进度始终可见，操作区之外的空间全部用于阅读。</summary>
    private void SetupReading(Transform root)
    {
        reading = (RectTransform)root;
        var bar = Block(root, "Tabs", 0, 0, 240, 22, Color.clear).transform;
        UiLayout.SetSize(bar, 240, 22);
        string[] names = { "Personal", "Skills", "Atlas", "Acting", "Society", "Authority" };
        float x = 0;
        foreach (int index in new[] { 0, 3, 1, 5, 4, 2 })
        {
            float width = index == 2 ? 55 : 35;
            tabs[index] = new Tab(bar, names[index], x, 0, width, 22, null, () => Open(index));
            tabs[index].Text.text = T(names[index]);
            x += width + 2;
        }

        var status = Block(root, "Status", 0, 0, 240, 31, Color.clear).transform;
        UiLayout.SetSize(status, 240, 31);
        heading = Label(status, "Sequence", 0, 0, 240, 16, 10, Style.Ivory, TextAnchor.MiddleCenter);
        (leftFill, leftText) = Meter(status, "Progress", 0, new Color(.25f, .66f, .43f, .36f));
        (rightFill, rightText) = Meter(status, "Spirit", 122, new Color(.22f, .6f, .9f, .35f));
        details = UiScrollPane.CreateVertical(root, "Details", 240, 87);
        details.AttachOriginalScrollbar(WindowNewCreatureInfo.PageScrollbarTemplate);
        summary = UiElements.CreateText(details.Content, "Summary", "", 214, 80, 9, TextAnchor.UpperLeft);
        summary.lineSpacing = 1.12f;
        directory = UiElements.CreateButton(root, "Directory", T("Directory"), 240,
            UiTheme.Current.Metrics.ControlMedium, OpenDirectory).gameObject;
    }

    private void OpenDirectory()
    {
        if (Bound) WindowPotionSocieties.Open(identity);
    }

    private static (RectTransform, Text) Meter(Transform parent, string name, float x, Color color)
    {
        var track = Block(parent, name, x, 17, 118, 14, new Color(.3f, .2f, .1f, .10f)).transform;
        return (Block(track, "Fill", 0, 0, 118, 14, color).rectTransform,
            Label(track, "Value", 0, 0, 118, 14, 9, Style.Ivory, TextAnchor.MiddleCenter));
    }

    private void RefreshReading(Drinker p, int rows)
    {
        for (int i = 0; i < tabs.Length; i++) tabs[i].Select(i == tab);
        float left, right;
        if (p == null)
        {
            heading.text = T(selected.ToString()) + " · " + T(selected + "9.Name");
            left = PotionAffinity.Strength(actor) / 100f;
            leftText.text = string.Format(T("StrengthMeter"), Mathf.RoundToInt(left * 100));
            right = 0;
            rightText.text = string.Format(T("Threshold"), PotionAffinity.Threshold);
        }
        else
        {
            string rank = p.AuthorityOnly ? T(p.Path + "0") : p.Rank + " " + T(p.Path.ToString() + p.Rank + ".Name");
            heading.text = T(p.Path.ToString()) + " · " + rank + "  " + PotionTitle.Read(identity, p).Name(true) +
                (PotionFlight.Eligible(actor) ? "  " + T("Airborne") : "");
            int spirit = (int)p.Balance(PotionWorld.TimeOf(actor));
            right = spirit / (float)Mathf.Max(1, p.Capacity);
            rightText.text = string.Format(T("SpiritMeter"), spirit, p.Capacity);
            if (p.Active)
            {
                left = p.DisplayProgress / (float)Mathf.Max(1, p.Goal);
                leftText.text = string.Format(T("RiteMeter"), p.DisplayProgress, p.Goal);
            }
            else if (p.Wild || p.Divine)
            {
                left = (float)PotionWorld.Book.Instability(identity, p);
                leftText.text = string.Format(T("RiskMeter"), left * 100);
            }
            else
            {
                left = p.Digestion / 100f;
                leftText.text = string.Format(T("DigestMeter"), p.Digestion);
            }
        }
        Place(leftFill, 0, 0, 118 * Mathf.Clamp01(left), 14);
        Place(rightFill, 0, 0, 118 * Mathf.Clamp01(right), 14);

        float space = 200 - 22 - 31 - 6 - rows * (UiTheme.Current.Metrics.ControlMedium + 3);
        float height = Mathf.Ceil(summary.cachedTextGeneratorForLayout.GetPreferredHeight(summary.text,
            summary.GetGenerationSettings(new Vector2(214, 0))) / summary.pixelsPerUnit) + 4;
        if (details.Root.sizeDelta.y != space) details.Resize(240, space);
        if (summary.rectTransform.sizeDelta.y != height) UiLayout.SetSize(summary.transform, 214, height);
        details.SetScrollbarVisible(height + 8 > space);
        if (!resetScroll) return;
        details.ScrollRect.StopMovement();
        details.ResetToTop();
        resetScroll = false;
    }
}
