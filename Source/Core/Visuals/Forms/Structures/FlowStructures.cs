namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription WaterFlow() => new() {
        Structure = new() {
            Kind = "surface",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeFlow",
                Parameters = [
                    new() { Id = "across", Values = [5] },
                    new() { Id = "along", Values = [6] },
                    new() { Id = "halfWidth", Values = [3] },
                    new() { Id = "start", Values = [-2] },
                    new() { Id = "length", Values = [8] },
                    new() { Id = "columns", Values = [40] },
                    new() { Id = "rows", Values = [64] }
                ]
            },
            Connections = [
                new() {
                    Id = "water_layer/broken_foam",
                    Parent = "water_layer",
                    Child = "broken_foam",
                    Position = [0, 4.72f, 0.2950428f],
                    Detachable = true
                }
            ],
            Changes = ["transform", "material", "separate", "motion", "ground", "build"]
        },
        ConformToGround = true,
        Id = "water_flow",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["fluid.body"],
                Id = "water_layer",
                Surface = "water",
                Pivot = [0, 0, 0],
                Skin = true,
                HasBuildData = true,
                UseMatterSurface = true
            },
            new() {
                Roles = ["fluid.foam"],
                Id = "broken_foam",
                Surface = "foam",
                Pivot = [0, 0, 0],
                Skin = true,
                HasBuildData = true
            }
        ],
        Anchors = [
            new() {
                BuildAt = 0.04f,
                Id = "surface_0",
                Part = 0,
                Position = [-3, -2, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_0_0"
            },
            new() {
                BuildAt = 0.04f,
                Id = "surface_1",
                Part = 0,
                Position = [-1.5f, -2, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_0_1"
            },
            new() {
                BuildAt = 0.04f,
                Id = "surface_2",
                Part = 0,
                Position = [0, -2, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_0_2"
            },
            new() {
                BuildAt = 0.04f,
                Id = "surface_3",
                Part = 0,
                Position = [1.5f, -2, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_0_3"
            },
            new() {
                BuildAt = 0.04f,
                Id = "surface_4",
                Part = 0,
                Position = [3, -2, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_0_4"
            },
            new() {
                BuildAt = 0.232f,
                Id = "surface_5",
                Part = 0,
                Position = [-3, -0.4f, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_1_0"
            },
            new() {
                BuildAt = 0.232f,
                Id = "surface_6",
                Part = 0,
                Position = [-1.5f, -0.4f, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_1_1"
            },
            new() {
                BuildAt = 0.232f,
                Id = "surface_7",
                Part = 0,
                Position = [0, -0.4f, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_1_2"
            },
            new() {
                BuildAt = 0.232f,
                Id = "surface_8",
                Part = 0,
                Position = [1.5f, -0.4f, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_1_3"
            },
            new() {
                BuildAt = 0.232f,
                Id = "surface_9",
                Part = 0,
                Position = [3, -0.4f, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_1_4"
            },
            new() {
                BuildAt = 0.424f,
                Id = "surface_10",
                Part = 0,
                Position = [-3, 1.2f, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_2_0"
            },
            new() {
                BuildAt = 0.424f,
                Id = "surface_11",
                Part = 0,
                Position = [-1.5f, 1.2f, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_2_1"
            },
            new() {
                BuildAt = 0.424f,
                Id = "surface_12",
                Part = 0,
                Position = [0, 1.2f, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_2_2"
            },
            new() {
                BuildAt = 0.424f,
                Id = "surface_13",
                Part = 0,
                Position = [1.5f, 1.2f, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_2_3"
            },
            new() {
                BuildAt = 0.424f,
                Id = "surface_14",
                Part = 0,
                Position = [3, 1.2f, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_2_4"
            },
            new() {
                BuildAt = 0.616f,
                Id = "surface_15",
                Part = 0,
                Position = [-3, 2.8f, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_3_0"
            },
            new() {
                BuildAt = 0.616f,
                Id = "surface_16",
                Part = 0,
                Position = [-1.5f, 2.8f, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_3_1"
            },
            new() {
                BuildAt = 0.616f,
                Id = "surface_17",
                Part = 0,
                Position = [0, 2.8f, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_3_2"
            },
            new() {
                BuildAt = 0.616f,
                Id = "surface_18",
                Part = 0,
                Position = [1.5f, 2.8f, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_3_3"
            },
            new() {
                BuildAt = 0.616f,
                Id = "surface_19",
                Part = 0,
                Position = [3, 2.8f, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_3_4"
            },
            new() {
                BuildAt = 0.808f,
                Id = "surface_20",
                Part = 0,
                Position = [-3, 4.4f, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_4_0"
            },
            new() {
                BuildAt = 0.808f,
                Id = "surface_21",
                Part = 0,
                Position = [-1.5f, 4.4f, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_4_1"
            },
            new() {
                BuildAt = 0.808f,
                Id = "surface_22",
                Part = 0,
                Position = [0, 4.4f, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_4_2"
            },
            new() {
                BuildAt = 0.808f,
                Id = "surface_23",
                Part = 0,
                Position = [1.5f, 4.4f, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_4_3"
            },
            new() {
                BuildAt = 0.808f,
                Id = "surface_24",
                Part = 0,
                Position = [3, 4.4f, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_4_4"
            },
            new() {
                BuildAt = 1,
                Id = "surface_25",
                Part = 0,
                Position = [-3, 6, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_5_0"
            },
            new() {
                BuildAt = 1,
                Id = "surface_26",
                Part = 0,
                Position = [-1.5f, 6, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_5_1"
            },
            new() {
                BuildAt = 1,
                Id = "surface_27",
                Part = 0,
                Position = [0, 6, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_5_2"
            },
            new() {
                BuildAt = 1,
                Id = "surface_28",
                Part = 0,
                Position = [1.5f, 6, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_5_3"
            },
            new() {
                BuildAt = 1,
                Id = "surface_29",
                Part = 0,
                Position = [3, 6, 0.15f],
                Direction = [0, 1, 0],
                Control = "flow_5_4"
            }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            new() {
                BuildRange = [0, 0.04f],
                Id = "water_0_0",
                Part = 0,
                A = [-2.5646732f, -1.9091837f, 0.145f],
                B = [-1.2823366f, -2.027279f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_0_0", Weight = 0.6694947f },
                    new() { Control = "flow_0_1", Weight = 0.27374512f },
                    new() { Control = "flow_1_0", Weight = 0.040287364f },
                    new() { Control = "flow_1_1", Weight = 0.016472824f }
                ],
                BInfluences = [
                    new() { Control = "flow_0_1", Weight = 0.854891f },
                    new() { Control = "flow_0_2", Weight = 0.14510897f },
                    new() { Control = "flow_1_1", Weight = 0 },
                    new() { Control = "flow_1_2", Weight = 0 }
                ]
            },
            new() {
                BuildRange = [0, 0.04f],
                Id = "water_0_1",
                Part = 0,
                A = [-1.2823366f, -2.027279f, 0.145f],
                B = [0, -2, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_0_1", Weight = 0.854891f },
                    new() { Control = "flow_0_2", Weight = 0.14510897f },
                    new() { Control = "flow_1_1", Weight = 0 },
                    new() { Control = "flow_1_2", Weight = 0 }
                ],
                BInfluences = [
                    new() { Control = "flow_0_2", Weight = 1 },
                    new() { Control = "flow_0_3", Weight = 0 },
                    new() { Control = "flow_1_2", Weight = 0 },
                    new() { Control = "flow_1_3", Weight = 0 }
                ]
            },
            new() {
                BuildRange = [0, 0.04f],
                Id = "water_0_2",
                Part = 0,
                A = [0, -2, 0.145f],
                B = [1.2823366f, -1.9727211f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_0_2", Weight = 1 },
                    new() { Control = "flow_0_3", Weight = 0 },
                    new() { Control = "flow_1_2", Weight = 0 },
                    new() { Control = "flow_1_3", Weight = 0 }
                ],
                BInfluences = [
                    new() { Control = "flow_0_2", Weight = 0.14263496f },
                    new() { Control = "flow_0_3", Weight = 0.8403157f },
                    new() { Control = "flow_1_2", Weight = 0.0024740102f },
                    new() { Control = "flow_1_3", Weight = 0.014575317f }
                ]
            },
            new() {
                BuildRange = [0, 0.04f],
                Id = "water_0_3",
                Part = 0,
                A = [1.2823366f, -1.9727211f, 0.145f],
                B = [2.5646732f, -2.0908163f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_0_2", Weight = 0.14263496f },
                    new() { Control = "flow_0_3", Weight = 0.8403157f },
                    new() { Control = "flow_1_2", Weight = 0.0024740102f },
                    new() { Control = "flow_1_3", Weight = 0.014575317f }
                ],
                BInfluences = [
                    new() { Control = "flow_0_3", Weight = 0.29021794f },
                    new() { Control = "flow_0_4", Weight = 0.70978206f },
                    new() { Control = "flow_1_3", Weight = 0 },
                    new() { Control = "flow_1_4", Weight = 0 }
                ]
            },
            new() {
                BuildRange = [0.06f, 0.1f],
                Id = "water_1_0",
                Part = 0,
                A = [-2.7449305f, -1.4442241f, 0.145f],
                B = [-1.3724653f, -1.529956f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_0_0", Weight = 0.5416611f },
                    new() { Control = "flow_0_1", Weight = 0.110979035f },
                    new() { Control = "flow_1_0", Weight = 0.28829265f },
                    new() { Control = "flow_1_1", Weight = 0.059067268f }
                ],
                BInfluences = [
                    new() { Control = "flow_0_1", Weight = 0.6461772f },
                    new() { Control = "flow_0_2", Weight = 0.06004526f },
                    new() { Control = "flow_1_1", Weight = 0.26879963f },
                    new() { Control = "flow_1_2", Weight = 0.024977893f }
                ]
            },
            new() {
                BuildRange = [0.06f, 0.1f],
                Id = "water_1_1",
                Part = 0,
                A = [-1.3724653f, -1.529956f, 0.145f],
                B = [0, -1.5f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_0_1", Weight = 0.6461772f },
                    new() { Control = "flow_0_2", Weight = 0.06004526f },
                    new() { Control = "flow_1_1", Weight = 0.26879963f },
                    new() { Control = "flow_1_2", Weight = 0.024977893f }
                ],
                BInfluences = [
                    new() { Control = "flow_0_2", Weight = 0.6875f },
                    new() { Control = "flow_0_3", Weight = 0 },
                    new() { Control = "flow_1_2", Weight = 0.3125f },
                    new() { Control = "flow_1_3", Weight = 0 }
                ]
            },
            new() {
                BuildRange = [0.06f, 0.1f],
                Id = "water_1_2",
                Part = 0,
                A = [0, -1.5f, 0.145f],
                B = [1.3724653f, -1.4791894f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_0_2", Weight = 0.6875f },
                    new() { Control = "flow_0_3", Weight = 0 },
                    new() { Control = "flow_1_2", Weight = 0.3125f },
                    new() { Control = "flow_1_3", Weight = 0 }
                ],
                BInfluences = [
                    new() { Control = "flow_0_2", Weight = 0.057347555f },
                    new() { Control = "flow_0_3", Weight = 0.61714584f },
                    new() { Control = "flow_1_2", Weight = 0.027675597f },
                    new() { Control = "flow_1_3", Weight = 0.297831f }
                ]
            },
            new() {
                BuildRange = [0.06f, 0.1f],
                Id = "water_1_3",
                Part = 0,
                A = [1.3724653f, -1.4791894f, 0.145f],
                B = [2.7449305f, -1.6132346f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_0_2", Weight = 0.057347555f },
                    new() { Control = "flow_0_3", Weight = 0.61714584f },
                    new() { Control = "flow_1_2", Weight = 0.027675597f },
                    new() { Control = "flow_1_3", Weight = 0.297831f }
                ],
                BInfluences = [
                    new() { Control = "flow_0_3", Weight = 0.1289413f },
                    new() { Control = "flow_0_4", Weight = 0.6293304f },
                    new() { Control = "flow_1_3", Weight = 0.04110501f },
                    new() { Control = "flow_1_4", Weight = 0.20062332f }
                ]
            },
            new() {
                BuildRange = [0.12f, 0.16f],
                Id = "water_2_0",
                Part = 0,
                A = [-2.8554986f, -0.98701656f, 0.145f],
                B = [-1.4277493f, -1.0284696f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_0_0", Weight = 0.33154172f },
                    new() { Control = "flow_0_1", Weight = 0.035343654f },
                    new() { Control = "flow_1_0", Weight = 0.57212394f },
                    new() { Control = "flow_1_1", Weight = 0.060990673f }
                ],
                BInfluences = [
                    new() { Control = "flow_0_1", Weight = 0.3738737f },
                    new() { Control = "flow_0_2", Weight = 0.018919747f },
                    new() { Control = "flow_1_1", Weight = 0.5779591f },
                    new() { Control = "flow_1_2", Weight = 0.029247418f }
                ]
            },
            new() {
                BuildRange = [0.12f, 0.16f],
                Id = "water_2_1",
                Part = 0,
                A = [-1.4277493f, -1.0284696f, 0.145f],
                B = [0, -1, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_0_1", Weight = 0.3738737f },
                    new() { Control = "flow_0_2", Weight = 0.018919747f },
                    new() { Control = "flow_1_1", Weight = 0.5779591f },
                    new() { Control = "flow_1_2", Weight = 0.029247418f }
                ],
                BInfluences = [
                    new() { Control = "flow_0_2", Weight = 0.375f },
                    new() { Control = "flow_0_3", Weight = 0 },
                    new() { Control = "flow_1_2", Weight = 0.625f },
                    new() { Control = "flow_1_3", Weight = 0 }
                ]
            },
            new() {
                BuildRange = [0.12f, 0.16f],
                Id = "water_2_2",
                Part = 0,
                A = [0, -1, 0.145f],
                B = [1.4277493f, -0.9885502f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_0_2", Weight = 0.375f },
                    new() { Control = "flow_0_3", Weight = 0 },
                    new() { Control = "flow_1_2", Weight = 0.625f },
                    new() { Control = "flow_1_3", Weight = 0 }
                ],
                BInfluences = [
                    new() { Control = "flow_0_2", Weight = 0.017717995f },
                    new() { Control = "flow_0_3", Weight = 0.35012585f },
                    new() { Control = "flow_1_2", Weight = 0.030449169f },
                    new() { Control = "flow_1_3", Weight = 0.601707f }
                ]
            },
            new() {
                BuildRange = [0.12f, 0.16f],
                Id = "water_2_3",
                Part = 0,
                A = [1.4277493f, -0.9885502f, 0.145f],
                B = [2.8554986f, -1.1199151f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_0_2", Weight = 0.017717995f },
                    new() { Control = "flow_0_3", Weight = 0.35012585f },
                    new() { Control = "flow_1_2", Weight = 0.030449169f },
                    new() { Control = "flow_1_3", Weight = 0.601707f }
                ],
                BInfluences = [
                    new() { Control = "flow_0_3", Weight = 0.04334534f },
                    new() { Control = "flow_0_4", Weight = 0.4066016f },
                    new() { Control = "flow_1_3", Weight = 0.05298899f },
                    new() { Control = "flow_1_4", Weight = 0.49706405f }
                ]
            },
            new() {
                BuildRange = [0.18f, 0.22f],
                Id = "water_3_0",
                Part = 0,
                A = [-2.8755944f, -0.5316135f, 0.145f],
                B = [-1.4377972f, -0.5230263f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_0_0", Weight = 0.075436175f },
                    new() { Control = "flow_0_1", Weight = 0.0068222717f },
                    new() { Control = "flow_1_0", Weight = 0.84162676f },
                    new() { Control = "flow_1_1", Weight = 0.07611477f }
                ],
                BInfluences = [
                    new() { Control = "flow_0_1", Weight = 0.073702864f },
                    new() { Control = "flow_0_2", Weight = 0.003188574f },
                    new() { Control = "flow_1_1", Weight = 0.8848286f },
                    new() { Control = "flow_1_2", Weight = 0.038279943f }
                ]
            },
            new() {
                BuildRange = [0.18f, 0.22f],
                Id = "water_3_1",
                Part = 0,
                A = [-1.4377972f, -0.5230263f, 0.145f],
                B = [0, -0.5f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_0_1", Weight = 0.073702864f },
                    new() { Control = "flow_0_2", Weight = 0.003188574f },
                    new() { Control = "flow_1_1", Weight = 0.8848286f },
                    new() { Control = "flow_1_2", Weight = 0.038279943f }
                ],
                BInfluences = [
                    new() { Control = "flow_0_2", Weight = 0.0625f },
                    new() { Control = "flow_0_3", Weight = 0 },
                    new() { Control = "flow_1_2", Weight = 0.9375f },
                    new() { Control = "flow_1_3", Weight = 0 }
                ]
            },
            new() {
                BuildRange = [0.18f, 0.22f],
                Id = "water_3_2",
                Part = 0,
                A = [0, -0.5f, 0.145f],
                B = [1.4377972f, -0.49950224f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_0_2", Weight = 0.0625f },
                    new() { Control = "flow_0_3", Weight = 0 },
                    new() { Control = "flow_1_2", Weight = 0.9375f },
                    new() { Control = "flow_1_3", Weight = 0 }
                ],
                BInfluences = [
                    new() { Control = "flow_0_2", Weight = 0.0025788816f },
                    new() { Control = "flow_0_3", Weight = 0.05961002f },
                    new() { Control = "flow_1_2", Weight = 0.038889635f },
                    new() { Control = "flow_1_3", Weight = 0.8989215f }
                ]
            },
            new() {
                BuildRange = [0.18f, 0.22f],
                Id = "water_3_3",
                Part = 0,
                A = [1.4377972f, -0.49950224f, 0.145f],
                B = [2.8755944f, -0.6099292f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_0_2", Weight = 0.0025788816f },
                    new() { Control = "flow_0_3", Weight = 0.05961002f },
                    new() { Control = "flow_1_2", Weight = 0.038889635f },
                    new() { Control = "flow_1_3", Weight = 0.8989215f }
                ],
                BInfluences = [
                    new() { Control = "flow_0_3", Weight = 0.010881817f },
                    new() { Control = "flow_0_4", Weight = 0.12032395f },
                    new() { Control = "flow_1_3", Weight = 0.07205522f },
                    new() { Control = "flow_1_4", Weight = 0.79673904f }
                ]
            },
            new() {
                BuildRange = [0.24f, 0.28f],
                Id = "water_4_0",
                Part = 0,
                A = [-2.850263f, -0.07181666f, 0.145f],
                B = [-1.4251316f, -0.014382767f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_1_0", Weight = 0.7155363f },
                    new() { Control = "flow_1_1", Weight = 0.07934914f },
                    new() { Control = "flow_2_0", Weight = 0.1846391f },
                    new() { Control = "flow_2_1", Weight = 0.020475488f }
                ],
                BInfluences = [
                    new() { Control = "flow_1_1", Weight = 0.7211063f },
                    new() { Control = "flow_1_2", Weight = 0.03788291f },
                    new() { Control = "flow_2_1", Weight = 0.22898136f },
                    new() { Control = "flow_2_2", Weight = 0.012029406f }
                ]
            },
            new() {
                BuildRange = [0.24f, 0.28f],
                Id = "water_4_1",
                Part = 0,
                A = [-1.4251316f, -0.014382767f, 0.145f],
                B = [0, 0, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_1_1", Weight = 0.7211063f },
                    new() { Control = "flow_1_2", Weight = 0.03788291f },
                    new() { Control = "flow_2_1", Weight = 0.22898136f },
                    new() { Control = "flow_2_2", Weight = 0.012029406f }
                ],
                BInfluences = [
                    new() { Control = "flow_1_2", Weight = 0.75f },
                    new() { Control = "flow_1_3", Weight = 0 },
                    new() { Control = "flow_2_2", Weight = 0.25f },
                    new() { Control = "flow_2_3", Weight = 0 }
                ]
            },
            new() {
                BuildRange = [0.24f, 0.28f],
                Id = "water_4_2",
                Part = 0,
                A = [0, 0, 0.145f],
                B = [1.4251316f, -0.010523497f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_1_2", Weight = 0.75f },
                    new() { Control = "flow_1_3", Weight = 0 },
                    new() { Control = "flow_2_2", Weight = 0.25f },
                    new() { Control = "flow_2_3", Weight = 0 }
                ],
                BInfluences = [
                    new() { Control = "flow_1_2", Weight = 0.03776252f },
                    new() { Control = "flow_1_3", Weight = 0.7188147f },
                    new() { Control = "flow_2_2", Weight = 0.012149796f },
                    new() { Control = "flow_2_3", Weight = 0.23127303f }
                ]
            },
            new() {
                BuildRange = [0.24f, 0.28f],
                Id = "water_4_3",
                Part = 0,
                A = [1.4251316f, -0.010523497f, 0.145f],
                B = [2.850263f, -0.08466484f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_1_2", Weight = 0.03776252f },
                    new() { Control = "flow_1_3", Weight = 0.7188147f },
                    new() { Control = "flow_2_2", Weight = 0.012149796f },
                    new() { Control = "flow_2_3", Weight = 0.23127303f }
                ],
                BInfluences = [
                    new() { Control = "flow_1_3", Weight = 0.080150746f },
                    new() { Control = "flow_1_4", Weight = 0.7227648f },
                    new() { Control = "flow_2_3", Weight = 0.019673884f },
                    new() { Control = "flow_2_4", Weight = 0.17741059f }
                ]
            },
            new() {
                BuildRange = [0.3f, 0.34f],
                Id = "water_5_0",
                Part = 0,
                A = [-2.8533673f, 0.39796162f, 0.145f],
                B = [-1.4266837f, 0.49625975f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_1_0", Weight = 0.4522719f },
                    new() { Control = "flow_1_1", Weight = 0.04900208f },
                    new() { Control = "flow_2_0", Weight = 0.44997302f },
                    new() { Control = "flow_2_1", Weight = 0.048753005f }
                ],
                BInfluences = [
                    new() { Control = "flow_1_1", Weight = 0.41833946f },
                    new() { Control = "flow_1_2", Weight = 0.021498185f },
                    new() { Control = "flow_2_1", Weight = 0.532783f },
                    new() { Control = "flow_2_2", Weight = 0.02737936f }
                ]
            },
            new() {
                BuildRange = [0.3f, 0.34f],
                Id = "water_5_1",
                Part = 0,
                A = [-1.4266837f, 0.49625975f, 0.145f],
                B = [0, 0.5f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_1_1", Weight = 0.41833946f },
                    new() { Control = "flow_1_2", Weight = 0.021498185f },
                    new() { Control = "flow_2_1", Weight = 0.532783f },
                    new() { Control = "flow_2_2", Weight = 0.02737936f }
                ],
                BInfluences = [
                    new() { Control = "flow_1_2", Weight = 0.4375f },
                    new() { Control = "flow_1_3", Weight = 0 },
                    new() { Control = "flow_2_2", Weight = 0.5625f },
                    new() { Control = "flow_2_3", Weight = 0 }
                ]
            },
            new() {
                BuildRange = [0.3f, 0.34f],
                Id = "water_5_2",
                Part = 0,
                A = [0, 0.5f, 0.145f],
                B = [1.4266837f, 0.47991785f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_1_2", Weight = 0.4375f },
                    new() { Control = "flow_1_3", Weight = 0 },
                    new() { Control = "flow_2_2", Weight = 0.5625f },
                    new() { Control = "flow_2_3", Weight = 0 }
                ],
                BInfluences = [
                    new() { Control = "flow_1_2", Weight = 0.021997403f },
                    new() { Control = "flow_1_3", Weight = 0.42805395f },
                    new() { Control = "flow_2_2", Weight = 0.02688014f },
                    new() { Control = "flow_2_3", Weight = 0.52306855f }
                ]
            },
            new() {
                BuildRange = [0.3f, 0.34f],
                Id = "water_5_3",
                Part = 0,
                A = [1.4266837f, 0.47991785f, 0.145f],
                B = [2.8533673f, 0.45236668f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_1_2", Weight = 0.021997403f },
                    new() { Control = "flow_1_3", Weight = 0.42805395f },
                    new() { Control = "flow_2_2", Weight = 0.02688014f },
                    new() { Control = "flow_2_3", Weight = 0.52306855f }
                ],
                BInfluences = [
                    new() { Control = "flow_1_3", Weight = 0.0456781f },
                    new() { Control = "flow_1_4", Weight = 0.42159274f },
                    new() { Control = "flow_2_3", Weight = 0.052076988f },
                    new() { Control = "flow_2_4", Weight = 0.48065218f }
                ]
            },
            new() {
                BuildRange = [0.36f, 0.4f],
                Id = "water_6_0",
                Part = 0,
                A = [-2.923533f, 0.8819217f, 0.145f],
                B = [-1.4617665f, 1.0074221f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_1_0", Weight = 0.18866457f },
                    new() { Control = "flow_1_1", Weight = 0.010134375f },
                    new() { Control = "flow_2_0", Weight = 0.76035744f },
                    new() { Control = "flow_2_1", Weight = 0.040843636f }
                ],
                BInfluences = [
                    new() { Control = "flow_1_1", Weight = 0.11729329f },
                    new() { Control = "flow_1_2", Weight = 0.0030678867f },
                    new() { Control = "flow_2_1", Weight = 0.8572177f },
                    new() { Control = "flow_2_2", Weight = 0.02242112f }
                ]
            },
            new() {
                BuildRange = [0.36f, 0.4f],
                Id = "water_6_1",
                Part = 0,
                A = [-1.4617665f, 1.0074221f, 0.145f],
                B = [0, 1, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_1_1", Weight = 0.11729329f },
                    new() { Control = "flow_1_2", Weight = 0.0030678867f },
                    new() { Control = "flow_2_1", Weight = 0.8572177f },
                    new() { Control = "flow_2_2", Weight = 0.02242112f }
                ],
                BInfluences = [
                    new() { Control = "flow_1_2", Weight = 0.125f },
                    new() { Control = "flow_1_3", Weight = 0 },
                    new() { Control = "flow_2_2", Weight = 0.875f },
                    new() { Control = "flow_2_3", Weight = 0 }
                ]
            },
            new() {
                BuildRange = [0.36f, 0.4f],
                Id = "water_6_2",
                Part = 0,
                A = [0, 1, 0.145f],
                B = [1.4617665f, 0.9731503f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_1_2", Weight = 0.125f },
                    new() { Control = "flow_1_3", Weight = 0 },
                    new() { Control = "flow_2_2", Weight = 0.875f },
                    new() { Control = "flow_2_3", Weight = 0 }
                ],
                BInfluences = [
                    new() { Control = "flow_1_2", Weight = 0.003613858f },
                    new() { Control = "flow_1_3", Weight = 0.13816719f },
                    new() { Control = "flow_2_2", Weight = 0.021875147f },
                    new() { Control = "flow_2_3", Weight = 0.8363438f }
                ]
            },
            new() {
                BuildRange = [0.36f, 0.4f],
                Id = "water_6_3",
                Part = 0,
                A = [1.4617665f, 0.9731503f, 0.145f],
                B = [2.923533f, 0.99601847f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_1_2", Weight = 0.003613858f },
                    new() { Control = "flow_1_3", Weight = 0.13816719f },
                    new() { Control = "flow_2_2", Weight = 0.021875147f },
                    new() { Control = "flow_2_3", Weight = 0.8363438f }
                ],
                BInfluences = [
                    new() { Control = "flow_1_3", Weight = 0.006499107f },
                    new() { Control = "flow_1_4", Weight = 0.12098934f },
                    new() { Control = "flow_2_3", Weight = 0.044478904f },
                    new() { Control = "flow_2_4", Weight = 0.8280327f }
                ]
            },
            new() {
                BuildRange = [0.42f, 0.46f],
                Id = "water_7_0",
                Part = 0,
                A = [-3.0287127f, 1.3822929f, 0.145f],
                B = [-1.5143564f, 1.517553f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_2_0", Weight = 0.886067f },
                    new() { Control = "flow_2_1", Weight = 0 },
                    new() { Control = "flow_3_0", Weight = 0.11393302f },
                    new() { Control = "flow_3_1", Weight = 0 }
                ],
                BInfluences = [
                    new() { Control = "flow_2_0", Weight = 0.0076713776f },
                    new() { Control = "flow_2_1", Weight = 0.79385805f },
                    new() { Control = "flow_3_0", Weight = 0.0018995468f },
                    new() { Control = "flow_3_1", Weight = 0.19657102f }
                ]
            },
            new() {
                BuildRange = [0.42f, 0.46f],
                Id = "water_7_1",
                Part = 0,
                A = [-1.5143564f, 1.517553f, 0.145f],
                B = [0, 1.5f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_2_0", Weight = 0.0076713776f },
                    new() { Control = "flow_2_1", Weight = 0.79385805f },
                    new() { Control = "flow_3_0", Weight = 0.0018995468f },
                    new() { Control = "flow_3_1", Weight = 0.19657102f }
                ],
                BInfluences = [
                    new() { Control = "flow_2_2", Weight = 0.8125f },
                    new() { Control = "flow_2_3", Weight = 0 },
                    new() { Control = "flow_3_2", Weight = 0.1875f },
                    new() { Control = "flow_3_3", Weight = 0 }
                ]
            },
            new() {
                BuildRange = [0.42f, 0.46f],
                Id = "water_7_2",
                Part = 0,
                A = [0, 1.5f, 0.145f],
                B = [1.5143564f, 1.4701145f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_2_2", Weight = 0.8125f },
                    new() { Control = "flow_2_3", Weight = 0 },
                    new() { Control = "flow_3_2", Weight = 0.1875f },
                    new() { Control = "flow_3_3", Weight = 0 }
                ],
                BInfluences = [
                    new() { Control = "flow_2_3", Weight = 0.8232233f },
                    new() { Control = "flow_2_4", Weight = 0.007955146f },
                    new() { Control = "flow_3_3", Weight = 0.16720577f },
                    new() { Control = "flow_3_4", Weight = 0.0016157783f }
                ]
            },
            new() {
                BuildRange = [0.42f, 0.46f],
                Id = "water_7_3",
                Part = 0,
                A = [1.5143564f, 1.4701145f, 0.145f],
                B = [3.0287127f, 1.5402237f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_2_3", Weight = 0.8232233f },
                    new() { Control = "flow_2_4", Weight = 0.007955146f },
                    new() { Control = "flow_3_3", Weight = 0.16720577f },
                    new() { Control = "flow_3_4", Weight = 0.0016157783f }
                ],
                BInfluences = [
                    new() { Control = "flow_2_3", Weight = 0 },
                    new() { Control = "flow_2_4", Weight = 0.7873602f },
                    new() { Control = "flow_3_3", Weight = 0 },
                    new() { Control = "flow_3_4", Weight = 0.21263981f }
                ]
            },
            new() {
                BuildRange = [0.48f, 0.52f],
                Id = "water_8_0",
                Part = 0,
                A = [-3.0916488f, 1.8990235f, 0.145f],
                B = [-1.5458244f, 2.0252442f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_2_0", Weight = 0.56311035f },
                    new() { Control = "flow_2_1", Weight = 0 },
                    new() { Control = "flow_3_0", Weight = 0.43688968f },
                    new() { Control = "flow_3_1", Weight = 0 }
                ],
                BInfluences = [
                    new() { Control = "flow_2_0", Weight = 0.014792816f },
                    new() { Control = "flow_2_1", Weight = 0.4694296f },
                    new() { Control = "flow_3_0", Weight = 0.015756814f },
                    new() { Control = "flow_3_1", Weight = 0.50002074f }
                ]
            },
            new() {
                BuildRange = [0.48f, 0.52f],
                Id = "water_8_1",
                Part = 0,
                A = [-1.5458244f, 2.0252442f, 0.145f],
                B = [0, 2, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_2_0", Weight = 0.014792816f },
                    new() { Control = "flow_2_1", Weight = 0.4694296f },
                    new() { Control = "flow_3_0", Weight = 0.015756814f },
                    new() { Control = "flow_3_1", Weight = 0.50002074f }
                ],
                BInfluences = [
                    new() { Control = "flow_2_2", Weight = 0.5f },
                    new() { Control = "flow_2_3", Weight = 0 },
                    new() { Control = "flow_3_2", Weight = 0.5f },
                    new() { Control = "flow_3_3", Weight = 0 }
                ]
            },
            new() {
                BuildRange = [0.48f, 0.52f],
                Id = "water_8_2",
                Part = 0,
                A = [0, 2, 0.145f],
                B = [1.5458244f, 1.9712323f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_2_2", Weight = 0.5f },
                    new() { Control = "flow_2_3", Weight = 0 },
                    new() { Control = "flow_3_2", Weight = 0.5f },
                    new() { Control = "flow_3_3", Weight = 0 }
                ],
                BInfluences = [
                    new() { Control = "flow_2_3", Weight = 0.5021557f },
                    new() { Control = "flow_2_4", Weight = 0.015824093f },
                    new() { Control = "flow_3_3", Weight = 0.46729463f },
                    new() { Control = "flow_3_4", Weight = 0.014725538f }
                ]
            },
            new() {
                BuildRange = [0.48f, 0.52f],
                Id = "water_8_3",
                Part = 0,
                A = [1.5458244f, 1.9712323f, 0.145f],
                B = [3.0916488f, 2.0788383f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_2_3", Weight = 0.5021557f },
                    new() { Control = "flow_2_4", Weight = 0.015824093f },
                    new() { Control = "flow_3_3", Weight = 0.46729463f },
                    new() { Control = "flow_3_4", Weight = 0.014725538f }
                ],
                BInfluences = [
                    new() { Control = "flow_2_3", Weight = 0 },
                    new() { Control = "flow_2_4", Weight = 0.450726f },
                    new() { Control = "flow_3_3", Weight = 0 },
                    new() { Control = "flow_3_4", Weight = 0.54927397f }
                ]
            },
            new() {
                BuildRange = [0.54f, 0.58f],
                Id = "water_9_0",
                Part = 0,
                A = [-3.0551667f, 2.4297884f, 0.145f],
                B = [-1.5275834f, 2.5294268f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_2_0", Weight = 0.2313823f },
                    new() { Control = "flow_2_1", Weight = 0 },
                    new() { Control = "flow_3_0", Weight = 0.7686177f },
                    new() { Control = "flow_3_1", Weight = 0 }
                ],
                BInfluences = [
                    new() { Control = "flow_2_0", Weight = 0.003109721f },
                    new() { Control = "flow_2_1", Weight = 0.16599853f },
                    new() { Control = "flow_3_0", Weight = 0.015279216f },
                    new() { Control = "flow_3_1", Weight = 0.81561255f }
                ]
            },
            new() {
                BuildRange = [0.54f, 0.58f],
                Id = "water_9_1",
                Part = 0,
                A = [-1.5275834f, 2.5294268f, 0.145f],
                B = [0, 2.5f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_2_0", Weight = 0.003109721f },
                    new() { Control = "flow_2_1", Weight = 0.16599853f },
                    new() { Control = "flow_3_0", Weight = 0.015279216f },
                    new() { Control = "flow_3_1", Weight = 0.81561255f }
                ],
                BInfluences = [
                    new() { Control = "flow_2_2", Weight = 0.1875f },
                    new() { Control = "flow_2_3", Weight = 0 },
                    new() { Control = "flow_3_2", Weight = 0.8125f },
                    new() { Control = "flow_3_3", Weight = 0 }
                ]
            },
            new() {
                BuildRange = [0.54f, 0.58f],
                Id = "water_9_2",
                Part = 0,
                A = [0, 2.5f, 0.145f],
                B = [1.5275834f, 2.4763484f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_2_2", Weight = 0.1875f },
                    new() { Control = "flow_2_3", Weight = 0 },
                    new() { Control = "flow_3_2", Weight = 0.8125f },
                    new() { Control = "flow_3_3", Weight = 0 }
                ],
                BInfluences = [
                    new() { Control = "flow_2_3", Weight = 0.19856253f },
                    new() { Control = "flow_2_4", Weight = 0.0037197561f },
                    new() { Control = "flow_3_3", Weight = 0.7830485f },
                    new() { Control = "flow_3_4", Weight = 0.014669181f }
                ]
            },
            new() {
                BuildRange = [0.54f, 0.58f],
                Id = "water_9_3",
                Part = 0,
                A = [1.5275834f, 2.4763484f, 0.145f],
                B = [3.0551667f, 2.6064959f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_2_3", Weight = 0.19856253f },
                    new() { Control = "flow_2_4", Weight = 0.0037197561f },
                    new() { Control = "flow_3_3", Weight = 0.7830485f },
                    new() { Control = "flow_3_4", Weight = 0.014669181f }
                ],
                BInfluences = [
                    new() { Control = "flow_2_3", Weight = 0 },
                    new() { Control = "flow_2_4", Weight = 0.12094015f },
                    new() { Control = "flow_3_3", Weight = 0 },
                    new() { Control = "flow_3_4", Weight = 0.87905985f }
                ]
            },
            new() {
                BuildRange = [0.6f, 0.64f],
                Id = "water_10_0",
                Part = 0,
                A = [-2.9306736f, 2.9703116f, 0.145f],
                B = [-1.4653368f, 3.0295196f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_3_0", Weight = 0.8522574f },
                    new() { Control = "flow_3_1", Weight = 0.041297935f },
                    new() { Control = "flow_4_0", Weight = 0.10152509f },
                    new() { Control = "flow_4_1", Weight = 0.0049196132f }
                ],
                BInfluences = [
                    new() { Control = "flow_3_1", Weight = 0.8367564f },
                    new() { Control = "flow_3_2", Weight = 0.019793827f },
                    new() { Control = "flow_4_1", Weight = 0.14013478f },
                    new() { Control = "flow_4_2", Weight = 0.0033149477f }
                ]
            },
            new() {
                BuildRange = [0.6f, 0.64f],
                Id = "water_10_1",
                Part = 0,
                A = [-1.4653368f, 3.0295196f, 0.145f],
                B = [0, 3, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_3_1", Weight = 0.8367564f },
                    new() { Control = "flow_3_2", Weight = 0.019793827f },
                    new() { Control = "flow_4_1", Weight = 0.14013478f },
                    new() { Control = "flow_4_2", Weight = 0.0033149477f }
                ],
                BInfluences = [
                    new() { Control = "flow_3_2", Weight = 0.875f },
                    new() { Control = "flow_3_3", Weight = 0 },
                    new() { Control = "flow_4_2", Weight = 0.125f },
                    new() { Control = "flow_4_3", Weight = 0 }
                ]
            },
            new() {
                BuildRange = [0.6f, 0.64f],
                Id = "water_10_2",
                Part = 0,
                A = [0, 3, 0.145f],
                B = [1.4653368f, 2.9847517f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_3_2", Weight = 0.875f },
                    new() { Control = "flow_3_3", Weight = 0 },
                    new() { Control = "flow_4_2", Weight = 0.125f },
                    new() { Control = "flow_4_3", Weight = 0 }
                ],
                BInfluences = [
                    new() { Control = "flow_3_2", Weight = 0.02044041f },
                    new() { Control = "flow_3_3", Weight = 0.86408985f },
                    new() { Control = "flow_4_2", Weight = 0.002668365f },
                    new() { Control = "flow_4_3", Weight = 0.1128014f }
                ]
            },
            new() {
                BuildRange = [0.6f, 0.64f],
                Id = "water_10_3",
                Part = 0,
                A = [1.4653368f, 2.9847517f, 0.145f],
                B = [2.9306736f, 3.1193519f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_3_2", Weight = 0.02044041f },
                    new() { Control = "flow_3_3", Weight = 0.86408985f },
                    new() { Control = "flow_4_2", Weight = 0.002668365f },
                    new() { Control = "flow_4_3", Weight = 0.1128014f }
                ],
                BInfluences = [
                    new() { Control = "flow_3_3", Weight = 0.036992762f },
                    new() { Control = "flow_3_4", Weight = 0.76341236f },
                    new() { Control = "flow_4_3", Weight = 0.009224787f },
                    new() { Control = "flow_4_4", Weight = 0.19037013f }
                ]
            },
            new() {
                BuildRange = [0.66f, 0.7f],
                Id = "water_11_0",
                Part = 0,
                A = [-2.7878833f, 3.514961f, 0.145f],
                B = [-1.3939416f, 3.5255096f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_3_0", Weight = 0.4749279f },
                    new() { Control = "flow_3_1", Weight = 0.07822149f },
                    new() { Control = "flow_4_0", Weight = 0.38366094f },
                    new() { Control = "flow_4_1", Weight = 0.06318966f }
                ],
                BInfluences = [
                    new() { Control = "flow_3_1", Weight = 0.5079119f },
                    new() { Control = "flow_3_2", Weight = 0.038644593f },
                    new() { Control = "flow_4_1", Weight = 0.42138252f },
                    new() { Control = "flow_4_2", Weight = 0.032060985f }
                ]
            },
            new() {
                BuildRange = [0.66f, 0.7f],
                Id = "water_11_1",
                Part = 0,
                A = [-1.3939416f, 3.5255096f, 0.145f],
                B = [0, 3.5f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_3_1", Weight = 0.5079119f },
                    new() { Control = "flow_3_2", Weight = 0.038644593f },
                    new() { Control = "flow_4_1", Weight = 0.42138252f },
                    new() { Control = "flow_4_2", Weight = 0.032060985f }
                ],
                BInfluences = [
                    new() { Control = "flow_3_2", Weight = 0.5625f },
                    new() { Control = "flow_3_3", Weight = 0 },
                    new() { Control = "flow_4_2", Weight = 0.4375f },
                    new() { Control = "flow_4_3", Weight = 0 }
                ]
            },
            new() {
                BuildRange = [0.66f, 0.7f],
                Id = "water_11_2",
                Part = 0,
                A = [0, 3.5f, 0.145f],
                B = [1.3939416f, 3.4952743f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_3_2", Weight = 0.5625f },
                    new() { Control = "flow_3_3", Weight = 0 },
                    new() { Control = "flow_4_2", Weight = 0.4375f },
                    new() { Control = "flow_4_3", Weight = 0 }
                ],
                BInfluences = [
                    new() { Control = "flow_3_2", Weight = 0.039980724f },
                    new() { Control = "flow_3_3", Weight = 0.5254729f },
                    new() { Control = "flow_4_2", Weight = 0.030724853f },
                    new() { Control = "flow_4_3", Weight = 0.40382153f }
                ]
            },
            new() {
                BuildRange = [0.66f, 0.7f],
                Id = "water_11_3",
                Part = 0,
                A = [1.3939416f, 3.4952743f, 0.145f],
                B = [2.7878833f, 3.61562f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_3_2", Weight = 0.039980724f },
                    new() { Control = "flow_3_3", Weight = 0.5254729f },
                    new() { Control = "flow_4_2", Weight = 0.030724853f },
                    new() { Control = "flow_4_3", Weight = 0.40382153f }
                ],
                BInfluences = [
                    new() { Control = "flow_3_3", Weight = 0.06932507f },
                    new() { Control = "flow_3_4", Weight = 0.42091253f },
                    new() { Control = "flow_4_3", Weight = 0.07208609f },
                    new() { Control = "flow_4_4", Weight = 0.4376763f }
                ]
            },
            new() {
                BuildRange = [0.72f, 0.76f],
                Id = "water_12_0",
                Part = 0,
                A = [-2.6955836f, 4.057531f, 0.145f],
                B = [-1.3477918f, 4.0179543f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_3_0", Weight = 0.17060427f },
                    new() { Control = "flow_3_1", Weight = 0.043438803f },
                    new() { Control = "flow_4_0", Weight = 0.6264515f },
                    new() { Control = "flow_4_1", Weight = 0.1595054f }
                ],
                BInfluences = [
                    new() { Control = "flow_3_1", Weight = 0.21454927f },
                    new() { Control = "flow_3_2", Weight = 0.024229372f },
                    new() { Control = "flow_4_1", Weight = 0.6839786f },
                    new() { Control = "flow_4_2", Weight = 0.07724273f }
                ]
            },
            new() {
                BuildRange = [0.72f, 0.76f],
                Id = "water_12_1",
                Part = 0,
                A = [-1.3477918f, 4.0179543f, 0.145f],
                B = [0, 4, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_3_1", Weight = 0.21454927f },
                    new() { Control = "flow_3_2", Weight = 0.024229372f },
                    new() { Control = "flow_4_1", Weight = 0.6839786f },
                    new() { Control = "flow_4_2", Weight = 0.07724273f }
                ],
                BInfluences = [
                    new() { Control = "flow_3_2", Weight = 0.25f },
                    new() { Control = "flow_3_3", Weight = 0 },
                    new() { Control = "flow_4_2", Weight = 0.75f },
                    new() { Control = "flow_4_3", Weight = 0 }
                ]
            },
            new() {
                BuildRange = [0.72f, 0.76f],
                Id = "water_12_2",
                Part = 0,
                A = [0, 4, 0.145f],
                B = [1.3477918f, 4.0064535f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_3_2", Weight = 0.25f },
                    new() { Control = "flow_3_3", Weight = 0 },
                    new() { Control = "flow_4_2", Weight = 0.75f },
                    new() { Control = "flow_4_3", Weight = 0 }
                ],
                BInfluences = [
                    new() { Control = "flow_3_2", Weight = 0.024958739f },
                    new() { Control = "flow_3_3", Weight = 0.22100776f },
                    new() { Control = "flow_4_2", Weight = 0.076513365f },
                    new() { Control = "flow_4_3", Weight = 0.67752016f }
                ]
            },
            new() {
                BuildRange = [0.72f, 0.76f],
                Id = "water_12_3",
                Part = 0,
                A = [1.3477918f, 4.0064535f, 0.145f],
                B = [2.6955836f, 4.0958185f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_3_2", Weight = 0.024958739f },
                    new() { Control = "flow_3_3", Weight = 0.22100776f },
                    new() { Control = "flow_4_2", Weight = 0.076513365f },
                    new() { Control = "flow_4_3", Weight = 0.67752016f }
                ],
                BInfluences = [
                    new() { Control = "flow_3_3", Weight = 0.038582426f },
                    new() { Control = "flow_3_4", Weight = 0.15153104f },
                    new() { Control = "flow_4_3", Weight = 0.16436177f },
                    new() { Control = "flow_4_4", Weight = 0.64552474f }
                ]
            },
            new() {
                BuildRange = [0.78f, 0.82f],
                Id = "water_13_0",
                Part = 0,
                A = [-2.6655436f, 4.5921054f, 0.145f],
                B = [-1.3327718f, 4.5079036f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_4_0", Weight = 0.6837345f },
                    new() { Control = "flow_4_1", Weight = 0.19619977f },
                    new() { Control = "flow_5_0", Weight = 0.09329458f },
                    new() { Control = "flow_5_1", Weight = 0.026771178f }
                ],
                BInfluences = [
                    new() { Control = "flow_4_1", Weight = 0.82859343f },
                    new() { Control = "flow_4_2", Weight = 0.10396694f },
                    new() { Control = "flow_5_1", Weight = 0.059921075f },
                    new() { Control = "flow_5_2", Weight = 0.0075185373f }
                ]
            },
            new() {
                BuildRange = [0.78f, 0.82f],
                Id = "water_13_1",
                Part = 0,
                A = [-1.3327718f, 4.5079036f, 0.145f],
                B = [0, 4.5f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_4_1", Weight = 0.82859343f },
                    new() { Control = "flow_4_2", Weight = 0.10396694f },
                    new() { Control = "flow_5_1", Weight = 0.059921075f },
                    new() { Control = "flow_5_2", Weight = 0.0075185373f }
                ],
                BInfluences = [
                    new() { Control = "flow_4_2", Weight = 0.9375f },
                    new() { Control = "flow_4_3", Weight = 0 },
                    new() { Control = "flow_5_2", Weight = 0.0625f },
                    new() { Control = "flow_5_3", Weight = 0 }
                ]
            },
            new() {
                BuildRange = [0.78f, 0.82f],
                Id = "water_13_2",
                Part = 0,
                A = [0, 4.5f, 0.145f],
                B = [1.3327718f, 4.516736f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_4_2", Weight = 0.9375f },
                    new() { Control = "flow_4_3", Weight = 0 },
                    new() { Control = "flow_5_2", Weight = 0.0625f },
                    new() { Control = "flow_5_3", Weight = 0 }
                ],
                BInfluences = [
                    new() { Control = "flow_4_2", Weight = 0.103351496f },
                    new() { Control = "flow_4_3", Weight = 0.8236885f },
                    new() { Control = "flow_5_2", Weight = 0.008133983f },
                    new() { Control = "flow_5_3", Weight = 0.06482604f }
                ]
            },
            new() {
                BuildRange = [0.78f, 0.82f],
                Id = "water_13_3",
                Part = 0,
                A = [1.3327718f, 4.516736f, 0.145f],
                B = [2.6655436f, 4.5627f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_4_2", Weight = 0.103351496f },
                    new() { Control = "flow_4_3", Weight = 0.8236885f },
                    new() { Control = "flow_5_2", Weight = 0.008133983f },
                    new() { Control = "flow_5_3", Weight = 0.06482604f }
                ],
                BInfluences = [
                    new() { Control = "flow_4_3", Weight = 0.20029762f },
                    new() { Control = "flow_4_4", Weight = 0.69801503f },
                    new() { Control = "flow_5_3", Weight = 0.022673324f },
                    new() { Control = "flow_5_4", Weight = 0.07901402f }
                ]
            },
            new() {
                BuildRange = [0.84f, 0.88f],
                Id = "water_14_0",
                Part = 0,
                A = [-2.6471107f, 5.1138783f, 0.145f],
                B = [-1.3235554f, 4.996754f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_4_0", Weight = 0.42353323f },
                    new() { Control = "flow_4_1", Weight = 0.13029292f },
                    new() { Control = "flow_5_0", Weight = 0.34120718f },
                    new() { Control = "flow_5_1", Weight = 0.104966685f }
                ],
                BInfluences = [
                    new() { Control = "flow_4_1", Weight = 0.5532714f },
                    new() { Control = "flow_4_2", Weight = 0.07375726f },
                    new() { Control = "flow_5_1", Weight = 0.3290988f },
                    new() { Control = "flow_5_2", Weight = 0.043872546f }
                ]
            },
            new() {
                BuildRange = [0.84f, 0.88f],
                Id = "water_14_1",
                Part = 0,
                A = [-1.3235554f, 4.996754f, 0.145f],
                B = [0, 5, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_4_1", Weight = 0.5532714f },
                    new() { Control = "flow_4_2", Weight = 0.07375726f },
                    new() { Control = "flow_5_1", Weight = 0.3290988f },
                    new() { Control = "flow_5_2", Weight = 0.043872546f }
                ],
                BInfluences = [
                    new() { Control = "flow_4_2", Weight = 0.625f },
                    new() { Control = "flow_4_3", Weight = 0 },
                    new() { Control = "flow_5_2", Weight = 0.375f },
                    new() { Control = "flow_5_3", Weight = 0 }
                ]
            },
            new() {
                BuildRange = [0.84f, 0.88f],
                Id = "water_14_2",
                Part = 0,
                A = [0, 5, 0.145f],
                B = [1.3235554f, 5.0246925f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_4_2", Weight = 0.625f },
                    new() { Control = "flow_4_3", Weight = 0 },
                    new() { Control = "flow_5_2", Weight = 0.375f },
                    new() { Control = "flow_5_3", Weight = 0 }
                ],
                BInfluences = [
                    new() { Control = "flow_4_2", Weight = 0.07170327f },
                    new() { Control = "flow_4_3", Weight = 0.53786397f },
                    new() { Control = "flow_5_2", Weight = 0.04592653f },
                    new() { Control = "flow_5_3", Weight = 0.34450623f }
                ]
            },
            new() {
                BuildRange = [0.84f, 0.88f],
                Id = "water_14_3",
                Part = 0,
                A = [1.3235554f, 5.0246925f, 0.145f],
                B = [2.6471107f, 5.020867f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_4_2", Weight = 0.07170327f },
                    new() { Control = "flow_4_3", Weight = 0.53786397f },
                    new() { Control = "flow_5_2", Weight = 0.04592653f },
                    new() { Control = "flow_5_3", Weight = 0.34450623f }
                ],
                BInfluences = [
                    new() { Control = "flow_4_3", Weight = 0.14396906f },
                    new() { Control = "flow_4_4", Weight = 0.46798924f },
                    new() { Control = "flow_5_3", Weight = 0.09129054f },
                    new() { Control = "flow_5_4", Weight = 0.29675117f }
                ]
            },
            new() {
                BuildRange = [0.9f, 0.94f],
                Id = "water_15_0",
                Part = 0,
                A = [-2.5743606f, 5.619824f, 0.145f],
                B = [-1.2871803f, 5.486056f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_4_0", Weight = 0.17018598f },
                    new() { Control = "flow_4_1", Weight = 0.06742417f },
                    new() { Control = "flow_5_0", Weight = 0.54605436f },
                    new() { Control = "flow_5_1", Weight = 0.21633546f }
                ],
                BInfluences = [
                    new() { Control = "flow_4_1", Weight = 0.27564105f },
                    new() { Control = "flow_4_2", Weight = 0.045573924f },
                    new() { Control = "flow_5_1", Weight = 0.5824791f },
                    new() { Control = "flow_5_2", Weight = 0.09630589f }
                ]
            },
            new() {
                BuildRange = [0.9f, 0.94f],
                Id = "water_15_1",
                Part = 0,
                A = [-1.2871803f, 5.486056f, 0.145f],
                B = [0, 5.5f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_4_1", Weight = 0.27564105f },
                    new() { Control = "flow_4_2", Weight = 0.045573924f },
                    new() { Control = "flow_5_1", Weight = 0.5824791f },
                    new() { Control = "flow_5_2", Weight = 0.09630589f }
                ],
                BInfluences = [
                    new() { Control = "flow_4_2", Weight = 0.3125f },
                    new() { Control = "flow_4_3", Weight = 0 },
                    new() { Control = "flow_5_2", Weight = 0.6875f },
                    new() { Control = "flow_5_3", Weight = 0 }
                ]
            },
            new() {
                BuildRange = [0.9f, 0.94f],
                Id = "water_15_2",
                Part = 0,
                A = [0, 5.5f, 0.145f],
                B = [1.2871803f, 5.529217f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_4_2", Weight = 0.3125f },
                    new() { Control = "flow_4_3", Weight = 0 },
                    new() { Control = "flow_5_2", Weight = 0.6875f },
                    new() { Control = "flow_5_3", Weight = 0 }
                ],
                BInfluences = [
                    new() { Control = "flow_4_2", Weight = 0.041746635f },
                    new() { Control = "flow_4_3", Weight = 0.2524928f },
                    new() { Control = "flow_5_2", Weight = 0.10013318f },
                    new() { Control = "flow_5_3", Weight = 0.6056274f }
                ]
            },
            new() {
                BuildRange = [0.9f, 0.94f],
                Id = "water_15_3",
                Part = 0,
                A = [1.2871803f, 5.529217f, 0.145f],
                B = [2.5743606f, 5.4761333f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_4_2", Weight = 0.041746635f },
                    new() { Control = "flow_4_3", Weight = 0.2524928f },
                    new() { Control = "flow_5_2", Weight = 0.10013318f },
                    new() { Control = "flow_5_3", Weight = 0.6056274f }
                ],
                BInfluences = [
                    new() { Control = "flow_4_3", Weight = 0.09290759f },
                    new() { Control = "flow_4_4", Weight = 0.23450893f },
                    new() { Control = "flow_5_3", Weight = 0.19085205f },
                    new() { Control = "flow_5_4", Weight = 0.48173144f }
                ]
            },
            new() {
                BuildRange = [0.96f, 1],
                Id = "water_16_0",
                Part = 0,
                A = [-2.4228158f, 6.1091156f, 0.145f],
                B = [-1.2114079f, 5.977296f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_4_0", Weight = 0 },
                    new() { Control = "flow_4_1", Weight = 0 },
                    new() { Control = "flow_5_0", Weight = 0.61521053f },
                    new() { Control = "flow_5_1", Weight = 0.38478944f }
                ],
                BInfluences = [
                    new() { Control = "flow_4_1", Weight = 0.011459957f },
                    new() { Control = "flow_4_2", Weight = 0.0027300902f },
                    new() { Control = "flow_5_1", Weight = 0.7961453f },
                    new() { Control = "flow_5_2", Weight = 0.18966463f }
                ]
            },
            new() {
                BuildRange = [0.96f, 1],
                Id = "water_16_1",
                Part = 0,
                A = [-1.2114079f, 5.977296f, 0.145f],
                B = [0, 6, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_4_1", Weight = 0.011459957f },
                    new() { Control = "flow_4_2", Weight = 0.0027300902f },
                    new() { Control = "flow_5_1", Weight = 0.7961453f },
                    new() { Control = "flow_5_2", Weight = 0.18966463f }
                ],
                BInfluences = [
                    new() { Control = "flow_4_2", Weight = 0 },
                    new() { Control = "flow_4_3", Weight = 0 },
                    new() { Control = "flow_5_2", Weight = 1 },
                    new() { Control = "flow_5_3", Weight = 0 }
                ]
            },
            new() {
                BuildRange = [0.96f, 1],
                Id = "water_16_2",
                Part = 0,
                A = [0, 6, 0.145f],
                B = [1.2114079f, 6.0296807f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_4_2", Weight = 0 },
                    new() { Control = "flow_4_3", Weight = 0 },
                    new() { Control = "flow_5_2", Weight = 1 },
                    new() { Control = "flow_5_3", Weight = 0 }
                ],
                BInfluences = [
                    new() { Control = "flow_4_2", Weight = 0 },
                    new() { Control = "flow_4_3", Weight = 0 },
                    new() { Control = "flow_5_2", Weight = 0.19239472f },
                    new() { Control = "flow_5_3", Weight = 0.80760527f }
                ]
            },
            new() {
                BuildRange = [0.96f, 1],
                Id = "water_16_3",
                Part = 0,
                A = [1.2114079f, 6.0296807f, 0.145f],
                B = [2.4228158f, 5.9347177f, 0.145f],
                Radius = 0.13f,
                AInfluences = [
                    new() { Control = "flow_4_2", Weight = 0 },
                    new() { Control = "flow_4_3", Weight = 0 },
                    new() { Control = "flow_5_2", Weight = 0.19239472f },
                    new() { Control = "flow_5_3", Weight = 0.80760527f }
                ],
                BInfluences = [
                    new() { Control = "flow_4_3", Weight = 0.015700018f },
                    new() { Control = "flow_4_4", Weight = 0.025101565f },
                    new() { Control = "flow_5_3", Weight = 0.36908942f },
                    new() { Control = "flow_5_4", Weight = 0.590109f }
                ]
            }
        ],
        Controls = [
            new() {
                Id = "flow_0_0",
                Parent = "",
                Position = [-3, -2, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-2.877546f, -2.02918f, 0.025f],
                Maximum = [-1.509712f, -0.405172f, 0.148871f]
            },
            new() {
                Id = "flow_0_1",
                Parent = "",
                Position = [-1.5f, -2, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-2.877546f, -2.029348f, 0.025f],
                Maximum = [-0.128234f, -0.405172f, 0.164927f]
            },
            new() {
                Id = "flow_0_2",
                Parent = "",
                Position = [0, -2, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.487309f, -2.029348f, 0.025f],
                Maximum = [1.487309f, -0.4915f, 0.164978f]
            },
            new() {
                Id = "flow_0_3",
                Parent = "",
                Position = [1.5f, -2, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [0.128234f, -2.090816f, 0.025f],
                Maximum = [2.877546f, -0.406768f, 0.16492f]
            },
            new() {
                Id = "flow_0_4",
                Parent = "",
                Position = [3, -2, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [1.509712f, -2.090816f, 0.025f],
                Maximum = [2.877546f, -0.406768f, 0.144544f]
            },
            new() {
                Id = "flow_1_0",
                Parent = "",
                Position = [-3, -0.4f, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-2.97621f, -1.995517f, 0.025f],
                Maximum = [-1.509712f, 1.196952f, 0.156846f]
            },
            new() {
                Id = "flow_1_1",
                Parent = "",
                Position = [-1.5f, -0.4f, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-2.97621f, -1.995517f, 0.025f],
                Maximum = [-0.130646f, 1.196952f, 0.164927f]
            },
            new() {
                Id = "flow_1_2",
                Parent = "",
                Position = [0, -0.4f, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.487309f, -1.99994f, 0.025f],
                Maximum = [1.487309f, 1.137999f, 0.164978f]
            },
            new() {
                Id = "flow_1_3",
                Parent = "",
                Position = [1.5f, -0.4f, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [0.128234f, -1.99994f, 0.025f],
                Maximum = [2.949234f, 1.199481f, 0.16492f]
            },
            new() {
                Id = "flow_1_4",
                Parent = "",
                Position = [3, -0.4f, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [1.509712f, -1.990474f, 0.025f],
                Maximum = [2.949234f, 1.199481f, 0.156796f]
            },
            new() {
                Id = "flow_2_0",
                Parent = "",
                Position = [-3, 1.2f, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-3.092733f, -0.325382f, 0.025f],
                Maximum = [-1.500187f, 2.791605f, 0.156846f]
            },
            new() {
                Id = "flow_2_1",
                Parent = "",
                Position = [-1.5f, 1.2f, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-2.97621f, -0.396125f, 0.025f],
                Maximum = [-0.142217f, 2.791605f, 0.17079f]
            },
            new() {
                Id = "flow_2_2",
                Parent = "",
                Position = [0, 1.2f, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.488105f, -0.396125f, 0.025f],
                Maximum = [1.488105f, 2.773855f, 0.172116f]
            },
            new() {
                Id = "flow_2_3",
                Parent = "",
                Position = [1.5f, 1.2f, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [0.142217f, -0.39484f, 0.025f],
                Maximum = [2.97621f, 2.785418f, 0.171985f]
            },
            new() {
                Id = "flow_2_4",
                Parent = "",
                Position = [3, 1.2f, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [1.500187f, -0.39484f, 0.025f],
                Maximum = [3.092733f, 2.785418f, 0.156796f]
            },
            new() {
                Id = "flow_3_0",
                Parent = "",
                Position = [-3, 2.8f, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-3.092733f, 1.214002f, 0.025f],
                Maximum = [-1.500187f, 4.389052f, 0.284284f]
            },
            new() {
                Id = "flow_3_1",
                Parent = "",
                Position = [-1.5f, 2.8f, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-2.966766f, 1.214002f, 0.025f],
                Maximum = [-0.133462f, 4.394293f, 0.314636f]
            },
            new() {
                Id = "flow_3_2",
                Parent = "",
                Position = [0, 2.8f, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.491617f, 1.221126f, 0.025f],
                Maximum = [1.491617f, 4.398331f, 0.314636f]
            },
            new() {
                Id = "flow_3_3",
                Parent = "",
                Position = [1.5f, 2.8f, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [0.071365f, 1.201956f, 0.025f],
                Maximum = [2.97621f, 4.398331f, 0.303595f]
            },
            new() {
                Id = "flow_3_4",
                Parent = "",
                Position = [3, 2.8f, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [1.500187f, 1.201956f, 0.025f],
                Maximum = [3.092733f, 4.385779f, 0.281416f]
            },
            new() {
                Id = "flow_4_0",
                Parent = "",
                Position = [-3, 4.4f, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-2.966766f, 2.834558f, 0.025f],
                Maximum = [-1.503136f, 5.996568f, 0.301776f]
            },
            new() {
                Id = "flow_4_1",
                Parent = "",
                Position = [-1.5f, 4.4f, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-2.966766f, 2.834558f, 0.025f],
                Maximum = [-0.001957f, 5.999861f, 0.333217f]
            },
            new() {
                Id = "flow_4_2",
                Parent = "",
                Position = [0, 4.4f, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.491617f, 2.857119f, 0.025f],
                Maximum = [1.497822f, 5.999975f, 0.333217f]
            },
            new() {
                Id = "flow_4_3",
                Parent = "",
                Position = [1.5f, 4.4f, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [0.013537f, 2.80447f, 0.025f],
                Maximum = [2.966766f, 5.999975f, 0.323496f]
            },
            new() {
                Id = "flow_4_4",
                Parent = "",
                Position = [3, 4.4f, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [1.501766f, 2.80447f, 0.025f],
                Maximum = [3.000374f, 5.983056f, 0.317181f]
            },
            new() {
                Id = "flow_5_0",
                Parent = "",
                Position = [-3, 6, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-2.669237f, 4.404772f, 0.025f],
                Maximum = [-1.504479f, 6.109116f, 0.301776f]
            },
            new() {
                Id = "flow_5_1",
                Parent = "",
                Position = [-1.5f, 6, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-2.669237f, 4.404772f, 0.025f],
                Maximum = [-0.001957f, 6.109116f, 0.333217f]
            },
            new() {
                Id = "flow_5_2",
                Parent = "",
                Position = [0, 6, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.480215f, 4.408341f, 0.025f],
                Maximum = [1.497822f, 6.036919f, 0.333217f]
            },
            new() {
                Id = "flow_5_3",
                Parent = "",
                Position = [1.5f, 6, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [0.013537f, 4.408788f, 0.025f],
                Maximum = [2.682369f, 6.037234f, 0.323496f]
            },
            new() {
                Id = "flow_5_4",
                Parent = "",
                Position = [3, 6, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [1.501766f, 4.408788f, 0.025f],
                Maximum = [2.682369f, 6.037234f, 0.317181f]
            }
        ],
        Motions = [
            new() {
                Id = "run",
                Duration = 1.6f,
                Loop = true,
                Keys = [
                    Key(0, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.004651f, -1.5f, -0.4f, -0.004651f, 0, -0.4f, -0.004651f, 1.5f, -0.4f, -0.004651f, 3, -0.4f, -0.004651f, -3, 1.2f, 0.009488f, -1.5f, 1.2f, 0.009488f, 0, 1.2f, 0.009488f, 1.5f, 1.2f, 0.009488f, 3, 1.2f, 0.009488f, -3, 2.8f, -0.010806f, -1.5f, 2.8f, -0.010806f, 0, 2.8f, -0.010806f, 1.5f, 2.8f, -0.010806f, 3, 2.8f, -0.010806f, -3, 4.4f, 0.007038f, -1.5f, 4.4f, 0.007038f, 0, 4.4f, 0.007038f, 1.5f, 4.4f, 0.007038f, 3, 4.4f, 0.007038f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.033333f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.003919f, -1.5f, -0.4f, -0.003919f, 0, -0.4f, -0.003919f, 1.5f, -0.4f, -0.003919f, 3, -0.4f, -0.003919f, -3, 1.2f, 0.008579f, -1.5f, 1.2f, 0.008579f, 0, 1.2f, 0.008579f, 1.5f, 1.2f, 0.008579f, 3, 1.2f, 0.008579f, -3, 2.8f, -0.010234f, -1.5f, 2.8f, -0.010234f, 0, 2.8f, -0.010234f, 1.5f, 2.8f, -0.010234f, 3, 2.8f, -0.010234f, -3, 4.4f, 0.006917f, -1.5f, 4.4f, 0.006917f, 0, 4.4f, 0.006917f, 1.5f, 4.4f, 0.006917f, 3, 4.4f, 0.006917f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.066667f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.00312f, -1.5f, -0.4f, -0.00312f, 0, -0.4f, -0.00312f, 1.5f, -0.4f, -0.00312f, 3, -0.4f, -0.00312f, -3, 1.2f, 0.007524f, -1.5f, 1.2f, 0.007524f, 0, 1.2f, 0.007524f, 1.5f, 1.2f, 0.007524f, 3, 1.2f, 0.007524f, -3, 2.8f, -0.009487f, -1.5f, 2.8f, -0.009487f, 0, 2.8f, -0.009487f, 1.5f, 2.8f, -0.009487f, 3, 2.8f, -0.009487f, -3, 4.4f, 0.006678f, -1.5f, 4.4f, 0.006678f, 0, 4.4f, 0.006678f, 1.5f, 4.4f, 0.006678f, 3, 4.4f, 0.006678f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.1f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.002268f, -1.5f, -0.4f, -0.002268f, 0, -0.4f, -0.002268f, 1.5f, -0.4f, -0.002268f, 3, -0.4f, -0.002268f, -3, 1.2f, 0.006339f, -1.5f, 1.2f, 0.006339f, 0, 1.2f, 0.006339f, 1.5f, 1.2f, 0.006339f, 3, 1.2f, 0.006339f, -3, 2.8f, -0.008578f, -1.5f, 2.8f, -0.008578f, 0, 2.8f, -0.008578f, 1.5f, 2.8f, -0.008578f, 3, 2.8f, -0.008578f, -3, 4.4f, 0.006324f, -1.5f, 4.4f, 0.006324f, 0, 4.4f, 0.006324f, 1.5f, 4.4f, 0.006324f, 3, 4.4f, 0.006324f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.133333f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.001376f, -1.5f, -0.4f, -0.001376f, 0, -0.4f, -0.001376f, 1.5f, -0.4f, -0.001376f, 3, -0.4f, -0.001376f, -3, 1.2f, 0.005046f, -1.5f, 1.2f, 0.005046f, 0, 1.2f, 0.005046f, 1.5f, 1.2f, 0.005046f, 3, 1.2f, 0.005046f, -3, 2.8f, -0.007522f, -1.5f, 2.8f, -0.007522f, 0, 2.8f, -0.007522f, 1.5f, 2.8f, -0.007522f, 3, 2.8f, -0.007522f, -3, 4.4f, 0.005862f, -1.5f, 4.4f, 0.005862f, 0, 4.4f, 0.005862f, 1.5f, 4.4f, 0.005862f, 3, 4.4f, 0.005862f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.166667f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.000462f, -1.5f, -0.4f, -0.000462f, 0, -0.4f, -0.000462f, 1.5f, -0.4f, -0.000462f, 3, -0.4f, -0.000462f, -3, 1.2f, 0.003667f, -1.5f, 1.2f, 0.003667f, 0, 1.2f, 0.003667f, 1.5f, 1.2f, 0.003667f, 3, 1.2f, 0.003667f, -3, 2.8f, -0.006337f, -1.5f, 2.8f, -0.006337f, 0, 2.8f, -0.006337f, 1.5f, 2.8f, -0.006337f, 3, 2.8f, -0.006337f, -3, 4.4f, 0.0053f, -1.5f, 4.4f, 0.0053f, 0, 4.4f, 0.0053f, 1.5f, 4.4f, 0.0053f, 3, 4.4f, 0.0053f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.2f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.000461f, -1.5f, -0.4f, 0.000461f, 0, -0.4f, 0.000461f, 1.5f, -0.4f, 0.000461f, 3, -0.4f, 0.000461f, -3, 1.2f, 0.002225f, -1.5f, 1.2f, 0.002225f, 0, 1.2f, 0.002225f, 1.5f, 1.2f, 0.002225f, 3, 1.2f, 0.002225f, -3, 2.8f, -0.005044f, -1.5f, 2.8f, -0.005044f, 0, 2.8f, -0.005044f, 1.5f, 2.8f, -0.005044f, 3, 2.8f, -0.005044f, -3, 4.4f, 0.004648f, -1.5f, 4.4f, 0.004648f, 0, 4.4f, 0.004648f, 1.5f, 4.4f, 0.004648f, 3, 4.4f, 0.004648f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.233333f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.001376f, -1.5f, -0.4f, 0.001376f, 0, -0.4f, 0.001376f, 1.5f, -0.4f, 0.001376f, 3, -0.4f, 0.001376f, -3, 1.2f, 0.000745f, -1.5f, 1.2f, 0.000745f, 0, 1.2f, 0.000745f, 1.5f, 1.2f, 0.000745f, 3, 1.2f, 0.000745f, -3, 2.8f, -0.003665f, -1.5f, 2.8f, -0.003665f, 0, 2.8f, -0.003665f, 1.5f, 2.8f, -0.003665f, 3, 2.8f, -0.003665f, -3, 4.4f, 0.003915f, -1.5f, 4.4f, 0.003915f, 0, 4.4f, 0.003915f, 1.5f, 4.4f, 0.003915f, 3, 4.4f, 0.003915f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.266667f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.002267f, -1.5f, -0.4f, 0.002267f, 0, -0.4f, 0.002267f, 1.5f, -0.4f, 0.002267f, 3, -0.4f, 0.002267f, -3, 1.2f, -0.000748f, -1.5f, 1.2f, -0.000748f, 0, 1.2f, -0.000748f, 1.5f, 1.2f, -0.000748f, 3, 1.2f, -0.000748f, -3, 2.8f, -0.002222f, -1.5f, 2.8f, -0.002222f, 0, 2.8f, -0.002222f, 1.5f, 2.8f, -0.002222f, 3, 2.8f, -0.002222f, -3, 4.4f, 0.003116f, -1.5f, 4.4f, 0.003116f, 0, 4.4f, 0.003116f, 1.5f, 4.4f, 0.003116f, 3, 4.4f, 0.003116f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.3f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.003119f, -1.5f, -0.4f, 0.003119f, 0, -0.4f, 0.003119f, 1.5f, -0.4f, 0.003119f, 3, -0.4f, 0.003119f, -3, 1.2f, -0.002228f, -1.5f, 1.2f, -0.002228f, 0, 1.2f, -0.002228f, 1.5f, 1.2f, -0.002228f, 3, 1.2f, -0.002228f, -3, 2.8f, -0.000742f, -1.5f, 2.8f, -0.000742f, 0, 2.8f, -0.000742f, 1.5f, 2.8f, -0.000742f, 3, 2.8f, -0.000742f, -3, 4.4f, 0.002263f, -1.5f, 4.4f, 0.002263f, 0, 4.4f, 0.002263f, 1.5f, 4.4f, 0.002263f, 3, 4.4f, 0.002263f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.333333f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.003918f, -1.5f, -0.4f, 0.003918f, 0, -0.4f, 0.003918f, 1.5f, -0.4f, 0.003918f, 3, -0.4f, 0.003918f, -3, 1.2f, -0.00367f, -1.5f, 1.2f, -0.00367f, 0, 1.2f, -0.00367f, 1.5f, 1.2f, -0.00367f, 3, 1.2f, -0.00367f, -3, 2.8f, 0.000751f, -1.5f, 2.8f, 0.000751f, 0, 2.8f, 0.000751f, 1.5f, 2.8f, 0.000751f, 3, 2.8f, 0.000751f, -3, 4.4f, 0.001372f, -1.5f, 4.4f, 0.001372f, 0, 4.4f, 0.001372f, 1.5f, 4.4f, 0.001372f, 3, 4.4f, 0.001372f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.366667f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.00465f, -1.5f, -0.4f, 0.00465f, 0, -0.4f, 0.00465f, 1.5f, -0.4f, 0.00465f, 3, -0.4f, 0.00465f, -3, 1.2f, -0.005049f, -1.5f, 1.2f, -0.005049f, 0, 1.2f, -0.005049f, 1.5f, 1.2f, -0.005049f, 3, 1.2f, -0.005049f, -3, 2.8f, 0.002231f, -1.5f, 2.8f, 0.002231f, 0, 2.8f, 0.002231f, 1.5f, 2.8f, 0.002231f, 3, 2.8f, 0.002231f, -3, 4.4f, 0.000457f, -1.5f, 4.4f, 0.000457f, 0, 4.4f, 0.000457f, 1.5f, 4.4f, 0.000457f, 3, 4.4f, 0.000457f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.4f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.005303f, -1.5f, -0.4f, 0.005303f, 0, -0.4f, 0.005303f, 1.5f, -0.4f, 0.005303f, 3, -0.4f, 0.005303f, -3, 1.2f, -0.006342f, -1.5f, 1.2f, -0.006342f, 0, 1.2f, -0.006342f, 1.5f, 1.2f, -0.006342f, 3, 1.2f, -0.006342f, -3, 2.8f, 0.003672f, -1.5f, 2.8f, 0.003672f, 0, 2.8f, 0.003672f, 1.5f, 2.8f, 0.003672f, 3, 2.8f, 0.003672f, -3, 4.4f, -0.000465f, -1.5f, 4.4f, -0.000465f, 0, 4.4f, -0.000465f, 1.5f, 4.4f, -0.000465f, 3, 4.4f, -0.000465f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.433333f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.005864f, -1.5f, -0.4f, 0.005864f, 0, -0.4f, 0.005864f, 1.5f, -0.4f, 0.005864f, 3, -0.4f, 0.005864f, -3, 1.2f, -0.007526f, -1.5f, 1.2f, -0.007526f, 0, 1.2f, -0.007526f, 1.5f, 1.2f, -0.007526f, 3, 1.2f, -0.007526f, -3, 2.8f, 0.005051f, -1.5f, 2.8f, 0.005051f, 0, 2.8f, 0.005051f, 1.5f, 2.8f, 0.005051f, 3, 2.8f, 0.005051f, -3, 4.4f, -0.00138f, -1.5f, 4.4f, -0.00138f, 0, 4.4f, -0.00138f, 1.5f, 4.4f, -0.00138f, 3, 4.4f, -0.00138f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.466667f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.006326f, -1.5f, -0.4f, 0.006326f, 0, -0.4f, 0.006326f, 1.5f, -0.4f, 0.006326f, 3, -0.4f, 0.006326f, -3, 1.2f, -0.008582f, -1.5f, 1.2f, -0.008582f, 0, 1.2f, -0.008582f, 1.5f, 1.2f, -0.008582f, 3, 1.2f, -0.008582f, -3, 2.8f, 0.006344f, -1.5f, 2.8f, 0.006344f, 0, 2.8f, 0.006344f, 1.5f, 2.8f, 0.006344f, 3, 2.8f, 0.006344f, -3, 4.4f, -0.002271f, -1.5f, 4.4f, -0.002271f, 0, 4.4f, -0.002271f, 1.5f, 4.4f, -0.002271f, 3, 4.4f, -0.002271f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.5f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.006679f, -1.5f, -0.4f, 0.006679f, 0, -0.4f, 0.006679f, 1.5f, -0.4f, 0.006679f, 3, -0.4f, 0.006679f, -3, 1.2f, -0.00949f, -1.5f, 1.2f, -0.00949f, 0, 1.2f, -0.00949f, 1.5f, 1.2f, -0.00949f, 3, 1.2f, -0.00949f, -3, 2.8f, 0.007528f, -1.5f, 2.8f, 0.007528f, 0, 2.8f, 0.007528f, 1.5f, 2.8f, 0.007528f, 3, 2.8f, 0.007528f, -3, 4.4f, -0.003123f, -1.5f, 4.4f, -0.003123f, 0, 4.4f, -0.003123f, 1.5f, 4.4f, -0.003123f, 3, 4.4f, -0.003123f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.533333f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.006918f, -1.5f, -0.4f, 0.006918f, 0, -0.4f, 0.006918f, 1.5f, -0.4f, 0.006918f, 3, -0.4f, 0.006918f, -3, 1.2f, -0.010236f, -1.5f, 1.2f, -0.010236f, 0, 1.2f, -0.010236f, 1.5f, 1.2f, -0.010236f, 3, 1.2f, -0.010236f, -3, 2.8f, 0.008583f, -1.5f, 2.8f, 0.008583f, 0, 2.8f, 0.008583f, 1.5f, 2.8f, 0.008583f, 3, 2.8f, 0.008583f, -3, 4.4f, -0.003922f, -1.5f, 4.4f, -0.003922f, 0, 4.4f, -0.003922f, 1.5f, 4.4f, -0.003922f, 3, 4.4f, -0.003922f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.566667f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.007038f, -1.5f, -0.4f, 0.007038f, 0, -0.4f, 0.007038f, 1.5f, -0.4f, 0.007038f, 3, -0.4f, 0.007038f, -3, 1.2f, -0.010808f, -1.5f, 1.2f, -0.010808f, 0, 1.2f, -0.010808f, 1.5f, 1.2f, -0.010808f, 3, 1.2f, -0.010808f, -3, 2.8f, 0.009492f, -1.5f, 2.8f, 0.009492f, 0, 2.8f, 0.009492f, 1.5f, 2.8f, 0.009492f, 3, 2.8f, 0.009492f, -3, 4.4f, -0.004654f, -1.5f, 4.4f, -0.004654f, 0, 4.4f, -0.004654f, 1.5f, 4.4f, -0.004654f, 3, 4.4f, -0.004654f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.6f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.007038f, -1.5f, -0.4f, 0.007038f, 0, -0.4f, 0.007038f, 1.5f, -0.4f, 0.007038f, 3, -0.4f, 0.007038f, -3, 1.2f, -0.011194f, -1.5f, 1.2f, -0.011194f, 0, 1.2f, -0.011194f, 1.5f, 1.2f, -0.011194f, 3, 1.2f, -0.011194f, -3, 2.8f, 0.010238f, -1.5f, 2.8f, 0.010238f, 0, 2.8f, 0.010238f, 1.5f, 2.8f, 0.010238f, 3, 2.8f, 0.010238f, -3, 4.4f, -0.005306f, -1.5f, 4.4f, -0.005306f, 0, 4.4f, -0.005306f, 1.5f, 4.4f, -0.005306f, 3, 4.4f, -0.005306f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.633333f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.006918f, -1.5f, -0.4f, 0.006918f, 0, -0.4f, 0.006918f, 1.5f, -0.4f, 0.006918f, 3, -0.4f, 0.006918f, -3, 1.2f, -0.011388f, -1.5f, 1.2f, -0.011388f, 0, 1.2f, -0.011388f, 1.5f, 1.2f, -0.011388f, 3, 1.2f, -0.011388f, -3, 2.8f, 0.010808f, -1.5f, 2.8f, 0.010808f, 0, 2.8f, 0.010808f, 1.5f, 2.8f, 0.010808f, 3, 2.8f, 0.010808f, -3, 4.4f, -0.005867f, -1.5f, 4.4f, -0.005867f, 0, 4.4f, -0.005867f, 1.5f, 4.4f, -0.005867f, 3, 4.4f, -0.005867f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.666667f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.006679f, -1.5f, -0.4f, 0.006679f, 0, -0.4f, 0.006679f, 1.5f, -0.4f, 0.006679f, 3, -0.4f, 0.006679f, -3, 1.2f, -0.011388f, -1.5f, 1.2f, -0.011388f, 0, 1.2f, -0.011388f, 1.5f, 1.2f, -0.011388f, 3, 1.2f, -0.011388f, -3, 2.8f, 0.011194f, -1.5f, 2.8f, 0.011194f, 0, 2.8f, 0.011194f, 1.5f, 2.8f, 0.011194f, 3, 2.8f, 0.011194f, -3, 4.4f, -0.006328f, -1.5f, 4.4f, -0.006328f, 0, 4.4f, -0.006328f, 1.5f, 4.4f, -0.006328f, 3, 4.4f, -0.006328f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.7f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.006326f, -1.5f, -0.4f, 0.006326f, 0, -0.4f, 0.006326f, 1.5f, -0.4f, 0.006326f, 3, -0.4f, 0.006326f, -3, 1.2f, -0.011193f, -1.5f, 1.2f, -0.011193f, 0, 1.2f, -0.011193f, 1.5f, 1.2f, -0.011193f, 3, 1.2f, -0.011193f, -3, 2.8f, 0.011389f, -1.5f, 2.8f, 0.011389f, 0, 2.8f, 0.011389f, 1.5f, 2.8f, 0.011389f, 3, 2.8f, 0.011389f, -3, 4.4f, -0.00668f, -1.5f, 4.4f, -0.00668f, 0, 4.4f, -0.00668f, 1.5f, 4.4f, -0.00668f, 3, 4.4f, -0.00668f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.733333f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.005865f, -1.5f, -0.4f, 0.005865f, 0, -0.4f, 0.005865f, 1.5f, -0.4f, 0.005865f, 3, -0.4f, 0.005865f, -3, 1.2f, -0.010806f, -1.5f, 1.2f, -0.010806f, 0, 1.2f, -0.010806f, 1.5f, 1.2f, -0.010806f, 3, 1.2f, -0.010806f, -3, 2.8f, 0.011388f, -1.5f, 2.8f, 0.011388f, 0, 2.8f, 0.011388f, 1.5f, 2.8f, 0.011388f, 3, 2.8f, 0.011388f, -3, 4.4f, -0.006919f, -1.5f, 4.4f, -0.006919f, 0, 4.4f, -0.006919f, 1.5f, 4.4f, -0.006919f, 3, 4.4f, -0.006919f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.766667f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.005303f, -1.5f, -0.4f, 0.005303f, 0, -0.4f, 0.005303f, 1.5f, -0.4f, 0.005303f, 3, -0.4f, 0.005303f, -3, 1.2f, -0.010235f, -1.5f, 1.2f, -0.010235f, 0, 1.2f, -0.010235f, 1.5f, 1.2f, -0.010235f, 3, 1.2f, -0.010235f, -3, 2.8f, 0.011193f, -1.5f, 2.8f, 0.011193f, 0, 2.8f, 0.011193f, 1.5f, 2.8f, 0.011193f, 3, 2.8f, 0.011193f, -3, 4.4f, -0.007039f, -1.5f, 4.4f, -0.007039f, 0, 4.4f, -0.007039f, 1.5f, 4.4f, -0.007039f, 3, 4.4f, -0.007039f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.8f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.004651f, -1.5f, -0.4f, 0.004651f, 0, -0.4f, 0.004651f, 1.5f, -0.4f, 0.004651f, 3, -0.4f, 0.004651f, -3, 1.2f, -0.009488f, -1.5f, 1.2f, -0.009488f, 0, 1.2f, -0.009488f, 1.5f, 1.2f, -0.009488f, 3, 1.2f, -0.009488f, -3, 2.8f, 0.010806f, -1.5f, 2.8f, 0.010806f, 0, 2.8f, 0.010806f, 1.5f, 2.8f, 0.010806f, 3, 2.8f, 0.010806f, -3, 4.4f, -0.007038f, -1.5f, 4.4f, -0.007038f, 0, 4.4f, -0.007038f, 1.5f, 4.4f, -0.007038f, 3, 4.4f, -0.007038f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.833333f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.003919f, -1.5f, -0.4f, 0.003919f, 0, -0.4f, 0.003919f, 1.5f, -0.4f, 0.003919f, 3, -0.4f, 0.003919f, -3, 1.2f, -0.008579f, -1.5f, 1.2f, -0.008579f, 0, 1.2f, -0.008579f, 1.5f, 1.2f, -0.008579f, 3, 1.2f, -0.008579f, -3, 2.8f, 0.010234f, -1.5f, 2.8f, 0.010234f, 0, 2.8f, 0.010234f, 1.5f, 2.8f, 0.010234f, 3, 2.8f, 0.010234f, -3, 4.4f, -0.006917f, -1.5f, 4.4f, -0.006917f, 0, 4.4f, -0.006917f, 1.5f, 4.4f, -0.006917f, 3, 4.4f, -0.006917f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.866667f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.00312f, -1.5f, -0.4f, 0.00312f, 0, -0.4f, 0.00312f, 1.5f, -0.4f, 0.00312f, 3, -0.4f, 0.00312f, -3, 1.2f, -0.007524f, -1.5f, 1.2f, -0.007524f, 0, 1.2f, -0.007524f, 1.5f, 1.2f, -0.007524f, 3, 1.2f, -0.007524f, -3, 2.8f, 0.009487f, -1.5f, 2.8f, 0.009487f, 0, 2.8f, 0.009487f, 1.5f, 2.8f, 0.009487f, 3, 2.8f, 0.009487f, -3, 4.4f, -0.006678f, -1.5f, 4.4f, -0.006678f, 0, 4.4f, -0.006678f, 1.5f, 4.4f, -0.006678f, 3, 4.4f, -0.006678f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.9f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.002268f, -1.5f, -0.4f, 0.002268f, 0, -0.4f, 0.002268f, 1.5f, -0.4f, 0.002268f, 3, -0.4f, 0.002268f, -3, 1.2f, -0.006339f, -1.5f, 1.2f, -0.006339f, 0, 1.2f, -0.006339f, 1.5f, 1.2f, -0.006339f, 3, 1.2f, -0.006339f, -3, 2.8f, 0.008578f, -1.5f, 2.8f, 0.008578f, 0, 2.8f, 0.008578f, 1.5f, 2.8f, 0.008578f, 3, 2.8f, 0.008578f, -3, 4.4f, -0.006324f, -1.5f, 4.4f, -0.006324f, 0, 4.4f, -0.006324f, 1.5f, 4.4f, -0.006324f, 3, 4.4f, -0.006324f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.933333f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.001376f, -1.5f, -0.4f, 0.001376f, 0, -0.4f, 0.001376f, 1.5f, -0.4f, 0.001376f, 3, -0.4f, 0.001376f, -3, 1.2f, -0.005046f, -1.5f, 1.2f, -0.005046f, 0, 1.2f, -0.005046f, 1.5f, 1.2f, -0.005046f, 3, 1.2f, -0.005046f, -3, 2.8f, 0.007522f, -1.5f, 2.8f, 0.007522f, 0, 2.8f, 0.007522f, 1.5f, 2.8f, 0.007522f, 3, 2.8f, 0.007522f, -3, 4.4f, -0.005862f, -1.5f, 4.4f, -0.005862f, 0, 4.4f, -0.005862f, 1.5f, 4.4f, -0.005862f, 3, 4.4f, -0.005862f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.966667f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.000462f, -1.5f, -0.4f, 0.000462f, 0, -0.4f, 0.000462f, 1.5f, -0.4f, 0.000462f, 3, -0.4f, 0.000462f, -3, 1.2f, -0.003667f, -1.5f, 1.2f, -0.003667f, 0, 1.2f, -0.003667f, 1.5f, 1.2f, -0.003667f, 3, 1.2f, -0.003667f, -3, 2.8f, 0.006337f, -1.5f, 2.8f, 0.006337f, 0, 2.8f, 0.006337f, 1.5f, 2.8f, 0.006337f, 3, 2.8f, 0.006337f, -3, 4.4f, -0.0053f, -1.5f, 4.4f, -0.0053f, 0, 4.4f, -0.0053f, 1.5f, 4.4f, -0.0053f, 3, 4.4f, -0.0053f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.000461f, -1.5f, -0.4f, -0.000461f, 0, -0.4f, -0.000461f, 1.5f, -0.4f, -0.000461f, 3, -0.4f, -0.000461f, -3, 1.2f, -0.002225f, -1.5f, 1.2f, -0.002225f, 0, 1.2f, -0.002225f, 1.5f, 1.2f, -0.002225f, 3, 1.2f, -0.002225f, -3, 2.8f, 0.005044f, -1.5f, 2.8f, 0.005044f, 0, 2.8f, 0.005044f, 1.5f, 2.8f, 0.005044f, 3, 2.8f, 0.005044f, -3, 4.4f, -0.004648f, -1.5f, 4.4f, -0.004648f, 0, 4.4f, -0.004648f, 1.5f, 4.4f, -0.004648f, 3, 4.4f, -0.004648f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.033333f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.001376f, -1.5f, -0.4f, -0.001376f, 0, -0.4f, -0.001376f, 1.5f, -0.4f, -0.001376f, 3, -0.4f, -0.001376f, -3, 1.2f, -0.000745f, -1.5f, 1.2f, -0.000745f, 0, 1.2f, -0.000745f, 1.5f, 1.2f, -0.000745f, 3, 1.2f, -0.000745f, -3, 2.8f, 0.003665f, -1.5f, 2.8f, 0.003665f, 0, 2.8f, 0.003665f, 1.5f, 2.8f, 0.003665f, 3, 2.8f, 0.003665f, -3, 4.4f, -0.003915f, -1.5f, 4.4f, -0.003915f, 0, 4.4f, -0.003915f, 1.5f, 4.4f, -0.003915f, 3, 4.4f, -0.003915f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.066667f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.002267f, -1.5f, -0.4f, -0.002267f, 0, -0.4f, -0.002267f, 1.5f, -0.4f, -0.002267f, 3, -0.4f, -0.002267f, -3, 1.2f, 0.000748f, -1.5f, 1.2f, 0.000748f, 0, 1.2f, 0.000748f, 1.5f, 1.2f, 0.000748f, 3, 1.2f, 0.000748f, -3, 2.8f, 0.002222f, -1.5f, 2.8f, 0.002222f, 0, 2.8f, 0.002222f, 1.5f, 2.8f, 0.002222f, 3, 2.8f, 0.002222f, -3, 4.4f, -0.003116f, -1.5f, 4.4f, -0.003116f, 0, 4.4f, -0.003116f, 1.5f, 4.4f, -0.003116f, 3, 4.4f, -0.003116f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.1f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.003119f, -1.5f, -0.4f, -0.003119f, 0, -0.4f, -0.003119f, 1.5f, -0.4f, -0.003119f, 3, -0.4f, -0.003119f, -3, 1.2f, 0.002228f, -1.5f, 1.2f, 0.002228f, 0, 1.2f, 0.002228f, 1.5f, 1.2f, 0.002228f, 3, 1.2f, 0.002228f, -3, 2.8f, 0.000742f, -1.5f, 2.8f, 0.000742f, 0, 2.8f, 0.000742f, 1.5f, 2.8f, 0.000742f, 3, 2.8f, 0.000742f, -3, 4.4f, -0.002263f, -1.5f, 4.4f, -0.002263f, 0, 4.4f, -0.002263f, 1.5f, 4.4f, -0.002263f, 3, 4.4f, -0.002263f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.133333f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.003918f, -1.5f, -0.4f, -0.003918f, 0, -0.4f, -0.003918f, 1.5f, -0.4f, -0.003918f, 3, -0.4f, -0.003918f, -3, 1.2f, 0.00367f, -1.5f, 1.2f, 0.00367f, 0, 1.2f, 0.00367f, 1.5f, 1.2f, 0.00367f, 3, 1.2f, 0.00367f, -3, 2.8f, -0.000751f, -1.5f, 2.8f, -0.000751f, 0, 2.8f, -0.000751f, 1.5f, 2.8f, -0.000751f, 3, 2.8f, -0.000751f, -3, 4.4f, -0.001372f, -1.5f, 4.4f, -0.001372f, 0, 4.4f, -0.001372f, 1.5f, 4.4f, -0.001372f, 3, 4.4f, -0.001372f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.166667f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.00465f, -1.5f, -0.4f, -0.00465f, 0, -0.4f, -0.00465f, 1.5f, -0.4f, -0.00465f, 3, -0.4f, -0.00465f, -3, 1.2f, 0.005049f, -1.5f, 1.2f, 0.005049f, 0, 1.2f, 0.005049f, 1.5f, 1.2f, 0.005049f, 3, 1.2f, 0.005049f, -3, 2.8f, -0.002231f, -1.5f, 2.8f, -0.002231f, 0, 2.8f, -0.002231f, 1.5f, 2.8f, -0.002231f, 3, 2.8f, -0.002231f, -3, 4.4f, -0.000457f, -1.5f, 4.4f, -0.000457f, 0, 4.4f, -0.000457f, 1.5f, 4.4f, -0.000457f, 3, 4.4f, -0.000457f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.2f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.005303f, -1.5f, -0.4f, -0.005303f, 0, -0.4f, -0.005303f, 1.5f, -0.4f, -0.005303f, 3, -0.4f, -0.005303f, -3, 1.2f, 0.006342f, -1.5f, 1.2f, 0.006342f, 0, 1.2f, 0.006342f, 1.5f, 1.2f, 0.006342f, 3, 1.2f, 0.006342f, -3, 2.8f, -0.003672f, -1.5f, 2.8f, -0.003672f, 0, 2.8f, -0.003672f, 1.5f, 2.8f, -0.003672f, 3, 2.8f, -0.003672f, -3, 4.4f, 0.000465f, -1.5f, 4.4f, 0.000465f, 0, 4.4f, 0.000465f, 1.5f, 4.4f, 0.000465f, 3, 4.4f, 0.000465f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.233333f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.005864f, -1.5f, -0.4f, -0.005864f, 0, -0.4f, -0.005864f, 1.5f, -0.4f, -0.005864f, 3, -0.4f, -0.005864f, -3, 1.2f, 0.007526f, -1.5f, 1.2f, 0.007526f, 0, 1.2f, 0.007526f, 1.5f, 1.2f, 0.007526f, 3, 1.2f, 0.007526f, -3, 2.8f, -0.005051f, -1.5f, 2.8f, -0.005051f, 0, 2.8f, -0.005051f, 1.5f, 2.8f, -0.005051f, 3, 2.8f, -0.005051f, -3, 4.4f, 0.00138f, -1.5f, 4.4f, 0.00138f, 0, 4.4f, 0.00138f, 1.5f, 4.4f, 0.00138f, 3, 4.4f, 0.00138f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.266667f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.006326f, -1.5f, -0.4f, -0.006326f, 0, -0.4f, -0.006326f, 1.5f, -0.4f, -0.006326f, 3, -0.4f, -0.006326f, -3, 1.2f, 0.008582f, -1.5f, 1.2f, 0.008582f, 0, 1.2f, 0.008582f, 1.5f, 1.2f, 0.008582f, 3, 1.2f, 0.008582f, -3, 2.8f, -0.006344f, -1.5f, 2.8f, -0.006344f, 0, 2.8f, -0.006344f, 1.5f, 2.8f, -0.006344f, 3, 2.8f, -0.006344f, -3, 4.4f, 0.002271f, -1.5f, 4.4f, 0.002271f, 0, 4.4f, 0.002271f, 1.5f, 4.4f, 0.002271f, 3, 4.4f, 0.002271f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.3f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.006679f, -1.5f, -0.4f, -0.006679f, 0, -0.4f, -0.006679f, 1.5f, -0.4f, -0.006679f, 3, -0.4f, -0.006679f, -3, 1.2f, 0.00949f, -1.5f, 1.2f, 0.00949f, 0, 1.2f, 0.00949f, 1.5f, 1.2f, 0.00949f, 3, 1.2f, 0.00949f, -3, 2.8f, -0.007528f, -1.5f, 2.8f, -0.007528f, 0, 2.8f, -0.007528f, 1.5f, 2.8f, -0.007528f, 3, 2.8f, -0.007528f, -3, 4.4f, 0.003123f, -1.5f, 4.4f, 0.003123f, 0, 4.4f, 0.003123f, 1.5f, 4.4f, 0.003123f, 3, 4.4f, 0.003123f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.333333f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.006918f, -1.5f, -0.4f, -0.006918f, 0, -0.4f, -0.006918f, 1.5f, -0.4f, -0.006918f, 3, -0.4f, -0.006918f, -3, 1.2f, 0.010236f, -1.5f, 1.2f, 0.010236f, 0, 1.2f, 0.010236f, 1.5f, 1.2f, 0.010236f, 3, 1.2f, 0.010236f, -3, 2.8f, -0.008583f, -1.5f, 2.8f, -0.008583f, 0, 2.8f, -0.008583f, 1.5f, 2.8f, -0.008583f, 3, 2.8f, -0.008583f, -3, 4.4f, 0.003922f, -1.5f, 4.4f, 0.003922f, 0, 4.4f, 0.003922f, 1.5f, 4.4f, 0.003922f, 3, 4.4f, 0.003922f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.366667f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.007038f, -1.5f, -0.4f, -0.007038f, 0, -0.4f, -0.007038f, 1.5f, -0.4f, -0.007038f, 3, -0.4f, -0.007038f, -3, 1.2f, 0.010808f, -1.5f, 1.2f, 0.010808f, 0, 1.2f, 0.010808f, 1.5f, 1.2f, 0.010808f, 3, 1.2f, 0.010808f, -3, 2.8f, -0.009492f, -1.5f, 2.8f, -0.009492f, 0, 2.8f, -0.009492f, 1.5f, 2.8f, -0.009492f, 3, 2.8f, -0.009492f, -3, 4.4f, 0.004654f, -1.5f, 4.4f, 0.004654f, 0, 4.4f, 0.004654f, 1.5f, 4.4f, 0.004654f, 3, 4.4f, 0.004654f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.4f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.007038f, -1.5f, -0.4f, -0.007038f, 0, -0.4f, -0.007038f, 1.5f, -0.4f, -0.007038f, 3, -0.4f, -0.007038f, -3, 1.2f, 0.011194f, -1.5f, 1.2f, 0.011194f, 0, 1.2f, 0.011194f, 1.5f, 1.2f, 0.011194f, 3, 1.2f, 0.011194f, -3, 2.8f, -0.010238f, -1.5f, 2.8f, -0.010238f, 0, 2.8f, -0.010238f, 1.5f, 2.8f, -0.010238f, 3, 2.8f, -0.010238f, -3, 4.4f, 0.005306f, -1.5f, 4.4f, 0.005306f, 0, 4.4f, 0.005306f, 1.5f, 4.4f, 0.005306f, 3, 4.4f, 0.005306f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.433333f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.006918f, -1.5f, -0.4f, -0.006918f, 0, -0.4f, -0.006918f, 1.5f, -0.4f, -0.006918f, 3, -0.4f, -0.006918f, -3, 1.2f, 0.011388f, -1.5f, 1.2f, 0.011388f, 0, 1.2f, 0.011388f, 1.5f, 1.2f, 0.011388f, 3, 1.2f, 0.011388f, -3, 2.8f, -0.010808f, -1.5f, 2.8f, -0.010808f, 0, 2.8f, -0.010808f, 1.5f, 2.8f, -0.010808f, 3, 2.8f, -0.010808f, -3, 4.4f, 0.005867f, -1.5f, 4.4f, 0.005867f, 0, 4.4f, 0.005867f, 1.5f, 4.4f, 0.005867f, 3, 4.4f, 0.005867f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.466667f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.006679f, -1.5f, -0.4f, -0.006679f, 0, -0.4f, -0.006679f, 1.5f, -0.4f, -0.006679f, 3, -0.4f, -0.006679f, -3, 1.2f, 0.011388f, -1.5f, 1.2f, 0.011388f, 0, 1.2f, 0.011388f, 1.5f, 1.2f, 0.011388f, 3, 1.2f, 0.011388f, -3, 2.8f, -0.011194f, -1.5f, 2.8f, -0.011194f, 0, 2.8f, -0.011194f, 1.5f, 2.8f, -0.011194f, 3, 2.8f, -0.011194f, -3, 4.4f, 0.006328f, -1.5f, 4.4f, 0.006328f, 0, 4.4f, 0.006328f, 1.5f, 4.4f, 0.006328f, 3, 4.4f, 0.006328f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.5f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.006326f, -1.5f, -0.4f, -0.006326f, 0, -0.4f, -0.006326f, 1.5f, -0.4f, -0.006326f, 3, -0.4f, -0.006326f, -3, 1.2f, 0.011193f, -1.5f, 1.2f, 0.011193f, 0, 1.2f, 0.011193f, 1.5f, 1.2f, 0.011193f, 3, 1.2f, 0.011193f, -3, 2.8f, -0.011389f, -1.5f, 2.8f, -0.011389f, 0, 2.8f, -0.011389f, 1.5f, 2.8f, -0.011389f, 3, 2.8f, -0.011389f, -3, 4.4f, 0.00668f, -1.5f, 4.4f, 0.00668f, 0, 4.4f, 0.00668f, 1.5f, 4.4f, 0.00668f, 3, 4.4f, 0.00668f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.533333f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.005865f, -1.5f, -0.4f, -0.005865f, 0, -0.4f, -0.005865f, 1.5f, -0.4f, -0.005865f, 3, -0.4f, -0.005865f, -3, 1.2f, 0.010806f, -1.5f, 1.2f, 0.010806f, 0, 1.2f, 0.010806f, 1.5f, 1.2f, 0.010806f, 3, 1.2f, 0.010806f, -3, 2.8f, -0.011388f, -1.5f, 2.8f, -0.011388f, 0, 2.8f, -0.011388f, 1.5f, 2.8f, -0.011388f, 3, 2.8f, -0.011388f, -3, 4.4f, 0.006919f, -1.5f, 4.4f, 0.006919f, 0, 4.4f, 0.006919f, 1.5f, 4.4f, 0.006919f, 3, 4.4f, 0.006919f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.566667f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.005303f, -1.5f, -0.4f, -0.005303f, 0, -0.4f, -0.005303f, 1.5f, -0.4f, -0.005303f, 3, -0.4f, -0.005303f, -3, 1.2f, 0.010235f, -1.5f, 1.2f, 0.010235f, 0, 1.2f, 0.010235f, 1.5f, 1.2f, 0.010235f, 3, 1.2f, 0.010235f, -3, 2.8f, -0.011193f, -1.5f, 2.8f, -0.011193f, 0, 2.8f, -0.011193f, 1.5f, 2.8f, -0.011193f, 3, 2.8f, -0.011193f, -3, 4.4f, 0.007039f, -1.5f, 4.4f, 0.007039f, 0, 4.4f, 0.007039f, 1.5f, 4.4f, 0.007039f, 3, 4.4f, 0.007039f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.6f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.004651f, -1.5f, -0.4f, -0.004651f, 0, -0.4f, -0.004651f, 1.5f, -0.4f, -0.004651f, 3, -0.4f, -0.004651f, -3, 1.2f, 0.009488f, -1.5f, 1.2f, 0.009488f, 0, 1.2f, 0.009488f, 1.5f, 1.2f, 0.009488f, 3, 1.2f, 0.009488f, -3, 2.8f, -0.010806f, -1.5f, 2.8f, -0.010806f, 0, 2.8f, -0.010806f, 1.5f, 2.8f, -0.010806f, 3, 2.8f, -0.010806f, -3, 4.4f, 0.007038f, -1.5f, 4.4f, 0.007038f, 0, 4.4f, 0.007038f, 1.5f, 4.4f, 0.007038f, 3, 4.4f, 0.007038f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1])
                ],
                Markers = []
            },
            new() {
                Id = "form",
                Duration = 2.4f,
                Loop = false,
                Keys = [
                    Key(0, 0, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.004651f, -1.5f, -0.4f, -0.004651f, 0, -0.4f, -0.004651f, 1.5f, -0.4f, -0.004651f, 3, -0.4f, -0.004651f, -3, 1.2f, 0.009488f, -1.5f, 1.2f, 0.009488f, 0, 1.2f, 0.009488f, 1.5f, 1.2f, 0.009488f, 3, 1.2f, 0.009488f, -3, 2.8f, -0.010806f, -1.5f, 2.8f, -0.010806f, 0, 2.8f, -0.010806f, 1.5f, 2.8f, -0.010806f, 3, 2.8f, -0.010806f, -3, 4.4f, 0.007038f, -1.5f, 4.4f, 0.007038f, 0, 4.4f, 0.007038f, 1.5f, 4.4f, 0.007038f, 3, 4.4f, 0.007038f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.05f, 0.020833f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.003919f, -1.5f, -0.4f, -0.003919f, 0, -0.4f, -0.003919f, 1.5f, -0.4f, -0.003919f, 3, -0.4f, -0.003919f, -3, 1.2f, 0.008579f, -1.5f, 1.2f, 0.008579f, 0, 1.2f, 0.008579f, 1.5f, 1.2f, 0.008579f, 3, 1.2f, 0.008579f, -3, 2.8f, -0.010234f, -1.5f, 2.8f, -0.010234f, 0, 2.8f, -0.010234f, 1.5f, 2.8f, -0.010234f, 3, 2.8f, -0.010234f, -3, 4.4f, 0.006917f, -1.5f, 4.4f, 0.006917f, 0, 4.4f, 0.006917f, 1.5f, 4.4f, 0.006917f, 3, 4.4f, 0.006917f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.1f, 0.041667f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.00312f, -1.5f, -0.4f, -0.00312f, 0, -0.4f, -0.00312f, 1.5f, -0.4f, -0.00312f, 3, -0.4f, -0.00312f, -3, 1.2f, 0.007524f, -1.5f, 1.2f, 0.007524f, 0, 1.2f, 0.007524f, 1.5f, 1.2f, 0.007524f, 3, 1.2f, 0.007524f, -3, 2.8f, -0.009487f, -1.5f, 2.8f, -0.009487f, 0, 2.8f, -0.009487f, 1.5f, 2.8f, -0.009487f, 3, 2.8f, -0.009487f, -3, 4.4f, 0.006678f, -1.5f, 4.4f, 0.006678f, 0, 4.4f, 0.006678f, 1.5f, 4.4f, 0.006678f, 3, 4.4f, 0.006678f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.15f, 0.0625f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.002268f, -1.5f, -0.4f, -0.002268f, 0, -0.4f, -0.002268f, 1.5f, -0.4f, -0.002268f, 3, -0.4f, -0.002268f, -3, 1.2f, 0.006339f, -1.5f, 1.2f, 0.006339f, 0, 1.2f, 0.006339f, 1.5f, 1.2f, 0.006339f, 3, 1.2f, 0.006339f, -3, 2.8f, -0.008578f, -1.5f, 2.8f, -0.008578f, 0, 2.8f, -0.008578f, 1.5f, 2.8f, -0.008578f, 3, 2.8f, -0.008578f, -3, 4.4f, 0.006324f, -1.5f, 4.4f, 0.006324f, 0, 4.4f, 0.006324f, 1.5f, 4.4f, 0.006324f, 3, 4.4f, 0.006324f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.2f, 0.083333f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.001376f, -1.5f, -0.4f, -0.001376f, 0, -0.4f, -0.001376f, 1.5f, -0.4f, -0.001376f, 3, -0.4f, -0.001376f, -3, 1.2f, 0.005046f, -1.5f, 1.2f, 0.005046f, 0, 1.2f, 0.005046f, 1.5f, 1.2f, 0.005046f, 3, 1.2f, 0.005046f, -3, 2.8f, -0.007522f, -1.5f, 2.8f, -0.007522f, 0, 2.8f, -0.007522f, 1.5f, 2.8f, -0.007522f, 3, 2.8f, -0.007522f, -3, 4.4f, 0.005862f, -1.5f, 4.4f, 0.005862f, 0, 4.4f, 0.005862f, 1.5f, 4.4f, 0.005862f, 3, 4.4f, 0.005862f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.25f, 0.104167f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.000462f, -1.5f, -0.4f, -0.000462f, 0, -0.4f, -0.000462f, 1.5f, -0.4f, -0.000462f, 3, -0.4f, -0.000462f, -3, 1.2f, 0.003667f, -1.5f, 1.2f, 0.003667f, 0, 1.2f, 0.003667f, 1.5f, 1.2f, 0.003667f, 3, 1.2f, 0.003667f, -3, 2.8f, -0.006337f, -1.5f, 2.8f, -0.006337f, 0, 2.8f, -0.006337f, 1.5f, 2.8f, -0.006337f, 3, 2.8f, -0.006337f, -3, 4.4f, 0.0053f, -1.5f, 4.4f, 0.0053f, 0, 4.4f, 0.0053f, 1.5f, 4.4f, 0.0053f, 3, 4.4f, 0.0053f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.3f, 0.125f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.000461f, -1.5f, -0.4f, 0.000461f, 0, -0.4f, 0.000461f, 1.5f, -0.4f, 0.000461f, 3, -0.4f, 0.000461f, -3, 1.2f, 0.002225f, -1.5f, 1.2f, 0.002225f, 0, 1.2f, 0.002225f, 1.5f, 1.2f, 0.002225f, 3, 1.2f, 0.002225f, -3, 2.8f, -0.005044f, -1.5f, 2.8f, -0.005044f, 0, 2.8f, -0.005044f, 1.5f, 2.8f, -0.005044f, 3, 2.8f, -0.005044f, -3, 4.4f, 0.004648f, -1.5f, 4.4f, 0.004648f, 0, 4.4f, 0.004648f, 1.5f, 4.4f, 0.004648f, 3, 4.4f, 0.004648f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.35f, 0.145833f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.001376f, -1.5f, -0.4f, 0.001376f, 0, -0.4f, 0.001376f, 1.5f, -0.4f, 0.001376f, 3, -0.4f, 0.001376f, -3, 1.2f, 0.000745f, -1.5f, 1.2f, 0.000745f, 0, 1.2f, 0.000745f, 1.5f, 1.2f, 0.000745f, 3, 1.2f, 0.000745f, -3, 2.8f, -0.003665f, -1.5f, 2.8f, -0.003665f, 0, 2.8f, -0.003665f, 1.5f, 2.8f, -0.003665f, 3, 2.8f, -0.003665f, -3, 4.4f, 0.003915f, -1.5f, 4.4f, 0.003915f, 0, 4.4f, 0.003915f, 1.5f, 4.4f, 0.003915f, 3, 4.4f, 0.003915f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.4f, 0.166667f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.002267f, -1.5f, -0.4f, 0.002267f, 0, -0.4f, 0.002267f, 1.5f, -0.4f, 0.002267f, 3, -0.4f, 0.002267f, -3, 1.2f, -0.000748f, -1.5f, 1.2f, -0.000748f, 0, 1.2f, -0.000748f, 1.5f, 1.2f, -0.000748f, 3, 1.2f, -0.000748f, -3, 2.8f, -0.002222f, -1.5f, 2.8f, -0.002222f, 0, 2.8f, -0.002222f, 1.5f, 2.8f, -0.002222f, 3, 2.8f, -0.002222f, -3, 4.4f, 0.003116f, -1.5f, 4.4f, 0.003116f, 0, 4.4f, 0.003116f, 1.5f, 4.4f, 0.003116f, 3, 4.4f, 0.003116f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.45f, 0.1875f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.003119f, -1.5f, -0.4f, 0.003119f, 0, -0.4f, 0.003119f, 1.5f, -0.4f, 0.003119f, 3, -0.4f, 0.003119f, -3, 1.2f, -0.002228f, -1.5f, 1.2f, -0.002228f, 0, 1.2f, -0.002228f, 1.5f, 1.2f, -0.002228f, 3, 1.2f, -0.002228f, -3, 2.8f, -0.000742f, -1.5f, 2.8f, -0.000742f, 0, 2.8f, -0.000742f, 1.5f, 2.8f, -0.000742f, 3, 2.8f, -0.000742f, -3, 4.4f, 0.002263f, -1.5f, 4.4f, 0.002263f, 0, 4.4f, 0.002263f, 1.5f, 4.4f, 0.002263f, 3, 4.4f, 0.002263f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.5f, 0.208333f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.003918f, -1.5f, -0.4f, 0.003918f, 0, -0.4f, 0.003918f, 1.5f, -0.4f, 0.003918f, 3, -0.4f, 0.003918f, -3, 1.2f, -0.00367f, -1.5f, 1.2f, -0.00367f, 0, 1.2f, -0.00367f, 1.5f, 1.2f, -0.00367f, 3, 1.2f, -0.00367f, -3, 2.8f, 0.000751f, -1.5f, 2.8f, 0.000751f, 0, 2.8f, 0.000751f, 1.5f, 2.8f, 0.000751f, 3, 2.8f, 0.000751f, -3, 4.4f, 0.001372f, -1.5f, 4.4f, 0.001372f, 0, 4.4f, 0.001372f, 1.5f, 4.4f, 0.001372f, 3, 4.4f, 0.001372f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.55f, 0.229167f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.00465f, -1.5f, -0.4f, 0.00465f, 0, -0.4f, 0.00465f, 1.5f, -0.4f, 0.00465f, 3, -0.4f, 0.00465f, -3, 1.2f, -0.005049f, -1.5f, 1.2f, -0.005049f, 0, 1.2f, -0.005049f, 1.5f, 1.2f, -0.005049f, 3, 1.2f, -0.005049f, -3, 2.8f, 0.002231f, -1.5f, 2.8f, 0.002231f, 0, 2.8f, 0.002231f, 1.5f, 2.8f, 0.002231f, 3, 2.8f, 0.002231f, -3, 4.4f, 0.000457f, -1.5f, 4.4f, 0.000457f, 0, 4.4f, 0.000457f, 1.5f, 4.4f, 0.000457f, 3, 4.4f, 0.000457f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.6f, 0.25f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.005303f, -1.5f, -0.4f, 0.005303f, 0, -0.4f, 0.005303f, 1.5f, -0.4f, 0.005303f, 3, -0.4f, 0.005303f, -3, 1.2f, -0.006342f, -1.5f, 1.2f, -0.006342f, 0, 1.2f, -0.006342f, 1.5f, 1.2f, -0.006342f, 3, 1.2f, -0.006342f, -3, 2.8f, 0.003672f, -1.5f, 2.8f, 0.003672f, 0, 2.8f, 0.003672f, 1.5f, 2.8f, 0.003672f, 3, 2.8f, 0.003672f, -3, 4.4f, -0.000465f, -1.5f, 4.4f, -0.000465f, 0, 4.4f, -0.000465f, 1.5f, 4.4f, -0.000465f, 3, 4.4f, -0.000465f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.65f, 0.270833f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.005865f, -1.5f, -0.4f, 0.005865f, 0, -0.4f, 0.005865f, 1.5f, -0.4f, 0.005865f, 3, -0.4f, 0.005865f, -3, 1.2f, -0.007526f, -1.5f, 1.2f, -0.007526f, 0, 1.2f, -0.007526f, 1.5f, 1.2f, -0.007526f, 3, 1.2f, -0.007526f, -3, 2.8f, 0.005051f, -1.5f, 2.8f, 0.005051f, 0, 2.8f, 0.005051f, 1.5f, 2.8f, 0.005051f, 3, 2.8f, 0.005051f, -3, 4.4f, -0.00138f, -1.5f, 4.4f, -0.00138f, 0, 4.4f, -0.00138f, 1.5f, 4.4f, -0.00138f, 3, 4.4f, -0.00138f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.7f, 0.291667f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.006326f, -1.5f, -0.4f, 0.006326f, 0, -0.4f, 0.006326f, 1.5f, -0.4f, 0.006326f, 3, -0.4f, 0.006326f, -3, 1.2f, -0.008582f, -1.5f, 1.2f, -0.008582f, 0, 1.2f, -0.008582f, 1.5f, 1.2f, -0.008582f, 3, 1.2f, -0.008582f, -3, 2.8f, 0.006344f, -1.5f, 2.8f, 0.006344f, 0, 2.8f, 0.006344f, 1.5f, 2.8f, 0.006344f, 3, 2.8f, 0.006344f, -3, 4.4f, -0.002271f, -1.5f, 4.4f, -0.002271f, 0, 4.4f, -0.002271f, 1.5f, 4.4f, -0.002271f, 3, 4.4f, -0.002271f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.75f, 0.3125f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.006679f, -1.5f, -0.4f, 0.006679f, 0, -0.4f, 0.006679f, 1.5f, -0.4f, 0.006679f, 3, -0.4f, 0.006679f, -3, 1.2f, -0.00949f, -1.5f, 1.2f, -0.00949f, 0, 1.2f, -0.00949f, 1.5f, 1.2f, -0.00949f, 3, 1.2f, -0.00949f, -3, 2.8f, 0.007528f, -1.5f, 2.8f, 0.007528f, 0, 2.8f, 0.007528f, 1.5f, 2.8f, 0.007528f, 3, 2.8f, 0.007528f, -3, 4.4f, -0.003123f, -1.5f, 4.4f, -0.003123f, 0, 4.4f, -0.003123f, 1.5f, 4.4f, -0.003123f, 3, 4.4f, -0.003123f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.8f, 0.333333f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.006918f, -1.5f, -0.4f, 0.006918f, 0, -0.4f, 0.006918f, 1.5f, -0.4f, 0.006918f, 3, -0.4f, 0.006918f, -3, 1.2f, -0.010237f, -1.5f, 1.2f, -0.010237f, 0, 1.2f, -0.010237f, 1.5f, 1.2f, -0.010237f, 3, 1.2f, -0.010237f, -3, 2.8f, 0.008583f, -1.5f, 2.8f, 0.008583f, 0, 2.8f, 0.008583f, 1.5f, 2.8f, 0.008583f, 3, 2.8f, 0.008583f, -3, 4.4f, -0.003922f, -1.5f, 4.4f, -0.003922f, 0, 4.4f, -0.003922f, 1.5f, 4.4f, -0.003922f, 3, 4.4f, -0.003922f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.85f, 0.354167f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.007038f, -1.5f, -0.4f, 0.007038f, 0, -0.4f, 0.007038f, 1.5f, -0.4f, 0.007038f, 3, -0.4f, 0.007038f, -3, 1.2f, -0.010808f, -1.5f, 1.2f, -0.010808f, 0, 1.2f, -0.010808f, 1.5f, 1.2f, -0.010808f, 3, 1.2f, -0.010808f, -3, 2.8f, 0.009492f, -1.5f, 2.8f, 0.009492f, 0, 2.8f, 0.009492f, 1.5f, 2.8f, 0.009492f, 3, 2.8f, 0.009492f, -3, 4.4f, -0.004654f, -1.5f, 4.4f, -0.004654f, 0, 4.4f, -0.004654f, 1.5f, 4.4f, -0.004654f, 3, 4.4f, -0.004654f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.9f, 0.375f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.007038f, -1.5f, -0.4f, 0.007038f, 0, -0.4f, 0.007038f, 1.5f, -0.4f, 0.007038f, 3, -0.4f, 0.007038f, -3, 1.2f, -0.011194f, -1.5f, 1.2f, -0.011194f, 0, 1.2f, -0.011194f, 1.5f, 1.2f, -0.011194f, 3, 1.2f, -0.011194f, -3, 2.8f, 0.010238f, -1.5f, 2.8f, 0.010238f, 0, 2.8f, 0.010238f, 1.5f, 2.8f, 0.010238f, 3, 2.8f, 0.010238f, -3, 4.4f, -0.005306f, -1.5f, 4.4f, -0.005306f, 0, 4.4f, -0.005306f, 1.5f, 4.4f, -0.005306f, 3, 4.4f, -0.005306f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.95f, 0.395833f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.006918f, -1.5f, -0.4f, 0.006918f, 0, -0.4f, 0.006918f, 1.5f, -0.4f, 0.006918f, 3, -0.4f, 0.006918f, -3, 1.2f, -0.011388f, -1.5f, 1.2f, -0.011388f, 0, 1.2f, -0.011388f, 1.5f, 1.2f, -0.011388f, 3, 1.2f, -0.011388f, -3, 2.8f, 0.010808f, -1.5f, 2.8f, 0.010808f, 0, 2.8f, 0.010808f, 1.5f, 2.8f, 0.010808f, 3, 2.8f, 0.010808f, -3, 4.4f, -0.005867f, -1.5f, 4.4f, -0.005867f, 0, 4.4f, -0.005867f, 1.5f, 4.4f, -0.005867f, 3, 4.4f, -0.005867f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1, 0.416667f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.006679f, -1.5f, -0.4f, 0.006679f, 0, -0.4f, 0.006679f, 1.5f, -0.4f, 0.006679f, 3, -0.4f, 0.006679f, -3, 1.2f, -0.011388f, -1.5f, 1.2f, -0.011388f, 0, 1.2f, -0.011388f, 1.5f, 1.2f, -0.011388f, 3, 1.2f, -0.011388f, -3, 2.8f, 0.011194f, -1.5f, 2.8f, 0.011194f, 0, 2.8f, 0.011194f, 1.5f, 2.8f, 0.011194f, 3, 2.8f, 0.011194f, -3, 4.4f, -0.006328f, -1.5f, 4.4f, -0.006328f, 0, 4.4f, -0.006328f, 1.5f, 4.4f, -0.006328f, 3, 4.4f, -0.006328f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.05f, 0.4375f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.006326f, -1.5f, -0.4f, 0.006326f, 0, -0.4f, 0.006326f, 1.5f, -0.4f, 0.006326f, 3, -0.4f, 0.006326f, -3, 1.2f, -0.011193f, -1.5f, 1.2f, -0.011193f, 0, 1.2f, -0.011193f, 1.5f, 1.2f, -0.011193f, 3, 1.2f, -0.011193f, -3, 2.8f, 0.011389f, -1.5f, 2.8f, 0.011389f, 0, 2.8f, 0.011389f, 1.5f, 2.8f, 0.011389f, 3, 2.8f, 0.011389f, -3, 4.4f, -0.00668f, -1.5f, 4.4f, -0.00668f, 0, 4.4f, -0.00668f, 1.5f, 4.4f, -0.00668f, 3, 4.4f, -0.00668f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.1f, 0.458333f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.005865f, -1.5f, -0.4f, 0.005865f, 0, -0.4f, 0.005865f, 1.5f, -0.4f, 0.005865f, 3, -0.4f, 0.005865f, -3, 1.2f, -0.010806f, -1.5f, 1.2f, -0.010806f, 0, 1.2f, -0.010806f, 1.5f, 1.2f, -0.010806f, 3, 1.2f, -0.010806f, -3, 2.8f, 0.011388f, -1.5f, 2.8f, 0.011388f, 0, 2.8f, 0.011388f, 1.5f, 2.8f, 0.011388f, 3, 2.8f, 0.011388f, -3, 4.4f, -0.006919f, -1.5f, 4.4f, -0.006919f, 0, 4.4f, -0.006919f, 1.5f, 4.4f, -0.006919f, 3, 4.4f, -0.006919f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.15f, 0.479167f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.005303f, -1.5f, -0.4f, 0.005303f, 0, -0.4f, 0.005303f, 1.5f, -0.4f, 0.005303f, 3, -0.4f, 0.005303f, -3, 1.2f, -0.010235f, -1.5f, 1.2f, -0.010235f, 0, 1.2f, -0.010235f, 1.5f, 1.2f, -0.010235f, 3, 1.2f, -0.010235f, -3, 2.8f, 0.011193f, -1.5f, 2.8f, 0.011193f, 0, 2.8f, 0.011193f, 1.5f, 2.8f, 0.011193f, 3, 2.8f, 0.011193f, -3, 4.4f, -0.007039f, -1.5f, 4.4f, -0.007039f, 0, 4.4f, -0.007039f, 1.5f, 4.4f, -0.007039f, 3, 4.4f, -0.007039f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.2f, 0.5f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.004651f, -1.5f, -0.4f, 0.004651f, 0, -0.4f, 0.004651f, 1.5f, -0.4f, 0.004651f, 3, -0.4f, 0.004651f, -3, 1.2f, -0.009488f, -1.5f, 1.2f, -0.009488f, 0, 1.2f, -0.009488f, 1.5f, 1.2f, -0.009488f, 3, 1.2f, -0.009488f, -3, 2.8f, 0.010806f, -1.5f, 2.8f, 0.010806f, 0, 2.8f, 0.010806f, 1.5f, 2.8f, 0.010806f, 3, 2.8f, 0.010806f, -3, 4.4f, -0.007038f, -1.5f, 4.4f, -0.007038f, 0, 4.4f, -0.007038f, 1.5f, 4.4f, -0.007038f, 3, 4.4f, -0.007038f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.25f, 0.520833f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.003919f, -1.5f, -0.4f, 0.003919f, 0, -0.4f, 0.003919f, 1.5f, -0.4f, 0.003919f, 3, -0.4f, 0.003919f, -3, 1.2f, -0.008579f, -1.5f, 1.2f, -0.008579f, 0, 1.2f, -0.008579f, 1.5f, 1.2f, -0.008579f, 3, 1.2f, -0.008579f, -3, 2.8f, 0.010234f, -1.5f, 2.8f, 0.010234f, 0, 2.8f, 0.010234f, 1.5f, 2.8f, 0.010234f, 3, 2.8f, 0.010234f, -3, 4.4f, -0.006917f, -1.5f, 4.4f, -0.006917f, 0, 4.4f, -0.006917f, 1.5f, 4.4f, -0.006917f, 3, 4.4f, -0.006917f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.3f, 0.541667f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.00312f, -1.5f, -0.4f, 0.00312f, 0, -0.4f, 0.00312f, 1.5f, -0.4f, 0.00312f, 3, -0.4f, 0.00312f, -3, 1.2f, -0.007524f, -1.5f, 1.2f, -0.007524f, 0, 1.2f, -0.007524f, 1.5f, 1.2f, -0.007524f, 3, 1.2f, -0.007524f, -3, 2.8f, 0.009487f, -1.5f, 2.8f, 0.009487f, 0, 2.8f, 0.009487f, 1.5f, 2.8f, 0.009487f, 3, 2.8f, 0.009487f, -3, 4.4f, -0.006678f, -1.5f, 4.4f, -0.006678f, 0, 4.4f, -0.006678f, 1.5f, 4.4f, -0.006678f, 3, 4.4f, -0.006678f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.35f, 0.5625f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.002268f, -1.5f, -0.4f, 0.002268f, 0, -0.4f, 0.002268f, 1.5f, -0.4f, 0.002268f, 3, -0.4f, 0.002268f, -3, 1.2f, -0.006339f, -1.5f, 1.2f, -0.006339f, 0, 1.2f, -0.006339f, 1.5f, 1.2f, -0.006339f, 3, 1.2f, -0.006339f, -3, 2.8f, 0.008578f, -1.5f, 2.8f, 0.008578f, 0, 2.8f, 0.008578f, 1.5f, 2.8f, 0.008578f, 3, 2.8f, 0.008578f, -3, 4.4f, -0.006324f, -1.5f, 4.4f, -0.006324f, 0, 4.4f, -0.006324f, 1.5f, 4.4f, -0.006324f, 3, 4.4f, -0.006324f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.4f, 0.583333f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.001376f, -1.5f, -0.4f, 0.001376f, 0, -0.4f, 0.001376f, 1.5f, -0.4f, 0.001376f, 3, -0.4f, 0.001376f, -3, 1.2f, -0.005046f, -1.5f, 1.2f, -0.005046f, 0, 1.2f, -0.005046f, 1.5f, 1.2f, -0.005046f, 3, 1.2f, -0.005046f, -3, 2.8f, 0.007522f, -1.5f, 2.8f, 0.007522f, 0, 2.8f, 0.007522f, 1.5f, 2.8f, 0.007522f, 3, 2.8f, 0.007522f, -3, 4.4f, -0.005862f, -1.5f, 4.4f, -0.005862f, 0, 4.4f, -0.005862f, 1.5f, 4.4f, -0.005862f, 3, 4.4f, -0.005862f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.45f, 0.604167f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, 0.000462f, -1.5f, -0.4f, 0.000462f, 0, -0.4f, 0.000462f, 1.5f, -0.4f, 0.000462f, 3, -0.4f, 0.000462f, -3, 1.2f, -0.003667f, -1.5f, 1.2f, -0.003667f, 0, 1.2f, -0.003667f, 1.5f, 1.2f, -0.003667f, 3, 1.2f, -0.003667f, -3, 2.8f, 0.006337f, -1.5f, 2.8f, 0.006337f, 0, 2.8f, 0.006337f, 1.5f, 2.8f, 0.006337f, 3, 2.8f, 0.006337f, -3, 4.4f, -0.0053f, -1.5f, 4.4f, -0.0053f, 0, 4.4f, -0.0053f, 1.5f, 4.4f, -0.0053f, 3, 4.4f, -0.0053f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.5f, 0.625f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.000461f, -1.5f, -0.4f, -0.000461f, 0, -0.4f, -0.000461f, 1.5f, -0.4f, -0.000461f, 3, -0.4f, -0.000461f, -3, 1.2f, -0.002225f, -1.5f, 1.2f, -0.002225f, 0, 1.2f, -0.002225f, 1.5f, 1.2f, -0.002225f, 3, 1.2f, -0.002225f, -3, 2.8f, 0.005044f, -1.5f, 2.8f, 0.005044f, 0, 2.8f, 0.005044f, 1.5f, 2.8f, 0.005044f, 3, 2.8f, 0.005044f, -3, 4.4f, -0.004648f, -1.5f, 4.4f, -0.004648f, 0, 4.4f, -0.004648f, 1.5f, 4.4f, -0.004648f, 3, 4.4f, -0.004648f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.55f, 0.645833f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.001376f, -1.5f, -0.4f, -0.001376f, 0, -0.4f, -0.001376f, 1.5f, -0.4f, -0.001376f, 3, -0.4f, -0.001376f, -3, 1.2f, -0.000745f, -1.5f, 1.2f, -0.000745f, 0, 1.2f, -0.000745f, 1.5f, 1.2f, -0.000745f, 3, 1.2f, -0.000745f, -3, 2.8f, 0.003665f, -1.5f, 2.8f, 0.003665f, 0, 2.8f, 0.003665f, 1.5f, 2.8f, 0.003665f, 3, 2.8f, 0.003665f, -3, 4.4f, -0.003915f, -1.5f, 4.4f, -0.003915f, 0, 4.4f, -0.003915f, 1.5f, 4.4f, -0.003915f, 3, 4.4f, -0.003915f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.6f, 0.666667f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.002267f, -1.5f, -0.4f, -0.002267f, 0, -0.4f, -0.002267f, 1.5f, -0.4f, -0.002267f, 3, -0.4f, -0.002267f, -3, 1.2f, 0.000748f, -1.5f, 1.2f, 0.000748f, 0, 1.2f, 0.000748f, 1.5f, 1.2f, 0.000748f, 3, 1.2f, 0.000748f, -3, 2.8f, 0.002222f, -1.5f, 2.8f, 0.002222f, 0, 2.8f, 0.002222f, 1.5f, 2.8f, 0.002222f, 3, 2.8f, 0.002222f, -3, 4.4f, -0.003116f, -1.5f, 4.4f, -0.003116f, 0, 4.4f, -0.003116f, 1.5f, 4.4f, -0.003116f, 3, 4.4f, -0.003116f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.65f, 0.6875f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.003119f, -1.5f, -0.4f, -0.003119f, 0, -0.4f, -0.003119f, 1.5f, -0.4f, -0.003119f, 3, -0.4f, -0.003119f, -3, 1.2f, 0.002228f, -1.5f, 1.2f, 0.002228f, 0, 1.2f, 0.002228f, 1.5f, 1.2f, 0.002228f, 3, 1.2f, 0.002228f, -3, 2.8f, 0.000742f, -1.5f, 2.8f, 0.000742f, 0, 2.8f, 0.000742f, 1.5f, 2.8f, 0.000742f, 3, 2.8f, 0.000742f, -3, 4.4f, -0.002263f, -1.5f, 4.4f, -0.002263f, 0, 4.4f, -0.002263f, 1.5f, 4.4f, -0.002263f, 3, 4.4f, -0.002263f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.7f, 0.708333f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.003918f, -1.5f, -0.4f, -0.003918f, 0, -0.4f, -0.003918f, 1.5f, -0.4f, -0.003918f, 3, -0.4f, -0.003918f, -3, 1.2f, 0.00367f, -1.5f, 1.2f, 0.00367f, 0, 1.2f, 0.00367f, 1.5f, 1.2f, 0.00367f, 3, 1.2f, 0.00367f, -3, 2.8f, -0.000751f, -1.5f, 2.8f, -0.000751f, 0, 2.8f, -0.000751f, 1.5f, 2.8f, -0.000751f, 3, 2.8f, -0.000751f, -3, 4.4f, -0.001372f, -1.5f, 4.4f, -0.001372f, 0, 4.4f, -0.001372f, 1.5f, 4.4f, -0.001372f, 3, 4.4f, -0.001372f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.75f, 0.729167f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.00465f, -1.5f, -0.4f, -0.00465f, 0, -0.4f, -0.00465f, 1.5f, -0.4f, -0.00465f, 3, -0.4f, -0.00465f, -3, 1.2f, 0.005049f, -1.5f, 1.2f, 0.005049f, 0, 1.2f, 0.005049f, 1.5f, 1.2f, 0.005049f, 3, 1.2f, 0.005049f, -3, 2.8f, -0.002231f, -1.5f, 2.8f, -0.002231f, 0, 2.8f, -0.002231f, 1.5f, 2.8f, -0.002231f, 3, 2.8f, -0.002231f, -3, 4.4f, -0.000457f, -1.5f, 4.4f, -0.000457f, 0, 4.4f, -0.000457f, 1.5f, 4.4f, -0.000457f, 3, 4.4f, -0.000457f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.8f, 0.75f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.005303f, -1.5f, -0.4f, -0.005303f, 0, -0.4f, -0.005303f, 1.5f, -0.4f, -0.005303f, 3, -0.4f, -0.005303f, -3, 1.2f, 0.006342f, -1.5f, 1.2f, 0.006342f, 0, 1.2f, 0.006342f, 1.5f, 1.2f, 0.006342f, 3, 1.2f, 0.006342f, -3, 2.8f, -0.003672f, -1.5f, 2.8f, -0.003672f, 0, 2.8f, -0.003672f, 1.5f, 2.8f, -0.003672f, 3, 2.8f, -0.003672f, -3, 4.4f, 0.000465f, -1.5f, 4.4f, 0.000465f, 0, 4.4f, 0.000465f, 1.5f, 4.4f, 0.000465f, 3, 4.4f, 0.000465f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.85f, 0.770833f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.005865f, -1.5f, -0.4f, -0.005865f, 0, -0.4f, -0.005865f, 1.5f, -0.4f, -0.005865f, 3, -0.4f, -0.005865f, -3, 1.2f, 0.007526f, -1.5f, 1.2f, 0.007526f, 0, 1.2f, 0.007526f, 1.5f, 1.2f, 0.007526f, 3, 1.2f, 0.007526f, -3, 2.8f, -0.005051f, -1.5f, 2.8f, -0.005051f, 0, 2.8f, -0.005051f, 1.5f, 2.8f, -0.005051f, 3, 2.8f, -0.005051f, -3, 4.4f, 0.00138f, -1.5f, 4.4f, 0.00138f, 0, 4.4f, 0.00138f, 1.5f, 4.4f, 0.00138f, 3, 4.4f, 0.00138f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.9f, 0.791667f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.006326f, -1.5f, -0.4f, -0.006326f, 0, -0.4f, -0.006326f, 1.5f, -0.4f, -0.006326f, 3, -0.4f, -0.006326f, -3, 1.2f, 0.008582f, -1.5f, 1.2f, 0.008582f, 0, 1.2f, 0.008582f, 1.5f, 1.2f, 0.008582f, 3, 1.2f, 0.008582f, -3, 2.8f, -0.006344f, -1.5f, 2.8f, -0.006344f, 0, 2.8f, -0.006344f, 1.5f, 2.8f, -0.006344f, 3, 2.8f, -0.006344f, -3, 4.4f, 0.002271f, -1.5f, 4.4f, 0.002271f, 0, 4.4f, 0.002271f, 1.5f, 4.4f, 0.002271f, 3, 4.4f, 0.002271f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1.95f, 0.8125f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.006679f, -1.5f, -0.4f, -0.006679f, 0, -0.4f, -0.006679f, 1.5f, -0.4f, -0.006679f, 3, -0.4f, -0.006679f, -3, 1.2f, 0.00949f, -1.5f, 1.2f, 0.00949f, 0, 1.2f, 0.00949f, 1.5f, 1.2f, 0.00949f, 3, 1.2f, 0.00949f, -3, 2.8f, -0.007528f, -1.5f, 2.8f, -0.007528f, 0, 2.8f, -0.007528f, 1.5f, 2.8f, -0.007528f, 3, 2.8f, -0.007528f, -3, 4.4f, 0.003123f, -1.5f, 4.4f, 0.003123f, 0, 4.4f, 0.003123f, 1.5f, 4.4f, 0.003123f, 3, 4.4f, 0.003123f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(2, 0.833333f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.006918f, -1.5f, -0.4f, -0.006918f, 0, -0.4f, -0.006918f, 1.5f, -0.4f, -0.006918f, 3, -0.4f, -0.006918f, -3, 1.2f, 0.010237f, -1.5f, 1.2f, 0.010237f, 0, 1.2f, 0.010237f, 1.5f, 1.2f, 0.010237f, 3, 1.2f, 0.010237f, -3, 2.8f, -0.008583f, -1.5f, 2.8f, -0.008583f, 0, 2.8f, -0.008583f, 1.5f, 2.8f, -0.008583f, 3, 2.8f, -0.008583f, -3, 4.4f, 0.003922f, -1.5f, 4.4f, 0.003922f, 0, 4.4f, 0.003922f, 1.5f, 4.4f, 0.003922f, 3, 4.4f, 0.003922f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(2.05f, 0.854167f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.007038f, -1.5f, -0.4f, -0.007038f, 0, -0.4f, -0.007038f, 1.5f, -0.4f, -0.007038f, 3, -0.4f, -0.007038f, -3, 1.2f, 0.010808f, -1.5f, 1.2f, 0.010808f, 0, 1.2f, 0.010808f, 1.5f, 1.2f, 0.010808f, 3, 1.2f, 0.010808f, -3, 2.8f, -0.009492f, -1.5f, 2.8f, -0.009492f, 0, 2.8f, -0.009492f, 1.5f, 2.8f, -0.009492f, 3, 2.8f, -0.009492f, -3, 4.4f, 0.004654f, -1.5f, 4.4f, 0.004654f, 0, 4.4f, 0.004654f, 1.5f, 4.4f, 0.004654f, 3, 4.4f, 0.004654f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(2.1f, 0.875f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.007038f, -1.5f, -0.4f, -0.007038f, 0, -0.4f, -0.007038f, 1.5f, -0.4f, -0.007038f, 3, -0.4f, -0.007038f, -3, 1.2f, 0.011194f, -1.5f, 1.2f, 0.011194f, 0, 1.2f, 0.011194f, 1.5f, 1.2f, 0.011194f, 3, 1.2f, 0.011194f, -3, 2.8f, -0.010238f, -1.5f, 2.8f, -0.010238f, 0, 2.8f, -0.010238f, 1.5f, 2.8f, -0.010238f, 3, 2.8f, -0.010238f, -3, 4.4f, 0.005306f, -1.5f, 4.4f, 0.005306f, 0, 4.4f, 0.005306f, 1.5f, 4.4f, 0.005306f, 3, 4.4f, 0.005306f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(2.15f, 0.895833f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.006918f, -1.5f, -0.4f, -0.006918f, 0, -0.4f, -0.006918f, 1.5f, -0.4f, -0.006918f, 3, -0.4f, -0.006918f, -3, 1.2f, 0.011388f, -1.5f, 1.2f, 0.011388f, 0, 1.2f, 0.011388f, 1.5f, 1.2f, 0.011388f, 3, 1.2f, 0.011388f, -3, 2.8f, -0.010808f, -1.5f, 2.8f, -0.010808f, 0, 2.8f, -0.010808f, 1.5f, 2.8f, -0.010808f, 3, 2.8f, -0.010808f, -3, 4.4f, 0.005867f, -1.5f, 4.4f, 0.005867f, 0, 4.4f, 0.005867f, 1.5f, 4.4f, 0.005867f, 3, 4.4f, 0.005867f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(2.2f, 0.916667f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.006679f, -1.5f, -0.4f, -0.006679f, 0, -0.4f, -0.006679f, 1.5f, -0.4f, -0.006679f, 3, -0.4f, -0.006679f, -3, 1.2f, 0.011388f, -1.5f, 1.2f, 0.011388f, 0, 1.2f, 0.011388f, 1.5f, 1.2f, 0.011388f, 3, 1.2f, 0.011388f, -3, 2.8f, -0.011194f, -1.5f, 2.8f, -0.011194f, 0, 2.8f, -0.011194f, 1.5f, 2.8f, -0.011194f, 3, 2.8f, -0.011194f, -3, 4.4f, 0.006328f, -1.5f, 4.4f, 0.006328f, 0, 4.4f, 0.006328f, 1.5f, 4.4f, 0.006328f, 3, 4.4f, 0.006328f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(2.25f, 0.9375f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.006326f, -1.5f, -0.4f, -0.006326f, 0, -0.4f, -0.006326f, 1.5f, -0.4f, -0.006326f, 3, -0.4f, -0.006326f, -3, 1.2f, 0.011193f, -1.5f, 1.2f, 0.011193f, 0, 1.2f, 0.011193f, 1.5f, 1.2f, 0.011193f, 3, 1.2f, 0.011193f, -3, 2.8f, -0.011389f, -1.5f, 2.8f, -0.011389f, 0, 2.8f, -0.011389f, 1.5f, 2.8f, -0.011389f, 3, 2.8f, -0.011389f, -3, 4.4f, 0.00668f, -1.5f, 4.4f, 0.00668f, 0, 4.4f, 0.00668f, 1.5f, 4.4f, 0.00668f, 3, 4.4f, 0.00668f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(2.3f, 0.958333f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.005865f, -1.5f, -0.4f, -0.005865f, 0, -0.4f, -0.005865f, 1.5f, -0.4f, -0.005865f, 3, -0.4f, -0.005865f, -3, 1.2f, 0.010806f, -1.5f, 1.2f, 0.010806f, 0, 1.2f, 0.010806f, 1.5f, 1.2f, 0.010806f, 3, 1.2f, 0.010806f, -3, 2.8f, -0.011388f, -1.5f, 2.8f, -0.011388f, 0, 2.8f, -0.011388f, 1.5f, 2.8f, -0.011388f, 3, 2.8f, -0.011388f, -3, 4.4f, 0.006919f, -1.5f, 4.4f, 0.006919f, 0, 4.4f, 0.006919f, 1.5f, 4.4f, 0.006919f, 3, 4.4f, 0.006919f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(2.35f, 0.979167f, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.005303f, -1.5f, -0.4f, -0.005303f, 0, -0.4f, -0.005303f, 1.5f, -0.4f, -0.005303f, 3, -0.4f, -0.005303f, -3, 1.2f, 0.010235f, -1.5f, 1.2f, 0.010235f, 0, 1.2f, 0.010235f, 1.5f, 1.2f, 0.010235f, 3, 1.2f, 0.010235f, -3, 2.8f, -0.011193f, -1.5f, 2.8f, -0.011193f, 0, 2.8f, -0.011193f, 1.5f, 2.8f, -0.011193f, 3, 2.8f, -0.011193f, -3, 4.4f, 0.007039f, -1.5f, 4.4f, 0.007039f, 0, 4.4f, 0.007039f, 1.5f, 4.4f, 0.007039f, 3, 4.4f, 0.007039f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(2.4f, 1, 0,
                        [-3, -2, 0, -1.5f, -2, 0, 0, -2, 0, 1.5f, -2, 0, 3, -2, 0, -3, -0.4f, -0.004651f, -1.5f, -0.4f, -0.004651f, 0, -0.4f, -0.004651f, 1.5f, -0.4f, -0.004651f, 3, -0.4f, -0.004651f, -3, 1.2f, 0.009488f, -1.5f, 1.2f, 0.009488f, 0, 1.2f, 0.009488f, 1.5f, 1.2f, 0.009488f, 3, 1.2f, 0.009488f, -3, 2.8f, -0.010806f, -1.5f, 2.8f, -0.010806f, 0, 2.8f, -0.010806f, 1.5f, 2.8f, -0.010806f, 3, 2.8f, -0.010806f, -3, 4.4f, 0.007038f, -1.5f, 4.4f, 0.007038f, 0, 4.4f, 0.007038f, 1.5f, 4.4f, 0.007038f, 3, 4.4f, 0.007038f, -3, 6, 0, -1.5f, 6, 0, 0, 6, 0, 1.5f, 6, 0, 3, 6, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1])
                ],
                Markers = [new() { Id = "start", At = 0 }, new() { Id = "ready", At = 2.4f }]
            }
        ],
    };
}
