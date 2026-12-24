namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription TalismanContactSeal() => new() {
        Structure = new() {
            Kind = "articulated",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeTalismanForms",
                Parameters = [
                    new() {
                        Id = "stamp",
                        Values = [-0.62f, -0.37f, -0.39f, -0.59f, 0.41f, -0.53f, 0.62f, -0.29f, 0.59f, 0.36f, 0.33f, 0.58f, -0.39f, 0.51f, -0.61f, 0.3f]
                    },
                    new() {
                        Id = "seal",
                        Values = [-0.32f, 0.28f, 0.27f, 0.28f, 0.29f, 0.05f, 0.02f, 0.04f, 0.03f, -0.1f, 0.31f, -0.1f, 0.3f, -0.31f, -0.29f, -0.3f, -0.28f, -0.08f, -0.1f, -0.07f, -0.11f, 0.07f, -0.32f, 0.07f]
                    }
                ]
            },
            Connections = [
                new() {
                    Id = "imprint/symbol",
                    Parent = "imprint",
                    Child = "symbol",
                    Position = [0, 0, 0.03f],
                    Detachable = false
                },
                new() {
                    Id = "imprint/ridge",
                    Parent = "imprint",
                    Child = "ridge",
                    Position = [0, 0.33f, 0.04f],
                    Detachable = false
                }
            ],
            Changes = ["transform"]
        },
        ConformToGround = false,
        Id = "talisman_contact_seal",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() { Roles = ["talisman.contact"], Id = "imprint", Surface = "talisman_imprint", Pivot = [0, 0, 0] },
            new() { Roles = ["talisman.symbol"], Id = "symbol", Surface = "talisman_paper", Pivot = [0, 0, 0] },
            new() { Roles = ["talisman.rim"], Id = "ridge", Surface = "talisman_fold", Pivot = [0, 0, 0] }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [],
        Controls = [],
        Motions = [],
    };

    internal static FormDescription TalismanFoldedLeaf() => new() {
        Structure = new() {
            Kind = "articulated",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeTalismanForms",
                Parameters = [
                    new() {
                        Id = "paper",
                        Values = [-0.36f, -0.51f, -0.16f, -0.64f, 0.23f, -0.61f, 0.37f, -0.43f, 0.34f, 0.53f, 0.19f, 0.63f, -0.32f, 0.59f]
                    },
                    new() { Id = "fold", Values = [-0.33f, 0.56f, 0.18f, 0.6f, 0.35f, 0.49f, 0.17f, 0.31f, -0.08f, 0.36f] },
                    new() {
                        Id = "seal",
                        Values = [-0.32f, 0.28f, 0.27f, 0.28f, 0.29f, 0.05f, 0.02f, 0.04f, 0.03f, -0.1f, 0.31f, -0.1f, 0.3f, -0.31f, -0.29f, -0.3f, -0.28f, -0.08f, -0.1f, -0.07f, -0.11f, 0.07f, -0.32f, 0.07f]
                    }
                ]
            },
            Connections = [
                new() { Id = "paper/fold", Parent = "paper", Child = "fold", Position = [0, 0.37f, 0], Detachable = false },
                new() { Id = "paper/ink", Parent = "paper", Child = "ink", Position = [0, 0, 0.047f], Detachable = false }
            ],
            Changes = ["transform"]
        },
        ConformToGround = false,
        Id = "talisman_folded_leaf",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() { Roles = ["talisman.body"], Id = "paper", Surface = "talisman_paper", Pivot = [0, 0, 0] },
            new() { Roles = ["talisman.fold"], Id = "fold", Surface = "talisman_fold", Pivot = [0, 0, 0] },
            new() { Roles = ["talisman.symbol"], Id = "ink", Surface = "talisman_ink", Pivot = [0, 0, 0] }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("paper", 0, [0, -0.27f, 0], [0, 0.25f, 0], 0.33f)],
        Controls = [],
        Motions = [],
    };
}
