using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.UI;

/// <summary>地图侧卷和经营窗口共用山水底画。按原像素宽度保留铜木角饰和居中玉钉。</summary>
internal static class UiMapSheet
{
    /// <summary>短边窗口在四角、四边分别截取原卷册的对应部分，避免纵向压扁玉饰。</summary>
    internal static void Bind(RectTransform host)
    {
        float w = host.rect.width, h = host.rect.height;
        var sprite = UiResources.GetSprite(UiResources.Binding);
        float sx = sprite.rect.width, sy = sprite.rect.height;
        const float edge = 22;
        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? 0 : w - edge;
            float y = i == 0 ? 0 : h - edge;
            float u = i == 0 ? 0 : sx - edge;
            float v = i == 0 ? sy - edge : 0;
            Piece(x, 0, edge, edge, u, sy - edge, edge, edge);
            Piece(x, h - edge, edge, edge, u, 0, edge, edge);
            Piece(x, edge, edge, h / 2 - 32, u, sy / 2 + 10, edge, sy / 2 - 32);
            Piece(x, h / 2 - 10, edge, 20, u, sy / 2 - 10, edge, 20);
            Piece(x, h / 2 + 10, edge, h / 2 - 32, u, edge, edge, sy / 2 - 32);
            Piece(edge, y, w / 2 - 62, edge, edge, v, Mathf.Min(w / 2 - 62, sx / 2 - 62), edge);
            Piece(w / 2 - 40, y, 80, edge, sx / 2 - 40, v, 80, edge);
            Piece(w / 2 + 40, y, w / 2 - 62, edge, sx - edge - Mathf.Min(w / 2 - 62, sx / 2 - 62), v, Mathf.Min(w / 2 - 62, sx / 2 - 62), edge);
        }

        void Piece(float x, float y, float width, float height, float u, float v, float a, float b)
        {
            var image = new GameObject("Binding", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            image.transform.SetParent(host, false);
            image.texture = sprite.texture;
            image.uvRect = new Rect((sprite.rect.x + u) / sprite.texture.width, (sprite.rect.y + v) / sprite.texture.height,
                a / sprite.texture.width, b / sprite.texture.height);
            image.raycastTarget = false;
            Place(image.rectTransform, x, y, width, height);
        }
    }

    /// <summary>把政策、村务和铁路参数放进同一种卷册，原窗口仍处理导航和输入。</summary>
    internal static void Management(UiWindowContext context)
    {
        var host = (RectTransform)context.Background;
        UiWideWindowFit.Attach(host);
        host.gameObject.AddComponent<UiJournalScope>();
        host.gameObject.AddComponent<UiJournalEditScope>();
        float w = host.rect.width, h = host.rect.height;
        var paper = Art(host, "Landscape", 0, 0, w, h, UiResources.MoonValley);
        paper.transform.SetAsFirstSibling();
        Block(paper.transform, "Shadow", 4, 4, w - 8, h - 8, Style.Dusk);
        Art(paper.transform, "Ink", -10, 0, w + 10, h, UiResources.Wash).color = new Color(1, 1, 1, .65f);
        Bind(host);
        context.ApplyJournalFrame();
    }
}
