using System;
using System.Collections.Generic;
using Cultiway.Core.Visuals.Forms;
using Newtonsoft.Json.Linq;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>器物用立体模型，细小飞屑可直接用像素。两者在画层中都只占一笔。</summary>
internal readonly struct ArtPart
{
    /// <summary>不需要转面的轻小配件。</summary>
    private readonly PixelImage image;
    /// <summary>带前后关系的器身。</summary>
    private readonly FormMiniature model;

    /// <summary>有独立笔序和支点的手绘小景。</summary>
    internal readonly InkReel Reel;

    /// <summary>随身和行艺共用分件画稿。</summary>
    internal ArtPart(InkReel reel) => Reel = reel;

    /// <summary>从配件画稿创建。</summary>
    private ArtPart(PixelImage image) => this.image = image;
    /// <summary>保留配件的原始比例。</summary>
    public static implicit operator ArtPart(PixelImage image) => new(image);

    /// <summary>按各器物适宜的俯视角和回转幅度取景。</summary>
    internal ArtPart(Action<ArtParts> build, float pitch = 23, float arc = 39, float bearing = 9) =>
        model = new FormMiniature(faces => build(new ArtParts(faces)), pitch, arc, bearing);

    /// <summary>远景共用中间角度。外圈透明余量不计入器身宽度。</summary>
    internal void Draw(InkLines lines, Vector2 at, float width, float roll, float alpha, float sway, bool rear = false, float time = 0)
    {
        if (alpha <= .01f) return;
        if (Reel != null) Reel.Draw(lines, time, at, width, roll, alpha, rear);
        else if (model == null) lines.Picture(image, at, width, roll, alpha, rear);
        else lines.Picture(model.View(lines.Detail < .18f ? 0 : sway), at,
            width * FormMiniature.Size / FormMiniature.Width, roll, alpha, rear);
    }
}

/// <summary>用现有组合模型的基础形拼装器物。以器心为原点，横向三十二格，正面朝读者。</summary>
internal sealed class ArtParts(List<(Vector3[] points, Rgba32 color)> faces)
{
    /// <summary>只保留各面顶点和基色，原始描述用完即释放。</summary>
    private void Add(int tint, JObject part)
    {
        var color = new Rgba32((byte)(tint >> 16), (byte)(tint >> 8), (byte)tint);
        foreach (var face in FormPrimitives.Build(part)) faces.Add((face.Points, color));
    }

    /// <summary>梁柱、台座和纸页。</summary>
    internal void Box(int c, float x, float y, float z, float w, float h, float d, float tilt = 0) =>
        Add(c, new JObject
        {
            ["type"] = "box",
            ["offset"] = new JArray(x, y, z),
            ["size"] = new JArray(w, h, d),
            ["rot"] = new JArray(0, 0, tilt)
        });

    /// <summary>珠玉、花叶与圆肩。</summary>
    internal void Orb(int c, float x, float y, float z, float w, float h, float d, float tilt = 0) =>
        Add(c, new JObject
        {
            ["type"] = "ellipsoid",
            ["offset"] = new JArray(x, y, z),
            ["radius"] = new JArray(w, h, d),
            ["rot"] = new JArray(0, 0, tilt),
            ["segments"] = 12,
            ["rings"] = 6
        });

    /// <summary>按纵剖面旋制器腹。每对数字为半径、高度。</summary>
    internal void Lathe(int c, params float[] profile)
    {
        var path = new JArray();
        for (int i = 0; i < profile.Length; i += 2) path.Add(new JArray(profile[i], profile[i + 1]));
        Add(c, new JObject { ["type"] = "lathe", ["profile"] = path, ["segments"] = 18 });
    }

    /// <summary>镶口、提梁、星环。</summary>
    internal void Ring(int c, float x, float y, float z, float r, float thickness, float pitch = 0, float tilt = 0) =>
        Add(c, new JObject
        {
            ["type"] = "torus",
            ["offset"] = new JArray(x, y, z),
            ["major_radius"] = r,
            ["minor_radius"] = thickness,
            ["rot"] = new JArray(pitch, 0, tilt)
        });

    /// <summary>折弯的壶嘴、线绳或枝条，依次给出路径点的三个坐标。</summary>
    internal void Rod(int c, float r, params float[] path)
    {
        var nodes = new JArray();
        for (int i = 0; i < path.Length; i += 3) nodes.Add(new JArray(path[i], path[i + 1], path[i + 2]));
        Add(c, new JObject { ["type"] = "tube", ["points"] = nodes, ["radius"] = r, ["segments"] = 6 });
    }
}
