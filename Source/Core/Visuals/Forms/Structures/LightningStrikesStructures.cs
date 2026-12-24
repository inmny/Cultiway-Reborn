namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription LightningStrike0() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeLightningStrikeForms",
                Parameters = [
                    new() { Id = "index", Values = [0] },
                    new() { Id = "height", Values = [3.62f] },
                    new() { Id = "width", Values = [0.2f] },
                    new() { Id = "forks", Values = [3] },
                    new() { Id = "phase", Values = [0.17f] },
                    new() { Id = "bends", Values = [0.04f, -0.16f, 0.34f, -0.21f, 0.18f, 0.07f, 0] }
                ]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "lightning_strike_0",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body"],
                Id = "channel",
                Surface = "thunder_amber",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["impact.volume"],
                Id = "fork_0",
                Surface = "thunder_arc",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["impact.volume"],
                Id = "fork_1",
                Surface = "thunder_arc",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["impact.volume"],
                Id = "fork_2",
                Surface = "thunder_arc",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [
            new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" },
            new() { BuildAt = 0, Id = "head", Part = 0, Position = [0, 0, -3.62f], Direction = [0, 0, -1], Control = "root" }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, -0.12f], [0, 0, -0.16f], 0.12f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.021109f, -0.8785f, -3.62f],
                Maximum = [1.068651f, 0.291637f, 0]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, 0, -0.034999f], [0, 0, 0, 1]),
                    Key(0.041667f, 1, 0.074075f, [0, 0, -0.070001f], [0, 0, 0, 1]),
                    Key(0.0625f, 1, 0.15625f, [0, 0, -0.105f], [0, 0, 0, 1]),
                    Key(0.083333f, 1, 0.259257f, [0, 0, -0.139999f], [0, 0, 0, 1]),
                    Key(0.104167f, 1, 0.376159f, [0, 0, -0.175001f], [0, 0, 0, 1]),
                    Key(0.125f, 1, 0.5f, [0, 0, -0.21f], [0, 0, 0, 1]),
                    Key(0.145833f, 1, 0.623841f, [0, 0, -0.244999f], [0, 0, 0, 1]),
                    Key(0.166667f, 1, 0.740743f, [0, 0, -0.280001f], [0, 0, 0, 1]),
                    Key(0.1875f, 1, 0.84375f, [0, 0, -0.315f], [0, 0, 0, 1]),
                    Key(0.208333f, 1, 0.925925f, [0, 0, -0.349999f], [0, 0, 0, 1]),
                    Key(0.229167f, 1, 0.980325f, [0, 0, -0.385001f], [0, 0, 0, 1]),
                    Key(0.25f, 1, 1, [0, 0, -0.42f], [0, 0, 0, 1])
                ],
                Markers = []
            }
        ],
    };
}
