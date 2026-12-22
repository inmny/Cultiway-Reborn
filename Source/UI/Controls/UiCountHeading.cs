using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.UI;

/// <summary>标题、两端图标及计数各自分配空间。窗口与试排页共用同一标题。</summary>
internal sealed class UiCountHeading : UiControlPart
{
    private Image plate;
    private Text label, counter;
    private Image left, right;
    private string caption;
    private int amount;
    private Sprite symbol;

    internal static UiCountHeading Create(Transform host, float x, float y, float width)
    {
        var rect = UiNativeParts.Copy(UiNativeParts.Part.Title, host);
        Place(rect, x, y, width, 20);
        UiNativeParts.DisplayOnly(rect);
        var heading = rect.gameObject.AddComponent<UiCountHeading>();
        heading.plate = rect.GetComponent<Image>();
        heading.label = rect.Find("title_tab").GetComponent<Text>();
        heading.counter = rect.Find("title_tab_counter").GetComponent<Text>();
        heading.left = rect.Find("icon_left").GetComponent<Image>();
        heading.right = rect.Find("icon_right").GetComponent<Image>();
        Fit(heading.label, 7);
        Place(heading.label.rectTransform, 18, 0, width - 64, 20);
        Place(heading.counter.rectTransform, width - 45, 0, 26, 20);
        rect.gameObject.SetActive(true);
        return heading;
    }

    internal void Set(string title, int count, Sprite icon)
    {
        caption = title;
        amount = count;
        symbol = icon;
        Refresh();
    }

    protected override void Render()
    {
        var skin = Appearance.Widgets;
        var prefab = UiNativeParts.Template(UiNativeParts.Part.Title).GetComponent<Image>();
        plate.sprite = skin.Native ? prefab.sprite : UiResources.GetSprite(skin.Surface(UiInk.Wash));
        plate.type = skin.Native ? prefab.type : Image.Type.Sliced;
        // 原件是普通图，忽略了关闭中心填充的标记。换成切片时标题下方必须铺满。
        plate.fillCenter = !skin.Native || prefab.fillCenter;
        plate.color = skin.Native ? prefab.color : Color.white;
        label.font = counter.font = UiTheme.Current.Font;
        label.fontSize = counter.fontSize = 9;
        label.resizeTextMaxSize = 9;
        label.alignment = counter.alignment = TextAnchor.MiddleCenter;
        label.color = Style.Ivory;
        counter.color = Style.Gold;
        label.text = caption;
        counter.text = amount.ToString();
        left.sprite = right.sprite = symbol;
        left.enabled = right.enabled = symbol != null;
    }
}
