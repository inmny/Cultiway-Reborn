namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription BowingMountainSlab() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeBowingMountains",
                Parameters = [
                    new() {
                        Id = "outlines",
                        Values = [-2.42f, 0.1f, -2.12f, 0, -1.16f, 0, -1.03f, 1.54f, -1.85f, 1.4f, -2.46f, 0.64f, -1.13f, 0, 0.11f, 0, 0.34f, 1.94f, 0.16f, 2.19f, -0.52f, 2.02f, -1, 1.54f, 0.14f, 0, 1.37f, 0, 1.19f, 1.45f, 0.37f, 1.93f, 1.4f, 0, 2.27f, 0, 2.48f, 0.45f, 2.31f, 1.1f, 1.68f, 1.38f, 1.22f, 1.45f]
                    },
                    new() { Id = "depths", Values = [0.168f, 0.215f, 0.184f, 0.151f] }
                ]
            },
            Connections = [
                new() {
                    Id = "stratum_0/stratum_1",
                    Parent = "stratum_0",
                    Child = "stratum_1",
                    Position = [-1.07f, 0, 0.68f],
                    Detachable = true
                },
                new() {
                    Id = "stratum_1/stratum_2",
                    Parent = "stratum_1",
                    Child = "stratum_2",
                    Position = [0.25f, 0, 0.68f],
                    Detachable = true
                },
                new() {
                    Id = "stratum_2/stratum_3",
                    Parent = "stratum_2",
                    Child = "stratum_3",
                    Position = [1.31f, 0, 0.68f],
                    Detachable = true
                }
            ],
            Changes = ["transform", "material", "separate"]
        },
        ConformToGround = false,
        Id = "bowing_mountain_slab",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["terrain.slab", "terrain.stratum"],
                Id = "stratum_0",
                Surface = "stone_strata",
                Pivot = [-1.84f, 0, 0.61333334f],
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.slab", "terrain.stratum"],
                Id = "stratum_1",
                Surface = "stone_strata",
                Pivot = [-0.34f, 0, 1.2816666f],
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.slab", "terrain.stratum"],
                Id = "stratum_2",
                Surface = "stone_strata",
                Pivot = [0.7675f, 0, 0.845f],
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.slab", "terrain.stratum"],
                Id = "stratum_3",
                Surface = "stone_strata",
                Pivot = [1.8933333f, 0, 0.73f],
                UseMatterSurface = true
            }
        ],
        Anchors = [
            Socket("left", 0, [-2.42f, 0, 0], [0, 1, 0]),
            Socket("right", 3, [2.27f, 0, 0], [0, 1, 0]),
            Socket("crest", 1, [0.16f, 0, 2.19f], [0, 1, 0])
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            new() {
                Id = "stratum_0",
                Part = 0,
                A = [0, 0, 0],
                Footprint = new() {
                    Points = [[-2.42f, 0.1f], [-2.12f, 0], [-1.16f, 0], [-1.03f, 1.54f], [-1.85f, 1.4f], [-2.46f, 0.64f]],
                    HalfThickness = 0.168f
                }
            },
            new() {
                Id = "stratum_1",
                Part = 1,
                A = [0, 0, 0],
                Footprint = new() {
                    Points = [[-1.13f, 0], [0.11f, 0], [0.34f, 1.94f], [0.16f, 2.19f], [-0.52f, 2.02f], [-1, 1.54f]],
                    HalfThickness = 0.215f
                }
            },
            new() {
                Id = "stratum_2",
                Part = 2,
                A = [0, 0, 0],
                Footprint = new() { Points = [[0.14f, 0], [1.37f, 0], [1.19f, 1.45f], [0.37f, 1.93f]], HalfThickness = 0.184f }
            },
            new() {
                Id = "stratum_3",
                Part = 3,
                A = [0, 0, 0],
                Footprint = new() {
                    Points = [[1.4f, 0], [2.27f, 0], [2.48f, 0.45f], [2.31f, 1.1f], [1.68f, 1.38f], [1.22f, 1.45f]],
                    HalfThickness = 0.151f
                }
            }
        ],
        Controls = [],
        Motions = [],
    };
}
