using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.TileScatterCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>巨瓦从实际离手点长成成排的陶脊，沿瓦心的弧线翻面，在真实挡面或落点解体。</summary>
internal sealed partial class TileScatterDrawing
{
    private const int GrandSize = 288, GrandDensity = 12;
    private PixelWorldCanvas grandGround, grandRoof;

    private void CreateGrandDrawing(Transform root)
    {
        grandGround = new PixelWorldCanvas(root, "瓦雨 · 巨瓦投影", RenderSortingLayerNames.Objects_4, -106,
            GrandSize, GrandSize, GrandDensity);
        grandRoof = new PixelWorldCanvas(root, "瓦雨 · 叠脊巨瓦", RenderSortingLayerNames.EffectsTop_5, 2,
            GrandSize, GrandSize, GrandDensity);
        grandGround.Place(canvasCentre, false);
        grandRoof.Place(canvasCentre, false);
    }

    private void DrawGrand(Flight[] flights)
    {
        grandGround.Clear();
        grandRoof.Clear();
        foreach (Flight flight in flights)
        {
            if (!flight.Released) continue;
            float until = flight.Hit.Kind == Surface.None ? time : flight.Hit.At;
            float age = Mathf.Max(0f, until - flight.ReleaseAt);
            float travel = Mathf.Clamp01(age / flight.Duration);
            float grown = Mathf.Clamp01((appearance.At(age, appearance.Seconds) - 1f) / 8f);
            if (flight.Hit.Kind == Surface.None)
                DrawRoof(flight, grown, travel);
            else if (flight.Hit.Kind is Surface.Ground or Surface.Wall)
                DrawRoofBreak(flight, grown);
        }
        grandGround.Publish();
        grandRoof.Publish();
    }

    private void DrawRoof(Flight flight, float grown, float travel)
    {
        Vector3 air = flight.At(time);
        Vector2 at = air;
        Vector2 along = flight.Direction;
        Vector2 across = new(-along.y, along.x);
        float footprint = Mathf.Lerp(.18f, 3.65f, grown);
        float height = Mathf.Max(0f, air.z - GroundAt(at));
        if (Config.shadows_active)
            grandGround.Disc(GrandPixel(at), footprint * GrandDensity, footprint * GrandDensity * .62f,
                Rim, .5f / (1f + height));

        float tumble = Mathf.Sin(travel * Mathf.PI * 1.6f);
        for (int row = 3; row >= -3; row--)
        {
            float reveal = Mathf.InverseLerp(Mathf.Abs(row) * .13f, .84f, grown);
            if (reveal <= 0f) continue;
            Vector2 centre = at + across * (row * footprint * .38f);
            float lip = footprint * reveal * .29f;
            float length = footprint * (.98f - Mathf.Abs(row) * .09f) * reveal;
            float rise = footprint * (.80f + .28f * tumble) * reveal;
            Vector2 Point(float u, float v, float z) =>
                GrandPixel(centre + along * u + across * v + Vector2.up * (height + z));

            Vector2 heel = Point(-length, 0f, rise * .42f);
            Vector2 edge = Point(length, lip, -rise * tumble * .4f);
            Vector2 peak = Point(length * .14f, 0f, rise);
            Vector2 near = Point(-length * .82f, lip, 0f);
            Vector2 far = Point(length, -lip, rise * .12f);
            Vector2 thickness = Vector2.down * Mathf.Lerp(2f, 7f, grown);
            grandRoof.Poly(Rim, 1f, heel, peak, far, edge, edge + thickness, near);
            grandRoof.Poly(Under, 1f, near, edge, edge + thickness, near + thickness);
            grandRoof.Poly(Face, 1f, heel, peak, edge, near);
            grandRoof.Poly(Ridge, 1f, heel, peak, far, Point(length * .6f, -lip * .51f, rise * .34f));
            grandRoof.Bar(far, edge, 1f, Cut);
            grandRoof.Bar(heel, peak, 1f, Cut);
        }
    }

    private void DrawRoofBreak(Flight flight, float grown)
    {
        Impact hit = flight.Hit;
        float part = Mathf.Clamp01((time - hit.At) / DebrisTime);
        if (part >= 1f) return;
        bool landed = hit.Kind == Surface.Ground;
        Vector2 outward = landed ? flight.Direction : new Vector2(hit.Normal.x, hit.Normal.y).normalized;
        if (outward.sqrMagnitude < .01f) outward = -flight.Direction;
        Vector2 across = new(-outward.y, outward.x);
        for (int chip = 0; chip < 9; chip++)
        {
            float angle = chip * Mathf.PI * 2f / 9f;
            Vector2 ray = outward * (landed ? Mathf.Cos(angle) : .72f) + across * Mathf.Sin(angle);
            Vector2 foot = (Vector2)hit.Point + ray * (radius * .88f * PixelMotion.EaseOut(part));
            if (landed && !OnSplash(hit.Point, foot)) continue;
            float lift = (landed ? 0f : Mathf.Max(0f, hit.Point.z - GroundAt(foot)) * (1f - part)) +
                Mathf.Sin(part * Mathf.PI) * (.22f + 2.35f * grown);
            Vector2 point = GrandPixel(foot + Vector2.up * lift);
            float size = (1f + grown * (chip < 5 ? 10f : 5f)) * (1f - .65f * part);
            Vector2 slant = new(Mathf.Cos(angle + part * 2f), Mathf.Sin(angle + part * 2f));
            Vector2 corner = new(-slant.y, slant.x);
            grandRoof.Poly(Rim, 1f - part, point - slant * size, point + corner * size,
                point + slant * (size * 1.3f), point - corner * (size * .7f));
            grandRoof.Bar(point + corner * (size * .64f), point + slant * size, 1f, Cut, 1f - part);
        }
    }

    private Vector2 GrandPixel(Vector2 point) =>
        new(GrandSize * .5f + (point.x - canvasCentre.x) * GrandDensity,
            GrandSize * .5f - (point.y - canvasCentre.y) * GrandDensity);
}
