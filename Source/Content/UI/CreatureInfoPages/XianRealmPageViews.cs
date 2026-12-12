using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Skills;
using Cultiway.UI;
using Cultiway.UI.Prefab;
using Cultiway.UI.Components;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.Content.UI.CreatureInfoPages;

/// <summary>由固定主体和两层实例强调色组成的境界纹章。</summary>
internal sealed class RealmEmblemView : MonoBehaviour
{
    private Image baseLayer;
    private Image primaryLayer;
    private Image secondaryLayer;
    private Color primaryColor;
    private Color secondaryColor;

    /// <summary>创建固定尺寸的三层纹章。</summary>
    public static RealmEmblemView Create(Transform parent, float size)
    {
        var obj = new GameObject("Realm Emblem", typeof(RectTransform), typeof(LayoutElement));
        obj.transform.SetParent(parent, false);
        UiLayout.SetSize(obj.transform, size, size);

        Image baseLayer = CreateLayer(obj.transform, "Base");
        Image primaryLayer = CreateLayer(obj.transform, "Primary");
        Image secondaryLayer = CreateLayer(obj.transform, "Secondary");

        var view = obj.AddComponent<RealmEmblemView>();
        view.baseLayer = baseLayer;
        view.primaryLayer = primaryLayer;
        view.secondaryLayer = secondaryLayer;
        return view;
    }

    /// <summary>刷新纹章三层贴图和实例强调色。</summary>
    public void SetPresentation(RealmEmblemPresentation presentation)
    {
        baseLayer.sprite = SpriteTextureLoader.getSprite(presentation.BasePath);
        primaryLayer.sprite = SpriteTextureLoader.getSprite(presentation.PrimaryPath);
        secondaryLayer.sprite = SpriteTextureLoader.getSprite(presentation.SecondaryPath);
        primaryColor = presentation.PrimaryColor;
        secondaryColor = presentation.SecondaryColor;
        ApplyAnimatedColors(1f);
    }

    private void Update()
    {
        float time = Time.unscaledTime;
        float pulse = 0.5f + Mathf.Sin(time * 2.2f) * 0.5f;
        transform.localScale = Vector3.one * Mathf.Lerp(1f, 1.03f, pulse);
        primaryLayer.rectTransform.localRotation = Quaternion.Euler(0f, 0f, time * 2.1f);
        secondaryLayer.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -time * 2.8f);
        ApplyAnimatedColors(pulse);
    }

    private void OnDisable()
    {
        transform.localScale = Vector3.one;
        primaryLayer.rectTransform.localRotation = Quaternion.identity;
        secondaryLayer.rectTransform.localRotation = Quaternion.identity;
    }

    private void ApplyAnimatedColors(float pulse)
    {
        primaryLayer.color = WithAlpha(primaryColor, Mathf.Lerp(0.78f, 1f, pulse));
        secondaryLayer.color = WithAlpha(secondaryColor, Mathf.Lerp(0.7f, 0.94f, 1f - pulse));
    }

    private static Image CreateLayer(Transform parent, string name)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        obj.transform.SetParent(parent, false);
        UiLayout.Stretch(obj.GetComponent<RectTransform>(), 2f, 2f, 2f, 2f);
        var image = obj.GetComponent<Image>();
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    private static Color WithAlpha(Color color, float alpha)
    {
        color.a *= alpha;
        return color;
    }
}

/// <summary>三个修仙境界页共用的纹章、名称和摘要。</summary>
internal sealed class XianRealmHeaderView
{
    private readonly RealmEmblemView emblem;
    private readonly Text name;
    private readonly Text primary;
    private readonly Text secondary;

    private XianRealmHeaderView(RealmEmblemView emblem, Text name, Text primary, Text secondary)
    {
        this.emblem = emblem;
        this.name = name;
        this.primary = primary;
        this.secondary = secondary;
    }

    /// <summary>创建紧凑的公共境界页头部，为下方成果详情保留稳定空间。</summary>
    public static XianRealmHeaderView Create(Transform parent)
    {
        GameObject root = UiLayout.Create(parent, "Realm Header", true,
            XianRealmPagePresentation.PageWidth, 48f, 4f, TextAnchor.MiddleLeft);
        var record = parent.GetComponentInParent<RealmRecord>(true);
        RealmEmblemView emblem = record == null
            ? RealmEmblemView.Create(root.transform, 44f)
            : RealmEmblemView.Create(record.Figure, record.Figure.rect.width);

        float width = record == null ? 198f : XianRealmPagePresentation.PageWidth;
        GameObject textColumn = UiLayout.Create(root.transform, "Summary", false, width, 46f, 1f);
        Text name = record?.Name ?? UiElements.CreateText(textColumn.transform, "Name", string.Empty, width, 20f, 9,
            TextAnchor.MiddleLeft, FontStyle.Bold);
        if (record == null) ConfigureBestFit(name, 6, 9);
        float height = record == null ? 12f : 22f;
        Text primary = UiElements.CreateText(textColumn.transform, "Primary", string.Empty, width, height, 11,
            TextAnchor.MiddleLeft, FontStyle.Bold);
        primary.color = UiJournal.Style.Gold;
        ConfigureBestFit(primary, 7, record == null ? 7 : 11);
        Text secondary = UiElements.CreateText(textColumn.transform, "Secondary", string.Empty, width, height, 10,
            TextAnchor.MiddleLeft);
        secondary.color = UiJournal.Style.Ivory;
        ConfigureBestFit(secondary, 7, record == null ? 7 : 10);

        return new XianRealmHeaderView(emblem, name, primary, secondary);
    }

    /// <summary>刷新头部文字和纹章。</summary>
    public void Set(
        RealmEmblemPresentation emblemPresentation,
        string displayName,
        string primaryText,
        string secondaryText)
    {
        emblem.SetPresentation(emblemPresentation);
        name.text = displayName;
        primary.text = primaryText;
        secondary.text = secondaryText;
        secondary.gameObject.SetActive(!string.IsNullOrEmpty(secondaryText));
    }

    private static void ConfigureBestFit(Text text, int minSize, int maxSize)
    {
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = minSize;
        text.resizeTextMaxSize = maxSize;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
    }
}

/// <summary>三花、五气和成果成分共用卷册图例。图标保留元素色，数值用浅色保证可读。</summary>
internal sealed class RealmMetric
{
    private readonly Image root;
    private readonly Text value;
    private readonly string label;
    private readonly Color color;

    internal RealmMetric(Transform parent, string name, string iconPath, string label, Color color)
    {
        this.label = label;
        this.color = Color.Lerp(color, UiJournal.Style.Ivory, .55f);
        const float width = XianRealmPagePresentation.MetricCellWidth;
        const float height = XianRealmPagePresentation.MetricCellHeight;
        root = UiJournal.Block(parent, name, 0, 0, width, height, Color.clear);
        UiLayout.SetSize(root.transform, width, height);
        UiJournal.Art(root.transform, "Icon", 0, 4, 14, 14, iconPath).preserveAspect = true;
        value = UiJournal.Label(root.transform, "Value", 15, 0, width - 15, height,
            UiJournalStyle.Caption, UiJournal.Style.Ivory, TextAnchor.MiddleCenter);
    }

    internal void SetStrength(float amount)
    {
        bool active = XianRealmPagePresentation.IsPositive(amount);
        value.text = active ? StrengthLevelFormatter.GetLevelName(amount, Cultisyses.Xian.DisplayStyle)
            : "Cultiway.RealmPage.Foundation.Unformed".Localize();
        value.color = active ? color : UiJournal.Style.Muted;
        string detail = active ? string.Format("Cultiway.RealmPage.Foundation.RawStrength".Localize(),
            XianRealmPagePresentation.FormatNumber(amount)) : string.Empty;
        UiTooltip.Set(root.gameObject, label, value.text, detail);
    }

    internal void SetRatio(float ratio)
    {
        value.text = Mathf.Clamp01(ratio).ToString("P0");
        value.color = XianRealmPagePresentation.IsPositive(ratio) ? color : UiJournal.Style.Muted;
        UiTooltip.Set(root.gameObject, label, value.text);
    }
}

/// <summary>筑基页的一组归一化比例条和品阶单元。</summary>
internal sealed class FoundationMetricGroup
{
    private readonly UiWeightedSegmentBar bar;
    private readonly RealmMetric[] cells;

    private FoundationMetricGroup(UiWeightedSegmentBar bar, RealmMetric[] cells)
    {
        this.bar = bar;
        this.cells = cells;
    }

    /// <summary>创建三花或五气指标组。</summary>
    public static FoundationMetricGroup Create(
        Transform parent,
        string objectName,
        string title,
        string[] iconPaths,
        string[] labels,
        Color[] colors)
    {
        GameObject root = UiLayout.Create(parent, objectName, false,
            XianRealmPagePresentation.PageWidth, 60f, 3f);
        Text heading = UiElements.CreateText(root.transform, "Title", title,
            XianRealmPagePresentation.PageWidth, 13f, 8, TextAnchor.MiddleLeft, FontStyle.Bold);
        heading.color = UiTheme.Current.Palette.AccentText;
        UiWeightedSegmentBar bar = UiWeightedSegmentBar.Create(root.transform, "Composition", 246f, 8f);

        GameObject row = UiLayout.Create(root.transform, "Metrics", true,
            XianRealmPagePresentation.PageWidth, 33f, 5f, TextAnchor.MiddleCenter);
        var cells = new RealmMetric[labels.Length];
        for (var i = 0; i < cells.Length; i++)
        {
            cells[i] = new RealmMetric(row.transform, $"Metric {i}",
                iconPaths[i], labels[i], colors[i]);
        }
        return new FoundationMetricGroup(bar, cells);
    }

    /// <summary>刷新比例条和各项品阶。</summary>
    public void SetValues(float[] values, Color[] colors)
    {
        bar.SetSegments(values, colors);
        for (var i = 0; i < cells.Length; i++) cells[i].SetStrength(values[i]);
    }
}

/// <summary>构成区中一个已经显化的原子条目。</summary>
internal sealed class CoreFormationAtomEntry
{
    private readonly GameObject root;
    private readonly Image icon;
    private readonly Text label;
    private CoreFormationEffectTooltipModel tooltipModel;

    private CoreFormationAtomEntry(GameObject root, Image icon, Text label)
    {
        this.root = root;
        this.icon = icon;
        this.label = label;
    }

    /// <summary>创建 78×18 的无边框原子条目。</summary>
    public static CoreFormationAtomEntry Create(Transform parent, int index)
    {
        GameObject root = UiLayout.Create(parent, $"Atom {index}", true, 78f, 18f, 2f,
            TextAnchor.MiddleLeft);
        Image hitArea = root.AddComponent<Image>();
        hitArea.color = Color.clear;
        hitArea.raycastTarget = true;

        var iconObject = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
            typeof(LayoutElement));
        iconObject.transform.SetParent(root.transform, false);
        UiLayout.SetSize(iconObject.transform, 14f, 14f);
        Image icon = iconObject.GetComponent<Image>();
        icon.preserveAspect = true;
        icon.raycastTarget = false;

        Text label = UiElements.CreateText(root.transform, "Name", string.Empty, 62f, 18f, 6,
            TextAnchor.MiddleLeft, FontStyle.Bold);
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 6;
        label.resizeTextMaxSize = 8;
        var entry = new CoreFormationAtomEntry(root, icon, label);
        UiTooltip.Set(root, entry.ShowTooltip);
        return entry;
    }

    /// <summary>刷新原子图标、名称、继承来源和该原子提供的特殊效果提示。</summary>
    public void SetValue(
        CoreFormationAtomPresentation atom,
        CoreFormationRealm realm,
        ActorExtend actor,
        IList<CoreFormationResolvedEffect> resolvedEffects,
        bool includeRuntimeState)
    {
        root.SetActive(true);
        icon.sprite = SpriteTextureLoader.getSprite(atom.Asset.icon_path);
        label.text = atom.Asset.GetName();

        bool inherited = atom.State.inherited;
        Color realmColor = XianRealmPagePresentation.GetRealmColor(realm);
        label.color = inherited
            ? Color.Lerp(
                XianRealmPagePresentation.GetInheritedRealmColor(realm),
                UiTheme.Current.Palette.MutedText,
                0.35f)
            : realmColor;
        string origin = inherited
            ? "Cultiway.RealmPage.Atom.Inherited".Localize()
            : "Cultiway.RealmPage.Atom.Manifested".Localize();
        tooltipModel = CoreFormationEffectPresentation.BuildAtomTooltip(
            actor,
            atom.Asset,
            origin,
            resolvedEffects,
            includeRuntimeState);
    }

    /// <summary>隐藏当前未使用的固定槽位。</summary>
    public void Hide()
    {
        root.SetActive(false);
    }

    /// <summary>在当前条目上打开已经绑定的核心构成特殊效果 Tooltip。</summary>
    private void ShowTooltip()
    {
        CoreFormationEffectTooltip.Show(root, tooltipModel);
    }
}

/// <summary>显示成果的代表法术，可在演武小世界中查看。</summary>
internal sealed class RepresentativeSkillView
{
    private readonly GameObject iconObject;
    private readonly Image icon;
    private readonly Text name;

    private readonly Button preview;
    private string spellId;

    private RepresentativeSkillView(GameObject iconObject, Image icon, Text name, Button preview)
    {
        this.preview = preview;
        preview.onClick.AddListener(() => WindowNewCreatureInfo.Inspection.ShowRealmSpell(spellId, name.text));
        this.iconObject = iconObject;
        this.icon = icon;
        this.name = name;
    }

    /// <summary>创建固定高度的代表法术行。</summary>
    public static RepresentativeSkillView Create(Transform parent)
    {
        GameObject root = UiLayout.Create(parent, "Representative Skill", true,
            XianRealmPagePresentation.PageWidth, 16f, 3f, TextAnchor.MiddleLeft);
        Text title = UiElements.CreateText(root.transform, "Title",
            "Cultiway.RealmPage.Skill.Title".Localize(), 58f, 16f, 9,
            TextAnchor.MiddleLeft, FontStyle.Bold);
        title.color = UiTheme.Current.Palette.AccentText;

        var iconObject = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
            typeof(LayoutElement));
        iconObject.transform.SetParent(root.transform, false);
        UiLayout.SetSize(iconObject.transform, 14f, 14f);
        Image icon = iconObject.GetComponent<Image>();
        icon.preserveAspect = true;

        Text name = UiElements.CreateText(root.transform, "Name", string.Empty, 112f, 16f, 9,
            TextAnchor.MiddleLeft, FontStyle.Bold);
        name.resizeTextForBestFit = true;
        name.resizeTextMinSize = 6;
        name.resizeTextMaxSize = 9;
        var tab = new UiJournal.Tab(root.transform, "Rehearse", 177, -6, 68, 28, null, null);
        tab.Button.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        tab.Text.text = JournalInspection.T("Rehearse");
        tab.Select(true);
        return new RepresentativeSkillView(iconObject, icon, name, tab.Button);
    }

    /// <summary>刷新法术首帧、名称和现有编辑器说明。</summary>
    public void SetSkill(ActorExtend actor, string skillId)
    {
        SkillEntityAsset asset = XianRealmPagePresentation.ResolveRepresentativeSkill(skillId);
        string skillName = XianRealmPagePresentation.ResolveSkillName(actor, asset);
        name.text = skillName;
        spellId = skillId;
        preview.gameObject.SetActive(asset != null && SpellV4Catalog.TryGet(skillId, out _));
        iconObject.SetActive(asset != null);
        if (asset == null) return;

        icon.sprite = XianRealmPagePresentation.ResolveSkillPreview(asset);
        UiTooltip.Set(iconObject,
            skillName,
            XianRealmPagePresentation.ResolveSkillDescription(asset));
    }
}
