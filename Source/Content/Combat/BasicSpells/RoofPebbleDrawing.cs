using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>暖灰页岩翻面，在实际触点分成少量沿檐散开的角屑。</summary>
internal sealed class RoofPebbleDrawing : IDisposable
{
    /// <summary>每格的像素数、画布边长和中心。</summary>
    private const int Density = 20, Size = 48;
    private static readonly Vector2 Middle = Vector2.one * (Size * .5f);

    /// <summary>岩石全部采用实色。亮边是被照到的一小段断面。</summary>
    private const string Rim = "#3E3530", Dark = "#544942", Side = "#74675B",
        Face = "#A29582", Bare = "#C0B29B", Bright = "#D9C9AF";

    /// <summary>地影和石身独立定位。同一枚石头的碎片形状由固定种子决定。</summary>
    private readonly PixelWorldCanvas shadow, stone;
    private readonly int seed;

    /// <summary>将影子置于原版屋体和人物下方，岩石从空中显示。</summary>
    /// <param name="root">本次施放持有的画层根。</param>
    /// <param name="seed">这颗砾石的固定碎角种子。</param>
    internal RoofPebbleDrawing(Transform root, int seed)
    {
        this.seed = seed;
        shadow = new PixelWorldCanvas(root, "檐砾 · 垂足", RenderSortingLayerNames.EffectsBack_3, -4, Size, Size, Density);
        stone = new PixelWorldCanvas(root, "檐砾 · 岩面", RenderSortingLayerNames.EffectsTop_5, 1, Size, Size, Density);
    }

    /// <summary>石身随高低抬起，影子使用同一岩心的实际地图垂足。</summary>
    /// <param name="centre">实际岩心的世界坐标。</param>
    /// <param name="floor">岩心正下方的实际地表。</param>
    /// <param name="direction">人物出石的平面方向。</param>
    /// <param name="travel">实际飞行已走过的比例。</param>
    /// <param name="form">成形或空收的程度。</param>
    internal void Flight(Vector3 centre, float floor, Vector2 direction, float travel, float form)
    {
        float height = centre.z - floor;
        Open(centre, Project(centre, floor));
        Shadow(Middle, height, form);
        if (form > 0f)
            Rock(Middle, Turn(direction, travel), travel, RoofPebbleCast.Radius * Density * Mathf.Lerp(.55f, 1f, form), form);
        Publish();
    }

    /// <summary>主体先在触处短促挤紧，随后由实际接触位置向两侧甩出碎角。</summary>
    /// <param name="centre">停住之前那一刻的实际岩心。</param>
    /// <param name="contact">原版屋面或挡物的真实接触点。</param>
    /// <param name="normal">挡面指向石头一侧的方向。</param>
    /// <param name="direction">抵达挡面前的平面方向。</param>
    /// <param name="travel">触点形成时的飞行进度。</param>
    /// <param name="age">接触以后经过的世界秒数。</param>
    /// <param name="roof">是否贴着屋檐散落。</param>
    /// <param name="floor">读取实际地面高度。</param>
    internal void Breaking(Vector3 centre, Vector3 contact, Vector3 normal, Vector2 direction, float travel,
        float age, bool roof, Func<Vector2, float> floor)
    {
        Vector2 point = Project(contact, floor(contact));
        Open(contact, point);
        if (age < .065f)
        {
            float press = Mathf.InverseLerp(0f, .065f, age);
            Vector2 separation = InPixels(Project(centre, floor(centre)) - point);
            Rock(Middle + separation * (1f - .48f * press), Turn(direction, travel), travel + press * .03f,
                RoofPebbleCast.Radius * Density * (1f - .26f * press), 1f - Mathf.InverseLerp(.043f, .065f, age));
            Shadow(Middle + InPixels((Vector2)centre - (Vector2)contact), centre.z - floor(centre), 1f - press);
        }

        Vector2 outward = (Vector2)normal;
        Vector2 eave = roof ? Vector2.right : new Vector2(-outward.y, outward.x).normalized;
        if (eave == Vector2.zero) eave = new Vector2(-direction.y, direction.x);
        for (int index = 0; index < 5; index++)
        {
            float variation = PixelMotion.Noise(seed, index * 3);
            float after = age - index * .009f;
            float lifetime = .20f + .075f * variation;
            if (after < 0f || after >= lifetime) continue;

            float speed = (index % 2 == 0 ? 1f : -1f) * Mathf.Lerp(1.1f, 2.6f, variation);
            Vector2 shift = eave * (speed * after * (1f - after)) +
                (roof ? new Vector2(0f, -.40f) : outward * .85f) * after;
            float rise = Mathf.Lerp(.52f, 1.72f, PixelMotion.Noise(seed, index * 3 + 1));
            Vector3 chip = contact + (Vector3)shift + Vector3.forward * (rise * after - 8.5f * after * after);
            chip.z = Mathf.Max(floor(chip), chip.z);
            Vector2 at = Middle + InPixels(Project(chip, floor(chip)) - point);
            float alpha = 1f - Mathf.InverseLerp(lifetime * .66f, lifetime, after);
            if (index < 2)
            {
                Vector2 edge = Turn(direction, variation + after * 1.9f) * (1.25f + variation);
                Vector2 flank = new(-edge.y, edge.x);
                stone.Poly(index == 0 ? Side : Dark, alpha, at - edge, at + flank, at + edge * .85f, at - flank * .55f);
                stone.Bar(at - edge * .65f, at + flank * .6f, .44f, Bare, alpha);
            }
            else stone.Box(at.x, at.y, variation > .65f ? 2f : 1f, 1f, index == 4 ? Face : Side, alpha);
        }
        Publish();
    }

    /// <summary>不对称断面由整块暗缘和两块实色面组成，翻转时改变轮廓与亮边的位置。</summary>
    /// <param name="at">石身在画布上的中心。</param>
    /// <param name="axis">石头当前的画面朝向。</param>
    /// <param name="travel">石身实际飞行比例。</param>
    /// <param name="radius">画面中石身的半径。</param>
    /// <param name="alpha">成形或退场的显示强度。</param>
    private void Rock(Vector2 at, Vector2 axis, float travel, float radius, float alpha)
    {
        float roll = Mathf.Cos(.45f + travel * 6.65f);
        Vector2 along = axis * radius;
        Vector2 across = new Vector2(-axis.y, axis.x) * (radius * (.63f + .29f * Mathf.Abs(roll)));
        Vector2 heel = at - along * 1.14f + across * .20f;
        Vector2 cap = at - along * .52f - across * .87f;
        Vector2 shoulder = at + along * .26f - across * 1.00f;
        Vector2 tip = at + along * 1.08f - across * .17f;
        Vector2 toe = at + along * .56f + across * .76f;
        Vector2 rump = at - along * .47f + across * .98f;
        Vector2 fold = at + along * (.12f + .23f * roll) + across * (.17f - .62f * roll);
        stone.Poly(Rim, alpha, heel, cap, shoulder, tip, toe, rump);
        stone.Poly(roll > -.15f ? Face : Side, alpha, heel, cap, shoulder, tip - along * .15f, fold);
        stone.Poly(roll > -.15f ? Side : Face, alpha, heel, fold, tip - along * .15f, toe, rump - across * .18f);
        stone.Poly(Dark, alpha, heel, rump, toe, fold + across * .21f, rump - across * .18f);
        if (roll > -.15f)
            stone.Bar(cap + along * .11f + across * .13f, shoulder - along * .10f + across * .15f, .49f,
                roll > .52f ? Bright : Bare, alpha);
        else
            stone.Bar(fold + across * .18f - along * .28f, tip - along * .24f + across * .12f, .49f,
                roll < -.55f ? Bright : Bare, alpha);
    }

    /// <summary>起飞逐渐露出断面，落砾前沿下折的方向翻尖角。</summary>
    /// <param name="direction">飞行的平面方向。</param>
    /// <param name="travel">飞行进度。</param>
    private static Vector2 Turn(Vector2 direction, float travel)
    {
        float side = direction.x < 0f ? -1f : 1f;
        float angle = -.43f + .52f * Mathf.Sin(travel * 5.5f) + 1.20f * Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(.55f, 1f, travel));
        return new Vector2(side * Mathf.Cos(angle), Mathf.Sin(angle));
    }

    /// <summary>高度只影响影子的宽和淡，位置永远在垂足。</summary>
    /// <param name="at">真实垂足在画布的位置。</param>
    /// <param name="height">岩石实际离地高度。</param>
    /// <param name="alpha">石头的可见程度。</param>
    private void Shadow(Vector2 at, float height, float alpha)
    {
        float raised = Mathf.Clamp01(height / 4f);
        shadow.Disc(at, 4.1f + raised, 1.42f + .55f * raised, "#342B27", alpha * (.46f - .25f * raised));
    }

    /// <summary>先按地影和空中显示各自的位置开帧。</summary>
    /// <param name="foot">地面的实际投影。</param>
    /// <param name="screen">按原版离地高度投影后的位置。</param>
    private void Open(Vector2 foot, Vector2 screen)
    {
        shadow.Place(foot, false);
        stone.Place(screen, false);
        shadow.Clear();
        stone.Clear();
    }

    /// <summary>将真实离地高度加到原版画面的上方。</summary>
    /// <param name="point">世界空间位置。</param>
    /// <param name="floor">所在位置的地表高度。</param>
    private static Vector2 Project(Vector3 point, float floor) => new(point.x, point.y + point.z - floor);

    /// <summary>从世界画面距离换成向下为正的画布坐标。</summary>
    /// <param name="offset">既有的世界画面距离。</param>
    private static Vector2 InPixels(Vector2 offset) => new(offset.x * Density, -offset.y * Density);

    /// <summary>将本帧各层交给原版相机。</summary>
    private void Publish()
    {
        shadow.Publish();
        stone.Publish();
    }

    /// <summary>收回本招建立的画层。</summary>
    public void Dispose()
    {
        shadow.Dispose();
        stone.Dispose();
    }
}
