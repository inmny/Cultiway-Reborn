using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>以连成块的青色短翎表现横拨，地影独立留在实际地面。</summary>
internal sealed class NudgeFeatherDrawing : IDisposable
{
    /// <summary>两层共用的画布密度与中心。</summary>
    private const int Size = 60, Density = 20;
    private readonly Vector2 center;
    private Vector2 Center => center;

    /// <summary>从地影、压暗的背面到见光的折棱。</summary>
    private const string Shadow = "#213C40", Edge = "#214956", Back = "#337281",
        Face = "#61B8B8", Light = "#A3DDD4", Glint = "#DBF4DF";

    /// <summary>同一羽尖对应的地影和离地羽片。</summary>
    private readonly PixelWorldCanvas ground, air;

    /// <summary>建立本次使用的两张原版画布。</summary>
    /// <param name="root">共用世界特效的父节点。</param>
    /// <param name="grand">是否需要容下高处张开的整列长羽。</param>
    internal NudgeFeatherDrawing(Transform root, bool grand = false)
    {
        int size = grand ? 1024 : Size;
        center = Vector2.one * (size * .5f);
        ground = new PixelWorldCanvas(root, "拨翎 · 地影", RenderSortingLayerNames.Objects_4, -108, size, size, Density);
        air = new PixelWorldCanvas(root, "拨翎 · 风翎", RenderSortingLayerNames.EffectsTop_5, 1, size, size, Density);
    }

    /// <summary>巨翎从真实羽尖倒长出一列弯羽，脚下分片地影与高处的折羽分别展开。</summary>
    /// <param name="tip">羽尖的实战位置。</param>
    /// <param name="direction">羽尖实际发力的方向。</param>
    /// <param name="scale">本拍已经长出的尺寸。</param>
    /// <param name="progress">飞向目标的进度。</param>
    /// <param name="fold">从触点折回的进度。</param>
    /// <param name="hit">是否已经确实拨动敌人。</param>
    internal void Grand(Vector3 tip, Vector2 direction, float scale, float progress, float fold, bool hit)
    {
        Place(tip);
        Vector2 along = ScreenDirection(direction);
        Vector2 side = new(-along.y, along.x);
        float span = scale * Density * 1.05f;
        // 梗尖留在真实触点，梗尾抬高。影子按同一条梗的地图投影展开。
        Vector2 Spine(float t) => Center - along * span * t + Vector2.up * span * (.62f * t * t);
        float close = InverseLerp(hit ? .26f : 0f, 1f, fold);
        float alpha = 1f - SmoothStep(0f, 1f, close);

        for (int index = 8; index >= 1; index--)
        {
            float t = index / 9f;
            float open = InverseLerp(t * .44f, t * .44f + .36f, progress) *
                (1f - InverseLerp((1f - t) * .7f, (1f - t) * .7f + .3f, close));
            if (open <= 0f) continue;
            Vector2 across = index % 2 == 0 ? side : -side;
            float breadth = span * (.23f + .31f * t) * open;
            Vector2 root = Spine(t);
            Vector2 baseShadow = Center - along * (span * t);
            Vector2 featherTip = root + across * breadth + Vector2.up * (.52f * breadth) - along * (.33f * breadth);
            Vector2 shoulder = root + across * (.56f * breadth) + along * (.27f * breadth);
            Vector2 edge = root - along * (.36f * breadth);
            ground.Poly(Shadow, .58f * alpha, baseShadow + along * (breadth * .2f),
                baseShadow + across * (breadth * .9f), baseShadow - along * (breadth * .37f),
                baseShadow - across * (breadth * .11f));
            Vector2 curl = Vector2.Lerp(featherTip, edge, .24f) - Vector2.up * (.18f * breadth);
            Vector2 ridge = Vector2.Lerp(featherTip, root, .36f) + Vector2.up * (.08f * breadth);
            air.Poly(Edge, alpha, root, shoulder, featherTip, curl, edge);
            air.Poly(Back, alpha, root, ridge, featherTip, curl, edge);
            air.Poly(Face, alpha, root, shoulder, featherTip, ridge);
            air.Poly(Light, alpha, root, Vector2.Lerp(root, shoulder, .72f),
                Vector2.Lerp(shoulder, featherTip, .78f), ridge);
            if (open > .5f)
                air.Poly(Glint, .85f * alpha, Vector2.Lerp(root, ridge, .35f), ridge,
                    Vector2.Lerp(ridge, shoulder, .24f));
        }

        for (int index = 5; index >= 0; index--)
        {
            float a = index / 6f, b = (index + 1f) / 6f;
            if (a > Lerp(.45f, 1f, progress) * (1f - close)) continue;
            Vector2 near = Spine(a), far = Spine(b);
            float rib = span * Lerp(.016f, .045f, a);
            air.Poly(Edge, alpha, near, near + side * rib, far + side * rib, far - side * rib);
            air.Poly(hit && index == 0 ? Glint : Light, alpha, near, far - side * rib, far);
        }
        Publish();
    }

    /// <summary>风翎先收成细梗，随后展开亮面并在最后一拍露出厚的冷色暗面。</summary>
    /// <param name="tip">地图中的羽尖，最后一拍与真实触点重合。</param>
    /// <param name="direction">出手时固定的拨风方向。</param>
    /// <param name="width">用人物体型确定的实翎长度。</param>
    /// <param name="progress">从身前到触点的形变进度。</param>
    /// <param name="touching">本拍是否确认横拨。</param>
    internal void Flight(Vector3 tip, Vector2 direction, float width, float progress, bool touching)
    {
        Place(tip);
        Vector2 along = ScreenDirection(direction);
        Vector2 across = new(-along.y, along.x);
        float form = SmoothStep(0f, 1f, InverseLerp(0f, .68f, progress));
        float span = width * Density * Lerp(.46f, touching ? .90f : 1f, form);
        float spread = Lerp(.27f, touching ? .64f : .48f, form);
        float underside = Lerp(.025f, touching ? .115f : .081f, form);
        float opacity = Lerp(.76f, 1f, form);
        Vector2 At(float reach, float breadth, float down = 0f) =>
            Center + span * (reach * along + breadth * spread * across + Vector2.up * down);

        Shade(along, span, tip.z, opacity);
        air.Poly(Edge, opacity, At(0f, 0f), At(-.23f, -.31f), At(-.48f, -.48f),
            At(-.73f, -.44f), At(-1.03f, -.10f), At(-.86f, .01f), At(-.98f, .22f),
            At(-.69f, .20f, underside), At(-.61f, .39f, underside), At(-.38f, .46f, underside),
            At(-.18f, .32f, underside), At(-.06f, .14f, underside));
        air.Poly(Back, opacity, At(-.035f, .025f), At(-.34f, .24f), At(-.68f, .13f),
            At(-.86f, .11f), At(-.62f, .26f, underside), At(-.38f, .34f, underside), At(-.14f, .18f, underside));
        air.Poly(Face, opacity, At(-.025f, 0f), At(-.25f, -.26f), At(-.51f, -.37f),
            At(-.74f, -.31f), At(-.94f, -.11f), At(-.69f, -.08f), At(-.84f, .13f),
            At(-.60f, .09f), At(-.51f, .23f), At(-.31f, .25f), At(-.13f, .14f));
        air.Poly(Light, opacity, At(-.045f, -.015f), At(-.28f, -.23f), At(-.53f, -.32f),
            At(-.74f, -.26f), At(-.62f, -.15f), At(-.41f, -.12f), At(-.22f, .025f), At(-.12f, .07f));
        if (touching)
            air.Poly(Glint, opacity, At(0f, 0f), At(-.22f, -.19f), At(-.35f, -.20f),
                At(-.20f, -.065f), At(-.071f, .03f));
        Publish();
    }

    /// <summary>亮面首先消失，原触点只剩向外翻开的一截卷边和两粒碎色。</summary>
    /// <param name="tip">真实接触点、墙面或落地点。</param>
    /// <param name="direction">出手时固定的拨风方向。</param>
    /// <param name="width">本次实翎原来的长度。</param>
    /// <param name="hit">是否确实拨中了人。</param>
    /// <param name="age">卷边的进度。</param>
    internal void Fold(Vector3 tip, Vector2 direction, float width, bool hit, float age)
    {
        Place(tip);
        Vector2 along = ScreenDirection(direction);
        Vector2 down = new(-along.y, along.x);
        if (down.y < 0f) down = -down;
        float span = width * Density;
        float bend = SmoothStep(0f, 1f, age);
        float opacity = (1f - bend) * (hit ? 1f : .66f);
        float drift = bend * (hit ? .26f : .08f);
        float length = Lerp(hit ? .62f : .40f, .23f, bend);
        Vector2 At(float reach, float breadth) =>
            Center + span * ((drift + reach * length) * along + (breadth + bend * .09f) * down);

        Shade(along, span * Lerp(.69f, .30f, bend), tip.z, opacity * (1f - InverseLerp(0f, .56f, age)));
        air.Poly(Edge, opacity, At(-1f, .055f), At(-.65f, .12f), At(-.28f, .08f),
            At(-.05f, -.03f), At(0f, -.15f - bend * .1f), At(.18f, -.09f),
            At(.13f, .065f), At(-.19f, .19f), At(-.57f, .22f));
        air.Poly(Face, opacity, At(-.73f, .13f), At(-.30f, .12f), At(-.02f, .015f),
            At(.059f, -.12f - bend * .08f), At(.13f, -.07f), At(.06f, .053f), At(-.29f, .155f));
        if (hit && age < .73f)
        {
            Vector2 speck = Center + span * (along * Lerp(.04f, .39f, age) - down * Lerp(.12f, .23f, age));
            air.Box(speck.x, speck.y, 2f, 1f, Light, opacity);
            speck = Center + span * (along * Lerp(-.06f, .17f, age) + down * Lerp(.17f, .28f, age));
            air.Box(speck.x, speck.y, 1f, 1f, Face, opacity * .74f);
        }
        Publish();
    }

    /// <summary>把地图朝向变为俯视像素画面上的朝向。</summary>
    /// <param name="direction">实际施放方向。</param>
    private static Vector2 ScreenDirection(Vector2 direction) => new Vector2(direction.x, -.74f * direction.y).normalized;

    /// <summary>在羽尖实际投影后方铺一小段冷暗底色。</summary>
    /// <param name="along">画布上向前的单位方向。</param>
    /// <param name="span">当前形体的像素长度。</param>
    /// <param name="height">原版地图上的真实离地高度。</param>
    /// <param name="opacity">本拍可见度。</param>
    private void Shade(Vector2 along, float span, float height, float opacity)
    {
        Vector2 side = new(-along.y, along.x);
        float high = InverseLerp(0f, 3f, height);
        float alpha = opacity * Lerp(.53f, .30f, high);
        ground.Poly(Shadow, alpha, Center, Center - along * span * .22f + side * 1.7f,
            Center - along * span * .57f + side * 1.6f, Center - along * span * .73f,
            Center - along * span * .57f - side * 1.8f, Center - along * span * .21f - side * 1.55f);
    }

    /// <summary>地影对准同一个地图点，实翎加上原版的屏幕高度偏移。</summary>
    /// <param name="tip">三维世界点。</param>
    private void Place(Vector3 tip)
    {
        ground.Place(tip, false);
        air.Place((Vector2)tip + Vector2.up * tip.z, false);
        ground.Clear();
        air.Clear();
    }

    /// <summary>将两层像素一起交给原版镜头。</summary>
    private void Publish()
    {
        ground.Publish();
        air.Publish();
    }

    /// <summary>施放结束时回收两张画布。</summary>
    public void Dispose()
    {
        air.Dispose();
        ground.Dispose();
    }
}
