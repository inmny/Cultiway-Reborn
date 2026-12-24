namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription FoldingGroundSlab() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeFoldingGround",
                Parameters = [
                    new() {
                        Id = "perimeter",
                        Values = [-0.36f, 0.015f, 0.26f, 0, 0.48f, 0.16f, 0.46f, 0.71f, 0.29f, 1.04f, -0.19f, 1.02f, -0.47f, 0.83f, -0.49f, 0.29f]
                    },
                    new() { Id = "thickness", Values = [0.38f] }
                ]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "folding_ground_slab",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() { Roles = ["terrain.slab"], Id = "layer_0", Surface = "stone", Pivot = [0, 0, 0], UseMatterSurface = true },
            new() {
                Roles = ["terrain.slab"],
                Id = "layer_1",
                Surface = "stone_strata",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.slab"],
                Id = "layer_2",
                Surface = "stone_ridge",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.scree"],
                Id = "chips_0",
                Surface = "stone_strata",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.scree"],
                Id = "chips_1",
                Surface = "stone_ridge",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            new() {
                Id = "bed",
                Part = 0,
                A = [0, -0.19f, 0],
                Footprint = new() {
                    Points = [
                        [-0.36f, 0.015f],
                        [0.26f, 0],
                        [0.48f, 0.16f],
                        [0.46f, 0.71f],
                        [0.29f, 1.04f],
                        [-0.19f, 1.02f],
                        [-0.47f, 0.83f],
                        [-0.49f, 0.29f]
                    ],
                    HalfThickness = 0.19f
                }
            }
        ],
        Controls = [],
        Motions = [],
    };
}
