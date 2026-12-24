using System;
using UnityEngine;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>内建结构只定义局部坐标和作用面，变换、有效时间与阵位由施放提供。</summary>
internal static partial class ActionStructures
{
    internal const string Origin = "pivot";
    internal const string Area = "formation_area_sphere";
    internal const string Domain = "world_domain";

    /// <summary>无实体形体同样通过正式的编译与作用检测。</summary>
    internal static void Register(FormResourceGeneration registry)
    {
        RegisterParts(registry);
        Volume(Origin);
        Volume(Area, Ball("field", Vector3.zero, 1f));
        Volume(Domain, Capsule("domain", Vector3.back * 1000f, Vector3.forward * 1000f, 1f));

        void Volume(string id, params FormContactDescription[] contacts)
        {
            registry.Define(new FormDescription
            {
                Id = id,
                Structure = new FormStructureDescription
                {
                    Kind = contacts.Length == 0 ? "anchor" : "volume",
                    Generation = new FormGenerationDescription { Source = nameof(ActionStructures), Entry = id },
                    Changes = ["transform"]
                },
                Parts = [], Anchors = [], Contacts = contacts, Controls = [], Motions = [],
                Held = new FormHeldDescription { Groups = [] }
            }, Array.Empty<FormPartGeometry>());
        }
    }

    /// <summary>球体与胶囊共享碰撞、半径缩放和扫掠算法。</summary>
    internal static FormContactDescription Ball(string id, Vector3 center, float radius, int part = -1) =>
        Capsule(id, center, center, radius, part);

    internal static FormContactDescription Capsule(string id, Vector3 start, Vector3 end, float radius,
        int part = -1) => new()
    {
        Id = id, Part = part, Radius = radius,
        A = [start.x, start.y, start.z], B = [end.x, end.y, end.z]
    };

    /// <summary>握持处的位置、直径和可用尺寸共同决定能否装备以及对齐位置。</summary>
    private static FormGripDescription Hold(string name, float diameter, float[] up, float[] scales) =>
        new() { Id = name, Anchor = name, Diameter = diameter, Up = up, Scale = scales };

    private static FormAnchorDescription Socket(string id, int part, float[] point, float[] direction) =>
        new() { Id = id, Part = part, Position = point, Direction = direction };

    private static FormContactDescription Strike(string id, int part, float[] a, float[] b, float radius,
        string from = null, string to = null) => new()
    {
        Id = id, Part = part, A = a, B = b, Radius = radius, AControl = from, BControl = to
    };

    private static FormMotionKeyDescription Key(float time, float build, float fade, float[] positions, float[] rotations) =>
        new() { At = time, Build = build, Fade = fade, Positions = positions, Rotations = rotations };
}
