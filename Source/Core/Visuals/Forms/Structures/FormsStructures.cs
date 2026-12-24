namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription Hand() => new() {
        Structure = new() {
            Kind = "articulated",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "hand",
                Parameters = [
                    new() { Id = "fingers", Values = [5] },
                    new() { Id = "palmDepth", Values = [0.025f] },
                    new() {
                        Id = "joints",
                        Values = [-0.031f, 0.041f, 0, -0.031f, 0.0773f, 0, -0.01f, 0.041f, 0, -0.01f, 0.08555f, 0, 0.011f, 0.041f, 0, 0.011f, 0.0817f, 0, 0.032f, 0.041f, 0, 0.032f, 0.07125f, 0, -0.052f, -0.005f, 0, -0.052f, 0.0225f, 0]
                    }
                ]
            },
            Connections = [
                new() {
                    Id = "palm/finger_0_0",
                    Parent = "palm",
                    Child = "finger_0_0",
                    Position = [-0.031f, 0.041f, 0],
                    Detachable = true
                },
                new() {
                    Id = "finger_0_0/finger_0_1",
                    Parent = "finger_0_0",
                    Child = "finger_0_1",
                    Position = [-0.031f, 0.0773f, 0],
                    Detachable = true
                },
                new() {
                    Id = "palm/finger_1_0",
                    Parent = "palm",
                    Child = "finger_1_0",
                    Position = [-0.01f, 0.041f, 0],
                    Detachable = true
                },
                new() {
                    Id = "finger_1_0/finger_1_1",
                    Parent = "finger_1_0",
                    Child = "finger_1_1",
                    Position = [-0.01f, 0.08555f, 0],
                    Detachable = true
                },
                new() {
                    Id = "palm/finger_2_0",
                    Parent = "palm",
                    Child = "finger_2_0",
                    Position = [0.011f, 0.041f, 0],
                    Detachable = true
                },
                new() {
                    Id = "finger_2_0/finger_2_1",
                    Parent = "finger_2_0",
                    Child = "finger_2_1",
                    Position = [0.011f, 0.0817f, 0],
                    Detachable = true
                },
                new() {
                    Id = "palm/finger_3_0",
                    Parent = "palm",
                    Child = "finger_3_0",
                    Position = [0.032f, 0.041f, 0],
                    Detachable = true
                },
                new() {
                    Id = "finger_3_0/finger_3_1",
                    Parent = "finger_3_0",
                    Child = "finger_3_1",
                    Position = [0.032f, 0.07125f, 0],
                    Detachable = true
                },
                new() {
                    Id = "palm/finger_4_0",
                    Parent = "palm",
                    Child = "finger_4_0",
                    Position = [-0.052f, -0.005f, 0],
                    Detachable = true
                },
                new() {
                    Id = "finger_4_0/finger_4_1",
                    Parent = "finger_4_0",
                    Child = "finger_4_1",
                    Position = [-0.052f, 0.0225f, 0],
                    Detachable = true
                }
            ],
            Changes = ["transform", "material", "separate"]
        },
        ConformToGround = false,
        Id = "hand",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() { Roles = ["body.palm"], Id = "palm", Surface = "skin", Pivot = [0, 0, 0], UseMatterSurface = true },
            new() {
                Roles = ["body.finger"],
                Id = "finger_0_0",
                Surface = "skin",
                Pivot = [-0.031f, 0.041f, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["body.finger"],
                Id = "finger_0_1",
                Surface = "skin",
                Pivot = [-0.031f, 0.0773f, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["body.finger"],
                Id = "finger_1_0",
                Surface = "skin",
                Pivot = [-0.01f, 0.041f, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["body.finger"],
                Id = "finger_1_1",
                Surface = "skin",
                Pivot = [-0.01f, 0.08555f, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["body.finger"],
                Id = "finger_2_0",
                Surface = "skin",
                Pivot = [0.011f, 0.041f, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["body.finger"],
                Id = "finger_2_1",
                Surface = "skin",
                Pivot = [0.011f, 0.0817f, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["body.finger"],
                Id = "finger_3_0",
                Surface = "skin",
                Pivot = [0.032f, 0.041f, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["body.finger"],
                Id = "finger_3_1",
                Surface = "skin",
                Pivot = [0.032f, 0.07125f, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["body.finger"],
                Id = "finger_4_0",
                Surface = "skin",
                Pivot = [-0.052f, -0.005f, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["body.finger"],
                Id = "finger_4_1",
                Surface = "skin",
                Pivot = [-0.052f, 0.0225f, 0],
                UseMatterSurface = true
            }
        ],
        Anchors = [
            Socket("finger_0", 2, [-0.031f, 0.107f, 0], [0, 1, 0]),
            Socket("finger_1", 4, [-0.01f, 0.122f, 0], [0, 1, 0]),
            Socket("finger_2", 6, [0.011f, 0.115f, 0], [0, 1, 0]),
            Socket("finger_3", 8, [0.032f, 0.096f, 0], [0, 1, 0]),
            Socket("finger_4", 10, [-0.052f, 0.045f, 0], [0, 1, 0]),
            Socket("wrist", 0, [0, -0.04f, 0], [0, 1, 0]),
            Socket("grip", 0, [0, 0.02f, -0.025f], [1, 0, 0])
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("palm", 0, [0, -0.015f, 0.01f], [0, 0.067f, 0.01f], 0.042f)],
        Controls = [],
        Motions = [],
    };

    internal static FormDescription Limb() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "limb",
                Parameters = [new() { Id = "length", Values = [1] }, new() { Id = "sides", Values = [16] }]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "limb",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [new() { Roles = ["body.limb"], Id = "segment", Surface = "skin", Pivot = [0, 0, 0], UseMatterSurface = true }],
        Anchors = [Socket("start", 0, [0, 0, 0], [0, 0, 1]), Socket("end", 0, [0, 0, 1], [0, 0, 1])],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [],
        Controls = [],
        Motions = [],
    };
}
