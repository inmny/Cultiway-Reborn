using System;
using System.Linq;
using Cultiway.Content.Combat.SkillV4;
using UnityEngine;

namespace Cultiway.Content.Crafting;

/// <summary>按阵眼周围的真实角度排旗。每条闭合边与阵眼围成一个独立的作用面。</summary>
internal sealed class ArrayField
{
    /// <summary>地面位置按原部件序号索引。旗位失效时仍然保留序号和角度。</summary>
    internal readonly Vector2[] Points;
    /// <summary>相机裁剪、成阵时间与护山粗查均按真实落位计算。</summary>
    internal readonly float Extent;
    internal readonly int[] Ring;
    /// <summary>以第一面旗为索引的下一面旗。零表示缺口。</summary>
    internal readonly int[] Next;
    internal int Faces, Sources;
    /// <summary>待响应的实收、命中和承压。只在第一次收到信号时分配。</summary>
    internal (double Until, Vector2 Point, long Target, string Basis)[] Pending;
    /// <summary>当前最长供能路径有几段，用于按先后顺序绘线。</summary>
    internal int Depth;
    internal ArrayObservation Motion;
    /// <summary>按上一拍的阵界裁好的光路，绘制不用再查地格。</summary>
    internal Vector2 BeamFrom, BeamTo;
    /// <summary>短时作用随本场撤销。每次实伤最多添一片作用区、两道传导与一次合击。</summary>
    internal readonly System.Collections.Generic.List<ArrayEcho> Echoes = new();

    /// <summary>按线段交点检查穿越。平行贴边和沿线滑行不产生重复触发。</summary>
    internal bool Crosses(in InscribedDevice d, Vector2 from, Vector2 to)
    {
        Vector2 path = to - from;
        foreach (int i in Ring)
        {
            bool line = d.Pattern.Zone == ArrayZone.Lines;
            if (line ? (d.Connected & (1 << i)) == 0 : Next[i] == 0) continue;
            Vector2 a = Points[i], b = Points[line ? d.Parents[i] : Next[i]];
            float det = Cross(path, b - a);
            if (Mathf.Abs(det) < .00001f) continue;
            float t = Cross(a - from, b - a) / det, u = Cross(a - from, path) / det;
            if (t > 0 && t <= 1 && u >= 0 && u <= 1) return true;
        }
        return false;
    }

    internal ArrayField(InscribedNode[] nodes)
    {
        Points = nodes.Select(InscribedDevices.Center).ToArray();
        foreach (var p in Points) Extent = Mathf.Max(Extent, Vector2.Distance(Points[0], p));
        Next = new int[nodes.Length];
        Ring = Enumerable.Range(1, nodes.Length - 1).OrderBy(i =>
            Mathf.Atan2(Points[i].y - Points[0].y, Points[i].x - Points[0].x)).ThenBy(i => i).ToArray();
    }

    /// <summary>供能按杆座计算，投送与护面另看旗面；断旗后不擅自跨过缺口。</summary>
    internal void Refresh(in InscribedDevice device, int connected)
    {
        Faces = Sources = 0;
        Depth = 1;
        for (int i = 1; i < Points.Length; i++)
        {
            if ((connected & 1 << i) == 0) continue;
            int depth = 1;
            for (int p = device.Parents[i]; p != 0; p = device.Parents[p]) depth++;
            Depth = Mathf.Max(Depth, depth);
        }
        Array.Clear(Next, 0, Next.Length);
        for (int i = 0; i < Points.Length; i++)
            if ((connected & (1 << i)) != 0 && device.Emits(i)) Sources |= 1 << i;
        if (device.Pattern.Failure == ArrayBreak.Closed && Sources != (1 << Points.Length) - 1)
        {
            Sources = 0;
            return;
        }
        for (int n = 0; n < Ring.Length; n++)
        {
            int a = Ring[n];
            if ((Sources & (1 << a)) == 0) continue;
            for (int j = 1; j < Ring.Length; j++)
            {
                int b = Ring[(n + j) % Ring.Length];
                if ((Sources & (1 << b)) == 0 && device.Pattern.Failure == ArrayBreak.Rejoin) continue;
                if ((Sources & (1 << b)) != 0 && Cross(Points[a] - Points[0], Points[b] - Points[0]) > .01f &&
                    InscribedDevices.Linked(device.Nodes[a], device.Nodes[b], device.Pattern.LinkSpan(Ring.Length, true)) &&
                    GroundCoverageV4.Clear(null, Points[0], Points[a]) && GroundCoverageV4.Clear(null, Points[0], Points[b]))
                {
                    Next[a] = b;
                    Faces++;
                }
                break;
            }
        }
        if (device.Pattern.Failure == ArrayBreak.Closed && Faces != Ring.Length &&
            device.Pattern.Zone is ArrayZone.Interior or ArrayZone.Border)
        {
            Array.Clear(Next, 0, Next.Length);
            Sources = Faces = 0;
        }
    }

    /// <summary>返回实际护面。阵心没有来向时选第一块仍在的护面。</summary>
    internal int Sector(Vector2 p)
    {
        foreach (int i in Ring)
        {
            int j = Next[i];
            if (j == 0) continue;
            if (Cross(Points[i] - Points[0], p - Points[0]) >= -.001f &&
                Cross(Points[0] - Points[j], p - Points[j]) >= -.001f) return i;
        }
        return 0;
    }

    /// <summary>求从边外射进护面的第一个交点，越过旗顶、从内向外和缺口均放行。</summary>
    internal int Entry(Vector3 from, Vector3 to, float height, float limit, out float at)
    {
        Vector2 path = to - from;
        at = limit;
        int face = 0;
        foreach (int i in Ring)
        {
            if (Next[i] == 0) continue;
            Vector2 edge = Points[Next[i]] - Points[i];
            float speed = Cross(edge, path);
            if (speed <= .00001f) continue;
            Vector2 offset = (Vector2)from - Points[i];
            float t = -Cross(edge, offset) / speed;
            float u = Cross(offset, path) / speed;
            if (t < 0 || t > 1 || t >= at || u < 0 || u > 1 || Mathf.Lerp(from.z, to.z, t) > height) continue;
            at = t;
            face = i;
        }
        return face;
    }

    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    private static bool Near(Vector2 p, Vector2 a, Vector2 b, float radius)
    {
        Vector2 axis = b - a;
        float along = Mathf.Clamp01(Vector2.Dot(p - a, axis) / Mathf.Max(.001f, axis.sqrMagnitude));
        return (p - a - along * axis).sqrMagnitude <= radius * radius;
    }

    /// <summary>同一查询供选敌、出手复核和真实承伤使用。边沿两侧各半格。</summary>
    internal bool Contains(in InscribedDevice d, Vector2 p)
    {
        if (Sources == 0) return false;
        var zone = d.Pattern.Zone;
        if (zone == ArrayZone.Reach) return true;
        Vector2 o = Points[0];
        if (zone == ArrayZone.Core) return (p - o).sqrMagnitude <= 16 && GroundCoverageV4.Clear(null, o, p);
        bool inside = false, outside = false;
        foreach (int i in Ring)
        {
            Vector2 a = Points[i];
            if (zone == ArrayZone.Lines && (d.Connected & 1 << i) != 0 && Near(p, a, Points[d.Parents[i]], .55f)) return true;
            if (zone == ArrayZone.Posts && (Sources & 1 << i) != 0 && (p - a).sqrMagnitude <= 16 &&
                GroundCoverageV4.Clear(null, a, p)) return true;
            if (Next[i] == 0) continue;
            Vector2 b = Points[Next[i]];
            if (zone == ArrayZone.Border && Near(p, a, b, .5f)) return true;
            if (Cross(a - o, p - o) >= -.001f && Cross(b - a, p - a) >= -.001f && Cross(o - b, p - b) >= -.001f)
                inside = true;
            if (zone == ArrayZone.Exterior && Near(p, a, b, 3f)) outside = true;
        }
        return (zone == ArrayZone.Interior && inside || zone == ArrayZone.Exterior && outside && !inside) &&
            GroundCoverageV4.Clear(null, o, p);
    }
}
