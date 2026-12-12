using System;
using Cultiway.Abstract;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Blueprints;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills;
using Friflo.Engine.ECS;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI.Prefab;

public sealed class ActorSkillRow : APrefabPreview<ActorSkillRow>
{
    private UiListRowChrome _chrome;
    private Image _icon;
    private LayoutElement _labelsLayout;
    private Text _name;
    private Text _detail;
    private Button _edit;

    protected override void OnInit()
    {
        _chrome = UiListRowChrome.From(gameObject);
        _icon = transform.Find("Icon").GetComponent<Image>();
        var inspectIcon = _icon.gameObject.AddComponent<Button>();
        inspectIcon.targetGraphic = _icon;
        inspectIcon.onClick.AddListener(_chrome.Button.onClick.Invoke);
        _icon.gameObject.AddComponent<TipButton>().showOnClick = false;
        _labelsLayout = transform.Find("Labels").GetComponent<LayoutElement>();
        _name = transform.Find("Labels/Name").GetComponent<Text>();
        _detail = transform.Find("Labels/Detail").GetComponent<Text>();
        _edit = transform.Find("Edit").GetComponent<Button>();
    }

    /// <summary>人物总览与列表共用图标缺失时的占位图，避免绘制空白方块。</summary>
    internal static Sprite DisplayIcon(SkillContainer skill) =>
        skill.Asset?.ResolveIcon(skill.AnimationIndex) ?? UiResources.GetSprite(UiIcons.Spell);

    /// <summary>把来源授予技能显示为不可导入、不可编辑的只读条目。</summary>
    public void SetupReadOnly(Entity container, string detail)
    {
        Init();
        ref SkillContainer skill = ref container.GetComponent<SkillContainer>();
        _name.text = container.HasName ? container.Name.value : skill.SkillEntityAssetID.Localize();
        _detail.text = detail ?? SkillCastResourceFormatter.FormatItemLevel(skill.CastResourceRequirement,
            container.GetComponent<ItemLevel>());
        _icon.sprite = DisplayIcon(skill);
        _chrome.Button.onClick.RemoveAllListeners();
        _chrome.Button.onClick.AddListener(() => WindowNewCreatureInfo.Inspection.ShowSkill(container, detail));
        UiTooltip.Set(_icon.gameObject, () => SkillTooltip.Show(_icon.gameObject, container));
        _labelsLayout.preferredWidth = 196f;
        _edit.gameObject.SetActive(false);
        _chrome.SetState(UiControlState.Normal);
    }

    /// <summary>实际掌握的构造直接进入正式改造，不创建旧法术实体副本。</summary>
    /// <param name="entry">当前构造摘要。</param>
    /// <param name="edit">打开独立草稿。</param>
    public void SetupConstruction(ConstructionEntry entry, Action edit)
    {
        Init();
        _chrome.Button.onClick.RemoveAllListeners();
        _chrome.Button.onClick.AddListener(edit.Invoke);
        _name.text = entry.Name ?? LocalizedTextManager.getText("Cultiway.Construction.Unnamed");
        _detail.text = string.Format(LocalizedTextManager.getText("Cultiway.Construction.ActorDetail"), entry.Revision, entry.Forms);
        _labelsLayout.preferredWidth = 164f;
        _icon.sprite = UiResources.GetSprite(UiIcons.Options);
        UiTooltip.Set(_icon.gameObject, _name.text, _detail.text);
        _edit.gameObject.SetActive(true);
        _edit.interactable = true;
        _edit.onClick.RemoveAllListeners(); _edit.onClick.AddListener(edit.Invoke);
        UiTooltip.Set(_edit.gameObject, "Cultiway.Construction.Properties", "Cultiway.Construction.ReplaceHint");
        _chrome.SetState(UiControlState.Normal);
    }

    internal void ClearWorldBinding()
    {
        _chrome.Button.onClick.RemoveAllListeners();
        _edit.onClick.RemoveAllListeners();
        UiTooltip.Clear(_icon.gameObject);
    }

    private static void _init()
    {
        var obj = UiLayout.Create(ModClass.I.PrefabLibrary, nameof(ActorSkillRow), true, 238f, 38f, 3f);
        UiListRowChrome.Attach(obj, true);
        var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        icon.transform.SetParent(obj.transform, false);
        UiLayout.SetSize(icon.transform, 34f, 34f);
        icon.GetComponent<Image>().preserveAspect = true;
        var labels = UiLayout.Create(obj.transform, "Labels", false, 132f, 34f, 0f);
        var name = UiElements.CreateText(labels.transform, "Name", string.Empty, 132f, 18f, UiJournalStyle.Body,
            TextAnchor.MiddleLeft, FontStyle.Bold);
        var detail = UiElements.CreateText(labels.transform, "Detail", string.Empty, 132f, 16f, UiJournalStyle.Caption);
        name.color = UiJournal.Style.Ivory;
        detail.color = UiJournal.Style.Muted;
        UiJournal.Fit(name, 6);
        UiJournal.Fit(detail, 6);
        UiElements.CreateIconButton(obj.transform, "Edit", UiIcons.Edit, 28f, 24f, () => { });
        Prefab = obj.AddComponent<ActorSkillRow>();
    }
}
