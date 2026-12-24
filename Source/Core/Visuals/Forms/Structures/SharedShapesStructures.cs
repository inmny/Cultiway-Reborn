namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription FireSharedSword() => new() {
        Structure = new() {
            Kind = "volume",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "publishSword",
                Parameters = [new() { Id = "bladeLength", Values = [1.95f] }, new() { Id = "seconds", Values = [0.78f] }]
            },
            Changes = ["transform", "material", "motion", "build"]
        },
        ConformToGround = false,
        Id = "fire_shared_sword",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["blade.edge", "blade.spine"],
                Id = "blade",
                Surface = "shared_fire_blade",
                Pivot = [0, 0, 0],
                Skin = true,
                HasBuildData = true,
                UseMatterSurface = true
            },
            new() {
                Roles = ["decoration"],
                Id = "flame_0",
                Surface = "shared_fire_wisp",
                Pivot = [0.035f, 0.028f, -0.065f],
                Control = "flame_0"
            },
            new() {
                Roles = ["decoration"],
                Id = "flame_1",
                Surface = "shared_fire_wisp",
                Pivot = [-0.052f, -0.028f, -0.15f],
                Control = "flame_1"
            },
            new() {
                Roles = ["decoration"],
                Id = "flame_2",
                Surface = "shared_fire_wisp",
                Pivot = [0.069f, 0.028f, -0.235f],
                Control = "flame_2"
            },
            new() {
                Roles = ["decoration"],
                Id = "flame_3",
                Surface = "shared_fire_wisp",
                Pivot = [-0.086f, -0.028f, 0.3f],
                Control = "flame_3"
            },
            new() {
                Roles = ["decoration"],
                Id = "flame_4",
                Surface = "shared_fire_wisp",
                Pivot = [0.103f, 0.028f, 0.6f],
                Control = "flame_4"
            }
        ],
        Anchors = [
            new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" },
            new() { BuildAt = 0.96f, Id = "tip", Part = 0, Position = [0, 0, 1.95f], Direction = [0, 0, 1], Control = "root" }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            new() {
                BuildRange = [0.014769231f, 0.28615385f],
                BuildAlong = true,
                Id = "edge_0",
                Part = 0,
                A = [0, 0, 0.03f],
                B = [0, 0, 0.5f],
                Radius = 0.076f,
                HeldMatter = "",
                AControl = "root",
                BControl = "root"
            },
            new() {
                BuildRange = [0.24615385f, 0.5372308f],
                BuildAlong = true,
                Id = "edge_1",
                Part = 0,
                A = [0, 0, 0.5f],
                B = [0, 0, 1.01f],
                Radius = 0.071f,
                HeldMatter = "",
                AControl = "root",
                BControl = "root"
            },
            new() {
                BuildRange = [0.49723077f, 0.7833846f],
                BuildAlong = true,
                Id = "edge_2",
                Part = 0,
                A = [0, 0, 1.01f],
                B = [0, 0, 1.51f],
                Radius = 0.06f,
                HeldMatter = "",
                AControl = "root",
                BControl = "root"
            },
            new() {
                BuildRange = [0.7433846f, 1],
                BuildAlong = true,
                Id = "edge_3",
                Part = 0,
                A = [0, 0, 1.51f],
                B = [0, 0, 1.95f],
                Radius = 0.033f,
                HeldMatter = "",
                AControl = "root",
                BControl = "root"
            }
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.23f, -0.088f, 0],
                Maximum = [0.23f, 0.088f, 1.95f]
            },
            new() {
                Id = "flame_0",
                Parent = "root",
                Position = [0.035f, 0.028f, -0.065f],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.21756f, -0.029236f, -0.200536f],
                Maximum = [0.035f, 0.115086f, 0.259529f]
            },
            new() {
                Id = "flame_1",
                Parent = "root",
                Position = [-0.052f, -0.028f, -0.15f],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.30456f, -0.085236f, -0.285536f],
                Maximum = [-0.052f, 0.059086f, 0.174529f]
            },
            new() {
                Id = "flame_2",
                Parent = "root",
                Position = [0.069f, 0.028f, -0.235f],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.18356f, -0.029236f, -0.370536f],
                Maximum = [0.069f, 0.115086f, 0.089529f]
            },
            new() {
                Id = "flame_3",
                Parent = "root",
                Position = [-0.086f, -0.028f, 0.3f],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.33856f, -0.085236f, 0.164464f],
                Maximum = [-0.086f, 0.059086f, 0.624529f]
            },
            new() {
                Id = "flame_4",
                Parent = "root",
                Position = [0.103f, 0.028f, 0.6f],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.14956f, -0.029236f, 0.464464f],
                Maximum = [0.103f, 0.115086f, 0.924529f]
            }
        ],
        Motions = [
            new() {
                Id = "form",
                Duration = 0.78f,
                Loop = false,
                Keys = [
                    Key(0, 0.008f, 0,
                        [0, 0, 0, -0.311562f, 0.345482f, -0.305f, 0.001326f, -0.635665f, -0.39f, 0.269787f, 0.289886f, -0.475f, -0.548816f, -0.10986f, 0.06f, 0.617685f, -0.299412f, 0.36f],
                        [0, 0, 0, 1, 0, 0, 0.932032f, 0.362376f, 0, 0, 0.675493f, -0.737367f, 0, 0, -0.442467f, -0.896785f, 0, 0, -0.996172f, 0.087419f, 0, 0, -0.279512f, 0.960142f]),
                    Key(0.027857f, 0.008f, 0,
                        [0, 0, 0, -0.315382f, 0.335601f, -0.303083f, 0.013644f, -0.629558f, -0.388083f, 0.262642f, 0.291952f, -0.473083f, -0.543299f, -0.118903f, 0.061917f, 0.620334f, -0.285921f, 0.361917f],
                        [0, 0, 0, 1, 0, 0, 0.932363f, 0.361524f, 0, 0, 0.681859f, -0.731483f, 0, 0, -0.426027f, -0.904711f, 0, 0, -0.998219f, 0.059662f, 0, 0, -0.315232f, 0.949015f]),
                    Key(0.055714f, 0.008f, 0,
                        [0, 0, 0, -0.324851f, 0.307315f, -0.297612f, 0.047504f, -0.610789f, -0.382612f, 0.242276f, 0.296838f, -0.467612f, -0.526613f, -0.143627f, 0.067388f, 0.626041f, -0.24763f, 0.367388f],
                        [0, 0, 0, 1, 0, 0, 0.932968f, 0.359958f, 0, 0, 0.700415f, -0.713736f, 0, 0, -0.377469f, -0.926022f, 0, 0, -0.999786f, -0.020692f, 0, 0, -0.41546f, 0.909611f]),
                    Key(0.083571f, 0.008f, 0,
                        [0, 0, 0, -0.335498f, 0.262872f, -0.289003f, 0.096657f, -0.577591f, -0.374003f, 0.210538f, 0.301557f, -0.459003f, -0.497821f, -0.179118f, 0.075997f, 0.629602f, -0.188423f, 0.375997f],
                        [0, 0, 0, 1, 0, 0, 0.932916f, 0.360095f, 0, 0, 0.730579f, -0.682828f, 0, 0, -0.296309f, -0.955092f, 0, 0, -0.988775f, -0.149413f, 0, 0, -0.565281f, 0.824898f]),
                    Key(0.111429f, 0.008f, 0,
                        [0, 0, 0, -0.341833f, 0.205358f, -0.277673f, 0.153142f, -0.528105f, -0.362673f, 0.169922f, 0.302458f, -0.447673f, -0.456034f, -0.21914f, 0.087327f, 0.624698f, -0.113487f, 0.387327f],
                        [0, 0, 0, 1, 0, 0, 0.930961f, 0.365118f, 0, 0, 0.771508f, -0.636219f, 0, 0, -0.181134f, -0.983459f, 0, 0, -0.947552f, -0.319603f, 0, 0, -0.739791f, 0.672837f]),
                    Key(0.139286f, 0.008f, 0,
                        [0, 0, 0, -0.338581f, 0.139225f, -0.26404f, 0.208009f, -0.461963f, -0.34904f, 0.123865f, 0.296125f, -0.43404f, -0.401572f, -0.256798f, 0.10096f, 0.605593f, -0.029701f, 0.40096f],
                        [0, 0, 0, 1, 0, 0, 0.92564f, 0.378405f, 0, 0, 0.821299f, -0.570498f, 0, 0, -0.031495f, -0.999504f, 0, 0, -0.855588f, -0.517658f, 0, 0, -0.89998f, 0.435932f]),
                    Key(0.167143f, 0.008f, 0,
                        [0, 0, 0, -0.321896f, 0.070316f, -0.248522f, 0.252454f, -0.381389f, -0.333522f, 0.076692f, 0.280225f, -0.418522f, -0.336734f, -0.285484f, 0.116478f, 0.568692f, 0.054594f, 0.416478f],
                        [0, 0, 0, 1, 0, 0, 0.915208f, 0.402982f, 0, 0, 0.876227f, -0.481898f, 0, 0, 0.149818f, -0.988714f, 0, 0, -0.694129f, -0.719851f, 0, 0, -0.993508f, 0.113758f]),
                    Key(0.195f, 0.008f, 0,
                        [0, 0, 0, -0.290341f, 0.005335f, -0.231534f, 0.279224f, -0.291537f, -0.316534f, 0.033178f, 0.254165f, -0.401534f, -0.265966f, -0.299979f, 0.133466f, 0.513674f, 0.13051f, 0.433466f],
                        [0, 0, 0, 1, 0, 0, 0.897512f, 0.44099f, 0, 0, 0.930157f, -0.367161f, 0, 0, 0.354317f, -0.935125f, 0, 0, -0.453308f, -0.891354f, 0, 0, -0.964391f, -0.264481f]),
                    Key(0.222857f, 0.008f, 0,
                        [0, 0, 0, -0.245366f, -0.049211f, -0.213495f, 0.284003f, -0.199907f, -0.298495f, -0.002213f, 0.21936f, -0.383495f, -0.195314f, -0.297476f, 0.151505f, 0.443864f, 0.190055f, 0.451505f],
                        [0, 0, 0, 1, 0, 0, 0.869918f, 0.493196f, 0, 0, 0.974412f, -0.224767f, 0, 0, 0.565985f, -0.824415f, 0, 0, -0.140372f, -0.990099f, 0, 0, -0.772838f, -0.634603f]),
                    Key(0.250714f, 0.025483f, 0,
                        [0, 0, 0, -0.1911f, -0.088252f, -0.194822f, 0.266298f, -0.114969f, -0.279822f, -0.026189f, 0.179008f, -0.364822f, -0.131313f, -0.278165f, 0.170178f, 0.365685f, 0.227684f, 0.470178f],
                        [0, 0, 0, 1, 0, 0, 0.829455f, 0.558573f, 0, 0, 0.998408f, -0.056406f, 0, 0, 0.761263f, -0.648443f, 0, 0, 0.214479f, -0.976729f, 0, 0, -0.419544f, -0.907735f]),
                    Key(0.278571f, 0.055393f, 0,
                        [0, 0, 0, -0.133444f, -0.109189f, -0.175932f, 0.229477f, -0.044384f, -0.260932f, -0.037295f, 0.137396f, -0.345932f, -0.079617f, -0.245149f, 0.189068f, 0.287266f, 0.241409f, 0.489068f],
                        [0, 0, 0, 1, 0, 0, 0.773288f, 0.634055f, 0, 0, 0.991283f, 0.131749f, 0, 0, 0.912059f, -0.41006f, 0, 0, 0.559369f, -0.828919f, 0, 0, 0.038962f, -0.999241f]),
                    Key(0.306429f, 0.095023f, 0,
                        [0, 0, 0, -0.078717f, -0.112355f, -0.157242f, 0.179877f, 0.006625f, -0.242242f, -0.03615f, 0.098923f, -0.327242f, -0.043805f, -0.203643f, 0.207758f, 0.216607f, 0.233084f, 0.507758f],
                        [0, 0, 0, 1, 0, 0, 0.699522f, 0.714612f, 0, 0, 0.944454f, 0.328643f, 0, 0, 0.99203f, -0.126f, 0, 0, 0.832308f, -0.554313f, 0, 0, 0.498664f, -0.866796f]),
                    Key(0.334286f, 0.143074f, 0,
                        [0, 0, 0, -0.032252f, -0.100742f, -0.13917f, 0.125229f, 0.036247f, -0.22417f, -0.025175f, 0.067136f, -0.30917f, -0.02475f, -0.159703f, 0.22583f, 0.159848f, 0.207739f, 0.52583f],
                        [0, 0, 0, 1, 0, 0, 0.608188f, 0.793793f, 0, 0, 0.854516f, 0.519425f, 0, 0, 0.984668f, 0.174438f, 0, 0, 0.980949f, -0.194265f, 0, 0, 0.843865f, -0.536556f]),
                    Key(0.362143f, 0.198251f, 0,
                        [0, 0, 0, 0.002657f, -0.079107f, -0.122132f, 0.072854f, 0.046147f, -0.207132f, -0.0079f, 0.044048f, -0.292132f, -0.020679f, -0.118837f, 0.242868f, 0.120125f, 0.172198f, 0.542868f],
                        [0, 0, 0, 1, 0, 0, 0.502069f, 0.864828f, 0, 0, 0.725421f, 0.688305f, 0, 0, 0.889981f, 0.455998f, 0, 0, 0.982411f, 0.186734f, 0, 0, 0.995219f, -0.097665f]),
                    Key(0.39f, 0.259259f, 0,
                        [0, 0, 0, 0.025165f, -0.052766f, -0.106547f, 0.02822f, 0.040671f, -0.191547f, 0.011905f, 0.029922f, -0.276547f, -0.027889f, -0.084947f, 0.258453f, 0.097312f, 0.133445f, 0.558453f],
                        [0, 0, 0, 1, 0, 0, 0.38702f, 0.922071f, 0, 0, 0.568868f, 0.822429f, 0, 0, 0.726256f, 0.687424f, 0, 0, 0.852417f, 0.522863f, 0, 0, 0.941927f, 0.335819f]),
                    Key(0.417857f, 0.324803f, 0,
                        [0, 0, 0, 0.03665f, -0.026477f, -0.092831f, -0.005819f, 0.025581f, -0.177831f, 0.030998f, 0.023502f, -0.262831f, -0.041764f, -0.059837f, 0.272169f, 0.088577f, 0.09725f, 0.572169f],
                        [0, 0, 0, 1, 0, 0, 0.27153f, 0.96243f, 0, 0, 0.402397f, 0.915465f, 0, 0, 0.525485f, 0.850803f, 0, 0, 0.638415f, 0.769693f, 0, 0, 0.739002f, 0.673703f]),
                    Key(0.445714f, 0.393585f, 0,
                        [0, 0, 0, 0.040005f, -0.003726f, -0.081401f, -0.028976f, 0.00675f, -0.166401f, 0.047117f, 0.022552f, -0.251401f, -0.057777f, -0.043332f, 0.283599f, 0.089431f, 0.067416f, 0.583599f],
                        [0, 0, 0, 1, 0, 0, 0.165597f, 0.986194f, 0, 0, 0.245821f, 0.969315f, 0, 0, 0.324394f, 0.945922f, 0, 0, 0.400786f, 0.916172f, 0, 0, 0.474485f, 0.880264f]),
                    Key(0.473571f, 0.464312f, 0,
                        [0, 0, 0, 0.03876f, 0.013448f, -0.072675f, -0.04284f, -0.010777f, -0.157675f, 0.059052f, 0.024477f, -0.242675f, -0.072164f, -0.033871f, 0.292325f, 0.094905f, 0.045749f, 0.592325f],
                        [0, 0, 0, 1, 0, 0, 0.079309f, 0.99685f, 0, 0, 0.117495f, 0.993074f, 0, 0, 0.155508f, 0.987835f, 0, 0, 0.193291f, 0.981141f, 0, 0, 0.230791f, 0.973003f]),
                    Key(0.501429f, 0.535688f, 0,
                        [0, 0, 0, 0.036255f, 0.024146f, -0.06707f, -0.049822f, -0.023211f, -0.15207f, 0.066381f, 0.026886f, -0.23707f, -0.082178f, -0.029349f, 0.29793f, 0.100525f, 0.032642f, 0.59793f],
                        [0, 0, 0, 1, 0, 0, 0.021676f, 0.999765f, 0, 0, 0.032022f, 0.999487f, 0, 0, 0.042364f, 0.999102f, 0, 0, 0.052701f, 0.99861f, 0, 0, 0.063033f, 0.998011f]),
                    Key(0.529286f, 0.606415f, 0,
                        [0, 0, 0, 0.035002f, 0.027994f, -0.065003f, -0.051997f, -0.027993f, -0.150003f, 0.068996f, 0.027998f, -0.235003f, -0.085994f, -0.028002f, 0.299997f, 0.102996f, 0.028007f, 0.599997f],
                        [0, 0, 0, 1, 0, 0, 3.3e-05f, 1, 0, 0, 4.9e-05f, 1, 0, 0, 6.5e-05f, 1, 0, 0, 8.1e-05f, 1, 0, 0, 9.7e-05f, 1]),
                    Key(0.557143f, 0.675197f, 0,
                        [0, 0, 0, 0.035f, 0.028f, -0.065f, -0.052f, -0.028f, -0.15f, 0.069f, 0.028f, -0.235f, -0.086f, -0.028f, 0.3f, 0.103f, 0.028f, 0.6f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.585f, 0.740741f, 0,
                        [0, 0, 0, 0.035f, 0.028f, -0.065f, -0.052f, -0.028f, -0.15f, 0.069f, 0.028f, -0.235f, -0.086f, -0.028f, 0.3f, 0.103f, 0.028f, 0.6f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.612857f, 0.801749f, 0,
                        [0, 0, 0, 0.035f, 0.028f, -0.065f, -0.052f, -0.028f, -0.15f, 0.069f, 0.028f, -0.235f, -0.086f, -0.028f, 0.3f, 0.103f, 0.028f, 0.6f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.640714f, 0.856926f, 0,
                        [0, 0, 0, 0.035f, 0.028f, -0.065f, -0.052f, -0.028f, -0.15f, 0.069f, 0.028f, -0.235f, -0.086f, -0.028f, 0.3f, 0.103f, 0.028f, 0.6f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.668571f, 0.904977f, 0,
                        [0, 0, 0, 0.035f, 0.028f, -0.065f, -0.052f, -0.028f, -0.15f, 0.069f, 0.028f, -0.235f, -0.086f, -0.028f, 0.3f, 0.103f, 0.028f, 0.6f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.696429f, 0.944607f, 0,
                        [0, 0, 0, 0.035f, 0.028f, -0.065f, -0.052f, -0.028f, -0.15f, 0.069f, 0.028f, -0.235f, -0.086f, -0.028f, 0.3f, 0.103f, 0.028f, 0.6f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.724286f, 0.974517f, 0,
                        [0, 0, 0, 0.035f, 0.028f, -0.065f, -0.052f, -0.028f, -0.15f, 0.069f, 0.028f, -0.235f, -0.086f, -0.028f, 0.3f, 0.103f, 0.028f, 0.6f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.752143f, 0.993413f, 0,
                        [0, 0, 0, 0.035f, 0.028f, -0.065f, -0.052f, -0.028f, -0.15f, 0.069f, 0.028f, -0.235f, -0.086f, -0.028f, 0.3f, 0.103f, 0.028f, 0.6f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.78f, 1, 0,
                        [0, 0, 0, 0.035f, 0.028f, -0.065f, -0.052f, -0.028f, -0.15f, 0.069f, 0.028f, -0.235f, -0.086f, -0.028f, 0.3f, 0.103f, 0.028f, 0.6f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1])
                ],
                Markers = [new() { Id = "ready", At = 0.78f }]
            }
        ],
    };

    internal static FormDescription GoldSharedSword() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "publishSword",
                Parameters = [new() { Id = "bladeLength", Values = [1.95f] }, new() { Id = "seconds", Values = [0.47f] }]
            },
            Changes = ["transform", "material", "motion", "build"]
        },
        ConformToGround = false,
        Id = "gold_shared_sword",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["blade.edge", "blade.spine"],
                Id = "blade",
                Surface = "gold",
                Pivot = [0, 0, 0],
                Skin = true,
                HasBuildData = true,
                UseMatterSurface = true
            },
            new() { Roles = ["weapon.guard"], Id = "guard", Surface = "gold", Pivot = [0, 0, 0], Control = "root" },
            new() { Roles = ["weapon.grip"], Id = "grip", Surface = "leather", Pivot = [0, 0, -0.3f], Control = "root" }
        ],
        Anchors = [
            new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" },
            new() { BuildAt = 0.96f, Id = "tip", Part = 0, Position = [0, 0, 1.95f], Direction = [0, 0, 1], Control = "root" }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            new() {
                BuildRange = [0.014769231f, 0.28615385f],
                BuildAlong = true,
                Id = "edge_0",
                Part = 0,
                A = [0, 0, 0.03f],
                B = [0, 0, 0.5f],
                Radius = 0.076f,
                HeldMatter = "",
                AControl = "root",
                BControl = "root"
            },
            new() {
                BuildRange = [0.24615385f, 0.5372308f],
                BuildAlong = true,
                Id = "edge_1",
                Part = 0,
                A = [0, 0, 0.5f],
                B = [0, 0, 1.01f],
                Radius = 0.071f,
                HeldMatter = "",
                AControl = "root",
                BControl = "root"
            },
            new() {
                BuildRange = [0.49723077f, 0.7833846f],
                BuildAlong = true,
                Id = "edge_2",
                Part = 0,
                A = [0, 0, 1.01f],
                B = [0, 0, 1.51f],
                Radius = 0.06f,
                HeldMatter = "",
                AControl = "root",
                BControl = "root"
            },
            new() {
                BuildRange = [0.7433846f, 1],
                BuildAlong = true,
                Id = "edge_3",
                Part = 0,
                A = [0, 0, 1.51f],
                B = [0, 0, 1.95f],
                Radius = 0.033f,
                HeldMatter = "",
                AControl = "root",
                BControl = "root"
            }
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.36f, -0.103f, -0.56f],
                Maximum = [0.36f, 0.103f, 1.95f]
            }
        ],
        Motions = [
            new() {
                Id = "form",
                Duration = 0.47f,
                Loop = false,
                Keys = [
                    Key(0, 0, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.016786f, 0, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.033571f, 0.00044f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.050357f, 0.007293f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.067143f, 0.02194f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.083929f, 0.04372f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.100714f, 0.071976f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.1175f, 0.106051f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.134286f, 0.145286f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.151071f, 0.18902f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.167857f, 0.236601f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.184643f, 0.287367f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.201429f, 0.34066f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.218214f, 0.395819f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.235f, 0.452193f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.251786f, 0.509119f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.268571f, 0.565937f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.285357f, 0.621994f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.302143f, 0.67663f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.318929f, 0.729187f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.335714f, 0.779002f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.3525f, 0.825424f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.369286f, 0.867792f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.386071f, 0.905445f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.402857f, 0.93773f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.419643f, 0.963986f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.436429f, 0.983555f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.453214f, 0.995779f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.47f, 1, 0, [0, 0, 0], [0, 0, 0, 1])
                ],
                Markers = [new() { Id = "ready", At = 0.47f }]
            }
        ],
    };

    internal static FormDescription IceSharedShard() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() { Source = nameof(ActionStructures), Entry = "publishShard", Parameters = [new() { Id = "ice", Values = [1] }] },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "ice_shared_shard",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "core",
                Surface = "shared_clear_ice",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["decoration"],
                Id = "fractures",
                Surface = "shared_ice_fracture",
                Pivot = [0, 0, 0],
                Control = "root"
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("core_0", 0, [0, 0, -0.61f], [0.011f, 0, 0.32f], 0.227f, "root", "root"),
            Strike("core_1", 0, [0.011f, 0, 0.29f], [0.085f, 0, 0.94f], 0.121f, "root", "root")
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.584116f, -0.515316f, -1.0367f],
                Maximum = [0.550419f, 0.42967f, 1.3533f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription IceSharedSword() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "publishSword",
                Parameters = [new() { Id = "bladeLength", Values = [1.95f] }, new() { Id = "seconds", Values = [0.57f] }]
            },
            Changes = ["transform", "material", "motion", "build"]
        },
        ConformToGround = false,
        Id = "ice_shared_sword",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["blade.edge", "blade.spine"],
                Id = "blade",
                Surface = "shared_clear_ice",
                Pivot = [0, 0, 0],
                Skin = true,
                HasBuildData = true,
                UseMatterSurface = true
            },
            new() {
                Roles = ["weapon.guard"],
                Id = "guard",
                Surface = "shared_clear_ice",
                Pivot = [0, 0, 0],
                Control = "root"
            },
            new() { Roles = ["weapon.grip"], Id = "grip", Surface = "ice", Pivot = [0, 0, -0.3f], Control = "root" }
        ],
        Anchors = [
            new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" },
            new() { BuildAt = 0.96f, Id = "tip", Part = 0, Position = [0, 0, 1.95f], Direction = [0, 0, 1], Control = "root" }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            new() {
                BuildRange = [0.014769231f, 0.28615385f],
                BuildAlong = true,
                Id = "edge_0",
                Part = 0,
                A = [0, 0, 0.03f],
                B = [0, 0, 0.5f],
                Radius = 0.076f,
                HeldMatter = "",
                AControl = "root",
                BControl = "root"
            },
            new() {
                BuildRange = [0.24615385f, 0.5372308f],
                BuildAlong = true,
                Id = "edge_1",
                Part = 0,
                A = [0, 0, 0.5f],
                B = [0, 0, 1.01f],
                Radius = 0.071f,
                HeldMatter = "",
                AControl = "root",
                BControl = "root"
            },
            new() {
                BuildRange = [0.49723077f, 0.7833846f],
                BuildAlong = true,
                Id = "edge_2",
                Part = 0,
                A = [0, 0, 1.01f],
                B = [0, 0, 1.51f],
                Radius = 0.06f,
                HeldMatter = "",
                AControl = "root",
                BControl = "root"
            },
            new() {
                BuildRange = [0.7433846f, 1],
                BuildAlong = true,
                Id = "edge_3",
                Part = 0,
                A = [0, 0, 1.51f],
                B = [0, 0, 1.95f],
                Radius = 0.033f,
                HeldMatter = "",
                AControl = "root",
                BControl = "root"
            }
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.36f, -0.12144f, -0.56f],
                Maximum = [0.36f, 0.12144f, 1.95f]
            }
        ],
        Motions = [
            new() {
                Id = "form",
                Duration = 0.57f,
                Loop = false,
                Keys = [
                    Key(0, 0, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020357f, 0, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.040714f, 0.00044f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.061071f, 0.007293f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.081429f, 0.02194f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.101786f, 0.04372f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.122143f, 0.071976f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.1425f, 0.106051f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.162857f, 0.145285f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.183214f, 0.189021f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.203571f, 0.2366f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.223929f, 0.287367f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.244286f, 0.340659f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.264643f, 0.39582f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.285f, 0.452193f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.305357f, 0.509118f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.325714f, 0.565937f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.346071f, 0.621994f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.366429f, 0.676631f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.386786f, 0.729186f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.407143f, 0.779003f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.4275f, 0.825424f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.447857f, 0.867791f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.468214f, 0.905446f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.488571f, 0.93773f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.508929f, 0.963987f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.529286f, 0.983555f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.549643f, 0.995779f, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.57f, 1, 0, [0, 0, 0], [0, 0, 0, 1])
                ],
                Markers = [new() { Id = "ready", At = 0.57f }]
            }
        ],
    };

    internal static FormDescription RockSharedShard() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() { Source = nameof(ActionStructures), Entry = "publishShard", Parameters = [new() { Id = "ice", Values = [0] }] },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "rock_shared_shard",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "core",
                Surface = "stone_strata",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, -0.64f], [0, 0, 0.6f], 0.32f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.65f, -0.66f, -1.03f],
                Maximum = [0.74f, 0.57f, 1.03f]
            }
        ],
        Motions = [],
    };
}
