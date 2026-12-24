namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription FivePhaseKiln() => new() {
        Structure = new() {
            Kind = "articulated",
            UnitInTiles = 1,
            Generation = new() { Source = nameof(ActionStructures), Entry = "makeKiln", Parameters = [new() { Id = "jets", Values = [3] }] },
            Changes = ["transform", "motion"]
        },
        ConformToGround = false,
        Id = "five_phase_kiln",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() { Roles = ["fire.body"], Id = "jet_0", Surface = "solar_gold", Pivot = [0, 0, 0], Control = "jet_0" },
            new() { Roles = ["fire.body"], Id = "coal_0", Surface = "solar_kernel", Pivot = [0, 0, 0], Control = "jet_0" },
            new() { Roles = ["fire.body"], Id = "jet_1", Surface = "solar_gold", Pivot = [0, 0, 0], Control = "jet_1" },
            new() { Roles = ["fire.body"], Id = "coal_1", Surface = "solar_kernel", Pivot = [0, 0, 0], Control = "jet_1" },
            new() { Roles = ["fire.body"], Id = "jet_2", Surface = "solar_gold", Pivot = [0, 0, 0], Control = "jet_2" },
            new() { Roles = ["fire.body"], Id = "coal_2", Surface = "solar_kernel", Pivot = [0, 0, 0], Control = "jet_2" }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("heat_0", 0, [-0.66f, -0.1f, 0.48f], [-0.79f, 0.54f, 0.98f], 0.49f, "jet_0", "jet_0"),
            Strike("heat_1", 2, [0, 0.17f, 0.48f], [0, 0.81f, 0.98f], 0.49f, "jet_1", "jet_1"),
            Strike("heat_2", 4, [0.66f, -0.1f, 0.48f], [0.79f, 0.54f, 0.98f], 0.49f, "jet_2", "jet_2")
        ],
        Controls = [
            new() {
                Id = "jet_0",
                Parent = "",
                Position = [-0.66f, 0, 0.16f],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.230305f, -0.841499f, -0.116576f],
                Maximum = [0.046717f, 0.709535f, 1.368936f]
            },
            new() {
                Id = "jet_1",
                Parent = "",
                Position = [0, 0.27f, 0.16f],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.57505f, -0.427224f, -0.151147f],
                Maximum = [0.576502f, 0.874948f, 1.406842f]
            },
            new() {
                Id = "jet_2",
                Parent = "",
                Position = [0.66f, 0, 0.16f],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.084496f, -0.759461f, -0.185605f],
                Maximum = [1.170075f, 0.453623f, 1.422306f]
            }
        ],
        Motions = [
            new() {
                Id = "roll",
                Duration = 0.74f,
                Loop = true,
                Keys = [
                    Key(0, 1, 0,
                        [-0.66f, 0, 0.16f, 0, 0.358559f, 0.317438f, 0.66f, -0.03157f, 0.103875f],
                        [0.114747f, 0, 0, 0.993395f, -0.020407f, 0.093323f, -0.001913f, 0.995425f, -0.107425f, -0.033125f, 0.003581f, 0.993655f]),
                    Key(0.037f, 1, 0,
                        [-0.66f, 0.027812f, 0.209443f, 0, 0.349267f, 0.300919f, 0.66f, -0.05607f, 0.060321f],
                        [0.109107f, 0.029177f, 0.003204f, 0.993597f, -0.054246f, 0.083449f, -0.004549f, 0.995024f, -0.089677f, -0.058911f, 0.005314f, 0.994213f]),
                    Key(0.074f, 1, 0,
                        [-0.66f, 0.052901f, 0.254046f, 0, 0.332216f, 0.270607f, 0.66f, -0.07508f, 0.026524f],
                        [0.092758f, 0.055569f, 0.005185f, 0.994123f, -0.082822f, 0.065399f, -0.005447f, 0.994401f, -0.063172f, -0.079009f, 0.005017f, 0.994858f]),
                    Key(0.111f, 1, 0,
                        [-0.66f, 0.072812f, 0.289443f, 0, 0.309075f, 0.229467f, 0.66f, -0.086742f, 0.005793f],
                        [0.067344f, 0.076606f, 0.005186f, 0.994771f, -0.103323f, 0.041013f, -0.004264f, 0.993793f, -0.030531f, -0.09139f, 0.002803f, 0.995343f]),
                    Key(0.148f, 1, 0,
                        [-0.66f, 0.085595f, 0.312169f, 0, 0.282109f, 0.181527f, 0.66f, -0.089912f, 0.000157f],
                        [0.035385f, 0.090171f, 0.003206f, 0.995292f, -0.113699f, 0.012699f, -0.001453f, 0.993433f, 0.005064f, -0.094763f, -0.000482f, 0.995487f]),
                    Key(0.185f, 1, 0,
                        [-0.66f, 0.09f, 0.32f, 0, 0.253958f, 0.131481f, 0.66f, -0.084281f, 0.010167f],
                        [0, 0.094857f, 0, 0.995491f, -0.112901f, -0.016824f, 0.001912f, 0.993462f, 0.04017f, -0.088774f, -0.003583f, 0.995235f]),
                    Key(0.222f, 1, 0,
                        [-0.66f, 0.085595f, 0.312169f, 0, 0.227377f, 0.084226f, 0.66f, -0.0704f, 0.034844f],
                        [-0.035385f, 0.090171f, -0.003206f, 0.995292f, -0.10101f, -0.044745f, 0.004548f, 0.993868f, 0.071386f, -0.074053f, -0.005315f, 0.994682f]),
                    Key(0.259f, 1, 0,
                        [-0.66f, 0.072812f, 0.289443f, 0, 0.204968f, 0.044388f, 0.66f, -0.049628f, 0.071772f],
                        [-0.067344f, 0.076606f, -0.005186f, 0.994771f, -0.079228f, -0.068374f, 0.005447f, 0.994494f, 0.095657f, -0.052121f, -0.005016f, 0.994036f]),
                    Key(0.296f, 1, 0,
                        [-0.66f, 0.052901f, 0.254046f, 0, 0.188925f, 0.015867f, 0.66f, -0.023998f, 0.117337f],
                        [-0.092758f, 0.055569f, -0.005185f, 0.994123f, -0.049726f, -0.085368f, 0.004266f, 0.995099f, 0.110574f, -0.025173f, -0.002802f, 0.993545f]),
                    Key(0.333f, 1, 0,
                        [-0.66f, 0.027812f, 0.209443f, 0, 0.180818f, 0.001455f, 0.66f, 0.003981f, 0.167077f],
                        [-0.109107f, 0.029177f, -0.003204f, 0.993597f, -0.015404f, -0.093986f, 0.001454f, 0.995453f, 0.114634f, 0.004174f, 0.000482f, 0.993399f]),
                    Key(0.37f, 1, 0,
                        [-0.66f, 0, 0.16f, 0, 0.181441f, 0.002562f, 0.66f, 0.03157f, 0.216125f],
                        [-0.114747f, 0, 0, 0.993395f, 0.020407f, -0.093323f, -0.001913f, 0.995425f, 0.107425f, 0.033125f, 0.003581f, 0.993655f]),
                    Key(0.407f, 1, 0,
                        [-0.66f, -0.027812f, 0.110557f, 0, 0.190733f, 0.019081f, 0.66f, 0.05607f, 0.259679f],
                        [-0.109107f, -0.029177f, 0.003204f, 0.993597f, 0.054246f, -0.083449f, -0.004549f, 0.995024f, 0.089677f, 0.058911f, 0.005314f, 0.994213f]),
                    Key(0.444f, 1, 0,
                        [-0.66f, -0.052901f, 0.065954f, 0, 0.207784f, 0.049393f, 0.66f, 0.07508f, 0.293476f],
                        [-0.092758f, -0.055569f, 0.005185f, 0.994123f, 0.082822f, -0.065399f, -0.005447f, 0.994401f, 0.063172f, 0.079009f, 0.005017f, 0.994858f]),
                    Key(0.481f, 1, 0,
                        [-0.66f, -0.072812f, 0.030557f, 0, 0.230925f, 0.090533f, 0.66f, 0.086742f, 0.314207f],
                        [-0.067344f, -0.076606f, 0.005186f, 0.994771f, 0.103323f, -0.041013f, -0.004264f, 0.993793f, 0.030531f, 0.09139f, 0.002803f, 0.995343f]),
                    Key(0.518f, 1, 0,
                        [-0.66f, -0.085595f, 0.007831f, 0, 0.257891f, 0.138473f, 0.66f, 0.089912f, 0.319843f],
                        [-0.035385f, -0.090171f, 0.003206f, 0.995292f, 0.113699f, -0.012699f, -0.001453f, 0.993433f, -0.005064f, 0.094763f, -0.000482f, 0.995487f]),
                    Key(0.555f, 1, 0,
                        [-0.66f, -0.09f, 0, 0, 0.286042f, 0.188519f, 0.66f, 0.084281f, 0.309833f],
                        [0, -0.094857f, 0, 0.995491f, 0.112901f, 0.016824f, 0.001912f, 0.993462f, -0.04017f, 0.088774f, -0.003583f, 0.995235f]),
                    Key(0.592f, 1, 0,
                        [-0.66f, -0.085595f, 0.007831f, 0, 0.312623f, 0.235774f, 0.66f, 0.0704f, 0.285156f],
                        [0.035385f, -0.090171f, -0.003206f, 0.995292f, 0.10101f, 0.044745f, 0.004548f, 0.993868f, -0.071386f, 0.074053f, -0.005315f, 0.994682f]),
                    Key(0.629f, 1, 0,
                        [-0.66f, -0.072812f, 0.030557f, 0, 0.335032f, 0.275612f, 0.66f, 0.049628f, 0.248228f],
                        [0.067344f, -0.076606f, -0.005186f, 0.994771f, 0.079228f, 0.068374f, 0.005447f, 0.994494f, -0.095657f, 0.052121f, -0.005016f, 0.994036f]),
                    Key(0.666f, 1, 0,
                        [-0.66f, -0.052901f, 0.065954f, 0, 0.351075f, 0.304133f, 0.66f, 0.023998f, 0.202663f],
                        [0.092758f, -0.055569f, -0.005185f, 0.994123f, 0.049726f, 0.085368f, 0.004266f, 0.995099f, -0.110574f, 0.025173f, -0.002802f, 0.993545f]),
                    Key(0.703f, 1, 0,
                        [-0.66f, -0.027812f, 0.110557f, 0, 0.359182f, 0.318545f, 0.66f, -0.003981f, 0.152923f],
                        [0.109107f, -0.029177f, -0.003204f, 0.993597f, 0.015404f, 0.093986f, 0.001454f, 0.995453f, -0.114634f, -0.004174f, 0.000482f, 0.993399f]),
                    Key(0.74f, 1, 0,
                        [-0.66f, 0, 0.16f, 0, 0.358559f, 0.317438f, 0.66f, -0.03157f, 0.103875f],
                        [0.114747f, 0, 0, 0.993395f, -0.020407f, 0.093323f, -0.001913f, 0.995425f, -0.107425f, -0.033125f, 0.003581f, 0.993655f])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription FivePhaseMantle() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeMantle",
                Parameters = [new() { Id = "cols", Values = [-1.04f, 0, 1.04f] }]
            },
            Connections = [
                new() { Id = "footing/crown", Parent = "footing", Child = "crown", Position = [0, 0, 0.62f], Detachable = true },
                new() { Id = "footing/seams", Parent = "footing", Child = "seams", Position = [0, 0.4f, 0.6f], Detachable = true }
            ],
            Changes = ["transform", "separate"]
        },
        ConformToGround = false,
        Id = "five_phase_mantle",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() { Roles = ["structure.base"], Id = "footing", Surface = "stone_strata", Pivot = [0, 0, 0] },
            new() { Roles = ["shield.face"], Id = "crown", Surface = "five_shale", Pivot = [0, 0, 0] },
            new() { Roles = ["surface.mark"], Id = "seams", Surface = "five_silt", Pivot = [0, 0, 0] }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("bearing_0", 0, [-1.25f, 0.26f, 0.48f], [1.25f, 0.26f, 0.48f], 0.52f),
            Strike("bearing_1", 1, [-1.25f, 0.26f, 1.1f], [1.25f, 0.26f, 1.1f], 0.52f),
            Strike("bearing_2", 1, [-1.25f, 0.26f, 1.62f], [1.25f, 0.26f, 1.62f], 0.52f)
        ],
        Controls = [],
        Motions = [],
    };

    internal static FormDescription FivePhasePress() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makePress",
                Parameters = [new() { Id = "width", Values = [2.94f] }]
            },
            Connections = [
                new() { Id = "jaw/edge", Parent = "jaw", Child = "edge", Position = [0, 0.7f, 0.88f], Detachable = true },
                new() { Id = "jaw/mounts", Parent = "jaw", Child = "mounts", Position = [0, -0.1f, 0.74f], Detachable = true }
            ],
            Changes = ["transform", "separate"]
        },
        ConformToGround = false,
        Id = "five_phase_press",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() { Roles = ["blade.body"], Id = "jaw", Surface = "blade_steel", Pivot = [0, 0, 0] },
            new() { Roles = ["blade.edge"], Id = "edge", Surface = "silver", Pivot = [0, 0, 0] },
            new() { Roles = ["structure.base"], Id = "mounts", Surface = "bronze", Pivot = [0, 0, 0] }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("cut", 0, [-0.94f, 0.72f, 0.89f], [0.94f, 0.72f, 0.89f], 0.44f)],
        Controls = [],
        Motions = [],
    };

    internal static FormDescription FivePhaseRoots() => new() {
        Structure = new() {
            Kind = "articulated",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeRootFork",
                Parameters = [new() { Id = "spread", Values = [2.9f] }]
            },
            Connections = [
                new() {
                    Id = "shoot_0/leaves_0",
                    Parent = "shoot_0",
                    Child = "leaves_0",
                    Position = [-1, 1.15f, 1.34f],
                    Detachable = true
                },
                new() {
                    Id = "shoot_1/leaves_1",
                    Parent = "shoot_1",
                    Child = "leaves_1",
                    Position = [1, 1.49f, 1.34f],
                    Detachable = true
                }
            ],
            Changes = ["transform", "separate", "motion"]
        },
        ConformToGround = false,
        Id = "five_phase_roots",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() { Roles = ["wood.branch"], Id = "shoot_0", Surface = "five_root", Pivot = [0, 0, 0], Control = "shoot_0" },
            new() { Roles = ["leaf.crown"], Id = "leaves_0", Surface = "five_crown", Pivot = [0, 0, 0], Control = "shoot_0" },
            new() { Roles = ["wood.branch"], Id = "shoot_1", Surface = "five_root", Pivot = [0, 0, 0], Control = "shoot_1" },
            new() { Roles = ["leaf.crown"], Id = "leaves_1", Surface = "five_crown", Pivot = [0, 0, 0], Control = "shoot_1" }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("snare_0", 0, [-0.49f, -0.1f, 0.64f], [-1, 1.15f, 1.34f], 0.48f, "shoot_0", "shoot_0"),
            Strike("snare_1", 2, [0.49f, -0.1f, 0.64f], [1, 1.49f, 1.34f], 0.48f, "shoot_1", "shoot_1")
        ],
        Controls = [
            new() {
                Id = "shoot_0",
                Parent = "",
                Position = [-0.26f, -0.64f, 0.12f],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.698082f, -0.879748f, -0.135748f],
                Maximum = [0.039613f, 1.830481f, 1.737679f]
            },
            new() {
                Id = "shoot_1",
                Parent = "",
                Position = [0.26f, -0.64f, 0.12f],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.039613f, -0.879748f, -0.135748f],
                Maximum = [1.575649f, 2.170481f, 1.820303f]
            }
        ],
        Motions = [
            new() {
                Id = "rise",
                Duration = 0.66f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [-0.26f, -0.64f, 0, 0.26f, -0.64f, 0], [-0.405824f, -0.039694f, -0.088885f, 0.908752f, -0.405824f, 0.039694f, 0.088885f, 0.908752f]),
                    Key(0.036667f, 1, 0, [-0.26f, -0.64f, 0.000419f, 0.26f, -0.64f, 0], [-0.404503f, -0.039425f, -0.088633f, 0.909377f, -0.405824f, 0.039694f, 0.088885f, 0.908752f]),
                    Key(0.073333f, 1, 0, [-0.26f, -0.64f, 0.004009f, 0.26f, -0.64f, 0], [-0.393156f, -0.037162f, -0.086455f, 0.914644f, -0.405824f, 0.039694f, 0.088885f, 0.908752f]),
                    Key(0.11f, 1, 0, [-0.26f, -0.64f, 0.010767f, 0.26f, -0.64f, 0.001269f], [-0.371601f, -0.033067f, -0.082236f, 0.924152f, -0.401824f, 0.038884f, 0.088122f, 0.910637f]),
                    Key(0.146667f, 1, 0, [-0.26f, -0.64f, 0.020085f, 0.26f, -0.64f, 0.005783f], [-0.341491f, -0.027784f, -0.076184f, 0.93638f, -0.387521f, 0.036066f, 0.085362f, 0.917191f]),
                    Key(0.183333f, 1, 0, [-0.26f, -0.64f, 0.031352f, 0.26f, -0.64f, 0.01305f], [-0.304524f, -0.021972f, -0.068528f, 0.949782f, -0.364264f, 0.031733f, 0.080778f, 0.927243f]),
                    Key(0.22f, 1, 0, [-0.26f, -0.64f, 0.043959f, 0.26f, -0.64f, 0.02253f], [-0.26251f, -0.016239f, -0.05957f, 0.962952f, -0.333519f, 0.026468f, 0.074553f, 0.939418f]),
                    Key(0.256667f, 1, 0, [-0.26f, -0.64f, 0.057298f, 0.26f, -0.64f, 0.03368f], [-0.217416f, -0.011086f, -0.049702f, 0.97475f, -0.296813f, 0.020851f, 0.066903f, 0.952361f]),
                    Key(0.293333f, 1, 0, [-0.26f, -0.64f, 0.070759f, 0.26f, -0.64f, 0.045961f], [-0.171355f, -0.006859f, -0.039405f, 0.984397f, -0.255783f, 0.015406f, 0.058113f, 0.964863f]),
                    Key(0.33f, 1, 0, [-0.26f, -0.64f, 0.083732f, 0.26f, -0.64f, 0.058831f], [-0.126542f, -0.00373f, -0.029226f, 0.991524f, -0.212197f, 0.010555f, 0.048545f, 0.975963f]),
                    Key(0.366667f, 1, 0, [-0.26f, -0.64f, 0.095609f, 0.26f, -0.64f, 0.07175f], [-0.085249f, -0.00169f, -0.019745f, 0.996163f, -0.167943f, 0.006587f, 0.038635f, 0.985017f]),
                    Key(0.403333f, 1, 0, [-0.26f, -0.64f, 0.105779f, 0.26f, -0.64f, 0.084177f], [-0.04975f, -0.000575f, -0.01154f, 0.998695f, -0.124999f, 0.003639f, 0.028874f, 0.99173f]),
                    Key(0.44f, 1, 0, [-0.26f, -0.64f, 0.113634f, 0.26f, -0.64f, 0.095571f], [-0.02228f, -0.000115f, -0.005171f, 0.999738f, -0.085381f, 0.001695f, 0.019775f, 0.996151f]),
                    Key(0.476667f, 1, 0, [-0.26f, -0.64f, 0.118564f, 0.26f, -0.64f, 0.105391f], [-0.005026f, -6e-06f, -0.001167f, 0.999987f, -0.051106f, 0.000607f, 0.011854f, 0.998623f]),
                    Key(0.513333f, 1, 0, [-0.26f, -0.64f, 0.12f, 0.26f, -0.64f, 0.113096f], [0, 0, 0, 1, -0.024161f, 0.000136f, 0.005608f, 0.999692f]),
                    Key(0.55f, 1, 0, [-0.26f, -0.64f, 0.12f, 0.26f, -0.64f, 0.118146f], [0, 0, 0, 1, -0.006489f, 1e-05f, 0.001506f, 0.999978f]),
                    Key(0.586667f, 1, 0, [-0.26f, -0.64f, 0.12f, 0.26f, -0.64f, 0.119999f], [0, 0, 0, 1, -3e-06f, 0, 1e-06f, 1]),
                    Key(0.623333f, 1, 0, [-0.26f, -0.64f, 0.12f, 0.26f, -0.64f, 0.12f], [0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.66f, 1, 0, [-0.26f, -0.64f, 0.12f, 0.26f, -0.64f, 0.12f], [0, 0, 0, 1, 0, 0, 0, 1])
                ],
                Markers = []
            }
        ],
    };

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
