namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription PurificationSurge() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "surface",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makePurificationSurge",
                Parameters = [
                    new() { Id = "radius", Values = [2.5f] },
                    new() {
                        Id = "profile",
                        Values = [0, 0.025f, 0.8f, 0.025f, 2.25f, 0.026f, 2.5f, 0.055f, 2.5f, 0.135f, 2.38f, 0.25f, 2.2f, 0.41f, 1.98f, 0.38f, 1.75f, 0.235f, 1.48f, 0.153f, 1.12f, 0.125f, 0.48f, 0.145f, 0, 0.17f]
                    }
                ]
            },
            Changes = ["transform", "motion", "ground"]
        },
        ConformToGround = true,
        Id = "purification_surge",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["support.front"],
                Id = "crest",
                Surface = "purification_pearl",
                Pivot = [0, 0, 0],
                Control = "crest"
            }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            new() {
                Id = "wash",
                Part = 0,
                A = [0, 0, 0.1f],
                AControl = "crest",
                Sector = new() { Radius = 2.5f, Angle = 360, Direction = 0, HalfThickness = 0.14f }
            }
        ],
        Controls = [
            new() {
                Id = "crest",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-2.5f, -2.5f, 0.025f],
                Maximum = [2.5f, 2.5f, 0.579526f]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, 0, 0.01f], [0, 0, 0, 1]),
                    Key(0.041667f, 1, 0.074075f, [0, 0, 0.02f], [0, 0, 0, 1]),
                    Key(0.0625f, 1, 0.15625f, [0, 0, 0.03f], [0, 0, 0, 1]),
                    Key(0.083333f, 1, 0.259257f, [0, 0, 0.04f], [0, 0, 0, 1]),
                    Key(0.104167f, 1, 0.376159f, [0, 0, 0.05f], [0, 0, 0, 1]),
                    Key(0.125f, 1, 0.5f, [0, 0, 0.06f], [0, 0, 0, 1]),
                    Key(0.145833f, 1, 0.623841f, [0, 0, 0.07f], [0, 0, 0, 1]),
                    Key(0.166667f, 1, 0.740743f, [0, 0, 0.08f], [0, 0, 0, 1]),
                    Key(0.1875f, 1, 0.84375f, [0, 0, 0.09f], [0, 0, 0, 1]),
                    Key(0.208333f, 1, 0.925925f, [0, 0, 0.1f], [0, 0, 0, 1]),
                    Key(0.229167f, 1, 0.980325f, [0, 0, 0.11f], [0, 0, 0, 1]),
                    Key(0.25f, 1, 1, [0, 0, 0.12f], [0, 0, 0, 1])
                ],
                Markers = []
            }
        ],
    };
}
