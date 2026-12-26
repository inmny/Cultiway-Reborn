using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>一处候选垂足。只存当地坐标，实际地表在作用时复查。</summary>
    internal readonly struct Landing(Vector2Int cell, Vector2 point, float distance, int seed)
    {
        internal readonly Vector2Int Cell = cell;
        internal readonly Vector2 Delta = point;
        internal readonly float Fraction = distance;
        internal readonly int Seed = seed;
    }

    /// <summary>固定数目的同心采样，范围随世界规模，不随镜头变化。</summary>
    internal sealed class SignTerrain
    {
        internal readonly Landing[] Samples;
        internal readonly float Radius;
        private readonly HashSet<Vector2Int> seen = new();
        internal bool Contains(int x, int y) => seen.Contains(new Vector2Int(x, y));
        /// <summary>仅本场有效的真实落格回执，读档不重演过期光点。</summary>
        internal readonly Dictionary<Vector2Int, Trace> Effects = new();
        internal void Record(int x, int y, Trace trace)
        {
            var cell = new Vector2Int(x, y);
            Effects.TryGetValue(cell, out var prior);
            Effects[cell] = prior | trace;
        }

        internal SignTerrain(Sign sign)
        {
            Radius = Max(sign.Span * .93f, sign.Radius * 1.36f);
            int count = 48 + sign.Strength * 18;
            var list = new List<Landing>(count);
            var from = new Vector2(sign.Source.X, sign.Source.Y);
            void Include(Vector2Int tile, int seed)
            {
                if (!seen.Add(tile)) return;
                var p = (Vector2)tile + Vector2.one * .5f - from;
                list.Add(new Landing(tile, p, Clamp01(p.magnitude / Radius), seed & 65535));
            }
            Include(Vector2Int.FloorToInt(from), sign.Source.Seed);
            if (sign.Source.Connections != null)
                foreach (var node in sign.Source.Connections)
                    Include(new Vector2Int(node.x, node.y), sign.Source.Seed ^ node.x ^ node.y);
            for (int n = 0; n < count; n++)
            {
                int key = unchecked(sign.Source.Seed + n * 179);
                float a = n * 2.39996f + (sign.Source.Seed & 255) * .025f;
                Vector2 delta = new Vector2(Cos(a), Sin(a) * .79f) * (Radius * Sqrt((n + .3f) / count));
                var tile = Vector2Int.FloorToInt(from + delta);
                Include(tile, key);
            }
            Samples = list.ToArray();
        }
    }
}
