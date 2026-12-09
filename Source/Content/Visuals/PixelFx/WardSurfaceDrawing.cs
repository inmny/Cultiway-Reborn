using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat;
using Cultiway.Core.Visuals;
using Cultiway.Core.Visuals.WorldEffects;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>共用钟壁的像素材质、短时受压和断片。每一帧只读取原罩面及已确认的结果。</summary>
internal sealed class WardSurfaceDrawing : System.IDisposable
{
    private const int Density = 24;
    private const int Size = 240;
    private const string Umber = "#513324", Bronze = "#a76a32", Honey = "#ffc15d", Glint = "#fff2c9";
    private static readonly Color shadow = new(.43f, .245f, .092f);
    private static readonly Color gold = new(1f, .67f, .28f);
    private static readonly Color bright = new(1f, .91f, .61f);
    private readonly float[] bumps = new float[WardSurfacePanels.Count];
    private PixelWorldCanvas air, ground;
    private Vector2 canvasCentre;

    /// <summary>先更新实际模型面片，再用像素画布加上沿罩面运行的可读反馈。</summary>
    internal void Draw(List<SpatialVisualMeshInstance> meshes, in SpatialVisualMeshInstance shell, Actor actor, Vector3 centre,
        float age, float capacity, float closing, List<ShieldImpactReceipt> hits, ShieldImpactReceipt? broken,
        double now, float breakLife)
    {
        WardSurfacePanels surface = WardSurfacePanels.For(shell.Model);
        EnsureCanvases();
        canvasCentre = centre;
        ground.Place(canvasCentre, false);
        air.Place(canvasCentre, false);
        ground.Clear();
        air.Clear();
        if (broken is { } result)
        {
            float rupture = Max(0f, (float)(now - result.Time));
            DrawFragments(meshes, shell, surface, centre, result, rupture, breakLife);
            DrawRupture(shell, surface, centre, result, rupture);
        }
        else
        {
            DrawShell(meshes, shell, surface, centre, actor, age, capacity, closing, hits, now);
            DrawOpening(shell, surface, centre, age, closing);
        }
        foreach (var hit in hits)
        {
            float contactAge = Max(0f, (float)(now - hit.Time));
            if (hit.Point is { } point)
                DrawContact(shell, surface, point, hit.Normal, contactAge, hit.Absorbed / Max(.001f, hit.Before), hit.Broken);
            else DrawAbsorption(hit.Centre, contactAge, hit.Broken);
        }
        ground.Publish();
        air.Publish();
    }

    private void EnsureCanvases()
    {
        if (air != null) return;
        Transform root = PixelWorldCast.WorldEffectRoot(World.world);
        ground = new PixelWorldCanvas(root, "金钟口沿", RenderSortingLayerNames.Objects_4, -88, Size, Size, Density);
        air = new PixelWorldCanvas(root, "金钟沿光与碎片", RenderSortingLayerNames.EffectsTop_5, SpatialNativeMeshView.SortingOrder + 8, Size, Size, Density,
            joinNativeScene: true);
    }

    private void DrawShell(List<SpatialVisualMeshInstance> meshes, in SpatialVisualMeshInstance pose, WardSurfacePanels surface,
        Vector3 centre, Actor actor, float age, float capacity, float closing, List<ShieldImpactReceipt> hits, double now)
    {
        System.Array.Clear(bumps, 0, bumps.Length);
        foreach (var hit in hits)
        {
            if (hit.Point is not { } point) continue;
            int part = surface.PartAt(Local(pose, point));
            float t = Clamp01((float)(now - hit.Time) / .19f);
            float impulse = Sin(t * 2f * PI) * (1f - t) * Lerp(.16f, .24f, Clamp01(hit.Absorbed / Max(.001f, hit.Before)));
            bumps[part] += impulse;
            bumps[(part + 1) % WardSurfacePanels.Count] += impulse * .25f;
            bumps[(part + WardSurfacePanels.Count - 1) % WardSurfacePanels.Count] += impulse * .25f;
        }
        float open = SmoothStep(0f, 1f, age / .16f);
        float gleam = Sin(open * PI);
        for (int part = 0; part < WardSurfacePanels.Count; part++)
        {
            if (surface.Parts[part] is not { } model) continue;
            Vector3 outward = Radial(pose, model.Bounds.center);
            float facing = .5f - outward.y * .5f;
            float impact = Clamp01(Abs(bumps[part]) * 7.8f);
            Color tint = Color.Lerp(shadow, gold, .42f + facing * .36f + gleam * .12f);
            tint = Color.Lerp(tint, bright, impact * .65f);
            tint.a = (.16f + facing * .19f + gleam * .12f + impact * .36f) * (1f - closing) * Lerp(.68f, 1f, capacity);
            meshes.Add(new SpatialVisualMeshInstance(model, pose.Position - outward * bumps[part], pose.Rotation,
                pose.Scale, tint, true, true, centre, actor, additive: false, surface: SpatialSurface.None)
                .WithPixelBody(new SpatialPixelBody(new Color(1f, .76f, .38f, .31f))));
        }
    }

    private void DrawOpening(in SpatialVisualMeshInstance pose, WardSurfacePanels surface, Vector3 centre, float age, float closing)
    {
        float open = SmoothStep(0f, 1f, age / .20f);
        float settle = 1f - Clamp01(Abs(age - .19f) / .095f);
        float active = 1f - closing;
        const int slices = WardSurfacePanels.Count * 2;
        for (int index = 0; index < slices; index++)
        {
            float turn = index / (float)slices, next = (index + 1f) / slices;
            Vector3 bottom = pose.TransformPoint(surface.At(.021f, turn));
            Vector3 bottomNext = pose.TransformPoint(surface.At(.021f, next));
            float face = Clamp01(.55f + (centre.y - (bottom.y + bottomNext.y) * .5f) * .56f);
            Vector2 at = Pixel(bottom), end = Pixel(bottomNext);
            ground.Bar(Pixel(new Vector3(bottom.x, bottom.y, centre.z)),
                Pixel(new Vector3(bottomNext.x, bottomNext.y, centre.z)), 3.7f, Umber, .57f * active);
            air.Bar(at, end, 2.65f, Umber, .85f * active);
            air.Bar(at, end, 1.15f + face + settle * .71f, Honey, active * (.36f + face * .51f));
            if (settle > .02f && face > .45f)
                air.Bar(at, end, 1.12f, Glint, settle * face);
            if (index % 3 == 1 && face > .57f)
            {
                Vector2 mid = Pixel(pose.TransformPoint(surface.At(.36f, turn)));
                Vector2 shoulder = Pixel(pose.TransformPoint(surface.At(.76f, turn + .006f)));
                air.Bar(mid, shoulder, 1.15f, Honey, .28f * active);
            }
            if (index % 4 == 0 && face > .55f)
                air.Bar(at, Vector2.Lerp(at, end, .60f), 1.35f, Glint, .61f * active);

            if (closing > 0f || open >= 1f) continue;
            float branch = .05f * Sin(turn * 4f * PI + .5f);
            float level = Lerp(.98f, .04f, open) + branch * Sin(open * PI);
            Vector2 front = Pixel(pose.TransformPoint(surface.At(level, turn)));
            Vector2 frontNext = Pixel(pose.TransformPoint(surface.At(level, next)));
            Vector2 high = Pixel(pose.TransformPoint(surface.At(level + .23f * face, turn)));
            Vector2 highNext = Pixel(pose.TransformPoint(surface.At(level + .17f * face, next)));
            float fill = (.55f + face * .39f) * SmoothStep(.39f, 1f, open + .23f);
            air.Poly(Bronze, fill * .71f, high, highNext, frontNext, front);
            air.Bar(front, frontNext, 1.7f + 1.2f * face, Honey, fill);
            if (face > .45f) air.Bar(front, Vector2.Lerp(front, frontNext, .56f), 1.4f, Glint, fill);
        }
    }

    /// <summary>挡点本身只来自吸收回执。两条短回光沿真实钟壁分开。</summary>
    private void DrawContact(in SpatialVisualMeshInstance pose, WardSurfacePanels surface, Vector3 point, Vector3 normal,
        float age, float strength, bool broken)
    {
        float snap = Pow(1f - Clamp01(age / (broken ? .115f : .15f)), .64f);
        Vector3 side = Vector3.Cross(Vector3.forward, normal).normalized;
        if (side.sqrMagnitude < .001f) side = Vector3.right;
        Vector3 up = Vector3.Cross(normal, side);
        if (up.z < 0f) up = -up;
        if (up.sqrMagnitude < .001f) up = Vector3.forward;
        Vector2 at = Pixel(point);
        if (snap > 0f)
        {
            float width = Lerp(.38f, broken ? .69f : .65f, Clamp01(.49f + strength));
            Vector2 left = Pixel(point - side * width), right = Pixel(point + side * width);
            Vector2 crest = Pixel(point + up * (width * .78f)), heel = Pixel(point - up * (width * .49f));
            air.Poly(Bronze, snap * .85f, left, crest, right, heel);
            air.Poly(Honey, snap, Vector2.Lerp(left, at, .16f), crest, Vector2.Lerp(right, at, .14f), heel);
            air.Poly(Glint, snap, Vector2.Lerp(left, at, .37f), Vector2.Lerp(crest, at, .27f),
                Vector2.Lerp(right, at, .48f), Vector2.Lerp(heel, at, .3f));
            air.Disc(at, 2.2f, 2.2f, "#fff8dd", snap);
        }
        if (broken) return;
        float sparks = 1f - Clamp01(age / .24f);
        for (int index = -2; index <= 2; index++)
        {
            if (sparks <= 0f) break;
            float pace = 4.8f - Abs(index) * .57f;
            Vector3 velocity = normal * pace + up * (index * 1.95f) + side * (index % 2 * 1.4f);
            Vector2 first = Pixel(point + velocity * (age * .55f + .007f));
            Vector2 last = Pixel(point + velocity * (age + .025f));
            if ((last - first).sqrMagnitude < 1f) continue;
            air.Bar(first, last, 1.6f, Bronze, sparks * .88f);
            air.Bar(Vector2.Lerp(first, last, .32f), last, .82f, Glint, sparks);
        }
        float ripple = Clamp01(age / .26f);
        if (ripple >= 1f) return;
        Vector3 local = Local(pose, point);
        var bounds = pose.Model.Bounds;
        Vector3 delta = local - bounds.center;
        float turn = Atan2(delta.z, delta.x) / (2f * PI);
        float level = InverseLerp(bounds.min.y, bounds.max.y, local.y);
        for (int sideSign = -1; sideSign <= 1; sideSign += 2)
        {
            float from = turn + sideSign * Lerp(.022f, .23f, ripple);
            float to = from + sideSign * Lerp(.060f, .026f, ripple);
            Vector2 a = Pixel(pose.TransformPoint(surface.At(level - .03f, from)));
            Vector2 b = Pixel(pose.TransformPoint(surface.At(level + .08f, (from + to) * .5f)));
            Vector2 c = Pixel(pose.TransformPoint(surface.At(level + .02f, to)));
            float fade = (1f - ripple) * .94f;
            air.Poly(Honey, fade, a, b, c);
            air.Bar(b, c, 1.7f, Glint, fade);
        }
    }

    private void DrawFragments(List<SpatialVisualMeshInstance> meshes, in SpatialVisualMeshInstance pose, WardSurfacePanels surface,
        Vector3 centre, in ShieldImpactReceipt hit, float age, float lifetime)
    {
        int origin = hit.Point is { } point ? surface.PartAt(Local(pose, point)) : -1;
        for (int part = 0; part < WardSurfacePanels.Count; part++)
        {
            if (surface.Parts[part] is not { } model) continue;
            int distance = origin >= 0 ? WardSurfacePanels.Distance(part, origin) : part % 3;
            float after = age - distance * .016f;
            float remaining = 1f - Clamp01(after / (lifetime - distance * .016f));
            Vector3 side = Radial(pose, model.Bounds.center);
            if (origin >= 0 && distance == 0) after += .045f;
            float seconds = Max(0f, after);
            Vector3 pivot = pose.TransformPoint(model.Bounds.center);
            Vector3 speed = side * (2.05f + PixelMotion.Noise(907, part) * 2.5f) + Vector3.forward * (.73f + (part % 3) * .72f);
            Vector3 moved = pivot + speed * seconds - Vector3.forward * (12.5f * seconds * seconds);
            Vector3 axis = Vector3.Cross(side, Vector3.forward) + Vector3.forward * (part % 2 == 0 ? .45f : -.48f);
            Quaternion spin = Quaternion.AngleAxis(seconds * (230f + 50f * (part % 4)), axis);
            Color tint = Color.Lerp(gold, bright, 1f - Clamp01(seconds / .17f));
            tint.a = Lerp(.32f, .76f, Clamp01(seconds / .055f)) * remaining;
            meshes.Add(new SpatialVisualMeshInstance(model, moved + spin * (pose.Position - pivot), spin * pose.Rotation,
                pose.Scale, tint, true, true, centre, additive: false, surface: SpatialSurface.None)
                .WithPixelBody(new SpatialPixelBody(new Color(1f, .78f, .36f, remaining * .74f))));
        }
    }

    private void DrawRupture(in SpatialVisualMeshInstance pose, WardSurfacePanels surface, Vector3 centre,
        in ShieldImpactReceipt hit, float age)
    {
        float fade = 1f - Clamp01(age / .28f);
        if (fade <= 0f || hit.Point is not { } point) return;
        Vector3 local = Local(pose, point);
        Vector3 delta = local - pose.Model.Bounds.center;
        float turn = Atan2(delta.z, delta.x) / (2f * PI);
        float baseLevel = InverseLerp(pose.Model.Bounds.min.y, pose.Model.Bounds.max.y, local.y);
        for (int branch = -1; branch <= 1; branch += 2)
        {
            Vector2 last = Pixel(point);
            for (int index = 1; index <= 4; index++)
            {
                float phase = index * .25f;
                float seam = turn + branch * phase * (.105f + .095f * age) + (index % 2 == 0 ? -.017f : .013f);
                float level = Lerp(baseLevel, branch < 0 ? .98f : .025f, phase);
                Vector3 wall = pose.TransformPoint(surface.At(level, seam));
                Vector2 end = Pixel(wall);
                air.Bar(last, end, 3.8f - index * .48f, Umber, fade * .94f);
                air.Bar(last, end, 1.45f, index < 3 ? Glint : Honey, fade * (1f - phase * .42f));
                Vector3 speed = (wall - centre).normalized * (1.6f + phase * 1.45f) + Vector3.forward * 1.1f;
                Vector2 chip = Pixel(wall + speed * age - Vector3.forward * (9f * age * age));
                Vector2 axis = (end - last).normalized * (3f + 4f * phase);
                air.Poly(Honey, fade, chip - axis, chip + Vector2.Perpendicular(axis) * .38f, chip + axis * .74f);
                air.Bar(chip - axis, chip + axis * .22f, 1.25f, Glint, fade);
                last = end;
            }
        }
    }

    private void DrawAbsorption(Vector3 centre, float age, bool broke)
    {
        float fade = 1f - Clamp01(age / .22f);
        if (fade <= 0f) return;
        for (int index = 0; index < 5; index++)
        {
            float angle = index * 2f * PI / 5f;
            Vector3 outward = new(Cos(angle), Sin(angle), 0f);
            Vector3 point = centre + outward * (.18f + age * (broke ? 3.6f : 1.6f)) + Vector3.forward * (.34f + age * 1.3f);
            Vector2 at = Pixel(point);
            air.Bar(at + Vector2.up * 2f, at + Vector2.down * 5f, 2.3f, Honey, fade);
        }
    }

    private Vector2 Pixel(Vector3 point) => new(Size * .5f + (point.x - canvasCentre.x) * Density,
        Size * .5f - (point.y - canvasCentre.y + point.z) * Density);

    private static Vector3 Local(in SpatialVisualMeshInstance pose, Vector3 point) =>
        Quaternion.Inverse(pose.Rotation) * ((point - pose.Position) / pose.Scale.x);

    private static Vector3 Radial(in SpatialVisualMeshInstance pose, Vector3 local)
    {
        Vector3 outward = pose.Rotation * (local - pose.Model.Bounds.center);
        outward.z = 0f;
        return outward.normalized;
    }

    internal void Hide() { air?.Hide(); ground?.Hide(); }
    public void Dispose() { air?.Dispose(); ground?.Dispose(); }
}
