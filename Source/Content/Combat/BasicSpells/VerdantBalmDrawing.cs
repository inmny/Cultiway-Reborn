using System;
using System.Runtime.CompilerServices;
using Cultiway.Const;
using Cultiway.Content.CreatureCompositions.Visuals;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>卷叶压住枝干后贴着原树纹舒开，短暂留下几道细绿脉。</summary>
internal sealed class VerdantBalmDrawing : IDisposable
{
    /// <summary>小画布的像素大小与中心。</summary>
    private const int Size = 40, Density = 12;
    private static readonly Vector2 Centre = Vector2.one * (Size * .5f);

    /// <summary>从深边到薄叶透光处的色板。</summary>
    private const string Rim = "#284736", Fold = "#54815d", Face = "#84ae71", Edge = "#c8e59d", Sap = "#e3f2b6";

    /// <summary>从真实树干的低处向上取少量连续着色的像素。</summary>
    private static readonly ConditionalWeakTable<Sprite, BarkRow[]> barkBySprite = new();

    /// <summary>原图在这一行的实色区间，已换算为相对贴图支点的位置。</summary>
    private readonly struct BarkRow(Vector2 centre, float halfWidth)
    {
        /// <summary>当前树干的像素中心及该行两侧可用的宽度。</summary>
        internal readonly Vector2 Centre = centre;
        internal readonly float HalfWidth = halfWidth;
    }

    /// <summary>原版当前画面的支点、比例和摇晃角度。</summary>
    private readonly struct BarkPose
    {
        /// <summary>原版当前图片的着色行、根部和显示变换。</summary>
        internal readonly BarkRow[] Rows;
        internal readonly Vector2 Root;
        private readonly Vector3 position, scale;
        private readonly Quaternion rotation;

        /// <summary>记录这一拍的原版植被画面，不分配画布。</summary>
        /// <param name="plant">要读画面的原版植被。</param>
        internal BarkPose(Building plant)
        {
            Sprite sprite = plant.last_main_sprite ?? plant.calculateMainSprite();
            Rows = sprite == null ? Array.Empty<BarkRow>() : barkBySprite.GetValue(sprite, ReadBark);
            position = plant.cur_transform_position;
            Vector3 shownScale = plant.getCurrentScale();
            if (plant.flip_x) shownScale.x = -shownScale.x;
            scale = shownScale;
            rotation = Quaternion.Euler(plant.current_rotation);
            Root = (Vector2)plant.current_tile.posV3;
        }

        /// <summary>把原图局部像素换成游戏中的实际画面位置。</summary>
        /// <param name="point">相对原图支点的坐标。</param>
        internal Vector2 WorldPoint(Vector2 point) => position + rotation * Vector3.Scale(point, scale);

        /// <summary>优先取实际树纹，暂时读不到图片时取原株根部。</summary>
        internal Vector2 Contact => Rows.Length > 0 ? WorldPoint(Rows[0].Centre) : Root;
    }

    /// <summary>这一帧绿脉所依附的植被画面。</summary>
    private BarkPose barkPose;

    /// <summary>同一张小画布只负责叶片和枝干上的临时绿脉。</summary>
    private readonly PixelWorldCanvas canvas;

    /// <summary>真实接触像素，及其下方的原版根部格高度。</summary>
    internal Vector2 Contact => barkPose.Contact;
    internal float GroundY => barkPose.Root.y;

    /// <summary>取实际枝干像素，在地图上分开表示根部纵坐标和离地高度。</summary>
    /// <param name="plant">这枚叶当前所瞄准的植被。</param>
    internal static Vector3 ReadContact(Building plant)
    {
        var pose = new BarkPose(plant);
        Vector2 contact = pose.Contact;
        return new Vector3(contact.x, pose.Root.y, contact.y - pose.Root.y);
    }

    /// <summary>准备透明画层，保留原植被图片。</summary>
    /// <param name="root">本次施放的世界画层根。</param>
    internal VerdantBalmDrawing(Transform root)
    {
        canvas = new PixelWorldCanvas(root, "养枝 · 卷叶与绿脉", RenderSortingLayerNames.Objects_4, 1,
            Size, Size, Density, LibraryMaterials.instance.mat_world_object);
    }

    /// <summary>读取原版这帧的图片、翻转和摇晃，让叶尖及绿脉贴住这株植被。</summary>
    /// <param name="plant">已确认仍是原来点中的植被。</param>
    internal void Track(Building plant) => barkPose = new BarkPose(plant);

    /// <summary>从原图根部向上找连续实色，贴着上一行的树干取下一行。</summary>
    /// <param name="sprite">原版正在绘制的完整植被图片。</param>
    private static BarkRow[] ReadBark(Sprite sprite)
    {
        var bark = new BarkRow[9];
        int width = RoundToInt(sprite.rect.width), height = RoundToInt(sprite.rect.height);
        Color32[] pixels = CreatureAppearanceService.ReadPixels(sprite);
        int near = Clamp(FloorToInt(sprite.pivot.x), 0, width - 1);
        int first = -1, used = 0;
        for (int row = 0; row < height && used < bark.Length; row++)
        {
            int start = row * width;
            int nearest = -1, distance = width;
            for (int column = 0; column < width; column++)
            {
                int offset = Abs(column - near);
                if (offset >= distance || pixels[start + column].a < 128) continue;
                nearest = column;
                distance = offset;
            }
            if (nearest < 0 || first >= 0 && distance > 2)
            {
                if (first >= 0) break;
                continue;
            }

            int left = nearest, right = nearest;
            while (left > 0 && pixels[start + left - 1].a >= 128) left--;
            while (right + 1 < width && pixels[start + right + 1].a >= 128) right++;
            float middle = Clamp((left + right) * .5f, near - 1, near + 1);
            near = RoundToInt(Clamp(middle, left, right));
            if (first < 0) first = row;
            if (row - first < Min(2, height / 6) && row + 1 < height) continue;
            Vector2 at = (new Vector2(near + .5f, row + .5f) - sprite.pivot) / sprite.pixelsPerUnit;
            float across = Min(near - left, right - near) + .5f;
            bark[used++] = new BarkRow(at, across / sprite.pixelsPerUnit);
            if (row - first >= Max(2, RoundToInt(height * .28f))) break;
        }
        Array.Resize(ref bark, used);
        return bark;
    }

    /// <summary>送出一片从侧面翻开的薄叶，空收时在原位蜷起。</summary>
    /// <param name="tip">叶尖当下的画面位置。</param>
    /// <param name="direction">从出手处到枝干的方向。</param>
    /// <param name="progress">叶片的送出进度。</param>
    /// <param name="time">用于卷叶成形的世界时间。</param>
    /// <param name="alpha">合叶时逐渐降低的透明度。</param>
    internal void DrawLeaf(Vector2 tip, Vector2 direction, float progress, float time, float alpha)
    {
        canvas.Place(tip, false);
        canvas.Clear();
        Vector2 axis = ToPixels(-direction).normalized;
        float curl = 1f - SmoothStep(0f, 1f, progress);
        PaintLeaf(Centre, axis, 5.5f + 4f * progress, 2.6f - curl * .75f, curl,
            alpha * SmoothStep(0f, 1f, time / .08f));
        canvas.Publish();
    }

    /// <summary>叶尖固定在树干，薄叶压扁，细绿脉沿枝干连续实色分段向上舒开。</summary>
    /// <param name="direction">实际抵达的来向。</param>
    /// <param name="age">实际补到生命后经过的世界秒数。</param>
    /// <param name="duration">这段接触画面的总时长。</param>
    internal void DrawContact(Vector2 direction, float age, float duration)
    {
        Vector2 contact = Contact;
        canvas.Place(contact, false);
        canvas.Clear();

        float opened = SmoothStep(0f, 1f, age / .19f);
        float fade = 1f - SmoothStep(0f, 1f, InverseLerp(.19f, duration, age));
        Vector2 contactAxis = ToPixels(-direction).normalized;
        float press = SmoothStep(0f, 1f, age / .12f);
        Vector2 axis = Vector2.Lerp(contactAxis, Vector2.up, press * .84f).normalized;
        PaintLeaf(Centre, axis, Lerp(8.5f, 3f, press), Lerp(2.6f, 1.4f, press), press,
            1f - SmoothStep(0f, 1f, age / .18f));

        Vector2 previous = Centre;
        BarkRow[] bark = barkPose.Rows;
        int rows = bark.Length;
        for (int row = 0; row < rows; row++)
        {
            float amount = Clamp01(opened * rows - row);
            if (amount <= 0f) break;
            float opacity = fade * amount * Lerp(.92f, .63f, row / (float)rows);
            BarkRow track = bark[row];
            Vector2 next = Centre + ToPixels(barkPose.WorldPoint(track.Centre) - contact);
            if (row > 0)
                canvas.Bar(previous, next, .63f, Face, opacity);
            canvas.Disc(next, .65f, .65f, row < 2 ? Sap : Edge, opacity);
            if (row > 1 && row % 2 == 0)
            {
                float side = row % 4 == 0 ? 1f : -1f;
                float reach = Min(.12f, track.HalfWidth * .78f) * side * amount;
                Vector2 branch = Centre + ToPixels(barkPose.WorldPoint(track.Centre + Vector2.right * reach) - contact);
                canvas.Bar(previous, branch, .49f, Edge, opacity * .73f);
            }
            previous = next;
        }
        canvas.Publish();
    }

    /// <summary>同一枚叶片由窄内卷、阔叶面到末端回折，保留叶尖及薄亮边。</summary>
    /// <param name="tip">画布上的叶尖。</param>
    /// <param name="axis">从叶尖向叶柄的方向。</param>
    /// <param name="length">这一拍的叶身长度。</param>
    /// <param name="width">这一拍叶面最宽处的半宽。</param>
    /// <param name="curl">叶缘卷入的程度。</param>
    /// <param name="alpha">当前可见程度。</param>
    private void PaintLeaf(Vector2 tip, Vector2 axis, float length, float width, float curl, float alpha)
    {
        Vector2 side = new(-axis.y, axis.x);
        Vector2 shoulder = tip + axis * (length * .43f);
        Vector2 belly = tip + axis * (length * .70f);
        Vector2 heel = tip + axis * length + side * (width * curl);
        Vector2 edge = shoulder + side * width;
        Vector2 lower = shoulder - side * (width * .82f);
        Vector2 turned = belly + side * (width * Lerp(.73f, -.18f, curl));

        canvas.Poly(Rim, alpha, tip, edge, turned, heel, belly - side * width, lower);
        canvas.Poly(Fold, alpha, tip, shoulder - side * (width * .45f), belly - side * (width * .60f), heel);
        canvas.Poly(Face, alpha, tip, edge - side * .42f, turned, heel, belly, shoulder);
        canvas.Bar(tip + axis * 1.05f, belly, .49f, Edge, alpha * .92f);
    }

    /// <summary>把世界坐标换到向下数行的像素画布。</summary>
    /// <param name="offset">离画布中心的世界距离。</param>
    private static Vector2 ToPixels(Vector2 offset) => new(offset.x * Density, -offset.y * Density);

    /// <summary>细绿脉退尽后，把远景留给巨相的后半拍。</summary>
    internal void Hide() => canvas.Hide();

    /// <summary>施放结束后释放本次画布。</summary>
    public void Dispose() => canvas.Dispose();
}
