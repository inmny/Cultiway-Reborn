using System;
using System.Linq;
using Cultiway.Abstract;
using Cultiway.Core.Skills.Shared.Wanfa;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Shared.Blueprints;
using Cultiway.Core.Skills.Shared.Components;
using Cultiway.Core.Skills.Shared.Modifiers;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Shared.Utils;
using Friflo.Engine.ECS;
using Cultiway.UI.Components;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI.Prefab;

public sealed class SkillImportRow : APrefabPreview<SkillImportRow>
{
    private UiListRowChrome _chrome;
    private Image _icon;
    private LayoutElement _labelsLayout;
    private Text _name;
    private Text _detail;
    private Button _import;
    private Button _edit;

    protected override void OnInit()
    {
        _chrome = UiListRowChrome.From(gameObject);
        _icon = transform.Find("Icon").GetComponent<Image>();
        _labelsLayout = transform.Find("Labels").GetComponent<LayoutElement>();
        _name = transform.Find("Labels/Name").GetComponent<Text>();
        _detail = transform.Find("Labels/Detail").GetComponent<Text>();
        _import = transform.Find("Import").GetComponent<Button>();
        _edit = transform.Find("Edit").GetComponent<Button>();
    }

    public void Setup(Entity container, Action import, Action edit)
    {
        Init();
        _labelsLayout.preferredWidth = 132f;
        _import.gameObject.SetActive(true);
        _edit.gameObject.SetActive(true);
        var skill = container.GetComponent<SkillContainer>();
        _name.text = container.HasName ? container.Name.value : skill.SkillEntityAssetID.Localize();
        var trajectory = SkillBlueprintTrajectory.ResolveEffectiveId(container);
        var modifierCount = container.GetComponentTypes().Count(type =>
        {
            if (!typeof(IModifier).IsAssignableFrom(type) || type == typeof(Trajectory)) return false;
            var modifier = ModClass.I.SkillServices.ModifierLib.GetByComponentType(type);
            return modifier != null && !modifier.EditorDerived;
        });
        var itemLevel = container.GetComponent<ItemLevel>();
        _detail.text = string.Format("Cultiway.Wanfa.UI.Format.ImportDetail".Localize(),
            SkillCastResourceFormatter.FormatItemLevel(skill.CastResourceRequirement, itemLevel),
            trajectory.Localize(), modifierCount);
        _icon.sprite = skill.Asset.ResolveIcon(skill.AnimationIndex);
        UiTooltip.Set(_icon.gameObject, () => SkillTooltip.Show(_icon.gameObject, container));

        var signature = SkillContainerSignature.Build(container);
        var imported = WanfaPavilionService.Instance.ContainsSignature(signature);
        _chrome.SetState(imported ? UiControlState.Selected : UiControlState.Normal);
        _import.interactable = !imported;
        _import.onClick.RemoveAllListeners();
        _import.onClick.AddListener(import.Invoke);
        UiTooltip.Set(_import.gameObject,
            imported ? "Cultiway.Wanfa.UI.Action.Imported" : "Cultiway.Wanfa.UI.Action.Import",
            imported ? "Cultiway.Wanfa.UI.Tooltip.Imported" : "Cultiway.Wanfa.UI.Tooltip.Import");
        _edit.interactable = imported;
        _edit.onClick.RemoveAllListeners();
        _edit.onClick.AddListener(edit.Invoke);
        UiTooltip.Set(_edit.gameObject, "Cultiway.Wanfa.UI.Action.Edit",
            imported ? "Cultiway.Wanfa.UI.Tooltip.EditActorSkill" : "Cultiway.Wanfa.UI.Tooltip.EditRequiresImport");
    }

    /// <summary>把来源授予技能显示为不可导入、不可编辑的只读条目。</summary>
    public void SetupReadOnly(Entity container, string detail)
    {
        Init();
        ref SkillContainer skill = ref container.GetComponent<SkillContainer>();
        _name.text = container.HasName ? container.Name.value : skill.SkillEntityAssetID.Localize();
        _detail.text = detail;
        _icon.sprite = skill.Asset.ResolveIcon(skill.AnimationIndex);
        UiTooltip.Set(_icon.gameObject, () => SkillTooltip.Show(_icon.gameObject, container));
        _labelsLayout.preferredWidth = 196f;
        _import.gameObject.SetActive(false);
        _edit.gameObject.SetActive(false);
        _chrome.SetState(UiControlState.Normal);
    }

    /// <summary>实际掌握的构造直接进入正式改造，不创建旧法术实体副本。</summary>
    /// <param name="entry">当前构造摘要。</param>
    /// <param name="edit">打开独立草稿。</param>
    public void SetupConstruction(ConstructionEntry entry, Action edit)
    {
        Init();
        _name.text = entry.Name ?? LocalizedTextManager.getText("Cultiway.Construction.Unnamed");
        _detail.text = string.Format(LocalizedTextManager.getText("Cultiway.Construction.ActorDetail"), entry.Revision, entry.Forms);
        _labelsLayout.preferredWidth = 164f;
        UiResources.SetImage(_icon, UiIcons.Options);
        UiTooltip.Set(_icon.gameObject, _name.text, _detail.text);
        _import.gameObject.SetActive(false); _edit.gameObject.SetActive(true); _edit.interactable = true;
        _edit.onClick.RemoveAllListeners(); _edit.onClick.AddListener(edit.Invoke);
        UiTooltip.Set(_edit.gameObject, "Cultiway.Construction.Properties", "Cultiway.Construction.ReplaceHint");
        _chrome.SetState(UiControlState.Normal);
    }

    internal void ClearWorldBinding()
    {
        _import.onClick.RemoveAllListeners();
        _edit.onClick.RemoveAllListeners();
        UiTooltip.Clear(_icon.gameObject);
    }

    private static void _init()
    {
        var obj = UiLayout.Create(ModClass.I.PrefabLibrary, nameof(SkillImportRow), true, 238f, 38f, 3f);
        UiListRowChrome.Attach(obj, false);
        var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        icon.transform.SetParent(obj.transform, false);
        UiLayout.SetSize(icon.transform, 34f, 34f);
        icon.GetComponent<Image>().preserveAspect = true;
        var labels = UiLayout.Create(obj.transform, "Labels", false, 132f, 34f, 0f);
        UiElements.CreateText(labels.transform, "Name", string.Empty, 132f, 18f, 7, TextAnchor.MiddleLeft,
            FontStyle.Bold);
        UiElements.CreateText(labels.transform, "Detail", string.Empty, 132f, 16f, 6);
        UiElements.CreateIconButton(obj.transform, "Import", UiIcons.Import, 28f, 24f, () => { });
        UiElements.CreateIconButton(obj.transform, "Edit", UiIcons.Edit, 28f, 24f, () => { });
        Prefab = obj.AddComponent<SkillImportRow>();
    }
}
