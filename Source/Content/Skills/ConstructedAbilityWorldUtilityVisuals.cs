using System.Collections.Generic;
using System.Linq;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Visuals.Forms;
using UnityEngine;

namespace Cultiway.Content.Skills;

public sealed partial class ConstructedAbilityService
{
    /// <summary>净土在已经确认的地块上留下短暂画面。</summary>
    private static readonly List<WorldUtilityVisual> worldUtilityVisuals = new(128);

    /// <summary>只有净土实际清理的格子才留下薄面。</summary>
    private static bool AddWorldUtilityVisual(RunningCast running, int node, WorldTile tile, SkillEffectOutcomeFlags flags, double now)
    {
        if (node < 0 || (flags & LandPollution) == 0 ||
            running.Cast.Plan.Nodes[node].Resource?.Description.Id != "world_domain") return false;

        for (int i = worldUtilityVisuals.Count - 1; i >= 0; i--)
            if (worldUtilityVisuals[i].Tile == tile)
            {
                worldUtilityVisuals.RemoveAt(i);
                break;
            }
        if (worldUtilityVisuals.Count == 128) worldUtilityVisuals.RemoveAt(0);
        var delta = new Vector2(tile.pos.x - running.LastTarget.x, tile.pos.y - running.LastTarget.y);
        float distance = Mathf.Clamp01(delta.magnitude / Mathf.Max(.1f, running.Cast.Plan.Nodes[node].Scale));
        worldUtilityVisuals.Add(new WorldUtilityVisual(tile, running.Id, distance, now));
        return true;
    }

    /// <summary>净土可移除的真实状态，用于区分其他构造效果。</summary>
    private const SkillEffectOutcomeFlags LandPollution = SkillEffectOutcomeFlags.FireRemoved | SkillEffectOutcomeFlags.BurnRemoved |
        SkillEffectOutcomeFlags.FrozenRemoved | SkillEffectOutcomeFlags.HeatRemoved | SkillEffectOutcomeFlags.WastelandRemoved;

    /// <summary>回收结束的净土效果，并绘制仍有效的地块。</summary>
    private void AppendWorldUtilityVisuals(double now)
    {
        worldUtilityVisuals.RemoveAll(mark => now - mark.Time >= .64);
        if (worldUtilityVisuals.Count > 0) AppendGroundWash(now);
    }

    /// <summary>同一轮成功清理的邻格共用薄面，未清理的格子始终留空。</summary>
    private void AppendGroundWash(double now)
    {
        const int size = 16;
        var patches = worldUtilityVisuals.GroupBy(mark =>
            (mark.Cast, mark.Time, X: mark.Tile.pos.x / size * size, Y: mark.Tile.pos.y / size * size));
        foreach (var patch in patches)
        {
            float phase = Mathf.Clamp01((float)((now - patch.Key.Time) / .64f));
            float fading = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.14f, 1f, phase));
            var thickness = new float[size * size];
            var ground = new float[thickness.Length];
            foreach (WorldUtilityVisual mark in patch)
            {
                int x = mark.Tile.pos.x, y = mark.Tile.pos.y;
                int index = x - patch.Key.X + (y - patch.Key.Y) * size;
                float wave = (mark.Distance - phase * 1.8f) / .32f;
                thickness[index] = .015f + fading * (.044f + .092f * Mathf.Exp(-wave * wave));
                ground[index] = (terrain?.Sample(x + .5f, y + .5f) ?? 0f) + .03f;
            }
            var layer = new FormLayerFrame(patch.First(), new Vector2(patch.Key.X, patch.Key.Y), size, thickness, ground);
            visuals.Add(new FormVisualInstance(FormResources.Load("world_domain"), Matrix4x4.identity,
                surface: "purification_pearl", dye: new Color(.70f, .91f, 1f, .67f * fading), terrain: terrain, layer: layer));
        }
    }

    private sealed class WorldUtilityVisual
    {
        internal readonly WorldTile Tile;
        internal readonly long Cast;
        internal readonly float Distance;
        internal readonly double Time;

        internal WorldUtilityVisual(WorldTile tile, long cast, float distance, double time)
        {
            Tile = tile;
            Cast = cast;
            Distance = distance;
            Time = time;
        }
    }
}
