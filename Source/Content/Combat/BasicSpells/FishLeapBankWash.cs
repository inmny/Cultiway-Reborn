using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>贴着已确认的落岸点退去的余浪，人物回正后仍沿世界时间独立收束。</summary>
internal sealed class FishLeapBankWash : MonoBehaviour
{
    /// <summary>固定像素密度及余浪持续的世界秒数。</summary>
    private const float Density = 12f, Lifetime = .66f;
    private const int CanvasSize = 512;

    /// <summary>所属地图、固定的岸点、退浪方向、规模和接触时刻。</summary>
    private MapBox map;
    private Vector2 anchor, forward;
    private float size;
    private double landed;

    /// <summary>上一张画稿的世界时间。</summary>
    private float drawnAt = -1f;

    /// <summary>贴地水影与碎沫共用的画稿。</summary>
    private PixelWorldCanvas wash;

    /// <summary>实际落岸后建立一个独立退场的水面余浪。</summary>
    /// <param name="map">发生实际落岸的地图。</param>
    /// <param name="root">当前世界的法术图层根。</param>
    /// <param name="anchor">已确认的脚点。</param>
    /// <param name="forward">最后一段实际方向。</param>
    /// <param name="size">本次水翼的规模。</param>
    internal static void StartWash(MapBox map, Transform root, Vector2 anchor, Vector2 forward, float size)
    {
        GameObject node = new("鱼跃 · 落岸余浪");
        node.transform.SetParent(root, false);
        var effect = node.AddComponent<FishLeapBankWash>();
        effect.map = map;
        effect.anchor = anchor;
        effect.forward = forward;
        effect.size = size;
        effect.landed = map.getCurWorldTime();
        effect.wash = new PixelWorldCanvas(node.transform, "鱼跃 · 落岸余浪", RenderSortingLayerNames.Objects_4,
            -110, CanvasSize, CanvasSize, Density);
        effect.wash.Place(anchor, false);
    }

    /// <summary>内层浪脊拍下，外层水沫继续贴地扩开，分片退回浅水。</summary>
    private void LateUpdate()
    {
        if (map != World.world || map.getCurWorldTime() - landed >= Lifetime)
        {
            Destroy(gameObject);
            return;
        }

        float age = (float)(map.getCurWorldTime() - landed);
        if (age == drawnAt) return;
        drawnAt = age;
        wash.Clear();
        Vector2 side = new(-forward.y, forward.x);
        for (int wave = 0; wave < 2; wave++)
        {
            float progress = Mathf.Clamp01((age - wave * .10f) / (Lifetime - wave * .10f));
            float spread = PixelMotion.EaseOut(progress);
            float gain = Mathf.SmoothStep(0f, 1f, progress * 7f);
            for (int index = 0; index < 18; index++)
            {
                float start = index / 9f - 1f, end = (index + 1) / 9f - 1f;
                float lane = Mathf.Abs((start + end) * .5f);
                float fade = 1f - Mathf.SmoothStep(0f, 1f, (progress - lane * .27f) / (.75f - lane * .10f));
                float opacity = gain * fade * (wave == 0 ? .88f : .55f);
                float span = size * (wave == 0 ? .77f + .37f * spread : .52f + .52f * spread);
                float retreat = size * (.10f + .28f * spread + wave * .16f);
                Vector2 a = Pixel(anchor - forward * (retreat + start * start * size * .30f) + side * (start * span));
                Vector2 b = Pixel(anchor - forward * (retreat + end * end * size * .30f) + side * (end * span));
                Vector2 band = new(-forward.x, forward.y);
                band *= size * Density * (.14f - .09f * spread) * (1f - lane * .64f);
                wash.Poly("#145275", opacity * .72f, a, b, b + band, a + band);
                wash.Poly("#4BA7C0", opacity * .80f, a, b, b + band * .45f, a + band * .66f);
                float skip = progress > .40f ? (index % 3) * .14f : 0f;
                wash.Bar(Vector2.Lerp(a, b, skip), Vector2.Lerp(a, b, 1f - skip),
                    2.2f + 4f * (1f - spread), "#EDFFF6", opacity);
            }
        }
        wash.Publish();
    }

    /// <summary>独立余浪结束或换世界时释放画稿。</summary>
    private void OnDestroy() => wash?.Dispose();

    /// <summary>换算贴地浪纹所在的像素位置。</summary>
    /// <param name="point">浪纹地图坐标。</param>
    private Vector2 Pixel(Vector2 point) => new(CanvasSize * .5f + (point.x - anchor.x) * Density,
        CanvasSize * .5f - (point.y - anchor.y) * Density);
}
