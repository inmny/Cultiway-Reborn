using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用几块紧实的电光表现掌前接触，余下的碎光各自落回地面。</summary>
internal sealed class ThunderPalmDrawing : IDisposable
{
    /// <summary>画面只读取已经确认的接触和伤害结果。</summary>
    internal enum Result
    {
        /// <summary>确有接触，正在等伤害回执。</summary>
        Pending,
        /// <summary>确实扣除生命。</summary>
        Hit,
        /// <summary>护盾吸收且没有扣除生命。</summary>
        Shield,
        /// <summary>收在掌侧的落空或无伤。</summary>
        Miss,
    }

    /// <summary>同一地图像素网格上的上层电光和脚边余屑。</summary>
    private const int Size = 48, Density = 16;
    private readonly PixelWorldCanvas air, ground;
    private readonly int seed;

    /// <summary>紫蓝暗块包住青色边缘，最高亮度只留给击中的暖白电芯。</summary>
    private const string Dark = "#29234F", Violet = "#5155A3", Cyan = "#56DAE2",
        Blue = "#729AF4", White = "#FFF2C8";

    /// <summary>分别建立会遮到接触面的实色层，和留在人物脚下的碎屑层。</summary>
    /// <param name="root">共用原版绘制节点。</param>
    /// <param name="seed">本次施放独有的种子。</param>
    internal ThunderPalmDrawing(Transform root, int seed)
    {
        this.seed = seed;
        air = new PixelWorldCanvas(root, "雷掌 · 掌前", RenderSortingLayerNames.EffectsTop_5, 2, Size, Size, Density);
        ground = new PixelWorldCanvas(root, "雷掌 · 落脚", RenderSortingLayerNames.Objects_4, -96, Size, Size, Density);
    }

    /// <summary>收身时只在掌边把两个小暗块捏成一处。</summary>
    /// <param name="hand">实际掌前的地图位置和高度。</param>
    /// <param name="forward">当前瞄准方向。</param>
    /// <param name="progress">从收身开始到出手的比例。</param>
    internal void Charge(Vector3 hand, Vector2 forward, float progress)
    {
        Vector2 centre = Place(air, Project(hand));
        Vector2 across = new(-forward.y, forward.x);
        float gather = Mathf.SmoothStep(0f, 1f, progress);
        Vector3 chip = hand + (Vector3)(across * Mathf.Lerp(.17f, .045f, gather) - forward * .075f);
        Block(Pixel(chip, centre), (forward + across * .5f).normalized, .14f, .11f, Violet, .76f * gather, false);
        Block(Pixel(hand, centre), forward, Mathf.Lerp(.09f, .19f, gather), .12f, Cyan, .35f + .65f * gather, false);
        air.Publish();
    }

    /// <summary>先画实际结果的主体和碎光，碎光触地后由脚边图层接住。</summary>
    /// <param name="hand">实际出掌位置。</param>
    /// <param name="contact">共用碰撞确认的接触面。</param>
    /// <param name="forward">出手时冻结的方向。</param>
    /// <param name="age">从接触或收到结果起经过的世界秒数。</param>
    /// <param name="result">当前已经确认的结果。</param>
    internal void Released(Vector3 hand, Vector3 contact, Vector2 forward, float age, Result result)
    {
        if (result is Result.Pending or Result.Miss)
        {
            bool missed = result == Result.Miss;
            float fade = 1f - Mathf.Clamp01(age / (missed ? .095f : .045f));
            Vector3 point = missed ? hand - (Vector3)forward * (.13f * (1f - fade)) : contact;
            Vector2 centre = Place(air, Project(point));
            if (fade > 0f) Block(Pixel(point, centre), forward, .18f * fade, .105f,
                missed ? Violet : Blue, fade * (missed ? .68f : .85f), false);
            air.Publish();
            return;
        }

        Vector2 sky = Place(air, Project(contact) - Vector2.up * (contact.z * .5f * Mathf.InverseLerp(.045f, .16f, age)));
        Vector2 floor = Place(ground, contact);
        bool shield = result == Result.Shield;
        Vector2 across = new(-forward.y, forward.x);
        if (shield) DrawShield(contact, forward, across, sky, age);
        else DrawHit(hand, contact, forward, across, sky, age);
        DrawChips(contact, forward, across, sky, floor, age, shield);
        air.Publish();
        ground.Publish();
    }

    /// <summary>电芯贴近实际触点压亮。前段先收，两个短折块向边上错时分开。</summary>
    /// <param name="hand">出掌位置。</param>
    /// <param name="point">实际触点。</param>
    /// <param name="forward">掌路方向。</param>
    /// <param name="across">掌路的地图横向。</param>
    /// <param name="centre">空中画布中心。</param>
    /// <param name="age">实际扣血后经过的世界秒数。</param>
    private void DrawHit(Vector3 hand, Vector3 point, Vector2 forward, Vector2 across, Vector2 centre, float age)
    {
        float shrink = Mathf.InverseLerp(.035f, .091f, age);
        if (shrink < 1f)
        {
            Vector3 ridge = Vector3.Lerp(hand, point, .58f + .34f * shrink);
            float length = Mathf.Clamp(Vector3.Distance(hand, point) + .12f, .28f, .72f);
            Block(Pixel(ridge, centre), forward, length * (1f - .65f * shrink), .31f - .14f * shrink,
                Cyan, 1f - shrink, age < .063f);
        }

        Split(-1f, .008f, .088f);
        Split(1f, .024f, .112f);

        void Split(float side, float delay, float end)
        {
            if (age < delay || age >= end) return;
            float spread = PixelMotion.EaseOut(Mathf.InverseLerp(delay, end, age));
            Vector3 pos = point + (Vector3)(across * side * (.10f + .17f * spread) +
                forward * (.02f - .10f * spread));
            pos.z -= point.z * .30f * spread;
            Vector2 slant = (forward * .57f + across * side).normalized;
            Block(Pixel(pos, centre), slant, .27f - .12f * spread, .18f,
                age < .055f ? Cyan : Violet, 1f - Mathf.InverseLerp(end - .045f, end, age), age < .053f);
        }
    }

    /// <summary>吸收时沿挡面压扁成冷光，末段折回施术者这侧。</summary>
    /// <param name="point">共用受击记录的接触位置。</param>
    /// <param name="forward">来掌方向。</param>
    /// <param name="across">挡面的横向。</param>
    /// <param name="centre">空中画布中心。</param>
    /// <param name="age">实际吸盾后经过的世界秒数。</param>
    private void DrawShield(Vector3 point, Vector2 forward, Vector2 across, Vector2 centre, float age)
    {
        float fade = 1f - Mathf.InverseLerp(.034f, .10f, age);
        if (fade <= 0f) return;
        Vector3 rim = point - (Vector3)forward * (.05f + .11f * (1f - fade));
        Block(Pixel(rim, centre), across, .41f * fade, .14f, Blue, fade, false);
        Vector3 curl = rim - (Vector3)(forward * .10f + across * .12f);
        Block(Pixel(curl, centre), (across - forward).normalized, .24f * fade, .12f, Cyan, fade, false);
    }

    /// <summary>短块从同一触点依次松脱，用实际离地高度落到对应地图位置。</summary>
    /// <param name="point">实际触点及离地高度。</param>
    /// <param name="forward">电光朝向。</param>
    /// <param name="across">触点两侧的地图方向。</param>
    /// <param name="sky">空中画布中心。</param>
    /// <param name="floor">地面画布中心。</param>
    /// <param name="age">收到伤害结果后的世界秒数。</param>
    /// <param name="shield">是否从吸盾处朝回弹。</param>
    private void DrawChips(Vector3 point, Vector2 forward, Vector2 across, Vector2 sky, Vector2 floor, float age, bool shield)
    {
        for (int chip = 0; chip < (shield ? 3 : 5); chip++)
        {
            float elapsed = age - (.027f + chip * .009f);
            float landAt = Mathf.Lerp(.085f, .133f, PixelMotion.Noise(seed, chip * 3));
            if (elapsed < 0f || elapsed >= landAt + .043f) continue;
            float fall = Mathf.Clamp01(elapsed / landAt);
            float side = chip % 2 == 0 ? -1f : 1f;
            float spread = Mathf.Lerp(.19f, .38f, PixelMotion.Noise(seed, chip * 3 + 1));
            float depth = Mathf.Lerp(.035f, .24f, PixelMotion.Noise(seed, chip * 3 + 2));
            Vector2 travel = across * (spread * side) + forward * (shield ? -depth : depth - .10f);
            Vector3 where = point + (Vector3)(travel * PixelMotion.EaseOut(fall));
            where.z = point.z * (1f - fall * fall) + .10f * fall * (1f - fall);
            if (elapsed < landAt)
            {
                Block(Pixel(where, sky), travel.normalized, .16f - .06f * fall, .115f,
                    fall < .47f ? Cyan : Violet, 1f - .35f * fall, false);
            }
            else
            {
                Vector2 at = Pixel(where, floor);
                float fade = .80f * (1f - Mathf.InverseLerp(landAt, landAt + .043f, elapsed));
                ground.Box(at.x - 1f, at.y, 2f, 1f, Dark, fade);
                ground.Box(at.x, at.y, 1f, 1f, Violet, fade);
            }
        }
    }

    /// <summary>先铺不对称的紫蓝阶梯边，再补偏向亮边的青块和内芯。</summary>
    /// <param name="at">小块中心的像素位置。</param>
    /// <param name="axis">小块在地图上的伸展方向。</param>
    /// <param name="length">小块长度，单位为地块。</param>
    /// <param name="width">小块宽度，单位为地块。</param>
    /// <param name="colour">暗边内侧的有效颜色。</param>
    /// <param name="alpha">当前可见强度。</param>
    /// <param name="hot">是否显示扣血确认后的暖白芯。</param>
    private void Block(Vector2 at, Vector2 axis, float length, float width, string colour, float alpha, bool hot)
    {
        Vector2 along = new Vector2(axis.x, -axis.y) * (length * Density);
        Vector2 edge = new Vector2(-axis.y, -axis.x) * (width * Density);
        air.Poly(Dark, alpha, at - along * .62f - edge * .08f, at - along * .25f - edge * .53f,
            at + along * .23f - edge * .53f, at + along * .59f - edge * .12f,
            at + along * .37f + edge * .49f, at - along * .24f + edge * .33f);
        air.Poly(colour, alpha, at - along * .40f - edge * .09f, at - along * .14f - edge * .34f,
            at + along * .39f - edge * .22f, at + along * .22f + edge * .22f, at - along * .14f + edge * .18f);
        if (hot)
            air.Poly(White, alpha, at - along * .32f - edge * .05f, at - along * .05f - edge * .30f,
                at + along * .34f - edge * .18f, at + along * .15f + edge * .16f, at - along * .12f + edge * .15f);
    }

    /// <summary>把画布锁到地图像素格，再开启透明的新一帧。</summary>
    /// <param name="canvas">当前要放置的原版图层。</param>
    /// <param name="point">画面中心的地图坐标。</param>
    private static Vector2 Place(PixelWorldCanvas canvas, Vector2 point)
    {
        Vector2 centre = new(Mathf.Round(point.x * Density) / Density, Mathf.Round(point.y * Density) / Density);
        canvas.Place(centre, false);
        canvas.Clear();
        return centre;
    }

    /// <summary>原版俯视投影把离地高度加到屏幕纵向。</summary>
    /// <param name="point">真实地图位置和相对地面高度。</param>
    private static Vector2 Project(Vector3 point) => new(point.x, point.y + point.z);

    /// <summary>把实际高度投影到当前画布的像素坐标。</summary>
    /// <param name="point">真实地图位置和相对地面高度。</param>
    /// <param name="centre">当前画布在屏幕上的中心。</param>
    private static Vector2 Pixel(Vector3 point, Vector2 centre)
    {
        Vector2 offset = Project(point) - centre;
        return Vector2.one * (Size * .5f) + new Vector2(offset.x, -offset.y) * Density;
    }

    /// <summary>归还本次的电光和落脚余光两层。</summary>
    public void Dispose()
    {
        air.Dispose();
        ground.Dispose();
    }
}
