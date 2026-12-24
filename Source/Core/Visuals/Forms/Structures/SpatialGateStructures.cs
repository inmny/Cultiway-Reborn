namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription SpaceFoldGate() => new() {
        Structure = new() {
            Kind = "articulated",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeSpatialGate",
                Parameters = [
                    new() {
                        Id = "stone",
                        Values = [1.29f, 0.32f, 3.03f, 0.19f, -0.3f, 1.46f, 0.22f, 3.17f, 0.25f, -0.14f, 1.46f, 0.22f, 3.17f, 0.25f, 0.14f, 1.29f, 0.32f, 3.03f, 0.19f, 0.3f, 1.1f, 0.63f, 2.78f, 0.075f, 0.3f, 1.1f, 0.63f, 2.78f, 0.075f, -0.3f]
                    },
                    new() {
                        Id = "lip",
                        Values = [1.18f, 0.55f, 2.88f, 0.09f, -0.272f, 1.18f, 0.55f, 2.88f, 0.09f, 0.272f, 1.08f, 0.65f, 2.77f, 0.055f, 0.22f, 1.05f, 0.69f, 2.73f, 0.035f, 0.12f, 1.05f, 0.69f, 2.73f, 0.035f, -0.12f, 1.08f, 0.65f, 2.77f, 0.055f, -0.22f]
                    }
                ]
            },
            Connections = [
                new() { Id = "stone/inset", Parent = "stone", Child = "inset", Position = [0, 0, 1.72f], Detachable = false },
                new() { Id = "stone/step", Parent = "stone", Child = "step", Position = [0, -0.53f, 0.25f], Detachable = false },
                new() {
                    Id = "stone/left_socket",
                    Parent = "stone",
                    Child = "left_socket",
                    Position = [-1.24f, -0.49f, 0.29f],
                    Detachable = false
                },
                new() {
                    Id = "stone/right_socket",
                    Parent = "stone",
                    Child = "right_socket",
                    Position = [1.24f, -0.49f, 0.29f],
                    Detachable = false
                }
            ],
            Changes = ["transform"]
        },
        ConformToGround = false,
        Id = "space_fold_gate",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() { Roles = ["space.boundary"], Id = "stone", Surface = "space_gate_stone", Pivot = [0, 0, 0] },
            new() { Roles = ["space.opening"], Id = "inset", Surface = "space_gate_inlay", Pivot = [0, 0, 0] },
            new() { Roles = ["space.threshold"], Id = "step", Surface = "space_gate_stone", Pivot = [0, 0, 0] },
            new() { Roles = ["space.support"], Id = "left_socket", Surface = "space_gate_stone", Pivot = [0, 0, 0] },
            new() { Roles = ["space.support"], Id = "right_socket", Surface = "space_gate_stone", Pivot = [0, 0, 0] }
        ],
        Anchors = [Socket("threshold", 2, [0, 0, 0], [0, 1, 0])],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("threshold", 2, [-0.78f, 0, 0.13f], [0.78f, 0, 0.13f], 0.33f)],
        Controls = [],
        Motions = [],
    };
}
