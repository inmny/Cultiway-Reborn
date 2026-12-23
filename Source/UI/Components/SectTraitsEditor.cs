using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Core.Libraries;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Cultiway.UI.Components;

public class SectTraitsEditor : TraitsEditor<SectTrait, SectTraitButton, SectTraitEditorButton, SectTraitGroupAsset, SectTraitGroupElement>
{
    private const string SectIconPath = "cultiway/icons/iconSect";
    private const string TraitTabTitleKey = "tab_sect_trait_editor";
    private const string TraitTabDescriptionKey = "tab_sect_trait_editor_description";
    private const string TraitTitleKey = "traits_sect";
    private const string TraitEditorDescriptionKey = "traits_sect_editor_description";

    public override MetaType meta_type => MetaTypeExtend.Sect.Back();

    public override List<SectTraitGroupAsset> augmentation_groups_list => ModClass.L.SectTraitGroupLibrary.list;

    public override List<SectTrait> all_augmentations_list => ModClass.L.SectTraitLibrary.list;

    /// <summary>仅为宗门窗口配置特性编辑器及其独立模板。</summary>
    /// <param name="window">从国家窗口复制的宗门窗口。</param>
    /// <param name="content">宗门窗口的内容节点。</param>
    internal static void Setup(SectWindow window, Transform content)
    {
        Transform traitsContent = content.Find("content_traits_editor")
                                  ?? throw new InvalidOperationException("SectWindow 缺少原版 content_traits_editor");

        ConfigureTraitTab(window);
        ConfigureTraitTitle(traitsContent);
        ConfigureTraitLocalizedTexts(window);
        foreach (var editor in window.GetComponentsInChildren<KingdomTraitsEditor>(true))
            ReplaceEditor(editor);
        foreach (var source in window.GetComponentsInChildren<KingdomTraitsContainer>(true))
        {
            var target = source.gameObject.AddComponent<SectTraitsContainer>();
            source.CopyCompatibleSerializedFieldsTo(target);
            target._prefab_trait = CloneButton(source._prefab_trait);
            Object.DestroyImmediate(source);
        }
        foreach (var source in window.GetComponentsInChildren<KingdomSelectedContainerTraits>(true))
        {
            var target = source.gameObject.AddComponent<SectSelectedContainerTraits>();
            source.CopyCompatibleSerializedFieldsTo(target);
            target._prefab_trait = CloneButton(source._prefab_trait);
            Object.DestroyImmediate(source);
        }
    }

    private static void ConfigureTraitTab(SectWindow window)
    {
        WindowMetaTab[] tabs = window.GetComponentsInChildren<WindowMetaTab>(true);
        for (int i = 0; i < tabs.Length; i++)
        {
            WindowMetaTab tab = tabs[i];
            TipButton tipButton = tab.GetComponent<TipButton>();
            if (tipButton == null || tipButton.textOnClick != "tab_kingdom_trait_editor") continue;

            tipButton.textOnClick = TraitTabTitleKey;
            tipButton.textOnClickDescription = TraitTabDescriptionKey;
            tipButton.text_description_2 = string.Empty;
            UpdateTabWorldTip(tab);
        }
    }

    private static void ConfigureTraitTitle(Transform traitsContent)
    {
        Transform title = traitsContent.Find("tab_title_container_kingdom")
                          ?? traitsContent.Find("tab_title_container_traits");
        if (title == null) return;

        title.name = "tab_title_container_sect_traits";
        title.Find("title_tab")?.GetComponent<LocalizedText>()?.setKeyAndUpdate(TraitTitleKey);

        Sprite icon = SpriteTextureLoader.getSprite(SectIconPath);
        SetImageSprite(title.Find("icon_left"), icon);
        SetImageSprite(title.Find("icon_right"), icon);
    }

    private static void ConfigureTraitLocalizedTexts(SectWindow window)
    {
        LocalizedText[] localizedTexts = window.GetComponentsInChildren<LocalizedText>(true);
        for (int i = 0; i < localizedTexts.Length; i++)
        {
            LocalizedText localizedText = localizedTexts[i];
            switch (localizedText.key)
            {
                case "traits_kingdom":
                case "traits_culture":
                    localizedText.setKeyAndUpdate(TraitTitleKey);
                    break;
                case "tab_kingdom_trait_editor":
                    localizedText.setKeyAndUpdate(TraitTabTitleKey);
                    break;
                case "traits_kingdom_editor_description":
                    localizedText.setKeyAndUpdate(TraitEditorDescriptionKey);
                    break;
            }
        }
    }

    /// <summary>仅在宗门窗口副本上更换编辑器，原版按钮和分组模板由各自的副本承载。</summary>
    /// <param name="source">宗门窗口内的原版编辑器组件。</param>
    private static void ReplaceEditor(KingdomTraitsEditor source)
    {
        var target = source.gameObject.AddComponent<SectTraitsEditor>();
        source.CopyCompatibleSerializedFieldsTo(target);
        target.prefab_augmentation = CloneButton(source.prefab_augmentation);
        target.prefab_editor_augmentation = CloneEditorButton(source.prefab_editor_augmentation);
        target.prefab_augmentation_group = CloneGroup(source.prefab_augmentation_group);
        target.window_title_text?.setKeyAndUpdate(TraitTabTitleKey);
        Object.DestroyImmediate(source);
    }

    /// <summary>原版国家底栏也引用此模板，先放入未激活的模板库再替换副本上的组件。</summary>
    /// <param name="source">原版共享的国家特性按钮。</param>
    private static SectTraitButton CloneButton(KingdomTraitButton source)
    {
        if (source == null) return null;
        var copy = Object.Instantiate(source, ModClass.I.PrefabLibrary, false);
        var target = copy.gameObject.AddComponent<SectTraitButton>();
        Object.DestroyImmediate(copy);
        return target;
    }

    /// <summary>编辑按钮与特性按钮在同一物体上，整体复制以保留选中图标的内部引用。</summary>
    /// <param name="source">原版共享的国家特性编辑按钮。</param>
    private static SectTraitEditorButton CloneEditorButton(KingdomTraitEditorButton source)
    {
        if (source == null) return null;
        var copy = Object.Instantiate(source, ModClass.I.PrefabLibrary, false);
        var target = copy.gameObject.AddComponent<SectTraitEditorButton>();
        target.selected_icon = copy.selected_icon;
        target.augmentation_button = copy.gameObject.AddComponent<SectTraitButton>();
        Object.DestroyImmediate(copy.GetComponent<KingdomTraitButton>());
        Object.DestroyImmediate(copy);
        return target;
    }

    /// <summary>为宗门单独复制分组标题、计数器和按钮容器。</summary>
    /// <param name="source">原版共享的国家特性分组。</param>
    private static SectTraitGroupElement CloneGroup(KingdomTraitGroupElement source)
    {
        if (source == null) return null;
        var copy = Object.Instantiate(source, ModClass.I.PrefabLibrary, false);
        var target = copy.gameObject.AddComponent<SectTraitGroupElement>();
        copy.CopyCompatibleSerializedFieldsTo(target);
        Object.DestroyImmediate(copy);
        return target;
    }

    private static void SetImageSprite(Transform transform, Sprite sprite)
    {
        Image image = transform?.GetComponent<Image>();
        if (image != null)
        {
            image.sprite = sprite;
        }
    }

    private static void UpdateTabWorldTip(WindowMetaTab tab)
    {
        TipButton tipButton = tab.GetComponent<TipButton>();
        string worldTip = LocalizedTextManager.getText(tipButton.textOnClick);
        if (!string.IsNullOrEmpty(tipButton.textOnClickDescription))
        {
            worldTip = worldTip + "\n<size=9>" + LocalizedTextManager.getText(tipButton.textOnClickDescription) + "</size>";
        }

        tab._worldtip_text = worldTip;
    }
}
