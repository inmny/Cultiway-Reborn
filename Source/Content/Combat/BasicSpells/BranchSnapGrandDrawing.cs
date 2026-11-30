using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.BranchSnapCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在真实三节短枝上方画出依次翻开的古木虚影。</summary>
internal sealed class BranchSnapGrandDrawing : IDisposable
{
    /// <summary>画布中心在原株根格，地影和高处枝冠各有独立画层。</summary>
    private const int Size = 640, Density = 8;
    private const string Shadow = "#272d24", Bark = "#554332", Face = "#926845", Grain = "#d4aa67",
        Sap = "#ffe0a4", Broken = "#a5c478";
    private Vector3 root;
    private readonly PixelWorldCanvas floor, bough, impact;

    /// <summary>在本次真实折枝旁建立画稿，收势后跟随原术一起回收。</summary>
    /// <param name="parent">本次折枝的托管节点。</param>
    /// <param name="root">真实的树根。</param>
    internal BranchSnapGrandDrawing(Transform parent, Vector3 root)
    {
        floor = new PixelWorldCanvas(parent, "折枝巨相 · 盘根", RenderSortingLayerNames.Objects_4, -112, Size, Size, Density);
        bough = new PixelWorldCanvas(parent, "折枝巨相 · 枝冠", RenderSortingLayerNames.Objects_4, -73, Size, Size, Density);
        impact = new PixelWorldCanvas(parent, "折枝巨相 · 落屑", RenderSortingLayerNames.EffectsTop_5, 0, Size, Size, Density);
        Place(root);
    }

    internal void Place(Vector3 point)
    {
        root = point;
        floor.Place(point, false);
        bough.Place(point, false);
        impact.Place(point, false);
    }

    /// <summary>沿实际三节依次长出根影、主干与分杈，命中时从真实触点落下断屑。</summary>
    /// <param name="pose">实测枝形及受墙截住的各节。</param>
    /// <param name="at">枝形在施放中的时点。</param>
    /// <param name="foldAge">结束扫掠后经过的时间。</param>
    /// <param name="scale">当前生长倍率。</param>
    /// <param name="struck">是否触敌。</param>
    /// <param name="contact">短枝的真实触敌位置。</param>
    internal void Draw(in BranchPose pose, float at, float foldAge, float scale, bool struck, Vector3 contact)
    {
        floor.Clear();
        bough.Clear();
        impact.Clear();
        float rise = Mathf.Clamp((scale - 1f) / 6f, 0f, 1.15f);
        float alpha = Mathf.Clamp01(rise) * (1f - Ease(foldAge, .16f, .31f));
        DrawCrown(pose, at, foldAge, rise, alpha);
        Vector3 basePoint = pose.Root;
        for (int segment = 1; segment <= 3; segment++)
        {
            Vector3 actual = pose.Point(segment) - pose.Point(segment - 1);
            Vector2 axis = actual;
            if (axis.sqrMagnitude < .0025f) break;
            float tuck = 1f - Ease(foldAge, (3 - segment) * .05f, .18f + (3 - segment) * .05f);
            float wide = (1.87f - .39f * segment) * rise * tuck;
            float length = axis.magnitude;
            Vector2 side = new(-axis.y / length, axis.x / length);
            Vector3 end = basePoint + actual * ((1f + 7.4f * rise) * tuck);
            end.z += length * (3.1f + .8f * segment) * rise * tuck;

            floor.Bar(Pixel(basePoint, false), Pixel(end, false), wide * Density, Shadow, alpha * .61f);
            for (int fork = -1; fork <= 1; fork += 2)
            {
                float unfurl = Ease(at, .025f * segment + (fork == 1 ? .03f : 0f), .14f + .04f * segment);
                float spread = length * (5.6f + .76f * segment) * rise * tuck * unfurl;
                Vector3 joint = Vector3.Lerp(basePoint, end, fork == 1 ? .42f : .63f);
                Vector3 knee = joint + (Vector3)(side * (fork * spread * .6f) + axis.normalized * (spread * .30f));
                knee.z += spread * .65f;
                Vector3 tip = knee + (Vector3)(side * (fork * spread * .51f) - axis.normalized * (spread * .13f));
                tip.z += spread * .27f;
                floor.Bar(Pixel(joint, false), Pixel(tip, false), wide * Density * .42f, Shadow, alpha * .52f);
                DrawWood(joint, knee, wide * .66f, alpha);
                DrawWood(knee, tip, wide * .43f, alpha);
                Vector3 spur = knee + (Vector3)(side * (fork * spread * .18f) + axis.normalized * (spread * .44f));
                spur.z += spread * .38f;
                DrawWood(knee, spur, wide * .32f, alpha);
            }
            DrawWood(basePoint, end, wide, alpha);
            basePoint = end;
        }

        if (struck && foldAge is >= 0f and < .23f)
        {
            Vector2 foot = Pixel(contact, false);
            Vector2 hit = Pixel(contact, true);
            float recoil = Mathf.Clamp01(foldAge / .23f);
            for (int tip = 0; tip < 11; tip++)
            {
                float angle = tip * (2f * Mathf.PI / 11f);
                Vector2 ray = new(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 chip = Vector2.Lerp(hit, foot, recoil) + ray * ((3f + tip % 3 * 2f) * recoil * rise * 3f);
                impact.Poly(tip % 3 == 0 ? Sap : Broken, 1f - recoil,
                    chip, chip + ray * (5f * rise), chip + new Vector2(-ray.y, ray.x) * (2.5f * rise));
            }
        }

        floor.Publish();
        bough.Publish();
        impact.Publish();
    }

    /// <summary>让枝冠的两翼从真实木节向相反方向伸展，外端先回收并保留枝杈折点。</summary>
    /// <param name="pose">本次短枝的实际枝形。</param>
    /// <param name="at">枝形在施放中的时点。</param>
    /// <param name="foldAge">结束扫掠后经过的时间。</param>
    /// <param name="rise">巨相的当前发育比例。</param>
    /// <param name="alpha">巨相当前可见程度。</param>
    private void DrawCrown(in BranchPose pose, float at, float foldAge, float rise, float alpha)
    {
        Vector3 actualHeel = pose.Heel - pose.Root;
        Vector3 actualOuter = pose.Knuckle - pose.Root;
        float crownOpen = Ease(at, .055f, .25f) * rise;
        float shorten = 1f - Ease(foldAge, .005f, .26f);
        float seat = Mathf.Clamp01(actualHeel.magnitude / .4f);
        float mass = crownOpen * shorten * seat;
        if (mass < .04f) return;

        // 冠肩随真实折节倾斜，两个外梢朝相反方向翻出。
        Vector3 shoulder = root + actualHeel * (3.6f * mass) + Vector3.forward * (4.6f * mass);
        DrawWood(root, shoulder, 1.75f * mass, alpha);
        for (int wing = -1; wing <= 1; wing += 2)
        {
            float open = Ease(at, wing < 0 ? .075f : .055f, wing < 0 ? .29f : .25f);
            float spread = mass * open * (wing < 0 ? 12.8f : 15.2f);
            float rake = Mathf.Clamp(actualOuter.y * 2.3f, -2.2f, 2.2f) * mass;
            Vector3 elbow = shoulder + new Vector3(wing * spread * .41f, rake * .56f, 1.4f * mass);
            Vector3 outer = shoulder + new Vector3(wing * spread * .76f, rake, 4.1f * mass);
            Vector3 tip = shoulder + new Vector3(wing * spread, rake * 1.12f, 5.2f * mass);
            DrawWood(shoulder, elbow, 1.46f * mass, alpha);
            DrawWood(elbow, outer, 1.12f * mass, alpha);
            DrawWood(outer, tip, .73f * mass, alpha);
            floor.Bar(Pixel(shoulder, false), Pixel(elbow, false), 1.5f * Density * mass, Shadow, alpha * .50f);
            floor.Bar(Pixel(elbow, false), Pixel(outer, false), 1.1f * Density * mass, Shadow, alpha * .42f);

            // 分开的侧杈留出空处，远景仍能看清实木的宽面和亮节。
            Vector3 high = elbow + new Vector3(wing * spread * .12f, -.85f * mass, 5.1f * mass);
            Vector3 low = outer + new Vector3(wing * spread * .16f, 1.85f * mass, -2.3f * mass);
            DrawWood(elbow, high, .98f * mass, alpha);
            DrawWood(outer, low, .72f * mass, alpha);
        }
    }

    /// <summary>用错开的棱线、树皮和节面画出有转折的实体轮廓。</summary>
    /// <param name="start">本节内端。</param>
    /// <param name="end">本节外端。</param>
    /// <param name="width">以格计的根部半宽。</param>
    /// <param name="alpha">树冠当前可见程度。</param>
    private void DrawWood(Vector3 start, Vector3 end, float width, float alpha)
    {
        Vector2 near = Pixel(start, true), far = Pixel(end, true);
        if ((far - near).sqrMagnitude < 1f || width < .045f) return;
        Vector2 axis = (far - near).normalized;
        Vector2 edge = new Vector2(-axis.y, axis.x) * (width * Density);
        Vector2 shoulder = Vector2.Lerp(near, far, .28f);
        Vector2 outer = Vector2.Lerp(near, far, .73f);
        bough.Poly(Shadow, alpha, near - edge, shoulder - edge * .84f, outer - edge * .39f, far,
            outer + edge * .53f, shoulder + edge, near + edge * .74f);
        bough.Poly(Bark, alpha, near - edge * .27f, shoulder - edge * .60f, outer - edge * .31f, far,
            outer + edge * .47f, shoulder + edge * .78f, near + edge * .63f);
        bough.Poly(Face, alpha, near + edge * .09f, shoulder + edge * .32f, outer + edge * .14f, far,
            outer + edge * .47f, shoulder + edge * .73f, near + edge * .51f);
        bough.Bar(shoulder + edge * .44f, outer + edge * .29f, Mathf.Max(.6f, width * Density * .14f), Grain, alpha);
        if (width > .28f)
            bough.Poly(Sap, alpha * .82f, near - edge * .58f, shoulder - edge * .32f,
                shoulder + edge * .18f, near + edge * .31f);
    }

    /// <summary>按游戏画层坐标映射脚下投影和抬高的木节。</summary>
    /// <param name="point">世界位置。</param>
    /// <param name="raised">是否采用木节的高度。</param>
    private Vector2 Pixel(Vector3 point, bool raised) =>
        new(Size * .5f + (point.x - root.x) * Density,
            Size * .5f - (point.y - root.y + (raised ? point.z : 0f)) * Density);

    /// <summary>回收盘根、枝冠和触点画层。</summary>
    public void Dispose()
    {
        floor.Dispose();
        bough.Dispose();
        impact.Dispose();
    }
}
