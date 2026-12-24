namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription MaterialHandoff() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() { Source = nameof(ActionStructures), Entry = "makeHandoff", Parameters = [new() { Id = "width", Values = [2] }] },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "material_handoff",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["joint.release"],
                Id = "outgoing",
                Surface = "five_shale",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["joint.receive"],
                Id = "incoming",
                Surface = "solar_gold",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [],
        Controls = [],
        Motions = [],
    };
}
