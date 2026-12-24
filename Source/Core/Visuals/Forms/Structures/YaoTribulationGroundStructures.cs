namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription YaoTribulationGround() => new() {
        Id = "yao_tribulation_ground",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        ConformToGround = true,
        Parts = [
            new() {
                Id = "crest",
                Surface = "thunder_corona",
                Roles = ["impact.volume"],
                Pivot = [0, 0, 0],
                Control = "crest"
            }
        ],
        Anchors = [],
        Contacts = [
            new() {
                Id = "ground",
                Part = 0,
                A = [0, 0, 0.1f],
                AControl = "crest",
                Sector = new() { Radius = 2.5f, Angle = 360, Direction = 0, HalfThickness = 0.14f }
            }
        ],
        Controls = [
            new() {
                Id = "crest",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-2.5f, -2.5f, 0.025f],
                Maximum = [2.5f, 2.5f, 0.58f]
            }
        ],
        Motions = [],
        Structure = new() {
            Kind = "surface",
            UnitInTiles = 1,
            Generation = new() { Source = nameof(ActionStructures), Entry = "explicit-definition" },
            Changes = ["transform", "ground"]
        },
    };
}
