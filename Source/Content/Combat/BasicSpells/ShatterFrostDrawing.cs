using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>先画带斜反光的短冰面，再让同一片冰沿压碎方向翻落。</summary>
internal sealed class ShatterFrostDrawing : IDisposable
{
    /// <summary>让对合的碎面和地面接触共用一个像素网格。</summary>
    private const int Size = 80, Density = 16, Lanes = 12, Pieces = Lanes * 2;

    /// <summary>透明冰的暗厚边、透色面、反光面和短促亮缘。</summary>
    private const string Deep = "#1E4369", Blue = "#3B83AC", Ice = "#69BCD4", Pale = "#A5DDE6",
        Glint = "#E3F9F4", Shade = "#234657";

    /// <summary>原版人物前的实体画层和人物脚下的投影画层。</summary>
    private readonly PixelWorldCanvas air, ground;

    /// <summary>本次真实起点、方向、掌位以及对齐地图像素的画布中心。</summary>
    private readonly Vector2 origin, forward, side, centre;
    private readonly Vector3 hand;
    private readonly int seed;
    private readonly Func<Vector2, bool> allowsGround;

    /// <summary>和实际碎面共用的纵向及横向倍率。</summary>
    private readonly float reach, spread;

    /// <summary>由真实触敌回调加入的局部冰花。</summary>
    private readonly List<(Vector3 Point, float At)> contacts = new();

    /// <summary>在独立于人物贴图的两个原版画层上对齐冰面和脚下投影。</summary>
    /// <param name="root">本次原版世界绘制节点。</param><param name="origin">施术者脚点。</param>
    /// <param name="forward">受理后固定的施放方向。</param><param name="side">地图横向。</param>
    /// <param name="hand">由整身挂点取得的掌位。</param><param name="seed">本次施放的种子。</param>
    /// <param name="allowsGround">结算所用的实际地面许可。</param>
    /// <param name="reach">碎面向前铺开的倍率。</param>
    /// <param name="spread">碎面向两侧铺开的倍率。</param>
    internal ShatterFrostDrawing(Transform root, Vector2 origin, Vector2 forward, Vector2 side, Vector3 hand, int seed,
        Func<Vector2, bool> allowsGround, float reach, float spread)
    {
        this.origin = origin;
        this.forward = forward;
        this.side = side;
        this.hand = hand;
        this.seed = seed;
        this.allowsGround = allowsGround;
        this.reach = reach;
        this.spread = spread;
        Vector2 middle = origin + forward * (1.12f * reach);
        centre = new Vector2(Mathf.Round(middle.x * Density), Mathf.Round(middle.y * Density)) / Density;
        air = new PixelWorldCanvas(root, "碎霜 · 硬冰", RenderSortingLayerNames.EffectsTop_5, 2, Size, Size, Density);
        ground = new PixelWorldCanvas(root, "碎霜 · 地面", RenderSortingLayerNames.Objects_4, -96, Size, Size, Density);
        air.Place(centre, false);
        ground.Place(centre, false);
    }

    /// <summary>收到确认的接触后，在原版脚点记一处短亮面。</summary>
    /// <param name="point">实际接触点与高度。</param><param name="at">事件首次被游戏帧读到的时点。</param>
    internal void MarkContact(Vector3 point, float at) => contacts.Add((point, at));

    internal void Offset(Vector2 offset)
    {
        air.Place(centre + offset, false);
        ground.Place(centre + offset, false);
    }

    /// <summary>先铺脚下的层，再提交冰面、裂屑和当帧确认的触点。</summary>
    /// <param name="time">施放已经过的世界秒数。</param><param name="age">从真实压碎算起，蓄势时为负数。</param>
    internal void Draw(float time, float age)
    {
        ground.Clear();
        air.Clear();
        if (age < 0f) DrawPlate(time);
        else DrawChips(age);
        foreach (var contact in contacts)
        {
            float shine = 1f - Mathf.InverseLerp(.018f, .082f, time - contact.At);
            if (shine > 0f) DrawContact(contact.Point, shine);
        }
        ground.Publish();
        air.Publish();
    }

    /// <summary>短厚冰面由窄胚向两边结满，实边衬出透色面，再从受力侧出现折裂。</summary>
    /// <param name="time">实际蓄势时间。</param>
    private void DrawPlate(float time)
    {
        float grow = Mathf.SmoothStep(0f, 1f, time / ShatterFrostCast.FormAt);
        float crush = Mathf.InverseLerp(ShatterFrostCast.CrackAt, ShatterFrostCast.BreakAt, time);
        float opacity = Mathf.InverseLerp(0f, .041f, time);
        Vector2 anchor = (Vector2)hand + forward * (.055f * crush - .072f * (1f - grow));
        float halfWidth = Mathf.Lerp(.075f, .48f, grow) * spread;
        float halfDepth = Mathf.Lerp(.053f, .23f, grow) * (1f - .19f * crush) * reach;
        float top = Mathf.Max(.23f, hand.z) + .08f * grow - .14f * crush;
        float thick = Mathf.Lerp(.04f, .21f, grow) * (1f - .38f * crush);
        Vector2 shadow = Screen(anchor);
        if (allowsGround(anchor))
            ground.Disc(shadow, Mathf.Lerp(2f, 7.5f, grow) * spread, Mathf.Lerp(1f, 4.5f, grow) * reach,
                Shade, .24f * opacity);

        Vector2 backLeft = At(-.87f, -.69f), left = At(-.31f, -1f), farLeft = At(1f, -.83f);
        Vector2 farRight = At(.80f, .80f), right = At(.14f, 1f), backRight = At(-1f, .73f);
        Vector2 down = Vector2.up * (thick * Density);

        air.Poly(Deep, .42f * opacity,
            backLeft + down, left + down, farLeft + down, farRight + down, right + down, backRight + down);
        Wall(backLeft, left, Blue);
        Wall(left, farLeft, Deep);
        Wall(farLeft, farRight, Blue);
        Wall(farRight, right, Deep);
        Wall(right, backRight, Blue);
        Wall(backRight, backLeft, Deep);
        air.Poly(Ice, .78f * opacity, backLeft, left, farLeft, farRight, right, backRight);
        air.Poly(Blue, .68f * opacity, backLeft, left, At(.38f, -.51f), At(-.32f, .66f), backRight);
        air.Poly(Pale, .82f * opacity, At(-.68f, -.25f), At(-.57f, .10f), At(.69f, .62f), At(.82f, .34f));
        air.Poly(Glint, .78f * opacity * grow, At(-.65f, -.17f), At(-.58f, -.04f), At(.77f, .52f), At(.79f, .44f));
        air.Bar(left, farLeft, .46f, Pale, .87f * opacity);
        air.Bar(farLeft, farRight, .53f, Glint, opacity);
        air.Bar(farRight, right, .38f, Pale, .68f * opacity);

        if (crush <= 0f) return;
        Vector2 impact = At(-.86f, -.17f), seam = At(-.18f, -.26f), bend = At(.22f, .09f);
        air.Bar(impact, seam, .55f, Deep, crush);
        air.Bar(seam, Vector2.Lerp(seam, bend, Mathf.Clamp01(crush * 2f)), .48f, Deep, crush);
        air.Bar(bend, Vector2.Lerp(bend, At(.88f, .26f), crush), .53f, Glint, .87f * crush);
        air.Bar(seam, Vector2.Lerp(seam, At(.46f, -.81f), crush), .47f, Deep, .88f * crush);
        air.Bar(bend, Vector2.Lerp(bend, At(.02f, .92f), crush), .48f, Deep, .79f * crush);

        /// <summary>把冰面的相对尺寸投到原版画布。</summary>
        /// <param name="depth">沿朝向的比例。</param><param name="lane">横向的比例。</param>
        Vector2 At(float depth, float lane) =>
            Screen(anchor + forward * (depth * halfDepth) + side * (lane * halfWidth), top);

        /// <summary>绘制朝向相机的冰面厚边。</summary>
        /// <param name="first">顶面边的起点。</param><param name="last">顶面边的末点。</param>
        /// <param name="colour">这条侧边的颜色。</param>
        void Wall(Vector2 first, Vector2 last, string colour)
        {
            if (last.x > first.x)
                air.Poly(colour, .86f * opacity, first, last, last + down, first + down);
        }
    }

    /// <summary>活动碎屑从同一块厚冰分离，沿碎面一起抵近地表，随后各自翻暗和落地。</summary>
    /// <param name="age">压碎之后的实际世界秒数。</param>
    private void DrawChips(float age)
    {
        float progress = Mathf.Clamp01(age / ShatterFrostCast.FrontFor);
        float after = Mathf.Max(0f, age - ShatterFrostCast.FrontFor);
        for (int index = 0; index < Pieces; index++)
        {
            float key = PixelMotion.Noise(seed, index * 4);
            float turn = PixelMotion.Noise(seed, index * 4 + 1);
            float lane = 2f * (index % Lanes) / Lanes - 1f;
            float nextLane = lane + 2f / Lanes;
            float seam = Mathf.Lerp(.39f, .62f, PixelMotion.Noise(seed, index % Lanes + 90));
            float row = index < Lanes ? 0f : seam;
            float nextRow = index < Lanes ? seam : 1f;

            Vector2 back = WorldPoint(ShatterFrostCast.FacePoint(progress, lane, row));
            Vector2 edge = WorldPoint(ShatterFrostCast.FacePoint(progress, lane, nextRow));
            Vector2 tip = WorldPoint(ShatterFrostCast.FacePoint(progress, nextLane, nextRow));
            Vector2 heel = WorldPoint(ShatterFrostCast.FacePoint(progress, nextLane, row));
            Vector2 core = (back + edge + tip + heel) * .25f;
            float flight = Mathf.Lerp(.075f, .19f, key);
            float fall = Mathf.Clamp01(after / flight);
            float fade = 1f - Mathf.InverseLerp(flight * .62f, flight + .078f, after);
            if (fade <= 0f) continue;

            float settle = PixelMotion.EaseOut(fall);
            Vector2 point = core + forward * (Mathf.Lerp(-.08f, .05f, turn) * settle) +
                side * ((turn - .5f) * .17f * settle);
            if (!allowsGround(point)) continue;
            Vector2 foot = Screen(point);
            float flip = Mathf.Sin((.27f + progress * .63f + fall * .7f) * Mathf.PI + turn * 3f);
            float z = ShatterFrostCast.Top(progress) * (.70f + .30f * flip) * (1f - fall * fall);
            float shrink = Mathf.Lerp(.98f, .80f, progress) * Mathf.Lerp(1f, .37f, fall);
            ground.Box(foot.x - 1.2f, foot.y - .5f, 2.4f, 1f, Shade, .36f * fade);
            if (fall >= 1f)
            {
                ground.Box(foot.x - 1f, foot.y, key > .55f ? 2f : 1f, 1f, Blue, .77f * fade);
                if (key > .72f) ground.Box(foot.x, foot.y - 1f, 1f, 1f, Pale, .72f * fade);
                continue;
            }

            Vector2 delta = point - core;
            Vector2 a = Screen(Vector2.Lerp(core, back, shrink) + delta, z * .47f);
            Vector2 b = Screen(Vector2.Lerp(core, edge, shrink) + delta, z);
            Vector2 c = Screen(Vector2.Lerp(core, tip, shrink) + delta, z * (.76f + flip * .24f));
            Vector2 d = Screen(Vector2.Lerp(core, heel, shrink) + delta, z * .32f);
            Vector2 nick = Vector2.Lerp(d, a, .46f) + Vector2.down * .55f;
            air.Poly(Deep, .94f * fade, a, b, c, d, nick);
            air.Poly(flip > -.26f ? Ice : Blue, .91f * fade, Vector2.Lerp(a, b, .28f), b, c, Vector2.Lerp(d, c, .34f));
            if (flip > .14f)
                air.Bar(Vector2.Lerp(b, c, .12f), Vector2.Lerp(b, c, .82f), .52f,
                    age < .065f && flip > .60f ? Glint : Pale, fade);
            if (key > .56f)
            {
                Vector2 splinter = Screen(point - forward * (.058f + .10f * turn), z * .54f);
                air.Box(splinter.x, splinter.y, 1f, 1f, flip > .4f ? Pale : Blue, .81f * fade);
            }
        }
    }

    /// <summary>只在实际触点画一个顺力线展开的低处冰花。</summary>
    /// <param name="point">已确认的原版脚点。</param><param name="shine">冰花的剩余亮度。</param>
    private void DrawContact(Vector3 point, float shine)
    {
        Vector2 floor = point;
        Vector2 start = Screen(floor - forward * .075f, point.z + .03f);
        Vector2 left = Screen(floor + forward * .13f - side * .10f, point.z + .14f);
        Vector2 right = Screen(floor + forward * .19f + side * .08f, point.z + .075f);
        air.Poly(Blue, shine, start, left, right, Screen(floor, point.z));
        air.Bar(start, left, .61f, Glint, shine);
        air.Bar(start, right, .49f, Pale, shine * .90f);
    }

    /// <summary>把碎面的局部坐标放回本次实际地图位置。</summary>
    /// <param name="local">沿朝向和横向的距离。</param>
    private Vector2 WorldPoint(Vector2 local) => origin + forward * (local.x * reach) + side * (local.y * spread);

    /// <summary>原版俯视画面把离地高度加到屏幕纵向，投影仍取地面坐标。</summary>
    /// <param name="point">地图位置。</param><param name="height">这一点实际画在离地多少。</param>
    private Vector2 Screen(Vector2 point, float height = 0f)
    {
        Vector2 offset = point - centre;
        return new Vector2(Size * .5f + offset.x * Density, Size * .5f - (offset.y + height) * Density);
    }

    /// <summary>随本次施放统一回收两个画层。</summary>
    public void Dispose()
    {
        air.Dispose();
        ground.Dispose();
    }
}
