namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription TimeWeatheringStamp() => new() {
        Structure = new() {
            Kind = "articulated",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "shared-engraved-meshes",
                Parameters = [
                    new() {
                        Id = "outline",
                        Values = [-0.61f, -0.17f, -0.43f, -0.47f, 0.42f, -0.47f, 0.61f, -0.17f, 0.48f, 0.26f, 0.22f, 0.53f, -0.21f, 0.53f, -0.48f, 0.26f]
                    },
                    new() {
                        Id = "crest",
                        Values = [-0.33f, -0.29f, 0.33f, -0.29f, 0.24f, -0.13f, 0.1f, 0, 0.23f, 0.2f, 0.15f, 0.3f, -0.15f, 0.3f, -0.23f, 0.2f, -0.1f, 0, -0.24f, -0.13f]
                    }
                ]
            },
            Connections = [
                new() { Id = "slate/crest", Parent = "slate", Child = "crest", Position = [0, 0, 0.18f], Detachable = false },
                new() {
                    Id = "slate/left",
                    Parent = "slate",
                    Child = "left",
                    Position = [-0.41f, -0.04f, 0.2f],
                    Detachable = false
                },
                new() {
                    Id = "slate/right",
                    Parent = "slate",
                    Child = "right",
                    Position = [0.41f, -0.04f, 0.2f],
                    Detachable = false
                }
            ],
            Changes = ["transform"]
        },
        ConformToGround = false,
        Id = "time_weathering_stamp",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() { Roles = ["time.anchor"], Id = "slate", Surface = "time_stamp_slate", Pivot = [0, 0, 0] },
            new() { Roles = ["time.imprint"], Id = "crest", Surface = "time_stamp_brass", Pivot = [0, 0, 0] },
            new() { Roles = ["time.fastening"], Id = "left", Surface = "time_stamp_brass", Pivot = [0, 0, 0] },
            new() { Roles = ["time.fastening"], Id = "right", Surface = "time_stamp_brass", Pivot = [0, 0, 0] }
        ],
        Anchors = [Socket("clasp", 0, [0, 0, 0], [0, 0, 1])],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [new() { Id = "bed", Part = -1, A = [0, 0, 0.16f], HalfExtents = [0.59f, 0.48f, 0.46f] }],
        Controls = [],
        Motions = [],
    };
}
