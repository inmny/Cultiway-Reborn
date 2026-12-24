namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription TerrainLoweredSteps() => new() {
        Structure = new() {
            Kind = "volume",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeTerrainChanges",
                Parameters = [
                    new() { Id = "width", Values = [0.95f] },
                    new() { Id = "layers", Values = [3] },
                    new() { Id = "height", Values = [0.3f] }
                ]
            },
            Changes = ["transform"]
        },
        ConformToGround = false,
        Id = "terrain_lowered_steps",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() { Roles = ["ground.surface"], Id = "ledge_0", Surface = "stone_ridge", Pivot = [0, 0, 0] },
            new() { Roles = ["ground.surface"], Id = "ledge_1", Surface = "stone_ridge", Pivot = [0, 0, 0] },
            new() { Roles = ["ground.surface"], Id = "ledge_2", Surface = "stone_ridge", Pivot = [0, 0, 0] }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [],
        Controls = [],
        Motions = [],
    };

    internal static FormDescription TerrainRaisedSlab() => new() {
        Structure = new() {
            Kind = "volume",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeTerrainChanges",
                Parameters = [
                    new() { Id = "width", Values = [0.96f] },
                    new() { Id = "layers", Values = [2] },
                    new() { Id = "height", Values = [0.32f] }
                ]
            },
            Changes = ["transform"]
        },
        ConformToGround = false,
        Id = "terrain_raised_slab",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() { Roles = ["ground.surface"], Id = "bed", Surface = "stone_ridge", Pivot = [0, 0, 0] },
            new() { Roles = ["ground.surface"], Id = "crown", Surface = "stone", Pivot = [0, 0, 0] }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [],
        Controls = [],
        Motions = [],
    };
}
