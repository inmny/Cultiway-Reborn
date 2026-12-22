using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Cultiway.Utils.Extension;
using static Cultiway.UI.UiJournal;
using Part = Cultiway.UI.UiNativeParts.Part;
using Object = UnityEngine.Object;

namespace Cultiway.UI;

/// <summary>用正式组件给同一组数据排两次版。样例的值、状态与尺寸只在本次试排中生效。</summary>
internal sealed class UiStyleDesk
{
    internal readonly RectTransform Root;
    private readonly Tab[] pickers = new Tab[5], groups = new Tab[8];
    private readonly Tab width, icon, words, state, amount, share;
    private readonly Text source;
    private readonly InputField customWidth;
    private readonly Action<UiStyleChoice> accept;
    private readonly Func<Actor> subject;
    private UiStyleChoice draft;
    private RectTransform samples;
    private const int MinimumWidth = 214, MaximumWidth = 370;
    private int group, extent = 282, percent = 65;
    private bool alternate, longTitle, selected = true, shared;

    private static string T(string name) => ("Cultiway.Style." + name).Localize();
    private static string StyleName(int index) => index < 0 ? T("Inherit") :
        ("Cultiway.Profile.Style." + UiStyleChoice.Key(index)).Localize();

    internal static Actor FallbackActor() =>
        SelectedUnit.unit ?? World.world?.units?.getSimpleList()?.FirstOrDefault(actor => actor != null && actor.isAlive());

    internal UiStyleDesk(Transform parent, Func<Actor> subject, Action<UiStyleChoice> apply)
    {
        this.subject = subject;
        accept = apply;
        Root = Block(parent, "StyleDesk", 0, 0, 600, 324, Color.clear).rectTransform;
        Root.gameObject.SetActive(false);
        var ink = UiPresentations.Mountain.Theme;
        UiInkVolume.Scope(Root, new UiPresentation(theme: ink, controls: ink, motion: UiMotion.PageTurn));
        Art(Root, "Paper", 0, 0, 600, 324, UiInk.Folder + "actor_paper").raycastTarget = true;
        Label(Root, "Heading", 25, 12, 136, 30, 17, Style.Gold).text = T("Desk");
        Rule(Root, 23, 47, 554);
        string[] names = { "Meter", "Data", "Tabs", "Icons", "Settings", "Lists", "Pigment", "Notice" };
        for (int i = 0; i < groups.Length; i++)
        {
            int page = i;
            groups[i] = Command(names[i], 163 + i * 52, 14, 50, () => { group = page; Paint(); });
        }

        string[] options = { "Layout", "Theme", "Controls", "Scene", "Motion" };
        for (int i = 0; i < options.Length; i++)
        {
            int index = i;
            Label(Root, options[i], 26, 56 + 35 * i, 49, 25, 10, Style.Muted).text = T(options[i]);
            pickers[i] = Command(options[i], 77, 56 + 35 * i, 78, () => Cycle(index));
        }
        share = Command("Shared", 26, 234, 129, () => { shared = !shared; Paint(); });
        Command("Reset", 26, 279, 84, () =>
        {
            draft = UiStyleChoice.Default;
            group = 0;
            shared = false;
            extent = 282;
            percent = 65;
            selected = true;
            alternate = longTitle = false;
            Paint();
        });
        customWidth = UiElements.CreateInput(Root, "ExactWidth", "", "", 82, 22);
        customWidth.contentType = InputField.ContentType.IntegerNumber;
        customWidth.characterLimit = 3;
        UiNumberStep.Attach(customWidth, 82, MinimumWidth, MaximumWidth);
        Place((RectTransform)customWidth.transform.parent, 313, 281, 82, 22);
        customWidth.onValueChanged.AddListener(raw =>
        {
            if (!int.TryParse(raw, out int next) || next < MinimumWidth || next > MaximumWidth || extent == next) return;
            extent = next;
            Paint();
        });
        customWidth.onEndEdit.AddListener(_ => customWidth.SetTextWithoutNotify(extent.ToString()));
        width = Command("Width", 177, 234, 75, () =>
        {
            extent = extent < 282 ? 282 : extent < 350 ? 350 : MinimumWidth;
            Paint();
        });
        icon = Command("Symbol", 257, 234, 75, () => { alternate = !alternate; Paint(); });
        words = Command("Caption", 337, 234, 75, () => { longTitle = !longTitle; Paint(); });
        state = Command("State", 417, 234, 75, () => { selected = !selected; Paint(); });
        amount = Command("Amount", 497, 234, 75, () => { percent = percent == 100 ? 0 : Math.Min(100, percent + 20); Paint(); });
        Rule(Root, 23, 269, 554);
        source = Label(Root, "Source", 119, 280, 188, 24, 9, Style.Muted);
        Command("Cancel", 407, 279, 78, Hide);
        Command("Apply", 490, 279, 82, Commit).Select(true);
    }

    private Tab Command(string key, int x, int y, int w, UnityEngine.Events.UnityAction run)
    {
        var tab = new Tab(Root, "Style" + key, x, y, w, 25, null, run);
        tab.Text.text = T(key);
        return tab;
    }

    internal void Open(UiStyleChoice current)
    {
        draft = current;
        shared = UiInkVolume.SharedControls != null;
        Root.SetAsLastSibling();
        Root.gameObject.SetActive(true);
        Paint();
        UiInkVolume.Turn(Root);
    }

    internal void Hide()
    {
        if (samples != null)
        {
            samples.gameObject.SetActive(false);
            Object.Destroy(samples.gameObject);
            samples = null;
        }
        Root.gameObject.SetActive(false);
    }

    private void Commit()
    {
        UiInkVolume.Share(shared ? (draft.Controls < 0 ? draft.Theme : draft.Controls) : -1);
        Hide();
        accept(draft);
    }

    private void Cycle(int index)
    {
        switch (index)
        {
            case 0: draft.Compact = !draft.Compact; break;
            case 1: draft.Theme = (draft.Theme + 1) % UiPresentations.Choices.Length; break;
            case 2: draft.Controls = UiStyleChoice.Next(draft.Controls); break;
            case 3: draft.Scene = UiStyleChoice.Next(draft.Scene); break;
            case 4: draft.Motion = UiStyleChoice.Next(draft.Motion); break;
        }
        Paint();
    }

    private void Paint()
    {
        pickers[0].Text.text = ("Cultiway.Profile." + (draft.Compact ? "Compact" : "Wide")).Localize();
        pickers[1].Text.text = StyleName(draft.Theme);
        pickers[2].Text.text = StyleName(draft.Controls);
        pickers[3].Text.text = draft.Scene == 4 ? T("None") : StyleName(draft.Scene);
        pickers[4].Text.text = draft.Motion < 0 ? T("Inherit") : T("Motion" + draft.Motion);
        for (int i = 0; i < groups.Length; i++) groups[i].Select(i == group);
        share.Select(shared);
        share.Text.text = T(shared ? "All" : "Local");
        customWidth.SetTextWithoutNotify(extent.ToString());
        width.Text.text = T("Width") + " " + extent;
        amount.Text.text = percent + "%";
        amount.Select(false, group is 0 or 4 or 6);
        icon.Select(alternate);
        words.Select(longTitle);
        state.Select(selected, group != 0);
        state.Text.text = T(selected ? "Selected" : "Ordinary");
        if (samples != null)
        {
            samples.gameObject.SetActive(false);
            Object.Destroy(samples.gameObject);
        }
        samples = Block(Root, "Samples", 173, 50, 403, 180, Color.clear).rectTransform;
        var choice = draft.Resolve();
        Sample(0, UiPresentations.Original.Theme, T("Reference"), 214, false);
        Sample(89, choice.Widgets, T("Preview") + " · " + StyleName(draft.Controls < 0 ? draft.Theme : draft.Controls), extent, true);
        source.text = group switch
        {
            0 => "windows/unit · HealthBar / Mana",
            1 => "ui/KeyValueFieldStats · IconValue",
            2 => "ui/WindowMetaTabButton · TabToggleGeneric",
            3 => "ui/UnitAvatarElement · EquipmentButton",
            4 => "ui/SettingButton · Switch / SliderArea",
            5 => "SearchField · SortButtonGeneric · UnfoldButton",
            6 => "ColorElement · PrefabWorldBoxButton",
            _ => "list_window_list · MapTagButton · ToggleButton"
        };
    }

    private void Sample(int y, UiSkin skin, string heading, int extent, bool edit)
    {
        Label(samples, "Legend", 4, y, 392, 17, 9, Style.Gold).text = heading;
        var sheet = Block(samples, edit ? "Preview" : "Reference", 4, y + 18, 395, 66, Color.white);
        sheet.sprite = UiResources.GetSprite(skin.Native ? UiResources.WindowInner : skin.Paper);
        sheet.type = Image.Type.Sliced;
        var host = sheet.rectTransform;
        UiInkVolume.Scope(host, new UiPresentation(theme: skin, controls: skin, motion: UiMotion.Still));
        int left = (395 - extent) / 2;
        string title = edit && longTitle ? T("Long") : T("Short");
        string path = edit && alternate ? "cultiway/icons/iconKnight" : "cultiway/icons/iconCultivation";
        Sprite symbol = UiResources.GetSprite(path);
        var actor = subject?.Invoke() ?? FallbackActor();
        if (group == 0)
        {
            float max = actor == null ? 100 : actor.getMaxHealth();
            UiResourceMeter.Create(host, left, 12, extent).Set(edit && longTitle ? title : T("Life"),
                edit ? max * percent / 100 : actor == null ? max : actor.getHealth(), max, Style.Health,
                edit && alternate ? symbol : null);
            UiResourceMeter.Create(host, left, 36, extent).Set(T("Mana"), edit ? 100 - percent : 35, 100, Style.Mana);
        }
        else if (group == 1)
        {
            var stat = Block(host, "Stat", left, 10, extent, 18, Color.clear).rectTransform;
            var key = Label(stat, "Key", 2, 0, 65, 18, 9, Style.Muted);
            var value = Label(stat, "Value", 71, 0, extent - 74, 18, 10, Style.Ivory, TextAnchor.MiddleRight);
            key.text = title;
            value.text = actor?.getName() ?? T("Preview");
            var row = UiFactRow.Attach(stat, key, value, selected && edit ? 1 : 0);
            row.Refresh();
            var age = Prefab.CharacterPanelIconValue.Instantiate(host, pName: "Age");
            Place((RectTransform)age.transform, left, 33, 64, 20);
            int ageValue = actor?.getAge() ?? 18;
            age.Setup(new CharacterPanelIconValueState(ageValue.ToString(), "ui/icons/iconAge", T("Age")));
            var caption = UiCountHeading.Create(host, left + 69, 32, extent - 69);
            caption.Set(title, ageValue, symbol);
        }
        else if (group == 2)
        {
            var tab = new Tab(host, "Side", left, 17, 31, 31, path, null);
            tab.Text.text = title;
            tab.SetVertical(true);
            tab.Select(!edit || selected);
            for (int i = 0; i < 2; i++)
            {
                int index = i;
                int w = (extent - 42) / 2;
                var filter = new Tab(host, "Filter", left + 39 + i * (w + 3), 18, w, 29, path,
                    () => { selected = index == 0; Paint(); });
                filter.Text.text = i == 0 ? title : T("Other");
                filter.Select(i == 0 ? !edit || selected : edit && !selected);
                filter.Button.interactable = edit;
            }
        }
        else if (group == 3)
        {
            var avatar = UiNativeParts.Copy(Part.Avatar, host);
            UiJournal.Place(avatar, left, 9, 48, 48);
            avatar.gameObject.SetActive(true);
            avatar.GetComponent<UiUnitAvatarElement>().show(actor);
            Label(host, "Title", left + 56, 8, extent - 60, 16, 9, Style.Gold).text = title;
            for (int i = 0; i < 4; i++)
            {
                var socket = Art(host, "Slot", left + 55 + i * (extent - 55) / 4, 25, 32, 32, UiResources.Socket);
                var image = Block(socket.transform, "Icon", 5, 5, 22, 22, Color.white);
                UiJournal.Action(socket, () => { selected = !selected; Paint(); }).interactable = edit;
                var face = UiIconSeat.Attach(socket, image, Part.Equipment);
                face.Set(i == 0 ? symbol : UiResources.GetSprite(i == 1 ? "ui/icons/iconDamage" :
                    i == 2 ? "ui/icons/iconMana" : "cultiway/icons/iconTab"), i == 0 && edit && selected,
                    isLocked: i == 3, isFavorite: i == 1);
            }
        }
        else
        {
            var groupArea = Block(host, "Controls", left, 0, extent, 66, Color.clear).rectTransform;
            groupArea.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = edit;
            if (group == 4)
            {
                var slider = UiElements.CreateNativeSlider(groupArea, "Strength", extent - 60, 24, 0, 100, edit ? percent : 65);
                Place((RectTransform)slider.transform.parent, 0, 34, extent - 60, 24);
                var value = Label(groupArea, "Reading", extent - 58, 34, 52, 22, 11, Style.Gold, TextAnchor.MiddleCenter);
                value.text = (edit ? percent : 65) + "%";
                slider.wholeNumbers = true;
                slider.onValueChanged.AddListener(next =>
                {
                    percent = (int)next;
                    amount.Text.text = value.text = percent + "%";
                });
                UiCommandFace.Switch(Key("Switch", title, 0, 6, extent - 65), !edit || selected);
                var toggle = UiElements.CreateIconToggle(groupArea, "Toggle", path, !edit || selected, 28, 23);
                Place((RectTransform)toggle.transform, extent - 58, 6, 28, 23);
                var box = UiElements.CreateToggle(groupArea, "Check", "", !edit || selected, 18, 22);
                Place((RectTransform)box.transform, extent - 21, 6, 18, 22);
            }
            else if (group == 5)
            {
                var search = UiSearchField.Create(groupArea, "Find", title, T("Short"), extent - 90, 24,
                    edit && alternate ? path : UiIcons.Search);
                Place((RectTransform)search.Input.transform, 0, 6, extent - 90, 24);
                UiCommandFace.Sort(Key("Order", T("Age"), extent - 85, 6, 85), edit && selected);
                UiCommandFace.Fold(Key("Branch", title + "  12", 0, 35, extent), edit && selected);
            }
            else if (group == 6)
            {
                for (int i = 0; i < 6; i++)
                {
                    int index = i;
                    float hue = Mathf.Repeat(.08f + i * .15f + (alternate && edit ? .5f : 0), 1);
                    var button = UiElements.CreateSwatchButton(groupArea, "Pigment" + i,
                        Color.HSVToRGB(hue, .7f, .88f), 23, () => { percent = index * 20; Paint(); },
                        i == (edit && selected ? Mathf.RoundToInt(percent / 20f) : 0));
                    Place((RectTransform)button.transform, i * (extent - 23) / 5, 5, 23, 23);
                }
                UiCommandFace.Action(Key("Action", title, 0, 34, extent));
            }
            else
            {
                var hint = new UiEmptyState(groupArea, T("Empty"), extent, 26, path);
                Place(hint.Root, 0, 5, extent, 26);
                var tag = UiElements.CreateIconTextButton(groupArea, "Tag", path, title, extent - 40, 23, Toggle);
                Place((RectTransform)tag.transform, 0, 36, extent - 40, 23);
                var flag = UiElements.CreateStateIconToggle(groupArea, "Flag", UiIcons.ToggleOff, UiIcons.ToggleOn,
                    !edit || selected, 32, 23);
                Place((RectTransform)flag.transform, extent - 32, 36, 32, 23);
            }

            void Toggle() { selected = !selected; Paint(); }

            Button Key(string id, string text, int x, int top, int w)
            {
                var button = UiElements.CreateButton(groupArea, id, text, w, 24, Toggle);
                Place((RectTransform)button.transform, x, top, w, 24);
                button.GetComponentInChildren<Text>().fontSize = 10;
                return button;
            }
        }
    }
}
