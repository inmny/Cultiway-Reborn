using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.UI;

/// <summary>远近图层保持源像素比例。窄画心裁边，宽画心在空余处露出底纸。</summary>
internal sealed class UiLandscape
{
    private readonly RectTransform area;
    private readonly Image sky, near;
    private readonly Image[] details = new Image[12];
    private UiAccent accent;
    private float origin;
    private int count;

    internal UiLandscape(RectTransform paper, int index)
    {
        area = Block(paper, "Landscape", 0, 0, 0, 0, Color.clear).rectTransform;
        area.SetSiblingIndex(index);
        area.gameObject.AddComponent<RectMask2D>();
        sky = Block(area, "Sky", 0, 0, 0, 0, Color.white);
        near = Block(area, "Near", 0, 0, 0, 0, Color.white);
    }

    internal void Hide() => area.gameObject.SetActive(false);

    internal void Show(Rect slot, float crop, UiScenery scene, float intensity = 1)
    {
        Place(area, slot.x, slot.y, slot.width, slot.height);
        area.gameObject.SetActive(true);
        sky.sprite = UiResources.GetSprite(scene.Sky);
        near.sprite = UiResources.GetSprite(scene.Foreground);
        var size = sky.sprite.rect.size;
        float x = size.x < slot.width ? Mathf.Round((slot.width - size.x) / 2) : -Mathf.Clamp(crop, 0, size.x - slot.width);
        Place(sky.rectTransform, x, 0, size.x, size.y);
        Place(near.rectTransform, x, 0, size.x, size.y);
        origin = sky.rectTransform.anchoredPosition.x;
        accent = scene.Accent;
        count = accent switch { UiAccent.Birds => 3, UiAccent.Mist => 2, UiAccent.None => 0, _ => details.Length };
        count = Mathf.RoundToInt(count * intensity);
        for (int i = 0; i < details.Length; i++)
        {
            var item = details[i];
            if (i >= count)
            {
                if (item != null) item.gameObject.SetActive(false);
                continue;
            }
            if (item == null) details[i] = item = Block(area, "Accent", 0, 0, 1, 1, Color.white);
            item.gameObject.SetActive(true);
            item.rectTransform.localScale = Vector3.one;
            item.color = Color.white;
            item.sprite = accent == UiAccent.Mist ? UiResources.GetSprite("cultiway/ui/styles/mist") : null;
            item.rectTransform.sizeDelta = item.sprite != null ? item.sprite.rect.size : Vector2.one;
            if (accent == UiAccent.Birds && item.transform.childCount == 0)
                for (int wing = -1; wing <= 1; wing += 2)
                    Block(item.transform, "Wing", wing < 0 ? -2 : 1, -1, 2, 1, UiTheme.Current.Ink.Ivory);
            foreach (Transform wing in item.transform) wing.gameObject.SetActive(accent == UiAccent.Birds);
            if (accent == UiAccent.Birds) item.color = UiTheme.Current.Ink.Ivory;
        }
        near.transform.SetAsLastSibling();
        Draw(0);
    }

    internal void Draw(float time)
    {
        if (!area.gameObject.activeSelf) return;
        var rect = sky.rectTransform;
        rect.anchoredPosition = new Vector2(origin + Mathf.Round(2 * Mathf.Sin(time * .33f)), rect.anchoredPosition.y);
        float width = rect.rect.width;
        for (int i = 0; i < count; i++)
        {
            var item = details[i];
            var node = item.rectTransform;
            float phase = Mathf.Repeat(time * .041f + .21f, 1);
            float wave = Mathf.Sin(time * 5 + i);
            switch (accent)
            {
                case UiAccent.Birds:
                    node.anchoredPosition = new Vector2(Mathf.Round(phase * (width + 42) - 10 - i * 8),
                        -Mathf.Round(50 + 11 * Mathf.Cos(phase * 5) + i * 4 + wave));
                    node.localScale = new Vector3(1, wave > .25f ? -1 : 1, 1);
                    break;
                case UiAccent.Mist:
                    node.anchoredPosition = new Vector2(Mathf.Round(135 + 52 * Mathf.Sin(time * .32f + i * 3)),
                        -162 - i * 23);
                    break;
                default:
                    bool stars = accent == UiAccent.Stars;
                    float age = Mathf.Repeat(i * .37f + time * .18f, 1);
                    node.anchoredPosition = new Vector2(18 + i * 73 % 240 + Mathf.Round(wave * (stars ? 0 : 2)),
                        stars ? -24 - i * 47 % 100 : -204 + Mathf.Round(age * 95));
                    node.sizeDelta = Vector2.one * (wave > .68f ? 2 : 1);
                    item.color = stars ? new Color(1, .96f, .78f, .64f + .36f * wave)
                        : new Color(1, .72f, .35f, Mathf.Sin(age * Mathf.PI));
                    break;
            }
        }
    }
}
