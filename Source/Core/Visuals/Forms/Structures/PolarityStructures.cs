namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription PolarityPacket() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makePolarity",
                Parameters = [new() { Id = "length", Values = [1] }]
            },
            Connections = [
                new() {
                    Id = "wrapped_fins/leading_kernel",
                    Parent = "wrapped_fins",
                    Child = "leading_kernel",
                    Position = [0, 0.27f, 0.032f],
                    Detachable = true
                },
                new() {
                    Id = "wrapped_fins/trailing_kernel",
                    Parent = "wrapped_fins",
                    Child = "trailing_kernel",
                    Position = [0.055f, -0.31f, 0.045f],
                    Detachable = true
                }
            ],
            Changes = ["transform", "separate"]
        },
        ConformToGround = false,
        Id = "polarity_packet",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() { Roles = ["carrier.body"], Id = "wrapped_fins", Surface = "polarity_ink", Pivot = [0, 0, 0] },
            new() { Roles = ["carrier.core"], Id = "leading_kernel", Surface = "polarity_core", Pivot = [0, 0, 0] },
            new() { Roles = ["carrier.tail"], Id = "trailing_kernel", Surface = "polarity_depth", Pivot = [0, 0, 0] }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [],
        Controls = [],
        Motions = [],
    };

    internal static FormDescription PolarityReceiver() => new() {
        Structure = new() {
            Kind = "volume",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makePolarity",
                Parameters = [new() { Id = "angles", Values = [0.453786f, 2.199115f, 3.839724f, 5.480334f] }]
            },
            Connections = [
                new() {
                    Id = "outer_wall/folded_lining",
                    Parent = "outer_wall",
                    Child = "folded_lining",
                    Position = [0, 0, 0],
                    Detachable = true
                },
                new() {
                    Id = "folded_lining/settled_seed",
                    Parent = "folded_lining",
                    Child = "settled_seed",
                    Position = [0, 0, 0],
                    Detachable = true
                }
            ],
            Changes = ["transform", "separate"]
        },
        ConformToGround = false,
        Id = "polarity_receiver",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() { Roles = ["aura.body"], Id = "outer_wall", Surface = "polarity_pearl", Pivot = [0, 0, 0] },
            new() { Roles = ["aura.fold"], Id = "folded_lining", Surface = "polarity_gold", Pivot = [0, 0, 0] },
            new() { Roles = ["aura.core"], Id = "settled_seed", Surface = "polarity_core", Pivot = [0, 0, 0] }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [],
        Controls = [],
        Motions = [],
    };

    internal static FormDescription PolaritySeal() => new() {
        Structure = new() {
            Kind = "surface",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makePolarity",
                Parameters = [new() { Id = "radius", Values = [0.24f] }, new() { Id = "length", Values = [0.52f] }]
            },
            Connections = [
                new() {
                    Id = "junction_wall/junction_inlay",
                    Parent = "junction_wall",
                    Child = "junction_inlay",
                    Position = [0, 0, 0],
                    Detachable = true
                }
            ],
            Changes = ["transform", "separate"]
        },
        ConformToGround = false,
        Id = "polarity_seal",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() { Roles = ["junction.contact"], Id = "junction_wall", Surface = "polarity_pearl", Pivot = [0, 0, 0] },
            new() { Roles = ["junction.inlay"], Id = "junction_inlay", Surface = "polarity_depth", Pivot = [0, 0, 0] }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("junction", 0, [0, -0.26f, 0.04f], [0, 0.26f, 0.04f], 0.24f)],
        Controls = [],
        Motions = [],
    };

    internal static FormDescription PolaritySender() => new() {
        Structure = new() {
            Kind = "volume",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makePolarity",
                Parameters = [new() { Id = "angles", Values = [0.785398f, 2.303835f, 3.769911f, 4.921828f] }]
            },
            Connections = [
                new() {
                    Id = "outer_wall/folded_lining",
                    Parent = "outer_wall",
                    Child = "folded_lining",
                    Position = [0, 0, 0],
                    Detachable = true
                },
                new() {
                    Id = "folded_lining/settled_seed",
                    Parent = "folded_lining",
                    Child = "settled_seed",
                    Position = [0, 0, 0],
                    Detachable = true
                }
            ],
            Changes = ["transform", "separate"]
        },
        ConformToGround = false,
        Id = "polarity_sender",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() { Roles = ["aura.body"], Id = "outer_wall", Surface = "polarity_ink", Pivot = [0, 0, 0] },
            new() { Roles = ["aura.fold"], Id = "folded_lining", Surface = "polarity_depth", Pivot = [0, 0, 0] },
            new() { Roles = ["aura.core"], Id = "settled_seed", Surface = "polarity_depth", Pivot = [0, 0, 0] }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [],
        Controls = [],
        Motions = [],
    };
}
