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

    internal static void Setup(SectWindow window, Transform content)
    {
        Transform traitsContent = content.Find("content_traits_editor")
                                  ?? throw new InvalidOperationException("SectWindow 缺少原版 content_traits_editor");

        ConfigureTraitTab(window);
        ConfigureTraitTitle(traitsContent);
        ConfigureTraitLocalizedTexts(window);
        SetupTraitTemplates(window);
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

    /// <summary>王国窗口和底栏共用原版模板。宗门只转换自己的副本，同一个普通按钮只复制一次。</summary>
    /// <param name="window">尚未启用的宗门窗口。</param>
    private static void SetupTraitTemplates(SectWindow window)
    {
        var buttons = new Dictionary<KingdomTraitButton, SectTraitButton>();
        SectTraitButton CopyButton(KingdomTraitButton source)
        {
            if (source == null) return null;
            if (buttons.TryGetValue(source, out var button)) return button;
            button = ConvertButton(Instantiate(source, ModClass.I.PrefabLibrary));
            buttons.Add(source, button);
            return button;
        }

        foreach (var source in window.GetComponentsInChildren<KingdomTraitsEditor>(true))
        {
            var target = source.gameObject.AddComponent<SectTraitsEditor>();
            source.CopyCompatibleSerializedFieldsTo(target);
            target.prefab_augmentation = CopyButton(source.prefab_augmentation);
            target.prefab_editor_augmentation = CopyEditorButton(source.prefab_editor_augmentation);
            target.prefab_augmentation_group = CopyGroup(source.prefab_augmentation_group);
            target.window_title_text?.setKeyAndUpdate(TraitTabTitleKey);
            Object.DestroyImmediate(source);
        }

        foreach (var source in window.GetComponentsInChildren<KingdomTraitsContainer>(true))
        {
            var target = source.gameObject.AddComponent<SectTraitsContainer>();
            source.CopyCompatibleSerializedFieldsTo(target);
            target._prefab_trait = CopyButton(source._prefab_trait);
            Object.DestroyImmediate(source);
        }

        foreach (var source in window.GetComponentsInChildren<KingdomSelectedContainerTraits>(true))
        {
            var target = source.gameObject.AddComponent<SectSelectedContainerTraits>();
            source.CopyCompatibleSerializedFieldsTo(target);
            target._prefab_trait = CopyButton(source._prefab_trait);
            Object.DestroyImmediate(source);
        }
    }

    /// <summary>仅替换副本上的王国按钮，保留图标、布局和事件所在的节点。</summary>
    /// <param name="copy">普通模板副本或编辑模板副本内的按钮。</param>
    private static SectTraitButton ConvertButton(KingdomTraitButton copy)
    {
        var target = copy.gameObject.AddComponent<SectTraitButton>();
        copy.CopyCompatibleSerializedFieldsTo(target);
        Object.DestroyImmediate(copy);
        return target;
    }

    /// <summary>连同选中标识一起复制，让编辑按钮始终指向自己内部的特质按钮。</summary>
    /// <param name="source">王国特质编辑按钮模板。</param>
    private static SectTraitEditorButton CopyEditorButton(KingdomTraitEditorButton source)
    {
        if (source == null) return null;
        var copy = Instantiate(source, ModClass.I.PrefabLibrary);
        var target = copy.gameObject.AddComponent<SectTraitEditorButton>();
        target.selected_icon = copy.selected_icon;
        // 若原版改为引用外部模板，不能替换共享对象上的组件。
        var button = copy.augmentation_button;
        if (button != null && !button.transform.IsChildOf(copy.transform))
            button = Instantiate(button, copy.transform);
        target.augmentation_button = button == null ? null : ConvertButton(button);
        Object.DestroyImmediate(copy);
        return target;
    }

    /// <summary>保留原版分组模板，复制后的字段引用宗门自己的节点。</summary>
    /// <param name="source">王国特质分组模板。</param>
    private static SectTraitGroupElement CopyGroup(KingdomTraitGroupElement source)
    {
        if (source == null) return null;
        var copy = Instantiate(source, ModClass.I.PrefabLibrary);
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
