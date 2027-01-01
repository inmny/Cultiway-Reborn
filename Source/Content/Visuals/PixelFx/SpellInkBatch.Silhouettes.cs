using System.Collections.Generic;
using UnityEngine;

namespace Cultiway.Content.Visuals.PixelFx;

internal sealed partial class SpellInkBatch
{
    /// <summary>只登记无触点的背后合相。交锋双方照常展开，三人以上同处一地才按邻近施法者收拢。</summary>
    internal void Backdrop(IInkTarget owner, InkPattern drawing, in InkPose pose, in Pigment color, float padding)
    {
        if (!Add(owner, drawing, pose, color, padding, false)) return;
        (silhouettes ??= new()).Add(samples.Count - 1);
    }

    private List<int> silhouettes;
    private Dictionary<Vector2Int, int> neighbours;
    private Dictionary<(Vector2Int, Vector2Int, InkPattern), int> leading;

    /// <summary>在游戏线程按本拍脚点、朝向和画稿取舍。叠在同一处的相同虚影只留起势最足的一幅。</summary>
    private void PlaceSilhouettes()
    {
        if (silhouettes is not { Count: > 2 }) return;
        neighbours ??= new();
        leading ??= new();
        foreach (int i in silhouettes)
        {
            var at = Vector2Int.FloorToInt(samples[i].Pose.At / 3f);
            neighbours.TryGetValue(at, out int load);
            neighbours[at] = load + 1;
        }
        foreach (int i in silhouettes)
        {
            var picture = samples[i];
            var p = picture.Pose;
            var at = Vector2Int.FloorToInt(p.At / 3f);
            float load = 0;
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            {
                if (neighbours.TryGetValue(at + new Vector2Int(x, y), out int nearby))
                    load += nearby / (1f + .54f * (x * x + y * y));
            }
            if (load <= 2f) continue;
            var where = (Vector2Int.RoundToInt(p.At / 1.62f), Vector2Int.RoundToInt(p.X), picture.Pattern);
            if (leading.TryGetValue(where, out int prior))
            {
                if (samples[prior].Pose.Working >= p.Working) { Drop(i); continue; }
                Drop(prior);
            }
            leading[where] = i;
            float extent = Mathf.Clamp(1f / Mathf.Sqrt(1f + .61f * (load - 2f)), .28f, 1f);
            var folded = new InkPose(p.At, p.X, p.Y, p.Time, p.Phase, p.Scale * extent, p.Seed,
                p.Extrusion, actionAge: p.ActionAge, working: p.Working, section: p.Section, contents: p.Contents, formation: p.Formation);
            results[i].Detail *= extent;
            samples[i] = new Sample(picture.Pattern, folded, picture.Color, false);
        }

        void Drop(int index)
        {
            samples[index] = default;
            LastSamples--;
            LastSkipped++;
        }
    }
}
