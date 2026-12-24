namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription SoulPactSeal() => new() {
        Structure = new() {
            Kind = "articulated",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeSoulPactSeal",
                Parameters = [
                    new() {
                        Id = "outline",
                        Values = [-0.88f, 0, -0.58f, -0.36f, -0.2f, -0.55f, 0.2f, -0.55f, 0.58f, -0.36f, 0.88f, 0, 0.58f, 0.36f, 0.2f, 0.55f, -0.2f, 0.55f, -0.58f, 0.36f]
                    },
                    new() {
                        Id = "heart",
                        Values = [-0.57f, 0, -0.24f, -0.1f, -0.09f, -0.26f, 0.09f, -0.26f, 0.24f, -0.1f, 0.57f, 0, 0.24f, 0.1f, 0.09f, 0.26f, -0.09f, 0.26f, -0.24f, 0.1f]
                    }
                ]
            },
            Connections = [new() { Id = "case/heart", Parent = "case", Child = "heart", Position = [0, 0, 0.14f], Detachable = false }],
            Changes = ["transform"]
        },
        ConformToGround = false,
        Id = "soul_pact_seal",
        Forward = [1, 0, 0],
        Up = [0, 0, 1],
        Parts = [
            new() { Roles = ["pact.anchor"], Id = "case", Surface = "soul_seal_rim", Pivot = [0, 0, 0] },
            new() { Roles = ["pact.burden"], Id = "heart", Surface = "soul_seal_glass", Pivot = [0, 0, 0] }
        ],
        Anchors = [Socket("chain", 0, [0, 0, 0], [1, 0, 0])],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [],
        Controls = [],
        Motions = [],
    };
}
