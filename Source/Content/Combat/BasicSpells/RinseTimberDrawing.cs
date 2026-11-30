using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>画出贴到屋缘的实心水片、先翻下的亮沿和随后落下的滴珠。</summary>
/// <param name="root">本次施放的世界画层根节点。</param>
/// <param name="approachSide">水片从屋身哪一侧送入。</param>
/// <param name="seed">这次施放的水滴种子。</param>
internal sealed class RinseTimberDrawing(Transform root, float approachSide, int seed) : IDisposable
{
    /// <summary>画布大小、每格像素数及画面中的像素中心。</summary>
    private const int Size = 40;
    private const float Density = 10f;
    private static readonly Vector2 Centre = Vector2.one * (Size * .5f);

    /// <summary>水片的暗缘、背水厚面、青蓝面和最薄的反光。</summary>
    private const string Ink = "#133A57", Depth = "#1B6488", Water = "#299DB5", Shine = "#72D2D7", Glint = "#CEF5EB";

    /// <summary>与施放一同回收的透明画层。</summary>
    private readonly PixelWorldCanvas water = new(root, "洗梁 · 水片", RenderSortingLayerNames.EffectsTop_5,
        1, Size, Size, Density);

    /// <summary>原版贴图及其中读取的受水点，屋身翻转后重新读取。</summary>
    private Sprite sampledSprite;
    private bool sampledFlip;
    private Vector2? socket;

    /// <summary>水片当下的尖端、画面方向及轮廓，用于原地空收。</summary>
    internal Vector3? LastPoint { get; private set; }
    private Vector2 axis;
    private float length, width, curl;

    /// <summary>把原版贴图的实色边缘变换到游戏中的画面位置，再拆成地图点与高度。</summary>
    /// <param name="house">受理时锁定的原版房屋。</param>
    internal Vector3 ReadContact(Building house)
    {
        Sprite sprite = house.last_main_sprite ?? house.calculateMainSprite();
        bool flip = house.flip_x;
        if (sprite != sampledSprite || flip != sampledFlip)
        {
            sampledSprite = sprite;
            sampledFlip = flip;
            socket = ReadEdge(sprite, flip ? -approachSide : approachSide);
        }

        Vector3 foot = house.current_tile.posV3;
        if (!socket.HasValue) return new Vector3(foot.x, foot.y, 0f);
        Vector3 scale = house.getCurrentScale();
        if (flip) scale.x = -scale.x;
        Vector3 point = house.cur_transform_position +
            Quaternion.Euler(house.current_rotation) * Vector3.Scale(socket.Value, scale);
        float baseY = Min(point.y, foot.y);
        return new Vector3(point.x, baseY, point.y - baseY);
    }

    /// <summary>在真实贴图中沿来向找有实体的屋缘。找不到可读像素时使用原版屋基地点。</summary>
    /// <param name="sprite">建筑当前绘制的原版整张屋身贴图。</param>
    /// <param name="side">按贴图翻转换算后的来向。</param>
    private static Vector2? ReadEdge(Sprite sprite, float side)
    {
        if (sprite == null || !sprite.texture.isReadable) return null;
        Rect rect = sprite.rect;
        Texture2D texture = sprite.texture;
        int columns = (int)rect.width;
        int start = RoundToInt((columns - 1) * Lerp(.5f, side > 0f ? .88f : .12f, Abs(side)));
        for (int row = FloorToInt((rect.height - 1) * .57f); row >= 0; row--)
        for (int offset = 0; offset < 2 * columns - 1; offset++)
        {
            int delta = (offset + 1) / 2 * (offset % 2 == 0 ? 1 : -1) * (side > 0f ? 1 : -1);
            int column = start + delta;
            if (column < 0 || column >= columns ||
                texture.GetPixel((int)rect.x + column, (int)rect.y + row).a < .8f) continue;
            return (new Vector2(column + .5f, row + .5f) - sprite.pivot) / sprite.pixelsPerUnit;
        }
        return null;
    }

    /// <summary>水片由掌前铺开，厚尾跟上，接近屋缘时宽面压低。</summary>
    /// <param name="hand">施术者的离手位置及高度。</param>
    /// <param name="contact">实际屋身接触点及高度。</param>
    /// <param name="direction">两点重合时使用的地图朝向。</param>
    /// <param name="travel">从掌前抵达屋身的比例。</param>
    /// <param name="gather">离手前水片铺开的比例。</param>
    internal void Flight(Vector3 hand, Vector3 contact, Vector2 direction, float travel, float gather,
        Vector3? route = null)
    {
        float press = SmoothStep(0f, 1f, InverseLerp(.55f, 1f, travel));
        Vector3 point = Vector3.Lerp(hand, contact, travel * (.72f + .28f * travel));
        point.z += .34f * Sin(PI * travel);
        if (route.HasValue) point = route.Value;
        Vector2 path = Screen(contact) - Screen(hand);
        axis = ToPixels(path.sqrMagnitude > .0001f ? path : direction).normalized;
        length = Lerp(1.8f, 10.5f, gather) * Lerp(1f, .62f, press);
        width = Lerp(1f, 3.5f, gather) + 2.1f * press;
        curl = Lerp(.15f, 1.85f, press);
        LastPoint = point;
        DrawSheet(point, 1f, SmoothStep(0f, 1f, gather * 2.65f));
    }

    /// <summary>目标提前失火时，水在当前空中位置收窄散掉。</summary>
    /// <param name="age">空收过程的完成比例。</param>
    internal void Withdraw(float age)
    {
        if (LastPoint is not { } point) return;
        DrawSheet(point, 1f - .73f * age, .86f * (1f - age));
    }

    /// <summary>薄水沿实际屋缘留成凸起的水袋，等候时缓慢变窄。</summary>
    /// <param name="contact">此刻仍能触及的屋缘。</param>
    /// <param name="age">留水等候经过的比例。</param>
    internal void HoldAtEave(Vector3 contact, float age)
    {
        water.Place(Screen(contact), false);
        water.Clear();
        float span = Lerp(4.4f, 2.1f, age);
        Vector2 left = Centre + new Vector2(-span, -.6f);
        Vector2 right = Centre + new Vector2(span, -.6f);
        Vector2 bottom = Centre + new Vector2(0f, 2.3f);
        water.Poly(Ink, .92f, left, Centre + new Vector2(0f, -1.8f), right, bottom);
        water.Poly(Water, .9f, left + Vector2.right, right + Vector2.left, bottom);
        water.Bar(left + Vector2.right, right + Vector2.left, .8f, Shine, .9f);
        water.Publish();
    }

    /// <summary>亮沿贴住真实屋缘翻下，暗面变薄，水珠依次向下分离。</summary>
    /// <param name="contact">确认灭火时的原版屋身接触点。</param>
    /// <param name="age">实际接触后的收势比例。</param>
    internal void Runoff(Vector3 contact, float age)
    {
        water.Place(Screen(contact), false);
        water.Clear();

        float side = approachSide >= 0f ? 1f : -1f;
        float collapse = SmoothStep(0f, 1f, age / .53f);
        if (collapse < 1f)
        {
            Vector2 lip = Centre + new Vector2(0f, collapse * 2f);
            float spread = Lerp(4.8f, 2.3f, collapse);
            Vector2 left = lip + new Vector2(-spread, -1.3f);
            Vector2 right = lip + new Vector2(spread, -1.1f);
            Vector2 low = lip + new Vector2(side * 1.5f, Lerp(3.4f, 5.2f, collapse));
            float alpha = 1f - collapse;
            water.Poly(Ink, alpha, left, lip + new Vector2(-1.2f, -2.5f), right,
                right + new Vector2(-.8f, 2.6f), low, left + new Vector2(1.1f, 3f));
            water.Poly(Water, alpha, left + Vector2.right, lip + Vector2.up * -1.8f,
                right + Vector2.left, lip + new Vector2(side * 2f, 2.6f), low);
            water.Poly(Shine, alpha, left + Vector2.right, lip + Vector2.up * -1.8f,
                right + Vector2.left, lip + new Vector2(side * 1.8f, .85f));
            water.Disc(lip + new Vector2(side, -.25f), 1.65f, .85f, Glint, alpha);
        }

        for (int index = 0; index < 7; index++)
        {
            float delay = index * .041f;
            float fall = (age - delay) / (.65f + .23f * PixelMotion.Noise(seed, index + 12));
            if (fall <= 0f || fall >= 1f) continue;
            float drift = (index - 3f) * (1.05f + fall);
            float drop = Lerp(.72f, 1.33f, PixelMotion.Noise(seed, index));
            Vector2 spot = Centre + new Vector2(drift, 1.4f + 3f * fall + 7f * fall * fall);
            float alpha = 1f - SmoothStep(0f, 1f, InverseLerp(.53f, 1f, fall));
            water.Disc(spot, drop, drop * (1f + .38f * fall), Ink, alpha);
            water.Box(spot.x, spot.y - .6f, 1f, 1f, index % 3 == 0 ? Glint : Shine, alpha);
        }
        water.Publish();
    }

    /// <summary>用连在一起的厚底、青面和一道窄亮沿画出水片。</summary>
    /// <param name="point">水片前缘的地图位置及高度。</param>
    /// <param name="scale">空收时收缩的轮廓比例。</param>
    /// <param name="alpha">水片当前的可见程度。</param>
    private void DrawSheet(Vector3 point, float scale, float alpha)
    {
        water.Place(Screen(point), false);
        water.Clear();
        Vector2 tail = -axis * (length * scale);
        Vector2 side = new(-axis.y, axis.x);
        if (side.y > 0f) side = -side;
        Vector2 span = side * (width * scale);
        Vector2 ridge = Centre + Vector2.up * (-curl * scale);
        Vector2 back = Centre + tail;
        Vector2 high = ridge + tail * .26f + span;
        Vector2 low = ridge + tail * .14f - span * .83f;
        Vector2 belly = back + tail * -.28f - span * .76f;

        water.Poly(Ink, alpha, Centre, high, back + span * .43f, back, belly, low);
        water.Poly(Depth, alpha, Centre + tail * .12f, high - span * .19f, back + span * .30f,
            back - tail * .09f, belly + span * .19f, low + span * .12f);
        water.Poly(Water, alpha, Centre + tail * .09f, high - span * .13f, back - tail * .18f + span * .28f,
            ridge + tail * .46f - span * .32f, low + span * .28f);
        water.Poly(Shine, alpha, Centre + tail * .10f, high - span * .17f,
            ridge + tail * .53f + span * .47f, ridge + tail * .31f + span * .14f, low + span * .42f);
        if (width * scale > 2.4f)
            water.Bar(ridge + tail * .17f - span * .22f, high - span * .24f, .60f, Glint, alpha);
        water.Publish();
    }

    /// <summary>把原版地图位置和离地高度合成俯视画面坐标。</summary>
    /// <param name="point">地面坐标及离地高度。</param>
    private static Vector2 Screen(Vector3 point) => new(point.x, point.y + point.z);

    /// <summary>把世界方向换成画布向下的像素方向。</summary>
    /// <param name="direction">原版世界中的画面方向。</param>
    private static Vector2 ToPixels(Vector2 direction) => new(direction.x, -direction.y);

    /// <summary>随施放退出回收水片画层。</summary>
    public void Dispose() => water.Dispose();
}
