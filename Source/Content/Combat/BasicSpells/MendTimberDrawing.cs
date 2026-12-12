using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>先后送入三枚带浅木芯的木楔，让屋身挡住背片，脚边留下短暂的压影。</summary>
internal sealed class MendTimberDrawing : IDisposable
{
    /// <summary>主片到墙的时点、成功余势及空收长度，单位为世界秒。</summary>
    internal const float ContactTime = .30f, SettleTime = .33f, EmptyTime = .14f;

    /// <summary>每格八像素，三层都以实际的原版画面坐标为准。</summary>
    private const int Size = 64;
    private const float PixelsPerTile = 8f;
    private static readonly Vector2 PixelCentre = new(Size * .5f, Size * .5f);

    /// <summary>依次记住主片、背片、小前片在原版屋身上的位置。</summary>
    private readonly Vector2[] sockets = new Vector2[3];
    private readonly Vector2[] spots = new Vector2[3];
    /// <summary>主片从画面的哪一侧接近。</summary>
    private readonly float approachSide;

    /// <summary>与原版屋身按同样规则排序的前后片，以及落在地面的压影。</summary>
    private readonly Layer rear, front, ground;

    /// <summary>上一帧使用的屋身图片和翻转，以及最新的原版绘制位置。</summary>
    private Sprite houseSprite;
    private bool houseFlipped;
    private Vector3 housePosition;

    /// <summary>主片真正接触墙面的坐标，和用于表现其高度的地面点。</summary>
    internal Vector2 Contact => spots[0];
    internal Vector2 Foot { get; private set; }

    /// <summary>准备小幅透明画布，保留原版画层、距离排序和昼夜颜色。</summary>
    /// <param name="root">本次施放所属的世界画层根节点。</param>
    /// <param name="approachSide">主片由画面左侧或右侧送入。</param>
    internal MendTimberDrawing(Transform root, float approachSide)
    {
        this.approachSide = approachSide;
        rear = new Layer(root, "缮木 · 后楔", RenderSortingLayerNames.Objects_4);
        front = new Layer(root, "缮木 · 前楔", RenderSortingLayerNames.Objects_4);
        ground = new Layer(root, "缮木 · 地面", RenderSortingLayerNames.EffectsBack_3);
    }

    /// <summary>跟随原版屋身的当前图片、摇晃、翻转和缩放。</summary>
    /// <param name="building">仍在原处的那座建筑。</param>
    internal void Track(Vector2 foot)
    {
        Foot = foot;
        housePosition = foot;
        spots[0] = foot + new Vector2(.2f, .66f);
        spots[1] = foot + new Vector2(-.52f, .78f);
        spots[2] = foot + new Vector2(-.15f, .36f);
    }

    internal void Track(Building building)
    {
        Sprite sprite = building.last_main_sprite ?? building.calculateMainSprite();
        if (sprite != houseSprite || building.flip_x != houseFlipped)
        {
            houseSprite = sprite;
            houseFlipped = building.flip_x;
            float side = houseFlipped ? -approachSide : approachSide;
            sockets[0] = FindFace(sprite, side > 0f ? .69f : .31f, .30f);
            sockets[1] = FindFace(sprite, side > 0f ? .06f : .94f, .45f);
            sockets[2] = FindFace(sprite, side > 0f ? .37f : .63f, .22f);
        }

        housePosition = building.cur_transform_position;
        Vector3 scale = building.getCurrentScale();
        if (houseFlipped) scale.x = -scale.x;
        Quaternion rotation = Quaternion.Euler(building.current_rotation);
        for (int index = 0; index < sockets.Length; index++)
            spots[index] = housePosition + rotation * Vector3.Scale(sockets[index], scale);

        Foot = new Vector2(Contact.x, building.current_tile.posV3.y - .36f);
    }

    /// <summary>从贴图底部往上找到有实色的墙边，返回相对于原版贴图支点的坐标。</summary>
    /// <param name="sprite">原版当前使用的完整建筑贴图。</param>
    /// <param name="across">在实色横截面上的横向比例。</param>
    /// <param name="up">由贴图底边向上的比例。</param>
    private static Vector2 FindFace(Sprite sprite, float across, float up)
    {
        if (sprite == null) return Vector2.zero;

        Rect rect = sprite.rect;
        int width = (int)rect.width, height = (int)rect.height;
        int column = RoundToInt((width - 1) * across);
        int row = RoundToInt((height - 1) * up);
        Texture2D texture = sprite.texture;
        if (texture.isReadable)
        {
            int left = width, right = -1;
            int atlasX = (int)rect.x, atlasY = (int)rect.y;
            for (int pixel = 0; pixel < width; pixel++)
            {
                if (texture.GetPixel(atlasX + pixel, atlasY + row).a < .5f) continue;
                left = Min(left, pixel);
                right = pixel;
            }
            if (right >= left) column = RoundToInt(Lerp(left, right, across));
            for (int offset = 0; offset < width; offset++)
            {
                int low = Max(0, column - offset), high = Min(width - 1, column + offset);
                if (texture.GetPixel(atlasX + low, atlasY + row).a >= .5f)
                {
                    column = low;
                    break;
                }
                if (texture.GetPixel(atlasX + high, atlasY + row).a >= .5f)
                {
                    column = high;
                    break;
                }
            }
        }

        return (new Vector2(column + .5f, row + .5f) - sprite.pivot) / sprite.pixelsPerUnit;
    }

    /// <summary>依次送入前后木楔，在实得修补后压进墙里，空收时就地撤回。</summary>
    /// <param name="time">以主片的实际结算对齐的演出时间。</param>
    /// <param name="emptyAge">空收后经过的时间，正常阶段为负值。</param>
    internal void Draw(float time, float emptyAge, Vector3? route = null)
    {
        if (!front.InWindow && (!MapBox.isRenderGameplay() || !World.world.quality_changer.shouldRenderBuildings()))
        {
            rear.Hide();
            front.Hide();
            ground.Hide();
            return;
        }

        Vector2 offset = route is { } point ? (Vector2)point + Vector2.up * point.z - Contact : Vector2.zero;
        rear.Place(housePosition + (Vector3)offset + new Vector3(0f, 0f, .022f));
        front.Place(housePosition + (Vector3)offset - new Vector3(0f, 0f, .022f));
        ground.Place(route is { } groundPoint ? (Vector2)groundPoint : Foot);

        float travel = emptyAge >= 0f ? ContactTime - .035f - emptyAge * .48f : time;
        float opacity = emptyAge >= 0f ? 1f - SmoothStep(0f, 1f, emptyAge / EmptyTime) : 1f;
        DrawWedge(rear, 1, ContactTime + .050f, .79f, travel, opacity);
        DrawWedge(front, 2, ContactTime + .103f, .68f, travel, opacity);
        DrawWedge(front, 0, ContactTime, 1f, travel, opacity);

        float shadow = .27f * opacity * SmoothStep(0f, 1f, InverseLerp(.10f, ContactTime, travel)) *
            (1f - SmoothStep(0f, 1f, InverseLerp(ContactTime + .04f, ContactTime + .25f, travel)));
        if (shadow > 0f)
            ground.Disc(new Vector2(PixelCentre.x + approachSide * 2f, PixelCentre.y + 1f), 5f, 1.35f,
                Color(41, 29, 22, shadow));

        ground.Publish();
        rear.Publish();
        front.Publish();
    }

    /// <summary>每枚木楔先抬高尖端，再快速嵌入，最后缩到只剩一小段切面。</summary>
    /// <param name="layer">与该木楔前后关系一致的画层。</param>
    /// <param name="index">木楔对应的屋面接触位置。</param>
    /// <param name="hit">此片抵达屋面的演出时点。</param>
    /// <param name="size">此片相对于主片的大小。</param>
    /// <param name="travel">木楔飞过的时间，空收时从屋面前往回走。</param>
    /// <param name="opacity">空收时随撤回一起消退的可见程度。</param>
    private void DrawWedge(Layer layer, int index, float hit, float size, float travel, float opacity)
    {
        float start = hit - .21f;
        if (travel <= start || travel >= hit + .21f) return;

        float flight = InverseLerp(start, hit, travel);
        float seated = Max(0f, travel - hit);
        float fold = SmoothStep(0f, 1f, InverseLerp(0f, .16f, seated));
        float alpha = opacity * SmoothStep(0f, 1f, flight * 5f) *
            (1f - SmoothStep(0f, 1f, InverseLerp(.075f, .21f, seated)));

        float side = index == 0 ? approachSide : -approachSide;
        Vector2 outside = index == 1 ? new Vector2(side, .26f) : new Vector2(side * .76f, -.66f);
        float press = .24f * SmoothStep(0f, 1f, InverseLerp(0f, .055f, seated));
        Vector2 offset = outside * ((1f - flight * flight) * (index == 0 ? 1.45f : 1.12f) - press);
        offset.y += Sin(PI * flight) * (index == 1 ? .34f : .21f);
        Vector2 tip = PixelCentre + ToPixels(spots[index] - (Vector2)housePosition + offset);
        Vector2 axis = ToPixels(outside + Vector2.down * (.3f * (1f - flight))).normalized;
        Vector2 cross = new(-axis.y, axis.x);
        float length = size * Lerp(8.5f, 3.3f, fold) * Lerp(.65f, 1f, flight);
        float halfWidth = size * Lerp(1.55f, 2.5f, flight) * (1f - fold * .55f);

        Vector2 heel = tip + axis * length;
        Vector2 top = heel + cross * halfWidth, bottom = heel - cross * halfWidth;
        Vector2 grain = tip + axis * (length * .73f);
        float flash = travel >= hit ? 1f - Clamp01(seated / .075f) : 0f;
        layer.Poly(Color(83, 43, 23, alpha), tip, top, heel + axis * 1.25f, bottom);
        layer.Poly(Color(166, 91, 43, alpha), tip, top - axis, grain - cross * (halfWidth * .68f),
            heel - cross * (halfWidth * .56f));
        layer.Poly(Color(223, 151, 72, alpha), tip, top - axis, grain + cross * (halfWidth * .32f));
        layer.Poly(Color(255, (byte)Lerp(207f, 234f, flash), (byte)Lerp(132f, 177f, flash), alpha),
            tip, top - axis * 1.28f, grain + cross * (halfWidth * .52f), grain);
    }

    /// <summary>把世界平面中的偏移换成画布从上向下的像素。</summary>
    /// <param name="offset">相对画层支点的世界偏移。</param>
    private static Vector2 ToPixels(Vector2 offset) => new(offset.x * PixelsPerTile, -offset.y * PixelsPerTile);

    /// <summary>把木色与这一拍的可见程度合成画布颜色。</summary>
    /// <param name="red">色板的红色分量。</param>
    /// <param name="green">色板的绿色分量。</param>
    /// <param name="blue">色板的蓝色分量。</param>
    /// <param name="opacity">这块木色的可见程度。</param>
    private static Rgba32 Color(byte red, byte green, byte blue, float opacity) =>
        new(red, green, blue, (byte)RoundToInt(Clamp01(opacity) * 255f));

    /// <summary>释放本次施放的三层画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        rear.Dispose();
        front.Dispose();
    }

    /// <summary>在原版对象画层上，以支点和实际深度绘制透明像素。</summary>
    private sealed class Layer : IDisposable
    {
        /// <summary>一层复用的像素缓冲与对应的原版显示对象。</summary>
        private const float Span = Size / PixelsPerTile;
        private static readonly Bounds Frame = new(Vector3.zero, new Vector3(Span, Span, .01f));
        private readonly PixelWorldBatch gpu;
        private readonly PixelWorldCanvas window;
        internal bool InWindow => window != null;
        private static string ColorKey(Rgba32 color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        /// <summary>创建隐藏的原版画层，第一帧画好后才显示。</summary>
        /// <param name="root">所属世界画层的根节点。</param>
        /// <param name="name">游戏中辨认画层的名字。</param>
        /// <param name="sortingLayer">原版地面或物件画层。</param>
        internal Layer(Transform root, string name, string sortingLayer)
        {
            if (root != null && root.GetComponentInParent<PixelPreviewViewport>(true) != null)
                window = new PixelWorldCanvas(root, name, sortingLayer, 0, Size, Size, PixelsPerTile);
            else if (PixelWorldBatch.SupportedShader() is { } shader)
                gpu = new PixelWorldBatch(root, shader, name, sortingLayer, 0);
        }

        /// <summary>对齐原版绘制支点，清空上一帧。</summary>
        /// <param name="position">包含画层深度的世界坐标。</param>
        internal void Place(Vector3 position)
        {
            window?.Clear();
            window?.Place(position, false);
            if (gpu == null) return;
            gpu.Place(position, LibraryMaterials.instance.mat_world_object.color);
            gpu.Begin(new Rect(-Span * .5f, -Span * .5f, Span, Span), PixelsPerTile);
        }

        /// <summary>以实色画出木楔的切面。</summary>
        /// <param name="color">这块面的木色。</param>
        /// <param name="points">切面的像素边界。</param>
        internal void Poly(Rgba32 color, params Vector2[] points)
        {
            window?.Poly(ColorKey(color), color.A / 255f, points);
            gpu?.Poly(new Color32(color.R, color.G, color.B, color.A), points, 0, points.Length);
        }

        /// <summary>同一像素格中的楔片压影。</summary>
        internal void Disc(Vector2 centre, float radiusX, float radiusY, Rgba32 color)
        {
            window?.Disc(centre, radiusX, radiusY, ColorKey(color), color.A / 255f);
            gpu?.Disc(centre, radiusX, radiusY, new Color32(color.R, color.G, color.B, color.A));
        }

        /// <summary>提交本帧像素并让原版相机绘制。</summary>
        internal void Publish()
        {
            window?.Publish();
            if (gpu != null) PixelWorldSharedLayers.AddIndependentMesh(gpu.Publish(Frame));
        }

        /// <summary>原版不显示建筑的视图也隐藏木楔。</summary>
        internal void Hide()
        {
            window?.Hide();
            gpu?.Hide();
        }

        /// <summary>回收这次创建的画层与贴图。</summary>
        public void Dispose()
        {
            window?.Dispose();
            gpu?.Dispose();
        }
    }
}
