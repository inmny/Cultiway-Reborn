using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>水脉的青色潮翼贴着浅滩展开，中线翻起厚脊，两翼逐段压回水面。</summary>
internal sealed class ChannelRippleGrandDrawing(Transform root, ChannelRipplePath path, SpellAppearance appearance)
    : IDisposable
{
    internal const float Fade = .72f;
    private const int Density = 12, Size = 256, Strips = 36;
    private const string Wake = "#174B61", Water = "#2A7E8D", Back = "#399FA3", Face = "#6AD2C5",
        Hollow = "#245D76", Foam = "#A3E8D3", Crest = "#E1FFF0";
    private readonly PixelWorldCanvas ground = new(root, "水脉巨相 · 潮翼", RenderSortingLayerNames.EffectsBack_3,
        0, Size, Size, Density);
    private readonly PixelWorldCanvas ridge = new(root, "水脉巨相 · 卷脊", RenderSortingLayerNames.Objects_4,
        -73, Size, Size, Density);

    /// <summary>画面随真实浪头走，触足、触岸或走到最远点后把高脊折回水面。</summary>
    internal void Draw(float distance, float elapsed, float after, Vector2 stop, bool contact, float height = 0f)
    {
        Vector2 head = path.At(distance);
        Vector2 centre = new Vector2(Round(head.x * Density), Round(head.y * Density)) / Density;
        ground.Place(centre + Vector2.up * height, false);
        ridge.Place(centre + Vector2.up * height, false);
        ground.Clear();
        ridge.Clear();

        float growth = appearance.At(elapsed, appearance.Seconds);
        float build = SmoothStep(0f, 1f, InverseLerp(0f, 1.1f, distance));
        float age = Max(0f, after);
        float opacity = build * (1f - SmoothStep(0f, 1f, age / Fade));
        float wing = Min(5.8f, .69f * growth) * build;
        float depth = Min(3.5f, .5f + growth * .38f);
        float rise = Min(5.4f, growth * .62f) * build;
        float edge = wing / Strips;
        float nearSide = path.Side.y < 0f ? -1f : 1f;

        for (int index = 0; index < Strips; index++)
        {
            float lane = (1f - (index + .5f) * 2f / Strips) * nearSide;
            float side = lane * wing;
            float bed = 1f - lane * lane;
            float fold = SmoothStep(0f, 1f, age / Lerp(.23f, .42f, Abs(lane)));
            float ripple = .5f + .5f * Sin(lane * 17f - elapsed * 22f);
            float crown = rise * Lerp(.11f, 1f, bed) * Lerp(.77f, 1f, ripple) * (1f - fold);
            float lip = Max(0f, distance - .12f - (1f - bed) * depth * .63f - fold * .47f);
            if (lip <= 0f || !Wet(lip, side - edge) || !Wet(lip, side + edge)) continue;

            float heel = lip;
            float limit = Max(0f, lip - depth * Lerp(.24f, 1f, bed));
            while (heel - .2f >= limit && Wet(heel - .2f, side - edge) && Wet(heel - .2f, side + edge))
                heel -= .2f;
            Vector2 left = Pixel(lip, side - edge), right = Pixel(lip, side + edge);
            Vector2 backLeft = Pixel(heel, side - edge), backRight = Pixel(heel, side + edge);
            ground.Poly(Wake, opacity * .84f, left, right, backRight, backLeft);
            ground.Bar(left, right, 2f, Foam, opacity);
            if (index % 3 != 1)
            {
                Vector2 threadLeft = Vector2.Lerp(backLeft, left, .29f + ripple * .22f);
                Vector2 threadRight = Vector2.Lerp(backRight, right, .46f + ripple * .22f);
                ground.Bar(threadLeft, threadRight, 1.4f, Water, opacity);
            }
            if (crown < .1f) continue;

            float arch = Lerp(heel, lip, .73f);
            Vector2 topLeft = Pixel(arch, side - edge, crown), topRight = Pixel(arch, side + edge, crown);
            Vector2 lipLeft = Pixel(lip, side - edge, crown * .76f), lipRight = Pixel(lip, side + edge, crown * .76f);
            Vector2 foldLeft = Vector2.Lerp(left, topLeft, .48f), foldRight = Vector2.Lerp(right, topRight, .48f);
            ridge.Poly(Back, opacity, backLeft, backRight, topRight, topLeft);
            ridge.Poly(Hollow, opacity, left, right, lipRight, lipLeft);
            ridge.Poly(Face, opacity, left, right, foldRight, foldLeft);
            ridge.Poly(Foam, opacity, topLeft, topRight, lipRight, lipLeft);
            ridge.Bar(topLeft, lipRight, Lerp(1.6f, 3.4f, bed), Crest, opacity);
            if (index % 4 == 1)
                ridge.Bar(Vector2.Lerp(backLeft, topLeft, .52f), Vector2.Lerp(backRight, topRight, .74f),
                    1.3f, Face, opacity);
        }

        if (contact && after >= 0f && age < .42f)
        {
            float burst = Sin(PI * age / .42f);
            Vector2 offset = stop - path.Origin;
            float side = Vector2.Dot(offset, path.Side);
            float along = Vector2.Dot(offset, path.Direction);
            if (!Wet(along, side)) along = Max(0f, distance - .16f);
            if (Wet(along, side))
                ridge.Bar(Pixel(along, side, .18f), Pixel(along, side, rise * .31f * burst + .18f),
                    2.5f + 2f * burst, Crest, opacity);
        }
        ground.Publish();
        ridge.Publish();

        bool Wet(float along, float side) => path.IsConnected(path.At(along) + path.Side * side, along);

        Vector2 Pixel(float along, float side, float height = 0f)
        {
            Vector2 point = path.At(along) + path.Side * side - centre;
            return new Vector2(Size * .5f + point.x * Density, Size * .5f - (point.y + height) * Density);
        }
    }

    internal void SetPath(ChannelRipplePath next) => path = next;

    public void Dispose()
    {
        ground.Dispose();
        ridge.Dispose();
    }
}
