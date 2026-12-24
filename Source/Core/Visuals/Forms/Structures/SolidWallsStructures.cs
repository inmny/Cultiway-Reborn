namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription IceWall() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "surface",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeIceWall",
                Parameters = [
                    new() { Id = "count", Values = [11] },
                    new() { Id = "spacing", Values = [0.44f] },
                    new() { Id = "sides", Values = [8] }
                ]
            },
            Changes = ["transform", "material", "ground"]
        },
        ConformToGround = true,
        Id = "ice_wall",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["terrain.wall", "barrier.face", "crystal.body"],
                Id = "crystal_0",
                Surface = "ice",
                Pivot = [-2.2f, 0, 0],
                Control = "crystal_0",
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "crystal.body"],
                Id = "crystal_1",
                Surface = "ice",
                Pivot = [-1.76f, 0, 0],
                Control = "crystal_1",
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "crystal.body"],
                Id = "crystal_2",
                Surface = "ice",
                Pivot = [-1.32f, 0, 0],
                Control = "crystal_2",
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "crystal.body"],
                Id = "crystal_3",
                Surface = "ice",
                Pivot = [-0.88f, 0, 0],
                Control = "crystal_3",
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "crystal.body"],
                Id = "crystal_4",
                Surface = "ice",
                Pivot = [-0.44f, 0, 0],
                Control = "crystal_4",
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "crystal.body"],
                Id = "crystal_5",
                Surface = "ice",
                Pivot = [0, 0, 0],
                Control = "crystal_5",
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "crystal.body"],
                Id = "crystal_6",
                Surface = "ice",
                Pivot = [0.44f, 0, 0],
                Control = "crystal_6",
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "crystal.body"],
                Id = "crystal_7",
                Surface = "ice",
                Pivot = [0.88f, 0, 0],
                Control = "crystal_7",
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "crystal.body"],
                Id = "crystal_8",
                Surface = "ice",
                Pivot = [1.32f, 0, 0],
                Control = "crystal_8",
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "crystal.body"],
                Id = "crystal_9",
                Surface = "ice",
                Pivot = [1.76f, 0, 0],
                Control = "crystal_9",
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "crystal.body"],
                Id = "crystal_10",
                Surface = "ice",
                Pivot = [2.2f, 0, 0],
                Control = "crystal_10",
                UseMatterSurface = true
            }
        ],
        Anchors = [
            new() {
                BuildAt = 0,
                Id = "left",
                Part = 0,
                Position = [-2.2f, 0, 0],
                Direction = [0, 0, 1],
                Control = "crystal_0"
            },
            new() {
                BuildAt = 0,
                Id = "right",
                Part = 10,
                Position = [2.2f, 0, 0],
                Direction = [0, 0, 1],
                Control = "crystal_10"
            },
            new() {
                BuildAt = 0,
                Id = "crest",
                Part = 5,
                Position = [0, 0, 2.1f],
                Direction = [0, 0, 1],
                Control = "crystal_5"
            }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("crystal_0", 0, [-2.19f, 0, 0.25f], [-2.2f, 0, 1.3179113f], 0.265f, "crystal_0", "crystal_0"),
            Strike("crystal_1", 1, [-1.75f, 0, 0.25f], [-1.6664832f, 0, 1.3831095f], 0.265f, "crystal_1", "crystal_1"),
            Strike("crystal_2", 2, [-1.31f, 0, 0.25f], [-1.3391562f, 0, 1.0994558f], 0.265f, "crystal_2", "crystal_2"),
            Strike("crystal_3", 3, [-0.87f, 0, 0.25f], [-0.963365f, 0, 1.3206605f], 0.265f, "crystal_3", "crystal_3"),
            Strike("crystal_4", 4, [-0.43f, 0, 0.25f], [-0.3934759f, 0, 1.3809655f], 0.265f, "crystal_4", "crystal_4"),
            Strike("crystal_5", 5, [0.01f, 0, 0.25f], [0.059825085f, 0, 1.0988714f], 0.265f, "crystal_5", "crystal_5"),
            Strike("crystal_6", 6, [0.45f, 0, 0.25f], [0.3768493f, 0, 1.3233947f], 0.265f, "crystal_6", "crystal_6"),
            Strike("crystal_7", 7, [0.89f, 0, 0.25f], [0.82188994f, 0, 1.3787894f], 0.265f, "crystal_7", "crystal_7"),
            Strike("crystal_8", 8, [1.33f, 0, 0.25f], [1.3843396f, 0, 1.0983344f], 0.265f, "crystal_8", "crystal_8"),
            Strike("crystal_9", 9, [1.77f, 0, 0.25f], [1.795872f, 0, 1.3261129f], 0.265f, "crystal_9", "crystal_9"),
            Strike("crystal_10", 10, [2.21f, 0, 0.25f], [2.1097653f, 0, 1.3765817f], 0.265f, "crystal_10", "crystal_10")
        ],
        Controls = [
            new() {
                Id = "crystal_0",
                Parent = "",
                Position = [-2.2f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-2.56f, -0.342f, -0.06f],
                Maximum = [-1.84f, 0.342f, 1.996835f]
            },
            new() {
                Id = "crystal_1",
                Parent = "",
                Position = [-1.76f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-2.117848f, -0.339956f, -0.06f],
                Maximum = [-1.399137f, 0.339956f, 2.09562f]
            },
            new() {
                Id = "crystal_2",
                Parent = "",
                Position = [-1.32f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.677488f, -0.339613f, -0.06f],
                Maximum = [-0.962512f, 0.339613f, 1.665842f]
            },
            new() {
                Id = "crystal_3",
                Parent = "",
                Position = [-0.88f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.239939f, -0.341942f, -0.06f],
                Maximum = [-0.520061f, 0.341942f, 2.001001f]
            },
            new() {
                Id = "crystal_4",
                Parent = "",
                Position = [-0.44f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.798259f, -0.340346f, -0.06f],
                Maximum = [-0.081741f, 0.340346f, 2.092372f]
            },
            new() {
                Id = "crystal_5",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.357206f, -0.339346f, -0.06f],
                Maximum = [0.357206f, 0.339346f, 1.664957f]
            },
            new() {
                Id = "crystal_6",
                Parent = "",
                Position = [0.44f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [0.080237f, -0.341774f, -0.06f],
                Maximum = [0.799763f, 0.341774f, 2.005143f]
            },
            new() {
                Id = "crystal_7",
                Parent = "",
                Position = [0.88f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [0.521312f, -0.340753f, -0.06f],
                Maximum = [1.238688f, 0.340753f, 2.089075f]
            },
            new() {
                Id = "crystal_8",
                Parent = "",
                Position = [1.32f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [0.962973f, -0.339175f, -0.06f],
                Maximum = [1.677027f, 0.339175f, 1.664143f]
            },
            new() {
                Id = "crystal_9",
                Parent = "",
                Position = [1.76f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [1.400517f, -0.341509f, -0.06f],
                Maximum = [2.119483f, 0.341509f, 2.009262f]
            },
            new() {
                Id = "crystal_10",
                Parent = "",
                Position = [2.2f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [1.840293f, -0.341145f, -0.06f],
                Maximum = [2.5591f, 0.341145f, 2.08573f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription IceWallClear() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "surface",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeIceWall",
                Parameters = [
                    new() { Id = "count", Values = [11] },
                    new() { Id = "spacing", Values = [0.44f] },
                    new() { Id = "sides", Values = [8] }
                ]
            },
            Changes = ["transform", "material", "motion", "ground", "build"]
        },
        ConformToGround = true,
        Id = "ice_wall_clear",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["terrain.wall", "barrier.face", "crystal.body"],
                Id = "crystal_0",
                Surface = "shared_clear_ice",
                Pivot = [-2.2f, 0, 0],
                Skin = true,
                HasBuildData = true,
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "crystal.body"],
                Id = "crystal_1",
                Surface = "shared_clear_ice",
                Pivot = [-1.76f, 0, 0],
                Skin = true,
                HasBuildData = true,
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "crystal.body"],
                Id = "crystal_2",
                Surface = "shared_clear_ice",
                Pivot = [-1.32f, 0, 0],
                Skin = true,
                HasBuildData = true,
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "crystal.body"],
                Id = "crystal_3",
                Surface = "shared_clear_ice",
                Pivot = [-0.88f, 0, 0],
                Skin = true,
                HasBuildData = true,
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "crystal.body"],
                Id = "crystal_4",
                Surface = "shared_clear_ice",
                Pivot = [-0.44f, 0, 0],
                Skin = true,
                HasBuildData = true,
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "crystal.body"],
                Id = "crystal_5",
                Surface = "shared_clear_ice",
                Pivot = [0, 0, 0],
                Skin = true,
                HasBuildData = true,
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "crystal.body"],
                Id = "crystal_6",
                Surface = "shared_clear_ice",
                Pivot = [0.44f, 0, 0],
                Skin = true,
                HasBuildData = true,
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "crystal.body"],
                Id = "crystal_7",
                Surface = "shared_clear_ice",
                Pivot = [0.88f, 0, 0],
                Skin = true,
                HasBuildData = true,
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "crystal.body"],
                Id = "crystal_8",
                Surface = "shared_clear_ice",
                Pivot = [1.32f, 0, 0],
                Skin = true,
                HasBuildData = true,
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "crystal.body"],
                Id = "crystal_9",
                Surface = "shared_clear_ice",
                Pivot = [1.76f, 0, 0],
                Skin = true,
                HasBuildData = true,
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "crystal.body"],
                Id = "crystal_10",
                Surface = "shared_clear_ice",
                Pivot = [2.2f, 0, 0],
                Skin = true,
                HasBuildData = true,
                UseMatterSurface = true
            }
        ],
        Anchors = [
            new() {
                BuildAt = 0,
                Id = "left",
                Part = 0,
                Position = [-2.2f, 0, 0],
                Direction = [0, 0, 1],
                Control = "crystal_0"
            },
            new() {
                BuildAt = 0,
                Id = "right",
                Part = 10,
                Position = [2.2f, 0, 0],
                Direction = [0, 0, 1],
                Control = "crystal_10"
            },
            new() {
                BuildAt = 0,
                Id = "crest",
                Part = 5,
                Position = [0, 0, 2.1f],
                Direction = [0, 0, 1],
                Control = "crystal_5"
            }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            new() {
                BuildRange = [0.51f, 0.86869f],
                BuildAlong = true,
                Id = "crystal_0",
                Part = 0,
                A = [-2.19f, 0, 0.25f],
                B = [-2.2f, 0, 1.3179113f],
                Radius = 0.265f,
                HeldMatter = "",
                AControl = "crystal_0",
                BControl = "crystal_0"
            },
            new() {
                BuildRange = [0.418f, 0.85081995f],
                BuildAlong = true,
                Id = "crystal_1",
                Part = 1,
                A = [-1.75f, 0, 0.25f],
                B = [-1.6664832f, 0, 1.3831095f],
                Radius = 0.265f,
                HeldMatter = "",
                AControl = "crystal_1",
                BControl = "crystal_1"
            },
            new() {
                BuildRange = [0.326f, 0.83599687f],
                BuildAlong = true,
                Id = "crystal_2",
                Part = 2,
                A = [-1.31f, 0, 0.25f],
                B = [-1.3391562f, 0, 1.0994558f],
                Radius = 0.265f,
                HeldMatter = "",
                AControl = "crystal_2",
                BControl = "crystal_2"
            },
            new() {
                BuildRange = [0.234f, 0.8242209f],
                BuildAlong = true,
                Id = "crystal_3",
                Part = 3,
                A = [-0.87f, 0, 0.25f],
                B = [-0.963365f, 0, 1.3206605f],
                Radius = 0.265f,
                HeldMatter = "",
                AControl = "crystal_3",
                BControl = "crystal_3"
            },
            new() {
                BuildRange = [0.142f, 0.8154919f],
                BuildAlong = true,
                Id = "crystal_4",
                Part = 4,
                A = [-0.43f, 0, 0.25f],
                B = [-0.3934759f, 0, 1.3809655f],
                Radius = 0.265f,
                HeldMatter = "",
                AControl = "crystal_4",
                BControl = "crystal_4"
            },
            new() {
                BuildRange = [0.05f, 0.80981f],
                BuildAlong = true,
                Id = "crystal_5",
                Part = 5,
                A = [0.01f, 0, 0.25f],
                B = [0.059825085f, 0, 1.0988714f],
                Radius = 0.265f,
                HeldMatter = "",
                AControl = "crystal_5",
                BControl = "crystal_5"
            },
            new() {
                BuildRange = [0.142f, 0.8154919f],
                BuildAlong = true,
                Id = "crystal_6",
                Part = 6,
                A = [0.45f, 0, 0.25f],
                B = [0.3768493f, 0, 1.3233947f],
                Radius = 0.265f,
                HeldMatter = "",
                AControl = "crystal_6",
                BControl = "crystal_6"
            },
            new() {
                BuildRange = [0.234f, 0.8242209f],
                BuildAlong = true,
                Id = "crystal_7",
                Part = 7,
                A = [0.89f, 0, 0.25f],
                B = [0.82188994f, 0, 1.3787894f],
                Radius = 0.265f,
                HeldMatter = "",
                AControl = "crystal_7",
                BControl = "crystal_7"
            },
            new() {
                BuildRange = [0.326f, 0.83599687f],
                BuildAlong = true,
                Id = "crystal_8",
                Part = 8,
                A = [1.33f, 0, 0.25f],
                B = [1.3843396f, 0, 1.0983344f],
                Radius = 0.265f,
                HeldMatter = "",
                AControl = "crystal_8",
                BControl = "crystal_8"
            },
            new() {
                BuildRange = [0.418f, 0.85081995f],
                BuildAlong = true,
                Id = "crystal_9",
                Part = 9,
                A = [1.77f, 0, 0.25f],
                B = [1.795872f, 0, 1.3261129f],
                Radius = 0.265f,
                HeldMatter = "",
                AControl = "crystal_9",
                BControl = "crystal_9"
            },
            new() {
                BuildRange = [0.51f, 0.86869f],
                BuildAlong = true,
                Id = "crystal_10",
                Part = 10,
                A = [2.21f, 0, 0.25f],
                B = [2.1097653f, 0, 1.3765817f],
                Radius = 0.265f,
                HeldMatter = "",
                AControl = "crystal_10",
                BControl = "crystal_10"
            }
        ],
        Controls = [
            new() {
                Id = "crystal_0",
                Parent = "",
                Position = [-2.2f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-2.56f, -0.342f, -0.06f],
                Maximum = [-1.84f, 0.342f, 1.996835f]
            },
            new() {
                Id = "crystal_1",
                Parent = "",
                Position = [-1.76f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-2.117848f, -0.339956f, -0.06f],
                Maximum = [-1.399137f, 0.339956f, 2.09562f]
            },
            new() {
                Id = "crystal_2",
                Parent = "",
                Position = [-1.32f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.677488f, -0.339613f, -0.06f],
                Maximum = [-0.962512f, 0.339613f, 1.665842f]
            },
            new() {
                Id = "crystal_3",
                Parent = "",
                Position = [-0.88f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.239939f, -0.341942f, -0.06f],
                Maximum = [-0.520061f, 0.341942f, 2.001001f]
            },
            new() {
                Id = "crystal_4",
                Parent = "",
                Position = [-0.44f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.798259f, -0.340346f, -0.06f],
                Maximum = [-0.081741f, 0.340346f, 2.092372f]
            },
            new() {
                Id = "crystal_5",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.357206f, -0.339346f, -0.06f],
                Maximum = [0.357206f, 0.339346f, 1.664957f]
            },
            new() {
                Id = "crystal_6",
                Parent = "",
                Position = [0.44f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [0.080237f, -0.341774f, -0.06f],
                Maximum = [0.799763f, 0.341774f, 2.005143f]
            },
            new() {
                Id = "crystal_7",
                Parent = "",
                Position = [0.88f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [0.521312f, -0.340753f, -0.06f],
                Maximum = [1.238688f, 0.340753f, 2.089075f]
            },
            new() {
                Id = "crystal_8",
                Parent = "",
                Position = [1.32f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [0.962973f, -0.339175f, -0.06f],
                Maximum = [1.677027f, 0.339175f, 1.664143f]
            },
            new() {
                Id = "crystal_9",
                Parent = "",
                Position = [1.76f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [1.400517f, -0.341509f, -0.06f],
                Maximum = [2.119483f, 0.341509f, 2.009262f]
            },
            new() {
                Id = "crystal_10",
                Parent = "",
                Position = [2.2f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [1.840293f, -0.341145f, -0.06f],
                Maximum = [2.5591f, 0.341145f, 2.08573f]
            }
        ],
        Motions = [
            new() {
                Id = "form",
                Duration = 0.48f,
                Loop = false,
                Keys = [
                    Key(0, 0, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.015f, 0.002869f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.03f, 0.01123f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.045f, 0.024719f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.06f, 0.042969f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.075f, 0.065613f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.09f, 0.092285f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.105f, 0.12262f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.12f, 0.15625f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.135f, 0.19281f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.15f, 0.231934f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.165f, 0.273254f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.18f, 0.316406f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.195f, 0.361023f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.21f, 0.406738f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.225f, 0.453186f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.24f, 0.5f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.255f, 0.546814f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.27f, 0.593262f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.285f, 0.638977f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.3f, 0.683594f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.315f, 0.726746f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.33f, 0.768066f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.345f, 0.80719f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.36f, 0.84375f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.375f, 0.87738f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.39f, 0.907715f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.405f, 0.934387f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.42f, 0.957031f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.435f, 0.975281f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.45f, 0.98877f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.465f, 0.997131f, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.48f, 1, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1])
                ],
                Markers = [new() { Id = "ready", At = 0.48f }]
            }
        ],
    };

    internal static FormDescription WoodWall() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "branch",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeWoodWall",
                Parameters = [
                    new() { Id = "count", Values = [11] },
                    new() { Id = "spacing", Values = [0.44f] },
                    new() { Id = "sides", Values = [12] },
                    new() { Id = "bindings", Values = [2] }
                ]
            },
            Connections = [
                new() {
                    Id = "root_0/root_1",
                    Parent = "root_0",
                    Child = "root_1",
                    Position = [-1.98f, 0, 0.26f],
                    Detachable = true
                },
                new() {
                    Id = "root_1/root_2",
                    Parent = "root_1",
                    Child = "root_2",
                    Position = [-1.54f, 0, 0.26f],
                    Detachable = true
                },
                new() {
                    Id = "root_2/root_3",
                    Parent = "root_2",
                    Child = "root_3",
                    Position = [-1.1f, 0, 0.26f],
                    Detachable = true
                },
                new() {
                    Id = "root_3/root_4",
                    Parent = "root_3",
                    Child = "root_4",
                    Position = [-0.66f, 0, 0.26f],
                    Detachable = true
                },
                new() {
                    Id = "root_4/root_5",
                    Parent = "root_4",
                    Child = "root_5",
                    Position = [-0.22f, 0, 0.26f],
                    Detachable = true
                },
                new() {
                    Id = "root_5/root_6",
                    Parent = "root_5",
                    Child = "root_6",
                    Position = [0.22f, 0, 0.26f],
                    Detachable = true
                },
                new() {
                    Id = "root_6/root_7",
                    Parent = "root_6",
                    Child = "root_7",
                    Position = [0.66f, 0, 0.26f],
                    Detachable = true
                },
                new() {
                    Id = "root_7/root_8",
                    Parent = "root_7",
                    Child = "root_8",
                    Position = [1.1f, 0, 0.26f],
                    Detachable = true
                },
                new() {
                    Id = "root_8/root_9",
                    Parent = "root_8",
                    Child = "root_9",
                    Position = [1.54f, 0, 0.26f],
                    Detachable = true
                },
                new() {
                    Id = "root_9/root_10",
                    Parent = "root_9",
                    Child = "root_10",
                    Position = [1.98f, 0, 0.26f],
                    Detachable = true
                },
                new() {
                    Id = "root_5/binding_0",
                    Parent = "root_5",
                    Child = "binding_0",
                    Position = [0, 0.2f, 0.69f],
                    Detachable = true
                },
                new() {
                    Id = "root_5/binding_1",
                    Parent = "root_5",
                    Child = "binding_1",
                    Position = [0, -0.2f, 0.7737483f],
                    Detachable = true
                },
                new() {
                    Id = "root_1/crown_1",
                    Parent = "root_1",
                    Child = "crown_1",
                    Position = [-1.8634462f, -0.11498573f, 1.6742269f],
                    Detachable = true
                },
                new() {
                    Id = "crown_1/crown_1_leaf",
                    Parent = "crown_1",
                    Child = "crown_1_leaf",
                    Position = [-1.7634462f, 0.045014273f, 1.934227f],
                    Detachable = true
                },
                new() {
                    Id = "root_4/crown_4",
                    Parent = "root_4",
                    Child = "crown_4",
                    Position = [-0.33504435f, 0.07228467f, 1.7178702f],
                    Detachable = true
                },
                new() {
                    Id = "crown_4/crown_4_leaf",
                    Parent = "crown_4",
                    Child = "crown_4_leaf",
                    Position = [-0.43504438f, -0.08771533f, 1.9778702f],
                    Detachable = true
                },
                new() {
                    Id = "root_7/crown_7",
                    Parent = "root_7",
                    Child = "crown_7",
                    Position = [0.7934237f, 0.059030548f, 1.631559f],
                    Detachable = true
                },
                new() {
                    Id = "crown_7/crown_7_leaf",
                    Parent = "crown_7",
                    Child = "crown_7_leaf",
                    Position = [0.8934237f, 0.21903054f, 1.891559f],
                    Detachable = true
                },
                new() {
                    Id = "root_9/crown_9",
                    Parent = "root_9",
                    Child = "crown_9",
                    Position = [1.7071129f, -0.033938326f, 1.3893145f],
                    Detachable = true
                },
                new() {
                    Id = "crown_9/crown_9_leaf",
                    Parent = "crown_9",
                    Child = "crown_9_leaf",
                    Position = [1.8071129f, 0.12606168f, 1.6493145f],
                    Detachable = true
                }
            ],
            Changes = ["transform", "material", "separate", "motion", "ground", "build"]
        },
        ConformToGround = true,
        Id = "wood_wall",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["terrain.wall", "barrier.face", "root.body"],
                Id = "root_0",
                Surface = "wood",
                Pivot = [-2.2f, 0, 0],
                Control = "root_0",
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "root.body"],
                Id = "root_1",
                Surface = "wood",
                Pivot = [-1.76f, 0, 0],
                Control = "root_1",
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "root.body"],
                Id = "root_2",
                Surface = "wood",
                Pivot = [-1.32f, 0, 0],
                Control = "root_2",
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "root.body"],
                Id = "root_3",
                Surface = "wood",
                Pivot = [-0.88f, 0, 0],
                Control = "root_3",
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "root.body"],
                Id = "root_4",
                Surface = "wood",
                Pivot = [-0.44f, 0, 0],
                Control = "root_4",
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "root.body"],
                Id = "root_5",
                Surface = "wood",
                Pivot = [0, 0, 0],
                Control = "root_5",
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "root.body"],
                Id = "root_6",
                Surface = "wood",
                Pivot = [0.44f, 0, 0],
                Control = "root_6",
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "root.body"],
                Id = "root_7",
                Surface = "wood",
                Pivot = [0.88f, 0, 0],
                Control = "root_7",
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "root.body"],
                Id = "root_8",
                Surface = "wood",
                Pivot = [1.32f, 0, 0],
                Control = "root_8",
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "root.body"],
                Id = "root_9",
                Surface = "wood",
                Pivot = [1.76f, 0, 0],
                Control = "root_9",
                UseMatterSurface = true
            },
            new() {
                Roles = ["terrain.wall", "barrier.face", "root.body"],
                Id = "root_10",
                Surface = "wood",
                Pivot = [2.2f, 0, 0],
                Control = "root_10",
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.binding"],
                Id = "binding_0",
                Surface = "wood",
                Pivot = [0, 0.2f, 0.69f],
                Skin = true,
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.binding"],
                Id = "binding_1",
                Surface = "wood",
                Pivot = [0, -0.2f, 0.7737483f],
                Skin = true,
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.shoot"],
                Id = "crown_1",
                Surface = "wood",
                Pivot = [-1.8634462f, -0.11498573f, 1.6742269f],
                Skin = true,
                HasBuildData = true,
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.leaf"],
                Id = "crown_1_leaf",
                Surface = "wood_leaf",
                Pivot = [-1.8634462f, -0.11498573f, 1.6742269f],
                Skin = true,
                HasBuildData = true,
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.shoot"],
                Id = "crown_4",
                Surface = "wood",
                Pivot = [-0.33504435f, 0.07228467f, 1.7178702f],
                Skin = true,
                HasBuildData = true,
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.leaf"],
                Id = "crown_4_leaf",
                Surface = "wood_leaf",
                Pivot = [-0.33504435f, 0.07228467f, 1.7178702f],
                Skin = true,
                HasBuildData = true,
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.shoot"],
                Id = "crown_7",
                Surface = "wood",
                Pivot = [0.7934237f, 0.059030548f, 1.631559f],
                Skin = true,
                HasBuildData = true,
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.leaf"],
                Id = "crown_7_leaf",
                Surface = "wood_leaf",
                Pivot = [0.7934237f, 0.059030548f, 1.631559f],
                Skin = true,
                HasBuildData = true,
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.shoot"],
                Id = "crown_9",
                Surface = "wood",
                Pivot = [1.7071129f, -0.033938326f, 1.3893145f],
                Skin = true,
                HasBuildData = true,
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.leaf"],
                Id = "crown_9_leaf",
                Surface = "wood_leaf",
                Pivot = [1.7071129f, -0.033938326f, 1.3893145f],
                Skin = true,
                HasBuildData = true,
                UseMatterSurface = true
            }
        ],
        Anchors = [
            new() { BuildAt = 0, Id = "left", Part = 0, Position = [-2.2f, 0, 0], Direction = [0, 0, 1], Control = "root_0" },
            new() {
                BuildAt = 0,
                Id = "right",
                Part = 10,
                Position = [2.2f, 0, 0],
                Direction = [0, 0, 1],
                Control = "root_10"
            },
            new() {
                BuildAt = 0,
                Id = "crest",
                Part = 5,
                Position = [0.04492593f, 0.10917823f, 1.9264728f],
                Direction = [0, 0, 1],
                Control = "root_5"
            }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("root_0_0", 0, [-2.1932702f, 0.060304992f, 0.23f], [-2.1541252f, 0.11317807f, 0.72876555f], 0.245f, "root_0", "root_0"),
            Strike("root_0_1", 0, [-2.1541252f, 0.11317807f, 0.72876555f], [-2.1586738f, 0.022341602f, 1.2275311f], 0.245f, "root_0", "root_0"),
            Strike("root_0_2", 0, [-2.1586738f, 0.022341602f, 1.2275311f], [-2.2505715f, -0.09686345f, 1.7262965f], 0.245f, "root_0", "root_0"),
            Strike("root_1_0", 1, [-1.7455658f, 0.109560505f, 0.23f], [-1.7343804f, 0.0690653f, 0.74474233f], 0.245f, "root_1", "root_1"),
            Strike("root_1_1", 1, [-1.7343804f, 0.0690653f, 0.74474233f], [-1.7982726f, -0.06409332f, 1.2594846f], 0.245f, "root_1", "root_1"),
            Strike("root_1_2", 1, [-1.7982726f, -0.06409332f, 1.2594846f], [-1.8717661f, -0.11125933f, 1.7742269f], 0.245f, "root_1", "root_1"),
            Strike("root_2_0", 2, [-1.3111321f, 0.105868034f, 0.23f], [-1.329161f, 0.01825626f, 0.65090334f], 0.245f, "root_2", "root_2"),
            Strike("root_2_1", 2, [-1.329161f, 0.01825626f, 0.65090334f], [-1.380457f, -0.086453654f, 1.0718068f], 0.245f, "root_2", "root_2"),
            Strike("root_2_2", 2, [-1.380457f, -0.086453654f, 1.0718068f], [-1.405779f, -0.11019425f, 1.4927101f], 0.245f, "root_2", "root_2"),
            Strike("root_3_0", 3, [-0.88485146f, 0.051012054f, 0.23f], [-0.9209104f, -0.06630975f, 0.6775674f], 0.245f, "root_3", "root_3"),
            Strike("root_3_1", 3, [-0.9209104f, -0.06630975f, 0.6775674f], [-0.9364123f, -0.11420119f, 1.1251348f], 0.245f, "root_3", "root_3"),
            Strike("root_3_2", 3, [-0.9364123f, -0.11420119f, 1.1251348f], [-0.8780691f, -0.042516984f, 1.5727022f], 0.245f, "root_3", "root_3"),
            Strike("root_4_0", 4, [-0.45411044f, -0.028496841f, 0.23f], [-0.47040007f, -0.114855744f, 0.7592901f], 0.245f, "root_4", "root_4"),
            Strike("root_4_1", 4, [-0.47040007f, -0.114855744f, 0.7592901f], [-0.40668792f, -0.039497286f, 1.2885802f], 0.245f, "root_4", "root_4"),
            Strike("root_4_2", 4, [-0.40668792f, -0.039497286f, 1.2885802f], [-0.32555026f, 0.09147352f, 1.8178703f], 0.245f, "root_4", "root_4"),
            Strike("root_5_0", 5, [-0.01039636f, -0.094233885f, 0.23f], [0.007729896f, -0.100545354f, 0.69549096f], 0.245f, "root_5", "root_5"),
            Strike("root_5_1", 5, [0.007729896f, -0.100545354f, 0.69549096f], [0.066906154f, 0.006111804f, 1.1609819f], 0.245f, "root_5", "root_5"),
            Strike("root_5_2", 5, [0.066906154f, 0.006111804f, 1.1609819f], [0.08672854f, 0.10590199f, 1.6264728f], 0.245f, "root_5", "root_5"),
            Strike("root_6_0", 6, [0.4428761f, -0.114429936f, 0.23f], [0.47545505f, -0.053162135f, 0.64275885f], 0.245f, "root_6", "root_6"),
            Strike("root_6_1", 6, [0.47545505f, -0.053162135f, 0.64275885f], [0.50217366f, 0.05614612f, 1.0555177f], 0.245f, "root_6", "root_6"),
            Strike("root_6_2", 6, [0.50217366f, 0.05614612f, 1.0555177f], [0.47096986f, 0.11471742f, 1.4682765f], 0.245f, "root_6", "root_6"),
            Strike("root_7_0", 7, [0.89350426f, -0.079324715f, 0.23f], [0.91578287f, 0.048989482f, 0.7305197f], 0.245f, "root_7", "root_7"),
            Strike("root_7_1", 7, [0.91578287f, 0.048989482f, 0.7305197f], [0.867613f, 0.11471423f, 1.2310394f], 0.245f, "root_7", "root_7"),
            Strike("root_7_2", 7, [0.867613f, 0.11471423f, 1.2310394f], [0.7778778f, 0.033878922f, 1.731559f], 0.245f, "root_7", "root_7"),
            Strike("root_8_0", 8, [1.3317167f, -0.0058837403f, 0.23f], [1.3136362f, 0.106369495f, 0.74337286f], 0.245f, "root_8", "root_8"),
            Strike("root_8_1", 8, [1.3136362f, 0.106369495f, 0.74337286f], [1.2458007f, 0.07656894f, 1.2567458f], 0.245f, "root_8", "root_8"),
            Strike("root_8_2", 8, [1.2458007f, 0.07656894f, 1.2567458f], [1.2362838f, -0.05548751f, 1.7701186f], 0.245f, "root_8", "root_8"),
            Strike("root_9_0", 9, [1.7591568f, 0.07040071f, 0.23f], [1.7269484f, 0.114476316f, 0.6497715f], 0.245f, "root_9", "root_9"),
            Strike("root_9_1", 9, [1.7269484f, 0.114476316f, 0.6497715f], [1.6947213f, 0.05186391f, 1.069543f], 0.245f, "root_9", "root_9"),
            Strike("root_9_2", 9, [1.6947213f, 0.05186391f, 1.069543f], [1.7201365f, -0.05908389f, 1.4893144f], 0.245f, "root_9", "root_9"),
            Strike("root_10_0", 10, [2.1873722f, 0.11266216f, 0.23f], [2.161114f, 0.07356437f, 0.67945117f], 0.245f, "root_10", "root_10"),
            Strike("root_10_1", 10, [2.161114f, 0.07356437f, 0.67945117f], [2.186172f, -0.043145344f, 1.1289023f], 0.245f, "root_10", "root_10"),
            Strike("root_10_2", 10, [2.186172f, -0.043145344f, 1.1289023f], [2.2676466f, -0.114335835f, 1.5783535f], 0.245f, "root_10", "root_10")
        ],
        Controls = [
            new() {
                Id = "root_0",
                Parent = "",
                Position = [-2.2f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-2.634288f, -0.430364f, -0.12f],
                Maximum = [-1.762897f, 0.41995f, 2.08778f]
            },
            new() {
                Id = "root_1",
                Parent = "",
                Position = [-1.76f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-2.183265f, -0.382013f, -0.12f],
                Maximum = [-1.315046f, 0.442777f, 2.239018f]
            },
            new() {
                Id = "root_2",
                Parent = "",
                Position = [-1.32f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.756836f, -0.394098f, -0.12f],
                Maximum = [-0.875189f, 0.49944f, 1.852975f]
            },
            new() {
                Id = "root_3",
                Parent = "",
                Position = [-0.88f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.319249f, -0.548422f, -0.12f],
                Maximum = [-0.441572f, 0.533682f, 1.932835f]
            },
            new() {
                Id = "root_4",
                Parent = "",
                Position = [-0.44f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.879059f, -0.548422f, -0.12f],
                Maximum = [-0.0121f, 0.546533f, 2.282662f]
            },
            new() {
                Id = "root_5",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.439386f, -0.537387f, -0.12f],
                Maximum = [0.439974f, 0.546533f, 1.988024f]
            },
            new() {
                Id = "root_6",
                Parent = "",
                Position = [0.44f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [0.00046f, -0.48237f, -0.12f],
                Maximum = [0.878345f, 0.408158f, 1.829543f]
            },
            new() {
                Id = "root_7",
                Parent = "",
                Position = [0.88f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [0.444085f, -0.511412f, -0.12f],
                Maximum = [1.320669f, 0.4594f, 2.19635f]
            },
            new() {
                Id = "root_8",
                Parent = "",
                Position = [1.32f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [0.882578f, -0.484349f, -0.12f],
                Maximum = [1.767237f, 0.41113f, 2.132118f]
            },
            new() {
                Id = "root_9",
                Parent = "",
                Position = [1.76f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [1.322435f, -0.417936f, -0.12f],
                Maximum = [2.194477f, 0.420973f, 1.954106f]
            },
            new() {
                Id = "root_10",
                Parent = "",
                Position = [2.2f, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [1.76234f, -0.394546f, -0.12f],
                Maximum = [2.601688f, 0.454872f, 1.938854f]
            }
        ],
        Motions = [
            new() {
                Id = "wall_lifetime",
                Duration = 4,
                Loop = false,
                Keys = [
                    Key(0, 0, 0,
                        [-2.2f, -0.1f, -0.64f, -1.76f, -0.1f, -0.467972f, -1.32f, -0.1f, -0.407174f, -0.88f, -0.1f, -0.618513f, -0.44f, -0.1f, -0.542664f, 0, -0.1f, -0.380368f, 0.44f, -0.1f, -0.561154f, 0.88f, -0.1f, -0.606557f, 1.32f, -0.1f, -0.396414f, 1.76f, -0.1f, -0.486885f, 2.2f, -0.1f, -0.638532f],
                        [0, 0, 0, 1, 0.049773f, 0, 0, 0.998761f, 0.00903f, 0, 0, 0.999959f, -0.048138f, 0, 0, 0.998841f, -0.017762f, 0, 0, 0.999842f, 0.04492f, 0, 0, 0.998991f, 0.025909f, 0, 0, 0.999664f, -0.040226f, 0, 0, 0.999191f, -0.033202f, 0, 0, 0.999449f, 0.034208f, 0, 0, 0.999415f, 0.039402f, 0, 0, 0.999223f]),
                    Key(0.0144f, 0, 0,
                        [-2.2f, -0.1f, -0.64f, -1.76f, -0.1f, -0.467972f, -1.32f, -0.1f, -0.407174f, -0.88f, -0.1f, -0.618513f, -0.44f, -0.1f, -0.542664f, 0, -0.098717f, -0.375488f, 0.44f, -0.1f, -0.561154f, 0.88f, -0.1f, -0.606557f, 1.32f, -0.1f, -0.396414f, 1.76f, -0.1f, -0.486885f, 2.2f, -0.1f, -0.638532f],
                        [0, 0, 0, 1, 0.049773f, 0, 0, 0.998761f, 0.00903f, 0, 0, 0.999959f, -0.048138f, 0, 0, 0.998841f, -0.017762f, 0, 0, 0.999842f, 0.044344f, 0, 0, 0.999016f, 0.025909f, 0, 0, 0.999664f, -0.040226f, 0, 0, 0.999191f, -0.033202f, 0, 0, 0.999449f, 0.034208f, 0, 0, 0.999415f, 0.039402f, 0, 0, 0.999223f]),
                    Key(0.0288f, 0, 0,
                        [-2.2f, -0.1f, -0.64f, -1.76f, -0.1f, -0.467972f, -1.32f, -0.1f, -0.407174f, -0.88f, -0.1f, -0.618513f, -0.44f, -0.098775f, -0.536019f, 0, -0.095081f, -0.361656f, 0.44f, -0.098775f, -0.554282f, 0.88f, -0.1f, -0.606557f, 1.32f, -0.1f, -0.396414f, 1.76f, -0.1f, -0.486885f, 2.2f, -0.1f, -0.638532f],
                        [0, 0, 0, 1, 0.049773f, 0, 0, 0.998761f, 0.00903f, 0, 0, 0.999959f, -0.048138f, 0, 0, 0.998841f, -0.017544f, 0, 0, 0.999846f, 0.042712f, 0, 0, 0.999087f, 0.025591f, 0, 0, 0.999672f, -0.040226f, 0, 0, 0.999191f, -0.033202f, 0, 0, 0.999449f, 0.034208f, 0, 0, 0.999415f, 0.039402f, 0, 0, 0.999223f]),
                    Key(0.0432f, 0.001597f, 0,
                        [-2.2f, -0.1f, -0.64f, -1.76f, -0.1f, -0.467972f, -1.32f, -0.1f, -0.407174f, -0.88f, -0.098836f, -0.611312f, -0.44f, -0.09506f, -0.515854f, 0, -0.08946f, -0.340278f, 0.44f, -0.09506f, -0.533431f, 0.88f, -0.098836f, -0.599496f, 1.32f, -0.1f, -0.396414f, 1.76f, -0.1f, -0.486885f, 2.2f, -0.1f, -0.638532f],
                        [0, 0, 0, 1, 0.049773f, 0, 0, 0.998761f, 0.00903f, 0, 0, 0.999959f, -0.047578f, 0, 0, 0.998868f, -0.016884f, 0, 0, 0.999857f, 0.040189f, 0, 0, 0.999192f, 0.024629f, 0, 0, 0.999697f, -0.039758f, 0, 0, 0.999209f, -0.033202f, 0, 0, 0.999449f, 0.034208f, 0, 0, 0.999415f, 0.039402f, 0, 0, 0.999223f]),
                    Key(0.0576f, 0.013923f, 0,
                        [-2.2f, -0.1f, -0.64f, -1.76f, -0.1f, -0.467972f, -1.32f, -0.098898f, -0.402688f, -0.88f, -0.095037f, -0.587818f, -0.44f, -0.08925f, -0.484326f, 0, -0.082272f, -0.312938f, 0.44f, -0.08925f, -0.500828f, 0.88f, -0.095037f, -0.576456f, 1.32f, -0.098898f, -0.392046f, 1.76f, -0.1f, -0.486885f, 2.2f, -0.1f, -0.638532f],
                        [0, 0, 0, 1, 0.049773f, 0, 0, 0.998761f, 0.00893f, 0, 0, 0.99996f, -0.045751f, 0, 0, 0.998953f, -0.015852f, 0, 0, 0.999874f, 0.036961f, 0, 0, 0.999317f, 0.023124f, 0, 0, 0.999733f, -0.03823f, 0, 0, 0.999269f, -0.032836f, 0, 0, 0.999461f, 0.034208f, 0, 0, 0.999415f, 0.039402f, 0, 0, 0.999223f]),
                    Key(0.072f, 0.037418f, 0,
                        [-2.2f, -0.1f, -0.64f, -1.76f, -0.098962f, -0.463117f, -1.32f, -0.095014f, -0.386871f, -0.88f, -0.089025f, -0.550632f, -0.44f, -0.081798f, -0.443889f, 0, -0.073954f, -0.281296f, 0.44f, -0.081798f, -0.459013f, 0.88f, -0.089025f, -0.539988f, 1.32f, -0.095014f, -0.376648f, 1.76f, -0.098962f, -0.481833f, 2.2f, -0.1f, -0.638532f],
                        [0, 0, 0, 1, 0.049257f, 0, 0, 0.998786f, 0.008579f, 0, 0, 0.999963f, -0.042858f, 0, 0, 0.999081f, -0.014529f, 0, 0, 0.999894f, 0.033225f, 0, 0, 0.999448f, 0.021193f, 0, 0, 0.999775f, -0.035813f, 0, 0, 0.999359f, -0.031547f, 0, 0, 0.999502f, 0.033853f, 0, 0, 0.999427f, 0.039402f, 0, 0, 0.999223f]),
                    Key(0.0864f, 0.070874f, 0,
                        [-2.2f, -0.099029f, -0.633784f, -1.76f, -0.094989f, -0.44452f, -1.32f, -0.088785f, -0.361511f, -0.88f, -0.081292f, -0.502802f, -0.44f, -0.07318f, -0.397119f, 0, -0.06494f, -0.247009f, 0.44f, -0.07318f, -0.41065f, 0.88f, -0.081292f, -0.493083f, 1.32f, -0.088785f, -0.351957f, 1.76f, -0.094989f, -0.462485f, 2.2f, -0.099029f, -0.632329f],
                        [0, 0, 0, 1, 0.047281f, 0, 0, 0.998882f, 0.008017f, 0, 0, 0.999968f, -0.039137f, 0, 0, 0.999234f, -0.012998f, 0, 0, 0.999916f, 0.029177f, 0, 0, 0.999574f, 0.018961f, 0, 0, 0.99982f, -0.032703f, 0, 0, 0.999465f, -0.02948f, 0, 0, 0.999565f, 0.032494f, 0, 0, 0.999472f, 0.03902f, 0, 0, 0.999238f]),
                    Key(0.1008f, 0.113084f, 0,
                        [-2.2f, -0.094962f, -0.607755f, -1.76f, -0.088529f, -0.414289f, -1.32f, -0.080751f, -0.328799f, -0.88f, -0.072356f, -0.447528f, -0.44f, -0.063866f, -0.346578f, 0, -0.055645f, -0.211655f, 0.44f, -0.063866f, -0.358387f, 0.88f, -0.072356f, -0.438878f, 1.32f, -0.080751f, -0.32011f, 1.76f, -0.088529f, -0.431032f, 2.2f, -0.094962f, -0.606361f],
                        [0, 0, 0, 1, 0.044068f, 0, 0, 0.999029f, 0.007292f, 0, 0, 0.999973f, -0.034837f, 0, 0, 0.999393f, -0.011344f, 0, 0, 0.999936f, 0.025002f, 0, 0, 0.999687f, 0.016548f, 0, 0, 0.999863f, -0.029109f, 0, 0, 0.999576f, -0.026813f, 0, 0, 0.99964f, 0.030285f, 0, 0, 0.999541f, 0.037418f, 0, 0, 0.9993f]),
                    Key(0.1152f, 0.162841f, 0,
                        [-2.2f, -0.088253f, -0.564821f, -1.76f, -0.080173f, -0.375185f, -1.32f, -0.071477f, -0.291035f, -0.88f, -0.062728f, -0.387978f, -0.44f, -0.054305f, -0.294691f, 0, -0.046448f, -0.176671f, 0.44f, -0.054305f, -0.304732f, 0.88f, -0.062728f, -0.380479f, 1.32f, -0.071477f, -0.283344f, 1.76f, -0.080173f, -0.390348f, 2.2f, -0.088253f, -0.563525f],
                        [0, 0, 0, 1, 0.039911f, 0, 0, 0.999203f, 0.006454f, 0, 0, 0.999979f, -0.030203f, 0, 0, 0.999544f, -0.009646f, 0, 0, 0.999953f, 0.02087f, 0, 0, 0.999782f, 0.014071f, 0, 0, 0.999901f, -0.025237f, 0, 0, 0.999682f, -0.023734f, 0, 0, 0.999718f, 0.027427f, 0, 0, 0.999624f, 0.034776f, 0, 0, 0.999395f]),
                    Key(0.1296f, 0.218937f, 0,
                        [-2.2f, -0.079551f, -0.509129f, -1.76f, -0.070538f, -0.3301f, -1.32f, -0.061519f, -0.250488f, -0.88f, -0.052891f, -0.327137f, -0.44f, -0.044899f, -0.243653f, 0, -0.037676f, -0.143309f, 0.44f, -0.044899f, -0.251955f, 0.88f, -0.052891f, -0.320814f, 1.32f, -0.061519f, -0.243869f, 1.76f, -0.070538f, -0.343441f, 2.2f, -0.079551f, -0.507961f],
                        [0, 0, 0, 1, 0.035117f, 0, 0, 0.999383f, 0.005555f, 0, 0, 0.999985f, -0.025468f, 0, 0, 0.999676f, -0.007975f, 0, 0, 0.999968f, 0.016929f, 0, 0, 0.999857f, 0.011634f, 0, 0, 0.999932f, -0.02128f, 0, 0, 0.999774f, -0.020428f, 0, 0, 0.999791f, 0.024132f, 0, 0, 0.999709f, 0.031348f, 0, 0, 0.999509f]),
                    Key(0.144f, 0.280164f, 0,
                        [-2.2f, -0.069535f, -0.445021f, -1.76f, -0.060234f, -0.281877f, -1.32f, -0.051399f, -0.209282f, -0.88f, -0.043278f, -0.26768f, -0.44f, -0.035998f, -0.195348f, 0, -0.029601f, -0.112592f, 0.44f, -0.035998f, -0.202004f, 0.88f, -0.043278f, -0.262506f, 1.32f, -0.051399f, -0.203752f, 1.76f, -0.060234f, -0.293269f, 2.2f, -0.069535f, -0.444f],
                        [0, 0, 0, 1, 0.029988f, 0, 0, 0.99955f, 0.004641f, 0, 0, 0.999989f, -0.02084f, 0, 0, 0.999783f, -0.006394f, 0, 0, 0.99998f, 0.013301f, 0, 0, 0.999912f, 0.009327f, 0, 0, 0.999956f, -0.017413f, 0, 0, 0.999848f, -0.017068f, 0, 0, 0.999854f, 0.020607f, 0, 0, 0.999788f, 0.027402f, 0, 0, 0.999624f]),
                    Key(0.1584f, 0.345316f, 0,
                        [-2.2f, -0.058866f, -0.376744f, -1.76f, -0.049823f, -0.233158f, -1.32f, -0.04158f, -0.169303f, -0.88f, -0.034256f, -0.211876f, -0.44f, -0.02788f, -0.151294f, 0, -0.022424f, -0.085294f, 0.44f, -0.02788f, -0.156449f, 0.88f, -0.034256f, -0.20778f, 1.32f, -0.04158f, -0.164829f, 1.76f, -0.049823f, -0.242581f, 2.2f, -0.058866f, -0.375879f],
                        [0, 0, 0, 1, 0.024806f, 0, 0, 0.999692f, 0.003755f, 0, 0, 0.999993f, -0.016496f, 0, 0, 0.999864f, -0.004952f, 0, 0, 0.999988f, 0.010076f, 0, 0, 0.999949f, 0.007224f, 0, 0, 0.999974f, -0.013783f, 0, 0, 0.999905f, -0.013807f, 0, 0, 0.999905f, 0.017046f, 0, 0, 0.999855f, 0.023199f, 0, 0, 0.999731f]),
                    Key(0.1728f, 0.413184f, 0,
                        [-2.2f, -0.048158f, -0.308214f, -1.76f, -0.039802f, -0.186263f, -1.32f, -0.032449f, -0.132124f, -0.88f, -0.026113f, -0.161513f, -0.44f, -0.02075f, -0.112601f, 0, -0.01628f, -0.061923f, 0.44f, -0.02075f, -0.116438f, 0.88f, -0.026113f, -0.158391f, 1.32f, -0.032449f, -0.128632f, 1.76f, -0.039802f, -0.19379f, 2.2f, -0.048158f, -0.307506f],
                        [0, 0, 0, 1, 0.019818f, 0, 0, 0.999804f, 0.00293f, 0, 0, 0.999996f, -0.012575f, 0, 0, 0.999921f, -0.003686f, 0, 0, 0.999993f, 0.007315f, 0, 0, 0.999973f, 0.005377f, 0, 0, 0.999986f, -0.010507f, 0, 0, 0.999945f, -0.010775f, 0, 0, 0.999942f, 0.013618f, 0, 0, 0.999907f, 0.018979f, 0, 0, 0.99982f]),
                    Key(0.1872f, 0.482561f, 0,
                        [-2.2f, -0.037942f, -0.242828f, -1.76f, -0.030578f, -0.143097f, -1.32f, -0.024304f, -0.098958f, -0.88f, -0.019055f, -0.117856f, -0.44f, -0.014735f, -0.07996f, 0, -0.011232f, -0.042724f, 0.44f, -0.014735f, -0.082684f, 0.88f, -0.019055f, -0.115578f, 1.32f, -0.024304f, -0.096343f, 1.76f, -0.030578f, -0.14888f, 2.2f, -0.037942f, -0.24227f],
                        [0, 0, 0, 1, 0.015225f, 0, 0, 0.999884f, 0.002195f, 0, 0, 0.999998f, -0.009176f, 0, 0, 0.999958f, -0.002617f, 0, 0, 0.999997f, 0.005047f, 0, 0, 0.999987f, 0.003818f, 0, 0, 0.999993f, -0.007667f, 0, 0, 0.999971f, -0.008071f, 0, 0, 0.999967f, 0.010462f, 0, 0, 0.999945f, 0.014953f, 0, 0, 0.999888f]),
                    Key(0.2016f, 0.552241f, 0,
                        [-2.2f, -0.028644f, -0.183322f, -1.76f, -0.022456f, -0.105087f, -1.32f, -0.017346f, -0.070627f, -0.88f, -0.013198f, -0.081629f, -0.44f, -0.009884f, -0.053637f, 0, -0.007278f, -0.027683f, 0.44f, -0.009884f, -0.055464f, 0.88f, -0.013198f, -0.080052f, 1.32f, -0.017346f, -0.068761f, 1.76f, -0.022456f, -0.109334f, 2.2f, -0.028644f, -0.182902f],
                        [0, 0, 0, 1, 0.011181f, 0, 0, 0.999937f, 0.001566f, 0, 0, 0.999999f, -0.006356f, 0, 0, 0.99998f, -0.001756f, 0, 0, 0.999998f, 0.00327f, 0, 0, 0.999995f, 0.002561f, 0, 0, 0.999997f, -0.00531f, 0, 0, 0.999986f, -0.00576f, 0, 0, 0.999983f, 0.007683f, 0, 0, 0.99997f, 0.011289f, 0, 0, 0.999936f]),
                    Key(0.216f, 0.621015f, 0,
                        [-2.2f, -0.020575f, -0.131681f, -1.76f, -0.015631f, -0.073149f, -1.32f, -0.011679f, -0.047552f, -0.88f, -0.008573f, -0.053024f, -0.44f, -0.006174f, -0.033502f, 0, -0.004353f, -0.016556f, 0.44f, -0.006174f, -0.034644f, 0.88f, -0.008573f, -0.051999f, 1.32f, -0.011679f, -0.046295f, 1.76f, -0.015631f, -0.076105f, 2.2f, -0.020575f, -0.131379f],
                        [0, 0, 0, 1, 0.007783f, 0, 0, 0.99997f, 0.001055f, 0, 0, 0.999999f, -0.004128f, 0, 0, 0.999991f, -0.001097f, 0, 0, 0.999999f, 0.001956f, 0, 0, 0.999998f, 0.0016f, 0, 0, 0.999999f, -0.003449f, 0, 0, 0.999994f, -0.003878f, 0, 0, 0.999992f, 0.005348f, 0, 0, 0.999986f, 0.008109f, 0, 0, 0.999967f]),
                    Key(0.2304f, 0.687675f, 0,
                        [-2.2f, -0.01392f, -0.08909f, -1.76f, -0.010188f, -0.047679f, -1.32f, -0.00731f, -0.029765f, -0.88f, -0.005131f, -0.031737f, -0.44f, -0.003514f, -0.01907f, 0, -0.002339f, -0.008899f, 0.44f, -0.003514f, -0.01972f, 0.88f, -0.005131f, -0.031124f, 1.32f, -0.00731f, -0.028978f, 1.76f, -0.010188f, -0.049606f, 2.2f, -0.01392f, -0.088885f],
                        [0, 0, 0, 1, 0.005073f, 0, 0, 0.999987f, 0.00066f, 0, 0, 1, -0.002471f, 0, 0, 0.999997f, -0.000624f, 0, 0, 1, 0.001051f, 0, 0, 0.999999f, 0.000911f, 0, 0, 1, -0.002065f, 0, 0, 0.999998f, -0.002428f, 0, 0, 0.999997f, 0.003486f, 0, 0, 0.999994f, 0.005486f, 0, 0, 0.999985f]),
                    Key(0.2448f, 0.751016f, 0,
                        [-2.2f, -0.00874f, -0.055937f, -1.76f, -0.006108f, -0.028583f, -1.32f, -0.004161f, -0.016944f, -0.88f, -0.002754f, -0.017032f, -0.44f, -0.001761f, -0.009558f, 0, -0.001082f, -0.004114f, 0.44f, -0.001761f, -0.009884f, 0.88f, -0.002754f, -0.016703f, 1.32f, -0.004161f, -0.016496f, 1.76f, -0.006108f, -0.029739f, 2.2f, -0.00874f, -0.055809f],
                        [0, 0, 0, 1, 0.003041f, 0, 0, 0.999995f, 0.000376f, 0, 0, 1, -0.001326f, 0, 0, 0.999999f, -0.000313f, 0, 0, 1, 0.000486f, 0, 0, 1, 0.000456f, 0, 0, 1, -0.001108f, 0, 0, 0.999999f, -0.001382f, 0, 0, 0.999999f, 0.00209f, 0, 0, 0.999998f, 0.003445f, 0, 0, 0.999994f]),
                    Key(0.2592f, 0.809828f, 0,
                        [-2.2f, -0.00498f, -0.031871f, -1.76f, -0.003275f, -0.015327f, -1.32f, -0.00208f, -0.008469f, -0.88f, -0.001267f, -0.007834f, -0.44f, -0.000733f, -0.003976f, 0, -0.000397f, -0.001511f, 0.44f, -0.000733f, -0.004112f, 0.88f, -0.001267f, -0.007683f, 1.32f, -0.00208f, -0.008245f, 1.76f, -0.003275f, -0.015946f, 2.2f, -0.00498f, -0.031798f],
                        [0, 0, 0, 1, 0.001631f, 0, 0, 0.999999f, 0.000188f, 0, 0, 1, -0.00061f, 0, 0, 1, -0.00013f, 0, 0, 1, 0.000178f, 0, 0, 1, 0.00019f, 0, 0, 1, -0.00051f, 0, 0, 1, -0.000691f, 0, 0, 1, 0.001121f, 0, 0, 0.999999f, 0.001963f, 0, 0, 0.999998f]),
                    Key(0.2736f, 0.862905f, 0,
                        [-2.2f, -0.002484f, -0.015895f, -1.76f, -0.001499f, -0.007017f, -1.32f, -0.000859f, -0.003496f, -0.88f, -0.00046f, -0.002843f, -0.44f, -0.000225f, -0.001223f, 0, -9.8e-05f, -0.000372f, 0.44f, -0.000225f, -0.001264f, 0.88f, -0.00046f, -0.002788f, 1.32f, -0.000859f, -0.003403f, 1.76f, -0.001499f, -0.0073f, 2.2f, -0.002484f, -0.015858f],
                        [0, 0, 0, 1, 0.000747f, 0, 0, 1, 7.8e-05f, 0, 0, 1, -0.000221f, 0, 0, 1, -4e-05f, 0, 0, 1, 4.4e-05f, 0, 0, 1, 5.8e-05f, 0, 0, 1, -0.000185f, 0, 0, 1, -0.000285f, 0, 0, 1, 0.000513f, 0, 0, 1, 0.000979f, 0, 0, 1]),
                    Key(0.288f, 0.909039f, 0,
                        [-2.2f, -0.001018f, -0.006513f, -1.76f, -0.000538f, -0.002517f, -1.32f, -0.000259f, -0.001056f, -0.88f, -0.00011f, -0.000681f, -0.44f, -3.9e-05f, -0.00021f, 0, -1e-05f, -3.8e-05f, 0.44f, -3.9e-05f, -0.000217f, 0.88f, -0.00011f, -0.000668f, 1.32f, -0.000259f, -0.001028f, 1.76f, -0.000538f, -0.002619f, 2.2f, -0.001018f, -0.006499f],
                        [0, 0, 0, 1, 0.000268f, 0, 0, 1, 2.3e-05f, 0, 0, 1, -5.3e-05f, 0, 0, 1, -7e-06f, 0, 0, 1, 4e-06f, 0, 0, 1, 1e-05f, 0, 0, 1, -4.4e-05f, 0, 0, 1, -8.6e-05f, 0, 0, 1, 0.000184f, 0, 0, 1, 0.000401f, 0, 0, 1]),
                    Key(0.3024f, 0.947024f, 0,
                        [-2.2f, -0.000302f, -0.001934f, -1.76f, -0.000125f, -0.000587f, -1.32f, -4.3e-05f, -0.000174f, -0.88f, -1e-05f, -6.4e-05f, -0.44f, -1e-06f, -7e-06f, 0, 0, 0, 0.44f, -1e-06f, -7e-06f, 0.88f, -1e-05f, -6.3e-05f, 1.32f, -4.3e-05f, -0.000169f, 1.76f, -0.000125f, -0.000611f, 2.2f, -0.000302f, -0.001929f],
                        [0, 0, 0, 1, 6.2e-05f, 0, 0, 1, 4e-06f, 0, 0, 1, -5e-06f, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, -4e-06f, 0, 0, 1, -1.4e-05f, 0, 0, 1, 4.3e-05f, 0, 0, 1, 0.000119f, 0, 0, 1]),
                    Key(0.3168f, 0.97565f, 0,
                        [-2.2f, -4.7e-05f, -0.000304f, -1.76f, -1.1e-05f, -5.1e-05f, -1.32f, -1e-06f, -5e-06f, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, -1e-06f, -5e-06f, 1.76f, -1.1e-05f, -5.3e-05f, 2.2f, -4.7e-05f, -0.000303f],
                        [0, 0, 0, 1, 5e-06f, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 4e-06f, 0, 0, 1, 1.9e-05f, 0, 0, 1]),
                    Key(0.3312f, 0.993711f, 0,
                        [-2.2f, -1e-06f, -7e-06f, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, -1e-06f, -7e-06f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.3456f, 1, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.36f, 1, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(3.75f, 1, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(3.7625f, 1, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(3.775f, 1, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, 0, 0, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(3.7875f, 1, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, 0, 0, 0, -0.000443f, -0.00109f, 0.44f, 0, 0, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0.000204f, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(3.8f, 1, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, 0, 0, -0.44f, -0.000666f, -0.00164f, 0, -0.003028f, -0.007453f, 0.44f, -0.000666f, -0.00164f, 0.88f, 0, 0, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0.000307f, 0, 0, 1, 0.001397f, 0, 0, 0.999999f, 0.000307f, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(3.8125f, 1, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, 0, 0, -0.88f, -0.000966f, -0.002378f, -0.44f, -0.003767f, -0.009273f, 0, -0.007673f, -0.018887f, 0.44f, -0.003767f, -0.009273f, 0.88f, -0.000966f, -0.002378f, 1.32f, 0, 0, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0.000446f, 0, 0, 1, 0.001739f, 0, 0, 0.999998f, 0.003541f, 0, 0, 0.999994f, 0.001739f, 0, 0, 0.999998f, 0.000446f, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(3.825f, 1, 0,
                        [-2.2f, 0, 0, -1.76f, 0, 0, -1.32f, -0.001366f, -0.003362f, -0.88f, -0.004677f, -0.011513f, -0.44f, -0.009096f, -0.022389f, 0, -0.014092f, -0.034688f, 0.44f, -0.009096f, -0.022389f, 0.88f, -0.004677f, -0.011513f, 1.32f, -0.001366f, -0.003362f, 1.76f, 0, 0, 2.2f, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0.00063f, 0, 0, 1, 0.002159f, 0, 0, 0.999998f, 0.004198f, 0, 0, 0.999991f, 0.006504f, 0, 0, 0.999979f, 0.004198f, 0, 0, 0.999991f, 0.002159f, 0, 0, 0.999998f, 0.00063f, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(3.8375f, 1, 0.005213973f,
                        [-2.2f, -2.3e-05f, -5.6e-05f, -1.76f, -0.001895f, -0.004665f, -1.32f, -0.005802f, -0.014283f, -0.88f, -0.010801f, -0.026587f, -0.44f, -0.016316f, -0.040164f, 0, -0.021999f, -0.054152f, 0.44f, -0.016316f, -0.040164f, 0.88f, -0.010801f, -0.026587f, 1.32f, -0.005802f, -0.014283f, 1.76f, -0.001895f, -0.004665f, 2.2f, -2.3e-05f, -5.6e-05f],
                        [1e-05f, 0, 0, 1, 0.000875f, 0, 0, 1, 0.002678f, 0, 0, 0.999996f, 0.004985f, 0, 0, 0.999988f, 0.007531f, 0, 0, 0.999972f, 0.010153f, 0, 0, 0.999948f, 0.007531f, 0, 0, 0.999972f, 0.004985f, 0, 0, 0.999988f, 0.002678f, 0, 0, 0.999996f, 0.000875f, 0, 0, 1, 1e-05f, 0, 0, 1]),
                    Key(3.85f, 1, 0.03520456f,
                        [-2.2f, -0.002596f, -0.00639f, -1.76f, -0.007201f, -0.017726f, -1.32f, -0.012857f, -0.031647f, -0.88f, -0.018942f, -0.046626f, -0.44f, -0.025095f, -0.061772f, 0, -0.031108f, -0.076574f, 0.44f, -0.025095f, -0.061772f, 0.88f, -0.018942f, -0.046626f, 1.32f, -0.012857f, -0.031647f, 1.76f, -0.007201f, -0.017726f, 2.2f, -0.002596f, -0.00639f],
                        [0.001198f, 0, 0, 0.999999f, 0.003324f, 0, 0, 0.999994f, 0.005934f, 0, 0, 0.999982f, 0.008742f, 0, 0, 0.999962f, 0.011582f, 0, 0, 0.999933f, 0.014357f, 0, 0, 0.999897f, 0.011582f, 0, 0, 0.999933f, 0.008742f, 0, 0, 0.999962f, 0.005934f, 0, 0, 0.999982f, 0.003324f, 0, 0, 0.999994f, 0.001198f, 0, 0, 0.999999f]),
                    Key(3.8625f, 1, 0.08801725f,
                        [-2.2f, -0.008951f, -0.022033f, -1.76f, -0.01535f, -0.037784f, -1.32f, -0.022057f, -0.054293f, -0.88f, -0.028704f, -0.070657f, -0.44f, -0.035096f, -0.08639f, 0, -0.041133f, -0.10125f, 0.44f, -0.035096f, -0.08639f, 0.88f, -0.028704f, -0.070657f, 1.32f, -0.022057f, -0.054293f, 1.76f, -0.01535f, -0.037784f, 2.2f, -0.008951f, -0.022033f],
                        [0.004131f, 0, 0, 0.999991f, 0.007084f, 0, 0, 0.999975f, 0.01018f, 0, 0, 0.999948f, 0.013248f, 0, 0, 0.999912f, 0.016197f, 0, 0, 0.999869f, 0.018983f, 0, 0, 0.99982f, 0.016197f, 0, 0, 0.999869f, 0.013248f, 0, 0, 0.999912f, 0.01018f, 0, 0, 0.999948f, 0.007084f, 0, 0, 0.999975f, 0.004131f, 0, 0, 0.999991f]),
                    Key(3.875f, 1, 0.15926318f,
                        [-2.2f, -0.018394f, -0.045278f, -1.76f, -0.025773f, -0.06344f, -1.32f, -0.032931f, -0.08106f, -0.88f, -0.039693f, -0.097705f, -0.44f, -0.045984f, -0.113192f, 0, -0.051787f, -0.127476f, 0.44f, -0.045984f, -0.113192f, 0.88f, -0.039693f, -0.097705f, 1.32f, -0.032931f, -0.08106f, 1.76f, -0.025773f, -0.06344f, 2.2f, -0.018394f, -0.045278f],
                        [0.00849f, 0, 0, 0.999964f, 0.011895f, 0, 0, 0.999929f, 0.015198f, 0, 0, 0.999885f, 0.018319f, 0, 0, 0.999832f, 0.021222f, 0, 0, 0.999775f, 0.023899f, 0, 0, 0.999714f, 0.021222f, 0, 0, 0.999775f, 0.018319f, 0, 0, 0.999832f, 0.015198f, 0, 0, 0.999885f, 0.011895f, 0, 0, 0.999929f, 0.00849f, 0, 0, 0.999964f]),
                    Key(3.8875f, 1, 0.24455348f,
                        [-2.2f, -0.030231f, -0.074416f, -1.76f, -0.037901f, -0.093294f, -1.32f, -0.045007f, -0.110788f, -0.88f, -0.051512f, -0.126798f, -0.44f, -0.057426f, -0.141355f, 0, -0.062784f, -0.154546f, 0.44f, -0.057426f, -0.141355f, 0.88f, -0.051512f, -0.126798f, 1.32f, -0.045007f, -0.110788f, 1.76f, -0.037901f, -0.093294f, 2.2f, -0.030231f, -0.074416f],
                        [0.013952f, 0, 0, 0.999903f, 0.017492f, 0, 0, 0.999847f, 0.020771f, 0, 0, 0.999784f, 0.023772f, 0, 0, 0.999717f, 0.026501f, 0, 0, 0.999649f, 0.028973f, 0, 0, 0.99958f, 0.026501f, 0, 0, 0.999649f, 0.023772f, 0, 0, 0.999717f, 0.020771f, 0, 0, 0.999784f, 0.017492f, 0, 0, 0.999847f, 0.013952f, 0, 0, 0.999903f]),
                    Key(3.9f, 1, 0.3394993f,
                        [-2.2f, -0.043769f, -0.107738f, -1.76f, -0.051166f, -0.125948f, -1.32f, -0.057815f, -0.142314f, -0.88f, -0.063766f, -0.156962f, -0.44f, -0.069084f, -0.170054f, 0, -0.073839f, -0.181758f, 0.44f, -0.069084f, -0.170054f, 0.88f, -0.063766f, -0.156962f, 1.32f, -0.057815f, -0.142314f, 1.76f, -0.051166f, -0.125948f, 2.2f, -0.043769f, -0.107738f],
                        [0.0202f, 0, 0, 0.999796f, 0.023613f, 0, 0, 0.999721f, 0.026681f, 0, 0, 0.999644f, 0.029426f, 0, 0, 0.999567f, 0.03188f, 0, 0, 0.999492f, 0.034073f, 0, 0, 0.999419f, 0.03188f, 0, 0, 0.999492f, 0.029426f, 0, 0, 0.999567f, 0.026681f, 0, 0, 0.999644f, 0.023613f, 0, 0, 0.999721f, 0.0202f, 0, 0, 0.999796f]),
                    Key(3.9125f, 1, 0.43971172f,
                        [-2.2f, -0.058312f, -0.143537f, -1.76f, -0.065f, -0.16f, -1.32f, -0.070882f, -0.174479f, -0.88f, -0.07606f, -0.187223f, -0.44f, -0.080626f, -0.198464f, 0, -0.084665f, -0.208406f, 0.44f, -0.080626f, -0.198464f, 0.88f, -0.07606f, -0.187223f, 1.32f, -0.070882f, -0.174479f, 1.76f, -0.065f, -0.16f, 2.2f, -0.058312f, -0.143537f],
                        [0.02691f, 0, 0, 0.999638f, 0.029996f, 0, 0, 0.99955f, 0.032709f, 0, 0, 0.999465f, 0.035097f, 0, 0, 0.999384f, 0.037203f, 0, 0, 0.999308f, 0.039066f, 0, 0, 0.999237f, 0.037203f, 0, 0, 0.999308f, 0.035097f, 0, 0, 0.999384f, 0.032709f, 0, 0, 0.999465f, 0.029996f, 0, 0, 0.99955f, 0.02691f, 0, 0, 0.999638f]),
                    Key(3.925f, 1, 0.54080194f,
                        [-2.2f, -0.073168f, -0.180105f, -1.76f, -0.078834f, -0.194052f, -1.32f, -0.083737f, -0.206122f, -0.88f, -0.087997f, -0.216609f, -0.44f, -0.091716f, -0.225762f, 0, -0.094976f, -0.233787f, 0.44f, -0.091716f, -0.225762f, 0.88f, -0.087997f, -0.216609f, 1.32f, -0.083737f, -0.206122f, 1.76f, -0.078834f, -0.194052f, 2.2f, -0.073168f, -0.180105f],
                        [0.033763f, 0, 0, 0.99943f, 0.036377f, 0, 0, 0.999338f, 0.038638f, 0, 0, 0.999253f, 0.040603f, 0, 0, 0.999175f, 0.042318f, 0, 0, 0.999104f, 0.043821f, 0, 0, 0.999039f, 0.042318f, 0, 0, 0.999104f, 0.040603f, 0, 0, 0.999175f, 0.038638f, 0, 0, 0.999253f, 0.036377f, 0, 0, 0.999338f, 0.033763f, 0, 0, 0.99943f]),
                    Key(3.9375f, 1, 0.63838106f,
                        [-2.2f, -0.087642f, -0.215734f, -1.76f, -0.092099f, -0.226706f, -1.32f, -0.095908f, -0.236081f, -0.88f, -0.099183f, -0.244144f, -0.44f, -0.102018f, -0.251121f, 0, -0.104485f, -0.257195f, 0.44f, -0.102018f, -0.251121f, 0.88f, -0.099183f, -0.244144f, 1.32f, -0.095908f, -0.236081f, 1.76f, -0.092099f, -0.226706f, 2.2f, -0.087642f, -0.215734f],
                        [0.040439f, 0, 0, 0.999182f, 0.042494f, 0, 0, 0.999097f, 0.044251f, 0, 0, 0.99902f, 0.045761f, 0, 0, 0.998952f, 0.047068f, 0, 0, 0.998892f, 0.048205f, 0, 0, 0.998837f, 0.047068f, 0, 0, 0.998892f, 0.045761f, 0, 0, 0.998952f, 0.044251f, 0, 0, 0.99902f, 0.042494f, 0, 0, 0.999097f, 0.040439f, 0, 0, 0.999182f]),
                    Key(3.95f, 1, 0.72806025f,
                        [-2.2f, -0.10104f, -0.248715f, -1.76f, -0.104227f, -0.25656f, -1.32f, -0.106923f, -0.263196f, -0.88f, -0.109223f, -0.268856f, -0.44f, -0.111198f, -0.273719f, 0, -0.112908f, -0.277926f, 0.44f, -0.111198f, -0.273719f, 0.88f, -0.109223f, -0.268856f, 1.32f, -0.106923f, -0.263196f, 1.76f, -0.104227f, -0.25656f, 2.2f, -0.10104f, -0.248715f],
                        [0.046617f, 0, 0, 0.998913f, 0.048086f, 0, 0, 0.998843f, 0.049329f, 0, 0, 0.998783f, 0.050389f, 0, 0, 0.99873f, 0.0513f, 0, 0, 0.998683f, 0.052088f, 0, 0, 0.998643f, 0.0513f, 0, 0, 0.998683f, 0.050389f, 0, 0, 0.99873f, 0.049329f, 0, 0, 0.998783f, 0.048086f, 0, 0, 0.998843f, 0.046617f, 0, 0, 0.998913f]),
                    Key(3.9625f, 1, 0.8054506f,
                        [-2.2f, -0.112669f, -0.27734f, -1.76f, -0.11465f, -0.282216f, -1.32f, -0.116312f, -0.286307f, -0.88f, -0.11772f, -0.289771f, -0.44f, -0.118922f, -0.29273f, 0, -0.119956f, -0.295277f, 0.44f, -0.118922f, -0.29273f, 0.88f, -0.11772f, -0.289771f, 1.32f, -0.116312f, -0.286307f, 1.76f, -0.11465f, -0.282216f, 2.2f, -0.112669f, -0.27734f],
                        [0.051978f, 0, 0, 0.998648f, 0.052891f, 0, 0, 0.9986f, 0.053657f, 0, 0, 0.998559f, 0.054305f, 0, 0, 0.998524f, 0.054859f, 0, 0, 0.998494f, 0.055336f, 0, 0, 0.998468f, 0.054859f, 0, 0, 0.998494f, 0.054305f, 0, 0, 0.998524f, 0.053657f, 0, 0, 0.998559f, 0.052891f, 0, 0, 0.9986f, 0.051978f, 0, 0, 0.998648f]),
                    Key(3.975f, 1, 0.86616325f,
                        [-2.2f, -0.121835f, -0.299901f, -1.76f, -0.122799f, -0.302274f, -1.32f, -0.123602f, -0.304251f, -0.88f, -0.124278f, -0.305916f, -0.44f, -0.124853f, -0.30733f, 0, -0.125345f, -0.308542f, 0.44f, -0.124853f, -0.30733f, 0.88f, -0.124278f, -0.305916f, 1.32f, -0.123602f, -0.304251f, 1.76f, -0.122799f, -0.302274f, 2.2f, -0.121835f, -0.299901f],
                        [0.056202f, 0, 0, 0.998419f, 0.056646f, 0, 0, 0.998394f, 0.057016f, 0, 0, 0.998373f, 0.057328f, 0, 0, 0.998355f, 0.057593f, 0, 0, 0.99834f, 0.057819f, 0, 0, 0.998327f, 0.057593f, 0, 0, 0.99834f, 0.057328f, 0, 0, 0.998355f, 0.057016f, 0, 0, 0.998373f, 0.056646f, 0, 0, 0.998394f, 0.056202f, 0, 0, 0.998419f]),
                    Key(3.9875f, 1, 0.90580934f,
                        [-2.2f, -0.127843f, -0.314691f, -1.76f, -0.128105f, -0.315335f, -1.32f, -0.128322f, -0.315869f, -0.88f, -0.128504f, -0.316317f, -0.44f, -0.128657f, -0.316695f, 0, -0.128789f, -0.317018f, 0.44f, -0.128657f, -0.316695f, 0.88f, -0.128504f, -0.316317f, 1.32f, -0.128322f, -0.315869f, 1.76f, -0.128105f, -0.315335f, 2.2f, -0.127843f, -0.314691f],
                        [0.05897f, 0, 0, 0.99826f, 0.059091f, 0, 0, 0.998253f, 0.059191f, 0, 0, 0.998247f, 0.059275f, 0, 0, 0.998242f, 0.059345f, 0, 0, 0.998238f, 0.059406f, 0, 0, 0.998234f, 0.059345f, 0, 0, 0.998238f, 0.059275f, 0, 0, 0.998242f, 0.059191f, 0, 0, 0.998247f, 0.059091f, 0, 0, 0.998253f, 0.05897f, 0, 0, 0.99826f]),
                    Key(4, 1, 0.92f,
                        [-2.2f, -0.13f, -0.32f, -1.76f, -0.13f, -0.32f, -1.32f, -0.13f, -0.32f, -0.88f, -0.13f, -0.32f, -0.44f, -0.13f, -0.32f, 0, -0.13f, -0.32f, 0.44f, -0.13f, -0.32f, 0.88f, -0.13f, -0.32f, 1.32f, -0.13f, -0.32f, 1.76f, -0.13f, -0.32f, 2.2f, -0.13f, -0.32f],
                        [0.059964f, 0, 0, 0.998201f, 0.059964f, 0, 0, 0.998201f, 0.059964f, 0, 0, 0.998201f, 0.059964f, 0, 0, 0.998201f, 0.059964f, 0, 0, 0.998201f, 0.059964f, 0, 0, 0.998201f, 0.059964f, 0, 0, 0.998201f, 0.059964f, 0, 0, 0.998201f, 0.059964f, 0, 0, 0.998201f, 0.059964f, 0, 0, 0.998201f, 0.059964f, 0, 0, 0.998201f])
                ],
                Markers = []
            }
        ],
    };
}
