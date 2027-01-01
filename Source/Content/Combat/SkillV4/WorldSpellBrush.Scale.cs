using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class WorldSpellBrush : ISpellDetailBrush
{
    /// <summary>按配方的作用部位选取纹理挂点。独立提供精确截面的画法自行提交，保留既有身体和模型动作。</summary>
    public void PaintMaterial(in SpellFrame frame, SpellRecipe recipe, bool preparing)
    {
        if (!preparing && frame.Velocity.sqrMagnitude > .01f && Cast?.Gift is WayGift.Chorus or WayGift.Blood)
            PaintSupport(frame, Cast.Gift);
        if (preparing || recipe.Material == null || recipe.Shape is IInkBody or FieldOperation || Cast?.Batch == null) return;
        var skin = SpellSkin.For(recipe.Material);
        int seed = Seed + frame.Seed;
        if (recipe.Extent == SpellExtent.Surface)
        {
            // 原有地表负责实际裁边。动态只从已确认地格采样，不扫描整片面积。
            var field = Ground(frame.Seed);
            if (field == null || field.Active.Count == 0) return;
            int stride = Mathf.Max(1, (field.Active.Count + 7) / 8);
            for (int i = 0; i < field.Active.Count; i += stride)
            {
                var cell = field.Active[i].Cell;
                Vector2 centre = (Vector2)cell + Vector2.one * .5f;
                Paint(skin.Texture, new(centre, Vector2.right * .29f, Vector2.up * .18f,
                    frame.Age, .68f, 1, seed + i), skin.Color, decoration: true);
            }
            return;
        }

        // 起手由共同的实际出口绘制，地表和法体只负责自己的结构。
        float size = Mathf.Clamp(Mathf.Sqrt(frame.DetailScale), .48f, 2.4f);
        var volume = recipe.Shape.Measure(frame);
        Vector2 centrePoint = InkPose.Project(volume.Centre);
        if (Crowded(volume.Centre, 8)) return;
        float time = frame.Age;
        float phase = Mathf.Clamp01(time * 12 + .28f);
        Vector2 x, y;
        if (recipe.Shape is ISpellTravel)
        {
            // 跟实际脚点和当前速度，停步后不再拉长尾迹。
            Vector2 velocity = frame.Velocity;
            if (velocity.sqrMagnitude < .01f) return;
            x = Vector2.ClampMagnitude(velocity * Mathf.Min(time, .033f), .69f);
            centrePoint = InkPose.Project(frame.Position) - x;
            y = Vector2.Perpendicular(x.normalized) * .21f;
        }
        else if (recipe.Extent == SpellExtent.Attached || recipe.WornProtection)
        {
            // 贴身表现要露出脸和脚，避免用搜索半径围住整片战场。
            x = Vector2.right * Mathf.Clamp(volume.Half.x, .28f, .8f);
            y = Vector2.up * Mathf.Clamp(volume.Half.z, .28f, .76f);
        }
        else
        {
            // 飞行、击打、定点术沿法体自身的长短轴取样。面积很大的形体保留原有裁边。
            x = volume.Forward * Mathf.Min(2.5f, volume.Half.y);
            y = Vector2.Perpendicular(volume.Forward) * Mathf.Min(2.5f, volume.Half.x);
            if (volume.Half.z > volume.Half.x && !volume.Round && frame.Velocity.sqrMagnitude < .04f)
                y = Vector2.up * Mathf.Min(2.5f, volume.Half.z * HeightProjection);
            if (x.sqrMagnitude + y.sqrMagnitude < .001f) return;
        }
        Paint(skin.Texture, new(centrePoint, x, y, time, phase, size, seed, ground: volume.Centre.y), skin.Color, decoration: true);
    }

    /// <summary>沿已获协力的法体附着余弦或凝血。只取实际速度，不另造弹道。</summary>
    private void PaintSupport(in SpellFrame frame, WayGift gift)
    {
        bool chorus = gift == WayGift.Chorus;
        float scale = Mathf.Min(2.4f, frame.DetailScale);
        var wake = Vector3.ClampMagnitude(frame.Velocity * .28f, 3.6f);
        var side = (Vector3)frame.Side * scale;
        for (int j = -1; j <= 1; j++)
        {
            var last = frame.Position;
            for (int i = 1; i <= 10; i++)
            {
                float u = i * .1f;
                float wave = Mathf.Sin(u * 9 - frame.Age * 17 + j);
                var at = frame.Position - wake * u + side * ((j * .25f + wave * .17f) * u);
                Line(last, at, (chorus ? .055f : .19f) * scale,
                    chorus ? j == 0 ? "#ffeda6" : "#81fff1" : j == 0 ? "#fc4241" : "#8a0c35", 1 - .76f * u);
                if (!chorus && i % 3 == 0)
                    Disc(at - Vector3.up * (u * .31f), Vector2.one * (.084f * scale), "#ff7054");
                last = at;
            }
        }
    }

    /// <summary>只为有长身的阵位记脊线，不作为命中依据。画笔与本场施放一同回收。</summary>
    private Dictionary<int, InkPath> paths;

    /// <summary>画笔寿命内保存阵位自身的上下游关系。不同施放不借用旁人的节段。</summary>
    internal InkPath Spine(int member)
    {
        paths ??= new();
        if (!paths.TryGetValue(member, out var path)) paths.Add(member, path = new());
        return path;
    }

    /// <summary>本场地表的径向截面。高度与纹饰只在这些地脚上起落，岸外、树下和高墙上不再生出悬空的岩沿。</summary>
    internal InkPath Landscape(int index,Vector2 centre,float radius)
    {
        var rim=Spine(index);
        rim.Begin();
        const int sides=24;
        int steps=Mathf.Clamp(Mathf.CeilToInt(radius*2.2f),1,32);
        for(int i=0;i<sides;i++)
        {
            float angle=i*(Mathf.PI*2/sides);
            var direction=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
            float length=0;
            for(int j=1;j<=steps;j++)
            {
                float d=radius*j/steps;
                var foot=centre+direction*d;
                if(!Cast.Allows(foot)||!Cast.DryFoot(foot,true))break;
                length=d;
            }
            rim.Push(direction*length);
        }
        return rim;
    }

    /// <summary>在主线程记录位置，同一施放各成员分别保留自己的弯道。</summary>
    internal InkPath RecordPath(in SpellFrame frame, float length)
    {
        var path=Spine(frame.Seed);
        path.Append(frame.Position, frame.Age, length / 22);
        return path;
    }

    /// <summary>只随在画的法体保留一小段真实尾迹。不可见时不向世界登记任何实体。</summary>
    private Dictionary<int, Queue<Vector3>> wakes;

    /// <summary>按位移采样，沿弯道逐渐收细，停下和改向时不会穿过法体。</summary>
    internal void Wake(in SpellFrame frame, in Pigment color, float width)
    {
        wakes ??= new();
        if (!wakes.TryGetValue(frame.Seed, out var trail)) wakes.Add(frame.Seed, trail = new(19));
        var prev = frame.Position;
        int i = 0;
        foreach (var at in trail)
        {
            if (++i > 1)
            {
                float f = i / 19f;
                float w = width * f;
                Line(prev, at, 1.19f * w, color.Edge, .74f);
                Line(prev, at, .96f * w, color.Base, .92f);
                Line(prev, at, .53f * w, color.Mid, .94f);
                var shift = Vector3.up * (w * .12f * Mathf.Sin(i * .82f - 11 * frame.Age));
                Line(prev + shift, at + shift, .12f * w, color.Lit, .91f);
            }
            prev = at;
        }
        if (i > 0 && (prev - frame.Position).sqrMagnitude < .0225f) return;
        if (i == 19) trail.Dequeue();
        trail.Enqueue(frame.Position);
    }
}
