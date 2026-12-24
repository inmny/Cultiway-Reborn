namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription Fireball() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeImpactForms",
                Parameters = [new() { Id = "radius", Values = [0.49f] }, new() { Id = "backFlares", Values = [3] }]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "fireball",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "heart",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "flare_0",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "flare_1",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "flare_2",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, 0], [0, 0, 0.1f], 0.35f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.49f, -0.49f, -0.86f],
                Maximum = [0.49f, 0.49f, 0.49f]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, 0.010833f, -0.005f], [0, 0, 0, 1]),
                    Key(0.041667f, 1, 0.074075f, [0, 0.021667f, -0.01f], [0, 0, 0, 1]),
                    Key(0.0625f, 1, 0.15625f, [0, 0.0325f, -0.015f], [0, 0, 0, 1]),
                    Key(0.083333f, 1, 0.259257f, [0, 0.043333f, -0.02f], [0, 0, 0, 1]),
                    Key(0.104167f, 1, 0.376159f, [0, 0.054167f, -0.025f], [0, 0, 0, 1]),
                    Key(0.125f, 1, 0.5f, [0, 0.065f, -0.03f], [0, 0, 0, 1]),
                    Key(0.145833f, 1, 0.623841f, [0, 0.075833f, -0.035f], [0, 0, 0, 1]),
                    Key(0.166667f, 1, 0.740743f, [0, 0.086667f, -0.04f], [0, 0, 0, 1]),
                    Key(0.1875f, 1, 0.84375f, [0, 0.0975f, -0.045f], [0, 0, 0, 1]),
                    Key(0.208333f, 1, 0.925925f, [0, 0.108333f, -0.05f], [0, 0, 0, 1]),
                    Key(0.229167f, 1, 0.980325f, [0, 0.119167f, -0.055f], [0, 0, 0, 1]),
                    Key(0.25f, 1, 1, [0, 0.13f, -0.06f], [0, 0, 0, 1])
                ],
                Markers = []
            }
        ],
    };
}
