using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells.Lightning;

internal sealed partial class LightningDrawing
{
    /// <summary>接地一拍的原版地表样本，后续余光读取同一批格子。</summary>
    private SurfaceKind[] surface;
    private readonly List<Vector2> surfaceData = new();
    /// <summary>地表样本在原版地图上的覆盖范围。</summary>
    private int surfaceX, surfaceY, surfaceWidth;
    /// <summary>实际落点与接地半径的平方，均用画布像素计量。</summary>
    private Vector2 surfaceCentre;
    private float surfaceRadiusSquared;

    /// <summary>只有真正接地时才采样，分清水面、坚硬地表和植被、泥土。</summary>
    /// <param name="map">本次施放所属世界。</param>
    /// <param name="radius">实际放电半径。</param>
    /// <param name="scope">可选的实际生效地块限制。</param>
    internal void CaptureSurface(MapBox map, float radius, ConstructionWorldScope scope)
    {
        surfaceCentre = Pixel(centre);
        surfaceRadiusSquared = radius * Density * radius * Density;
        surfaceX = FloorToInt(centre.x - radius);
        surfaceY = FloorToInt(centre.y - radius);
        surfaceWidth = FloorToInt(centre.x + radius) - surfaceX + 1;
        int surfaceRows = FloorToInt(centre.y + radius) - surfaceY + 1;
        surface = new SurfaceKind[surfaceWidth * surfaceRows];
        for (int y = 0; y < surfaceRows; y++)
        for (int x = 0; x < surfaceWidth; x++)
        {
            WorldTile tile = map.GetTileSimple(surfaceX + x, surfaceY + y);
            if (tile == null || scope?.Allows("lightning.strike", tile) == false) continue;
            surface[y * surfaceWidth + x] = tile.Type.liquid && !tile.Type.lava ||
                Skills.WorldMaterialService.HasGroundSpellWater(new Vector2Int(surfaceX + x, surfaceY + y)) ? SurfaceKind.Water
                : tile.Type.block || tile.top_type == TopTileLibrary.road ? SurfaceKind.Hard : SurfaceKind.Earth;
        }
        surfaceData.Clear();
        surfaceData.Add(centre);
        surfaceData.Add(surfaceCentre);
        surfaceData.Add(new Vector2(surfaceRadiusSquared, Density));
        surfaceData.Add(new Vector2(surfaceX, surfaceY));
        surfaceData.Add(new Vector2(surfaceWidth, surfaceRows));
        for (int index = 0; index < surface.Length; index += 2)
            surfaceData.Add(new Vector2((int)surface[index], index + 1 < surface.Length ? (int)surface[index + 1] : 0));
    }

    /// <summary>找到画布像素下方实际被波及的地表材质。</summary>
    /// <param name="column">横向像素位置。</param>
    /// <param name="row">纵向像素位置，从顶部起算。</param>
    private SurfaceKind MaterialAt(float column, float row)
    {
        float dx = column - surfaceCentre.x, dy = row - surfaceCentre.y;
        if (dx * dx + dy * dy >= surfaceRadiusSquared) return SurfaceKind.Hidden;
        int tileX = FloorToInt(centre.x + dx / Density) - surfaceX;
        int tileY = FloorToInt(centre.y - dy / Density) - surfaceY;
        int tileIndex = tileY * surfaceWidth + tileX;
        return (uint)tileX < (uint)surfaceWidth && (uint)tileIndex < (uint)surface.Length
            ? surface[tileIndex] : SurfaceKind.Hidden;
    }

    /// <summary>从脚下压亮一小片地面，短促照到外围，再按地表散开。</summary>
    /// <param name="at">实际接地点在画布上的位置。</param>
    /// <param name="span">实际作用半径，单位为画布像素。</param>
    /// <param name="age">接地后的世界秒数。</param>
    /// <param name="strength">剩余雷力决定的亮度。</param>
    /// <param name="seed">同一个落点的固定种子。</param>
    private void GroundContact(Vector2 at, float span, float age, float strength, int seed)
    {
        float flash = strength * (1f - Smooth(.047f, .123f, age));
        float scatter = strength * (1f - Smooth(.076f, .26f, age));
        float inv = 1f / span;
        if (scatter > .015f)
            ground.SpellInk(PixelSpellInk.LightningGround, new Rect(at - Vector2.one * span, Vector2.one * (span * 2f)),
                new Vector4(at.x, at.y, inv, seed), new Vector4(flash, scatter, age), data: surfaceData);

        SurfaceKind origin = MaterialAt(at.x, at.y);
        if (origin == SurfaceKind.Hidden) return;
        float hot = 1f - Smooth(.049f, .096f, age);
        float splash = Min(9f, span * .36f);
        float half = Lerp(.66f, 2.4f, flash);
        DrawArc(air, at - new Vector2(0f, 3f), at, half * .60f, half, flash, hot);
        DrawArc(ground, at, at + new Vector2(-splash * .74f, -1.1f), half, .45f, flash, hot, material: origin);
        DrawArc(ground, at, at + new Vector2(splash, 1.4f), half, .52f, flash, hot, material: origin);
        if (origin != SurfaceKind.Water) SurfaceDischarge(at, span, age, strength, seed, origin);
    }

    /// <summary>路面让短弧走得更远，软地的电屑较低、较早散落。</summary>
    /// <param name="at">实际接地点在画布上的位置。</param>
    /// <param name="span">实际作用半径，单位为画布像素。</param>
    /// <param name="age">接地后的世界秒数。</param>
    /// <param name="strength">剩余雷力决定的亮度。</param>
    /// <param name="seed">同一个落点的固定种子。</param>
    /// <param name="material">接地点的真实地表材质。</param>
    private void SurfaceDischarge(Vector2 at, float span, float age, float strength, int seed, SurfaceKind material)
    {
        bool hard = material == SurfaceKind.Hard;
        float current = strength * (1f - Smooth(.067f, .189f, age));
        float opening = Lerp(.54f, 1f, Smooth(0f, .103f, age));
        int count = hard ? 8 : 6;
        for (int index = 0; index < count; index++)
        {
            float angle = index * 2.399963f + Noise(seed, index + 111) * .81f;
            Vector2 direction = new(Cos(angle), Sin(angle) * .57f);
            Vector2 side = new(-direction.y, direction.x);
            float travel = span * Lerp(.32f, hard ? .92f : .66f, Noise(seed, index + 127));
            if (index % 2 == 0 && current > .025f)
            {
                float reach = travel * opening * .88f;
                Vector2 root = at + direction * reach * Lerp(.05f, .54f, Smooth(.055f, .164f, age));
                Vector2 elbow = at + direction * reach * .64f + side * (Noise(seed, index + 204) - .5f) * reach * .60f;
                Vector2 tip = at + direction * reach;
                DrawArc(ground, root, elbow, Lerp(.60f, 1.28f, current), .73f, current * .97f,
                    current * .63f, material: material);
                DrawArc(ground, elbow, tip, .73f, .42f, current * .81f, material: material);
            }

            float delay = Lerp(.022f, .075f, Noise(seed, index + 241));
            float duration = Lerp(.14f, hard ? .31f : .26f, Noise(seed, index + 257));
            if (age < delay || age >= delay + duration) continue;
            float life = (age - delay) / duration;
            Vector2 foot = at + direction * travel * Lerp(.25f, 1f, 1f - (1f - life) * (1f - life));
            if (MaterialAt(foot.x, foot.y) != material) continue;
            float loft = life * (1f - life) * Lerp(6f, hard ? 26f : 17f, Noise(seed, index + 319));
            Vector2 spark = foot - Vector2.up * loft;
            float light = strength * Lerp(.71f, .98f, Noise(seed, index + 327)) * (1f - Smooth(.54f, 1f, life));
            float tail = Lerp(5.2f, 1.3f, life);
            DrawArc(air, spark, spark - direction * tail + Vector2.up * loft * .38f,
                Lerp(.87f, .52f, life), .36f, light, 1f - Smooth(.17f, .51f, life));
        }
    }

    /// <summary>保留实际范围预告，亮边随像素肌理逐段显露。</summary>
    private void WarningSurface(Vector2 at, float span, float light, int seed)
    {
        float inverse = 1f / span;
        ground.SpellInk(PixelSpellInk.LightningWarning,
                new Rect(at - Vector2.one * span, Vector2.one * (span * 2f)),
                new Vector4(at.x, at.y, inverse, seed), new Vector4(light, 0f));
    }

    /// <summary>沿实际导通水格画连贯的条纹，水边和干隙使用同一裁切条件。</summary>
    private void WaterLight(LightningWater water, float time, float strength, bool active)
    {
        if (water == null) return;
        var locations = active ? water.Visible : water.Preview;
        foreach (var part in locations)
        {
            float age = active ? time - LightningWater.Delay - part.Step * LightningWater.Interval : time;
            float opacity = active ? .86f * (1f - Smooth(.023f, .20f, age)) : .105f;
            if (opacity <= .01f) continue;

            Vector2 middle = Pixel(new Vector2(part.Cell.x + .5f, part.Cell.y + .5f));
            ground.WaterCurrent(new Vector4(middle.x, middle.y, (part.Cell.x + .5f) * Density,
                    (part.Cell.y + .5f) * Density), new Vector4(time, strength * opacity, Density));
        }
    }

    /// <summary>用于挑选受光方式的原版材质类别。</summary>
    private enum SurfaceKind : byte { Hidden, Earth, Hard, Water }
}
