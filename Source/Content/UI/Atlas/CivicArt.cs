using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;
using Cultiway.UI;

namespace Cultiway.Content.UI.Atlas;

/// <summary>经营画卷的像素图件和说明场景。场景在一张图集内，名录使用独立小图。</summary>
internal static class CivicArt
{
    internal const string Folder = "cultiway/ui/civic/";
    internal static string T(string key) => LocalizedTextManager.getText("Cultiway.Civic." + key);
    internal static string F(string key, params object[] values) => string.Format(T(key), values);
    internal static Sprite Icon(string icon) => UiResources.GetSprite(Folder + icon);

    /// <summary>无自动排版的子页，用于局部地图及带操作的示意图。</summary>
    internal static RectTransform Panel(Transform parent, string name, float width, float height)
    {
        var root = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(parent, false);
        UiLayout.SetSize(root, width, height);
        return root;
    }

    /// <summary>绘制单幅场景，按容器比例从格子中间取景，留出接缝。</summary>
    internal static void Scene(RawImage art, int cell)
    {
        var sprite = UiResources.GetSprite("cultiway/ui/policy_scenes");
        art.texture = sprite.texture;
        var rect = art.rectTransform.rect;
        float w = .326f, h = .24f;
        float ratio = rect.width / rect.height * sprite.texture.height / sprite.texture.width;
        w = Mathf.Min(w, h * ratio);
        h = w / ratio;
        art.uvRect = new Rect((cell % 3 + .5f) / 3 - w / 2, 1 - (cell / 3 + .5f) / 4 - h / 2, w, h);
    }

    internal static RawImage Picture(Transform parent, float x, float y, float w, float h, int cell)
    {
        var art = Panel(parent, "Landscape", w, h).gameObject.AddComponent<RawImage>();
        art.raycastTarget = false;
        Place(art.rectTransform, x, y, w, h);
        Scene(art, cell);
        return art;
    }

    /// <summary>村庄用建成的市政厅或篝火，初建时显示原版城市图标。</summary>
    internal static Sprite Village(City city) => city.getBuildingOfType("type_hall")?.getLastColoredSprite()
        ?? city.getBuildingOfType("type_bonfire")?.getLastColoredSprite() ?? UiResources.GetSprite(CityIcon);

    internal const string CityIcon = "ui/icons/iconVillages", Army = "ui/icons/iconArmyDefenders", People = "ui/icons/iconPopulation",
        Home = "ui/icons/iconHouseTier0", Grain = "ui/icons/iconResWheat", Stores = "ui/icons/iconCityInventory",
        Station = "cultiway/icons/plots/iconTrainStation", Engine = "actors/train/head/right/1",
        Cargo = "actors/train/cargo/right/1", Network = "cultiway/icons/plots/iconTrainNet";
}

/// <summary>按从左到右的顺序呈现生产步骤与数量。亮起的箭头只表示流程方向。</summary>
internal sealed class CivicFlow : MonoBehaviour
{
    private Text[] captions, arrows;
    private Image[] icons;
    private Image traveling;
    private float span;
    private int step = -1;

    internal static CivicFlow Create(Transform host, float x, float y, float width, int count, bool connected = true)
    {
        var panel = CivicArt.Panel(host, "Flow", width, 40);
        Place(panel, x, y, width, 40);
        var flow = panel.gameObject.AddComponent<CivicFlow>();
        flow.icons = new Image[count];
        flow.captions = new Text[count];
        flow.arrows = new Text[count - 1];
        float span = flow.span = width / count;
        for (int i = 0; i < count; i++)
        {
            float center = (i + .5f) * span;
            flow.icons[i] = Block(panel, "Icon", center - 12, 0, 24, 24, Color.white);
            flow.icons[i].preserveAspect = true;
            flow.captions[i] = Label(panel, "Amount", span * i, 24, span, 16, 10, Style.Ivory, TextAnchor.MiddleCenter);
            if (!connected || i == count - 1) continue;
            var link = Label(panel, "Arrow", (i + 1) * span - 11, 3, 22, 17, 15, Style.Gold, TextAnchor.MiddleCenter);
            link.text = "→";
            flow.arrows[i] = link;
        }
        if (connected)
        {
            flow.traveling = Block(panel, "Transfer", 0, 0, 12, 12, Color.white);
            flow.traveling.preserveAspect = true;
        }
        return flow;
    }

    internal void Set(int index, string icon, string text) => Set(index, CivicArt.Icon(icon), text);

    /// <summary>从实际资源、建筑或车辆帧绑定流程图。</summary>
    internal void Set(int index, Sprite sprite, string text)
    {
        icons[index].sprite = sprite;
        captions[index].text = text;
    }

    private void Update()
    {
        if (traveling == null) return;
        float time = Time.unscaledTime * .82f;
        int index = (int)time % arrows.Length;
        if (index != step)
        {
            if (step >= 0) icons[step].transform.localScale = Vector3.one;
            step = index;
            for (int i = 0; i < arrows.Length; i++) arrows[i].color = i == step ? Style.Gold : Style.Divider;
        }
        float t = time % 1;
        float lift = Mathf.Sin(t * Mathf.PI);
        traveling.sprite = icons[index].sprite;
        traveling.color = new Color(1, 1, 1, Mathf.Clamp01(4 * lift));
        icons[step].transform.localScale = Vector3.one * (1 + .12f * lift);
        Place(traveling.rectTransform, Mathf.Round((step + .5f + t) * span) - 6, 6 - Mathf.Round(11 * lift), 12, 12);
    }
}
