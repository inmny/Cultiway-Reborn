namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription FlyingSword() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeFlyingSwords",
                Parameters = [
                    new() { Id = "variant", Values = [0] },
                    new() { Id = "bladeLength", Values = [2.5f] },
                    new() { Id = "guardSpan", Values = [0.96f] }
                ]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "flying_sword",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["blade.edge", "blade.spine"],
                Id = "blade",
                Surface = "metal",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() { Roles = ["weapon.guard"], Id = "guard", Surface = "bronze", Pivot = [0, 0, 0], Control = "root" },
            new() { Roles = ["weapon.grip"], Id = "grip", Surface = "leather", Pivot = [0, 0, 0], Control = "root" },
            new() { Roles = ["weapon.pommel"], Id = "pommel", Surface = "gold", Pivot = [0, 0, 0], Control = "root" }
        ],
        Anchors = [
            new() { BuildAt = 0, Id = "grip", Part = 2, Position = [0, 0, -0.34f], Direction = [0, 0, 1], Control = "root" },
            new() { BuildAt = 0, Id = "choke", Part = 2, Position = [0, 0, -0.14f], Direction = [0, 0, 1], Control = "root" },
            new() { BuildAt = 0, Id = "edge", Part = 0, Position = [0.13f, 0, 1.3f], Direction = [1, 0, 0], Control = "root" },
            new() { BuildAt = 0, Id = "tip", Part = 0, Position = [0, 0, 2.5f], Direction = [0, 0, 1], Control = "root" }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("edge", 0, [0, 0, 0.05f], [0, 0, 2.35f], 0.035f, "root", "root"),
            Strike("edge/left/0", 0, [-0.135f, 0, 0.012f], [-0.155f, 0, 0.118f], 0.012f, "root", "root"),
            Strike("edge/left/1", 0, [-0.155f, 0, 0.142f], [-0.13f, 0, 1.688f], 0.012f, "root", "root"),
            Strike("edge/left/2", 0, [-0.13f, 0, 1.712f], [-0.105f, 0, 2.138f], 0.012f, "root", "root"),
            Strike("edge/left/3", 0, [-0.105f, 0, 2.162f], [-0.003f, 0, 2.488f], 0.012f, "root", "root"),
            Strike("edge/right/0", 0, [0.135f, 0, 0.012f], [0.155f, 0, 0.118f], 0.012f, "root", "root"),
            Strike("edge/right/1", 0, [0.155f, 0, 0.142f], [0.13f, 0, 1.688f], 0.012f, "root", "root"),
            Strike("edge/right/2", 0, [0.13f, 0, 1.712f], [0.105f, 0, 2.138f], 0.012f, "root", "root"),
            Strike("edge/right/3", 0, [0.105f, 0, 2.162f], [0.003f, 0, 2.488f], 0.012f, "root", "root"),
            Strike("tip", 0, [0, 0, 2.43f], [0, 0, 2.49f], 0.01f, "root", "root")
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.497467f, -0.08f, -0.78f],
                Maximum = [0.497467f, 0.08f, 2.5f]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, 0.007667f, -0.010833f], [-0.00375f, 0, 0, 0.999993f]),
                    Key(0.041667f, 1, 0.074075f, [0, 0.015333f, -0.021667f], [-0.0075f, 0, 0, 0.999972f]),
                    Key(0.0625f, 1, 0.15625f, [0, 0.023f, -0.0325f], [-0.01125f, 0, 0, 0.999937f]),
                    Key(0.083333f, 1, 0.259257f, [0, 0.030667f, -0.043333f], [-0.014999f, 0, 0, 0.999888f]),
                    Key(0.104167f, 1, 0.376159f, [0, 0.038333f, -0.054167f], [-0.018749f, 0, 0, 0.999824f]),
                    Key(0.125f, 1, 0.5f, [0, 0.046f, -0.065f], [-0.022498f, 0, 0, 0.999747f]),
                    Key(0.145833f, 1, 0.623841f, [0, 0.053667f, -0.075833f], [-0.026247f, 0, 0, 0.999655f]),
                    Key(0.166667f, 1, 0.740743f, [0, 0.061333f, -0.086667f], [-0.029996f, 0, 0, 0.99955f]),
                    Key(0.1875f, 1, 0.84375f, [0, 0.069f, -0.0975f], [-0.033744f, 0, 0, 0.999431f]),
                    Key(0.208333f, 1, 0.925925f, [0, 0.076667f, -0.108333f], [-0.037491f, 0, 0, 0.999297f]),
                    Key(0.229167f, 1, 0.980325f, [0, 0.084333f, -0.119167f], [-0.041238f, 0, 0, 0.999149f]),
                    Key(0.25f, 1, 1, [0, 0.092f, -0.13f], [-0.044985f, 0, 0, 0.998988f])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription FlyingSword1() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeFlyingSwords",
                Parameters = [
                    new() { Id = "variant", Values = [1] },
                    new() { Id = "bladeLength", Values = [1.5f] },
                    new() { Id = "guardSpan", Values = [0.35f] }
                ]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "flying_sword_1",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["blade.edge", "blade.spine"],
                Id = "blade",
                Surface = "metal",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() { Roles = ["weapon.guard"], Id = "guard", Surface = "gold", Pivot = [0, 0, 0], Control = "root" },
            new() { Roles = ["weapon.grip"], Id = "grip", Surface = "leather", Pivot = [0, 0, 0], Control = "root" },
            new() {
                Roles = ["weapon.pommel"],
                Id = "pommel",
                Surface = "metal",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [
            new() { BuildAt = 0, Id = "grip", Part = 2, Position = [0, 0, -0.2142f], Direction = [0, 0, 1], Control = "root" },
            new() {
                BuildAt = 0,
                Id = "choke",
                Part = 2,
                Position = [0, 0, -0.0882f],
                Direction = [0, 0, 1],
                Control = "root"
            },
            new() {
                BuildAt = 0,
                Id = "edge",
                Part = 0,
                Position = [0.1547f, 0, 0.78f],
                Direction = [1, 0, 0],
                Control = "root"
            },
            new() { BuildAt = 0, Id = "tip", Part = 0, Position = [0, 0, 1.5f], Direction = [0, 0, 1], Control = "root" }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("edge", 0, [0, 0, 0.03f], [0, 0, 1.41f], 0.035f, "root", "root"),
            Strike("edge/left/0", 0, [-0.16065f, 0, 0.0072f], [-0.18445f, 0, 0.0708f], 0.012f, "root", "root"),
            Strike("edge/left/1", 0, [-0.18445f, 0, 0.0852f], [-0.1547f, 0, 1.0128f], 0.012f, "root", "root"),
            Strike("edge/left/2", 0, [-0.1547f, 0, 1.0272f], [-0.12495f, 0, 1.2828f], 0.012f, "root", "root"),
            Strike("edge/left/3", 0, [-0.12495f, 0, 1.2972f], [-0.00357f, 0, 1.4928f], 0.012f, "root", "root"),
            Strike("edge/right/0", 0, [0.16065f, 0, 0.0072f], [0.18445f, 0, 0.0708f], 0.012f, "root", "root"),
            Strike("edge/right/1", 0, [0.18445f, 0, 0.0852f], [0.1547f, 0, 1.0128f], 0.012f, "root", "root"),
            Strike("edge/right/2", 0, [0.1547f, 0, 1.0272f], [0.12495f, 0, 1.2828f], 0.012f, "root", "root"),
            Strike("edge/right/3", 0, [0.12495f, 0, 1.2972f], [0.00357f, 0, 1.4928f], 0.012f, "root", "root"),
            Strike("tip", 0, [0, 0, 1.458f], [0, 0, 1.494f], 0.01f, "root", "root")
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.18445f, -0.068f, -0.4914f],
                Maximum = [0.18445f, 0.068f, 1.5f]
            }
        ],
        Motions = [],
    };
}
