namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription RiftBurst() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "surface",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeBurst",
                Parameters = [
                    new() { Id = "radius", Values = [2] },
                    new() {
                        Id = "profile",
                        Values = [0, 0.035f, 0.88f, 0.035f, 1.76f, 0.035f, 2, 0.051f, 2, 0.075f, 1.86f, 0.153f, 1.56f, 0.2f, 1.22f, 0.154f, 0.72f, 0.128f, 0.23f, 0.117f, 0, 0.094f]
                    }
                ]
            },
            Changes = ["transform", "motion", "ground"]
        },
        ConformToGround = true,
        Id = "rift_burst",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["space.pressure"],
                Id = "broken_surface",
                Surface = "rift_lip",
                Pivot = [0, 0, 0],
                Control = "sheet"
            }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            new() {
                Id = "shock",
                Part = 0,
                A = [0, 0, 0.07f],
                AControl = "sheet",
                Sector = new() { Radius = 2, Angle = 360, Direction = 0, HalfThickness = 0.074f }
            }
        ],
        Controls = [
            new() {
                Id = "sheet",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-2, -2, 0.033339f],
                Maximum = [2, 2, 0.315588f]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0.34f, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.352986f, [0, 0, -0.002917f], [0, 0, 0, 1]),
                    Key(0.041667f, 1, 0.38889f, [0, 0, -0.005833f], [0, 0, 0, 1]),
                    Key(0.0625f, 1, 0.443125f, [0, 0, -0.00875f], [0, 0, 0, 1]),
                    Key(0.083333f, 1, 0.51111f, [0, 0, -0.011667f], [0, 0, 0, 1]),
                    Key(0.104167f, 1, 0.588265f, [0, 0, -0.014583f], [0, 0, 0, 1]),
                    Key(0.125f, 1, 0.67f, [0, 0, -0.0175f], [0, 0, 0, 1]),
                    Key(0.145833f, 1, 0.751735f, [0, 0, -0.020417f], [0, 0, 0, 1]),
                    Key(0.166667f, 1, 0.82889f, [0, 0, -0.023333f], [0, 0, 0, 1]),
                    Key(0.1875f, 1, 0.896875f, [0, 0, -0.02625f], [0, 0, 0, 1]),
                    Key(0.208333f, 1, 0.951111f, [0, 0, -0.029167f], [0, 0, 0, 1]),
                    Key(0.229167f, 1, 0.987015f, [0, 0, -0.032083f], [0, 0, 0, 1]),
                    Key(0.25f, 1, 1, [0, 0, -0.035f], [0, 0, 0, 1])
                ],
                Markers = []
            }
        ],
    };
}
