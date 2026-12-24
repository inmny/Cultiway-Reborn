namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    /// <summary>杆上同径握位的安装方向、握持口径和手掌适配范围使用同一份尺寸。</summary>
    private static FormDescription GripBand(FormDescription form, float diameter, params (string Id, float Z, int SocketIndex)[] stations)
    {
        var sockets = new FormAnchorDescription[stations.Length + form.Anchors.Length];
        form.Grips = new FormGripDescription[stations.Length];
        for (int i = 0; i < stations.Length; i++)
        {
            var station = stations[i];
            sockets[station.SocketIndex] = Socket(station.Id, 0, [0, 0, station.Z], [0, 0, 1]);
            form.Grips[i] = Hold(station.Id, diameter, [0, 1, 0], [.2f, .6f]);
        }
        form.Anchors.CopyTo(sockets, stations.Length);
        form.Anchors = sockets;
        return form;
    }

    /// <summary>左右两面沿切向等距排列胶囊，编号保持从负端到正端的顺序。</summary>
    private static FormContactDescription[] Faces(int part, float inset, int rows, float spacing,
        float bottom, float top, float radius)
    {
        var result = new FormContactDescription[rows * 2];
        for (int i = 0; i < result.Length; i++)
        {
            int row = i % rows;
            float y = (float)System.Math.Round((row - (rows - 1) * .5) * spacing, 6);
            float x = i < rows ? -inset : inset;
            string side = i < rows ? "left" : "right";
            result[i] = Strike($"face/{side}/{row}", part, [x, y, bottom], [x, y, top], radius);
        }
        return result;
    }

    internal static FormDescription IronShortSword() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "shortSword",
                Parameters = [
                    new() {
                        Id = "stations",
                        Values = [0, -0.094f, 0.111f, 0.033f, 0.22f, -0.115f, 0.136f, 0.044f, 0.68f, -0.079f, 0.15f, 0.045f, 1.05f, -0.056f, 0.158f, 0.037f, 1.44f, 0.019f, 0.105f, 0.021f, 1.68f, 0.055f, 0.057f, 0.0015f]
                    },
                    new() { Id = "handle", Values = [0.128f, 0.46f, 0.32f] }
                ]
            },
            Connections = [
                new() { Id = "grip/guard", Parent = "grip", Child = "guard", Position = [0, 0, -0.04f], Detachable = true },
                new() { Id = "guard/blade", Parent = "guard", Child = "blade", Position = [0, 0, 0], Detachable = true }
            ],
            Changes = ["transform", "material", "separate"]
        },
        ConformToGround = false,
        Id = "iron_short_sword",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["blade.edge", "blade.spine"],
                Id = "blade",
                Surface = "metal",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() { Roles = ["weapon.guard"], Id = "guard", Surface = "metal", Pivot = [0, 0, 0], UseMatterSurface = true },
            new() { Roles = ["weapon.grip"], Id = "grip", Surface = "leather", Pivot = [0, 0, 0] }
        ],
        Anchors = [
            Socket("tip", 0, [0.056f, 0, 1.68f], [0, 0, 1]),
            Socket("grip", 2, [0, 0, -0.255f], [0, 0, 1]),
            Socket("choke", 2, [0, 0, -0.13f], [0, 0, 1])
        ],
        Grips = [Hold("grip", 0.126f, [0, 1, 0], [0.25f, 0.55f]), Hold("choke", 0.12f, [0, 1, 0], [0.25f, 0.55f])],
        Held = new() { Groups = ["sword"], EquipmentIds = ["sword_iron"], Scale = 0.42f },
        Contacts = [
            Strike("tip", 0, [0.056f, 0, 1.65f], [0.056f, 0, 1.672f], 0.009f),
            Strike("edge/cut/0", 0, [0.15f, 0, 0.68f], [0.158f, 0, 1.05f], 0.016f),
            Strike("edge/cut/1", 0, [0.158f, 0, 1.05f], [0.105f, 0, 1.44f], 0.016f),
            Strike("edge/sweep/0", 0, [-0.115f, 0, 0.22f], [-0.079f, 0, 0.68f], 0.016f),
            Strike("edge/sweep/1", 0, [0.136f, 0, 0.22f], [0.15f, 0, 0.68f], 0.016f)
        ],
        Controls = [],
        Motions = [],
    };

    internal static FormDescription RitualMirror() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeMirror",
                Parameters = [
                    new() { Id = "radius", Values = [0.56f] },
                    new() { Id = "height", Values = [0.95f] },
                    new() {
                        Id = "backProfile",
                        Values = [0, 0.08f, 0.2f, 0.075f, 0.45f, 0.05f, 0.58f, 0.015f, 0.61f, 0, 0.61f, 0.04f, 0.46f, 0.13f, 0.22f, 0.17f, 0, 0.18f]
                    },
                    new() { Id = "segments", Values = [64] },
                    new() { Id = "grip", Values = [0.066f, 0.083f, 0.69f] }
                ]
            },
            Connections = [
                new() {
                    Id = "frame/reflector",
                    Parent = "frame",
                    Child = "reflector",
                    Position = [0, -0.04f, 0.95f],
                    Detachable = true
                },
                new() { Id = "frame/back", Parent = "frame", Child = "back", Position = [0, 0.015f, 0.95f], Detachable = true },
                new() { Id = "frame/grip", Parent = "frame", Child = "grip", Position = [0, 0.02f, 0.4f], Detachable = true },
                new() {
                    Id = "frame/inlays",
                    Parent = "frame",
                    Child = "inlays",
                    Position = [0, -0.049f, 0.95f],
                    Detachable = true
                }
            ],
            Changes = ["transform", "material", "separate"]
        },
        ConformToGround = false,
        Id = "ritual_mirror",
        Forward = [0, -1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() { Roles = ["mirror.face"], Id = "reflector", Surface = "mirror", Pivot = [0, 0, 0] },
            new() { Roles = ["mirror.frame"], Id = "frame", Surface = "bronze", Pivot = [0, 0, 0], UseMatterSurface = true },
            new() { Roles = ["mirror.back"], Id = "back", Surface = "bronze", Pivot = [0, 0, 0], UseMatterSurface = true },
            new() { Roles = ["weapon.grip"], Id = "grip", Surface = "bronze", Pivot = [0, 0, 0], UseMatterSurface = true },
            new() { Roles = ["decoration.inlay"], Id = "inlays", Surface = "metal", Pivot = [0, 0, 0] }
        ],
        Anchors = [
            Socket("face", 0, [0, -0.055f, 0.95f], [0, -1, 0]),
            Socket("grip", 3, [0, 0.02f, 0.1f], [0, 0, 1]),
            Socket("back", 2, [0, 0.18f, 0.95f], [0, 1, 0])
        ],
        Grips = [Hold("grip", 0.166f, [0, -1, 0], [0.18f, 0.7f])],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("face_0", 0, [-0.5f, -0.055f, 0.84950125f], [-0.5f, -0.055f, 1.0504987f], 0.049f),
            Strike("face_1", 0, [-0.4f, -0.055f, 0.6336142f], [-0.4f, -0.055f, 1.2663858f], 0.049f),
            Strike("face_2", 0, [-0.3f, -0.055f, 0.5375682f], [-0.3f, -0.055f, 1.3624318f], 0.049f),
            Strike("face_3", 0, [-0.2f, -0.055f, 0.48085183f], [-0.2f, -0.055f, 1.4191482f], 0.049f),
            Strike("face_4", 0, [-0.1f, -0.055f, 0.4499f], [-0.1f, -0.055f, 1.4501f], 0.049f),
            Strike("face_5", 0, [0, -0.055f, 0.44f], [0, -0.055f, 1.46f], 0.049f),
            Strike("face_6", 0, [0.1f, -0.055f, 0.4499f], [0.1f, -0.055f, 1.4501f], 0.049f),
            Strike("face_7", 0, [0.2f, -0.055f, 0.48085183f], [0.2f, -0.055f, 1.4191482f], 0.049f),
            Strike("face_8", 0, [0.3f, -0.055f, 0.5375682f], [0.3f, -0.055f, 1.3624318f], 0.049f),
            Strike("face_9", 0, [0.4f, -0.055f, 0.6336142f], [0.4f, -0.055f, 1.2663858f], 0.049f),
            Strike("face_10", 0, [0.5f, -0.055f, 0.84950125f], [0.5f, -0.055f, 1.0504987f], 0.049f)
        ],
        Controls = [],
        Motions = [],
    };

    internal static FormDescription RitualVessel() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeVessel",
                Parameters = [
                    new() {
                        Id = "profile",
                        Values = [0, 0.12f, 0.35f, 0.12f, 0.6f, 0.28f, 0.72f, 0.68f, 0.63f, 1.08f, 0.48f, 1.25f, 0.47f, 1.34f, 0.4f, 1.34f, 0.4f, 1.26f, 0.52f, 1.05f, 0.61f, 0.7f, 0.5f, 0.37f, 0.29f, 0.24f, 0, 0.24f]
                    },
                    new() { Id = "segments", Values = [64] },
                    new() { Id = "mouth", Values = [0.435f, 0.048f, 1.335f] },
                    new() { Id = "feet", Values = [3] }
                ]
            },
            Connections = [
                new() {
                    Id = "body/mouth_ring",
                    Parent = "body",
                    Child = "mouth_ring",
                    Position = [0, 0, 1.335f],
                    Detachable = true
                },
                new() {
                    Id = "body/handle_left",
                    Parent = "body",
                    Child = "handle_left",
                    Position = [-0.63f, 0, 1.07f],
                    Detachable = true
                },
                new() {
                    Id = "body/handle_right",
                    Parent = "body",
                    Child = "handle_right",
                    Position = [0.63f, 0, 1.07f],
                    Detachable = true
                },
                new() {
                    Id = "body/foot_0",
                    Parent = "body",
                    Child = "foot_0",
                    Position = [2.6329907e-17f, 0.43f, 0.35f],
                    Detachable = true
                },
                new() {
                    Id = "body/foot_1",
                    Parent = "body",
                    Child = "foot_1",
                    Position = [-0.37239093f, -0.215f, 0.35f],
                    Detachable = true
                },
                new() {
                    Id = "body/foot_2",
                    Parent = "body",
                    Child = "foot_2",
                    Position = [0.37239093f, -0.215f, 0.35f],
                    Detachable = true
                }
            ],
            Changes = ["transform", "material", "separate"]
        },
        ConformToGround = false,
        Id = "ritual_vessel",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() { Roles = ["vessel.wall"], Id = "body", Surface = "bronze", Pivot = [0, 0, 0], UseMatterSurface = true },
            new() {
                Roles = ["vessel.mouth"],
                Id = "mouth_ring",
                Surface = "bronze",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["vessel.handle"],
                Id = "handle_left",
                Surface = "bronze",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["vessel.handle"],
                Id = "handle_right",
                Surface = "bronze",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["vessel.support"],
                Id = "foot_0",
                Surface = "bronze",
                Pivot = [2.6329907e-17f, 0.43f, 0.35f],
                UseMatterSurface = true
            },
            new() {
                Roles = ["vessel.support"],
                Id = "foot_1",
                Surface = "bronze",
                Pivot = [-0.37239093f, -0.215f, 0.35f],
                UseMatterSurface = true
            },
            new() {
                Roles = ["vessel.support"],
                Id = "foot_2",
                Surface = "bronze",
                Pivot = [0.37239093f, -0.215f, 0.35f],
                UseMatterSurface = true
            }
        ],
        Anchors = [
            Socket("mouth", 1, [0, 0, 1.34f], [0, 0, 1]),
            Socket("grip.left", 2, [-0.67f, 0, 1.25f], [0, 1, 0]),
            Socket("grip.right", 3, [0.67f, 0, 1.25f], [0, 1, 0]),
            Socket("base", 0, [0, 0, 0.12f], [0, 0, -1])
        ],
        Grips = [
            new() { Id = "left", Anchor = "grip.left", Up = [0, 0, 1], Diameter = 0.072f, Scale = [0.2f, 0.8f] },
            new() { Id = "right", Anchor = "grip.right", Up = [0, 0, 1], Diameter = 0.072f, Scale = [0.2f, 0.8f] }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("wall_0_0", 0, [0.43f, 0, 0.33f], [0.3972682f, 0.16455388f, 0.33f], 0.1f),
            Strike("wall_0_1", 0, [0.3972682f, 0.16455388f, 0.33f], [0.30405593f, 0.30405593f, 0.33f], 0.1f),
            Strike("wall_0_2", 0, [0.30405593f, 0.30405593f, 0.33f], [0.16455388f, 0.3972682f, 0.33f], 0.1f),
            Strike("wall_0_3", 0, [0.16455388f, 0.3972682f, 0.33f], [2.6329907e-17f, 0.43f, 0.33f], 0.1f),
            Strike("wall_0_4", 0, [2.6329907e-17f, 0.43f, 0.33f], [-0.16455388f, 0.3972682f, 0.33f], 0.1f),
            Strike("wall_0_5", 0, [-0.16455388f, 0.3972682f, 0.33f], [-0.30405593f, 0.30405593f, 0.33f], 0.1f),
            Strike("wall_0_6", 0, [-0.30405593f, 0.30405593f, 0.33f], [-0.3972682f, 0.16455388f, 0.33f], 0.1f),
            Strike("wall_0_7", 0, [-0.3972682f, 0.16455388f, 0.33f], [-0.43f, 5.2659813e-17f, 0.33f], 0.1f),
            Strike("wall_0_8", 0, [-0.43f, 5.2659813e-17f, 0.33f], [-0.3972682f, -0.16455388f, 0.33f], 0.1f),
            Strike("wall_0_9", 0, [-0.3972682f, -0.16455388f, 0.33f], [-0.30405593f, -0.30405593f, 0.33f], 0.1f),
            Strike("wall_0_10", 0, [-0.30405593f, -0.30405593f, 0.33f], [-0.16455388f, -0.3972682f, 0.33f], 0.1f),
            Strike("wall_0_11", 0, [-0.16455388f, -0.3972682f, 0.33f], [-7.898972e-17f, -0.43f, 0.33f], 0.1f),
            Strike("wall_0_12", 0, [-7.898972e-17f, -0.43f, 0.33f], [0.16455388f, -0.3972682f, 0.33f], 0.1f),
            Strike("wall_0_13", 0, [0.16455388f, -0.3972682f, 0.33f], [0.30405593f, -0.30405593f, 0.33f], 0.1f),
            Strike("wall_0_14", 0, [0.30405593f, -0.30405593f, 0.33f], [0.3972682f, -0.16455388f, 0.33f], 0.1f),
            Strike("wall_0_15", 0, [0.3972682f, -0.16455388f, 0.33f], [0.43f, -1.05319627e-16f, 0.33f], 0.1f),
            Strike("wall_1_0", 0, [0.6f, 0, 0.67f], [0.5543277f, 0.22961006f, 0.67f], 0.11f),
            Strike("wall_1_1", 0, [0.5543277f, 0.22961006f, 0.67f], [0.42426407f, 0.42426407f, 0.67f], 0.11f),
            Strike("wall_1_2", 0, [0.42426407f, 0.42426407f, 0.67f], [0.22961006f, 0.5543277f, 0.67f], 0.11f),
            Strike("wall_1_3", 0, [0.22961006f, 0.5543277f, 0.67f], [3.6739406e-17f, 0.6f, 0.67f], 0.11f),
            Strike("wall_1_4", 0, [3.6739406e-17f, 0.6f, 0.67f], [-0.22961006f, 0.5543277f, 0.67f], 0.11f),
            Strike("wall_1_5", 0, [-0.22961006f, 0.5543277f, 0.67f], [-0.42426407f, 0.42426407f, 0.67f], 0.11f),
            Strike("wall_1_6", 0, [-0.42426407f, 0.42426407f, 0.67f], [-0.5543277f, 0.22961006f, 0.67f], 0.11f),
            Strike("wall_1_7", 0, [-0.5543277f, 0.22961006f, 0.67f], [-0.6f, 7.347881e-17f, 0.67f], 0.11f),
            Strike("wall_1_8", 0, [-0.6f, 7.347881e-17f, 0.67f], [-0.5543277f, -0.22961006f, 0.67f], 0.11f),
            Strike("wall_1_9", 0, [-0.5543277f, -0.22961006f, 0.67f], [-0.42426407f, -0.42426407f, 0.67f], 0.11f),
            Strike("wall_1_10", 0, [-0.42426407f, -0.42426407f, 0.67f], [-0.22961006f, -0.5543277f, 0.67f], 0.11f),
            Strike("wall_1_11", 0, [-0.22961006f, -0.5543277f, 0.67f], [-1.1021821e-16f, -0.6f, 0.67f], 0.11f),
            Strike("wall_1_12", 0, [-1.1021821e-16f, -0.6f, 0.67f], [0.22961006f, -0.5543277f, 0.67f], 0.11f),
            Strike("wall_1_13", 0, [0.22961006f, -0.5543277f, 0.67f], [0.42426407f, -0.42426407f, 0.67f], 0.11f),
            Strike("wall_1_14", 0, [0.42426407f, -0.42426407f, 0.67f], [0.5543277f, -0.22961006f, 0.67f], 0.11f),
            Strike("wall_1_15", 0, [0.5543277f, -0.22961006f, 0.67f], [0.6f, -1.4695762e-16f, 0.67f], 0.11f),
            Strike("wall_2_0", 0, [0.54f, 0, 1.01f], [0.49889496f, 0.20664905f, 1.01f], 0.09f),
            Strike("wall_2_1", 0, [0.49889496f, 0.20664905f, 1.01f], [0.38183767f, 0.38183767f, 1.01f], 0.09f),
            Strike("wall_2_2", 0, [0.38183767f, 0.38183767f, 1.01f], [0.20664905f, 0.49889496f, 1.01f], 0.09f),
            Strike("wall_2_3", 0, [0.20664905f, 0.49889496f, 1.01f], [3.3065463e-17f, 0.54f, 1.01f], 0.09f),
            Strike("wall_2_4", 0, [3.3065463e-17f, 0.54f, 1.01f], [-0.20664905f, 0.49889496f, 1.01f], 0.09f),
            Strike("wall_2_5", 0, [-0.20664905f, 0.49889496f, 1.01f], [-0.38183767f, 0.38183767f, 1.01f], 0.09f),
            Strike("wall_2_6", 0, [-0.38183767f, 0.38183767f, 1.01f], [-0.49889496f, 0.20664905f, 1.01f], 0.09f),
            Strike("wall_2_7", 0, [-0.49889496f, 0.20664905f, 1.01f], [-0.54f, 6.6130926e-17f, 1.01f], 0.09f),
            Strike("wall_2_8", 0, [-0.54f, 6.6130926e-17f, 1.01f], [-0.49889496f, -0.20664905f, 1.01f], 0.09f),
            Strike("wall_2_9", 0, [-0.49889496f, -0.20664905f, 1.01f], [-0.38183767f, -0.38183767f, 1.01f], 0.09f),
            Strike("wall_2_10", 0, [-0.38183767f, -0.38183767f, 1.01f], [-0.20664905f, -0.49889496f, 1.01f], 0.09f),
            Strike("wall_2_11", 0, [-0.20664905f, -0.49889496f, 1.01f], [-9.919639e-17f, -0.54f, 1.01f], 0.09f),
            Strike("wall_2_12", 0, [-9.919639e-17f, -0.54f, 1.01f], [0.20664905f, -0.49889496f, 1.01f], 0.09f),
            Strike("wall_2_13", 0, [0.20664905f, -0.49889496f, 1.01f], [0.38183767f, -0.38183767f, 1.01f], 0.09f),
            Strike("wall_2_14", 0, [0.38183767f, -0.38183767f, 1.01f], [0.49889496f, -0.20664905f, 1.01f], 0.09f),
            Strike("wall_2_15", 0, [0.49889496f, -0.20664905f, 1.01f], [0.54f, -1.3226185e-16f, 1.01f], 0.09f),
            Strike("rim_0", 1, [0.435f, 0, 1.335f], [0.4018876f, 0.1664673f, 1.335f], 0.048f),
            Strike("rim_1", 1, [0.4018876f, 0.1664673f, 1.335f], [0.30759144f, 0.30759144f, 1.335f], 0.048f),
            Strike("rim_2", 1, [0.30759144f, 0.30759144f, 1.335f], [0.1664673f, 0.4018876f, 1.335f], 0.048f),
            Strike("rim_3", 1, [0.1664673f, 0.4018876f, 1.335f], [2.6636068e-17f, 0.435f, 1.335f], 0.048f),
            Strike("rim_4", 1, [2.6636068e-17f, 0.435f, 1.335f], [-0.1664673f, 0.4018876f, 1.335f], 0.048f),
            Strike("rim_5", 1, [-0.1664673f, 0.4018876f, 1.335f], [-0.30759144f, 0.30759144f, 1.335f], 0.048f),
            Strike("rim_6", 1, [-0.30759144f, 0.30759144f, 1.335f], [-0.4018876f, 0.1664673f, 1.335f], 0.048f),
            Strike("rim_7", 1, [-0.4018876f, 0.1664673f, 1.335f], [-0.435f, 5.3272135e-17f, 1.335f], 0.048f),
            Strike("rim_8", 1, [-0.435f, 5.3272135e-17f, 1.335f], [-0.4018876f, -0.1664673f, 1.335f], 0.048f),
            Strike("rim_9", 1, [-0.4018876f, -0.1664673f, 1.335f], [-0.30759144f, -0.30759144f, 1.335f], 0.048f),
            Strike("rim_10", 1, [-0.30759144f, -0.30759144f, 1.335f], [-0.1664673f, -0.4018876f, 1.335f], 0.048f),
            Strike("rim_11", 1, [-0.1664673f, -0.4018876f, 1.335f], [-7.99082e-17f, -0.435f, 1.335f], 0.048f),
            Strike("rim_12", 1, [-7.99082e-17f, -0.435f, 1.335f], [0.1664673f, -0.4018876f, 1.335f], 0.048f),
            Strike("rim_13", 1, [0.1664673f, -0.4018876f, 1.335f], [0.30759144f, -0.30759144f, 1.335f], 0.048f),
            Strike("rim_14", 1, [0.30759144f, -0.30759144f, 1.335f], [0.4018876f, -0.1664673f, 1.335f], 0.048f),
            Strike("rim_15", 1, [0.4018876f, -0.1664673f, 1.335f], [0.435f, -1.0654427e-16f, 1.335f], 0.048f)
        ],
        Controls = [],
        Motions = [],
    };

    internal static FormDescription Shield() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "shield",
                Parameters = [
                    new() { Id = "size", Values = [1.85f, 2.43f, 0.4f] },
                    new() { Id = "faceRows", Values = [15] },
                    new() { Id = "faceSections", Values = [4] }
                ]
            },
            Connections = [
                new() { Id = "plate/rim", Parent = "plate", Child = "rim", Position = [0, 0, 0.05f], Detachable = true },
                new() { Id = "plate/boss", Parent = "plate", Child = "boss", Position = [0, 0, 0.12f], Detachable = true },
                new() { Id = "plate/grip", Parent = "plate", Child = "grip", Position = [0, 0, -0.2f], Detachable = true }
            ],
            Changes = ["transform", "material", "separate"]
        },
        ConformToGround = false,
        Id = "shield",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["weapon.shield.face"],
                Id = "plate",
                Surface = "metal",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() { Roles = ["weapon.shield.rim"], Id = "rim", Surface = "metal", Pivot = [0, 0, 0], UseMatterSurface = true },
            new() {
                Roles = ["weapon.shield.boss"],
                Id = "boss",
                Surface = "metal",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() { Roles = ["weapon.grip"], Id = "grip", Surface = "leather", Pivot = [0, 0, 0] }
        ],
        Anchors = [
            Socket("grip", 3, [0, 0, -0.2f], [1, 0, 0]),
            Socket("face", 0, [0, 0, 0.14f], [0, 0, 1]),
            Socket("rim", 1, [0.88f, 0, 0.05f], [1, 0, 0])
        ],
        Grips = [Hold("grip", 0.11f, [0, 1, 0], [0.2f, 0.6f])],
        Held = new() { Groups = ["shield"], Scale = 0.42f },
        Contacts = ShieldFace(.88, 1.16, .14, 15, 4),
        Controls = [],
        Motions = [],
    };

    internal static FormDescription Spear() => GripBand(new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "spear",
                Parameters = [new() { Id = "length", Values = [5.96f] }, new() { Id = "shaftRadius", Values = [0.055f] }]
            },
            Connections = [
                new() { Id = "shaft/socket", Parent = "shaft", Child = "socket", Position = [0, 0, 2.75f], Detachable = true },
                new() { Id = "socket/point", Parent = "socket", Child = "point", Position = [0, 0, 3.1f], Detachable = true },
                new() { Id = "shaft/butt", Parent = "shaft", Child = "butt", Position = [0, 0, -1.6f], Detachable = true }
            ],
            Changes = ["transform", "material", "separate"]
        },
        ConformToGround = false,
        Id = "spear",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["weapon.shaft", "weapon.grip"],
                Id = "shaft",
                Surface = "wood",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() { Roles = ["weapon.socket"], Id = "socket", Surface = "metal", Pivot = [0, 0, 0], UseMatterSurface = true },
            new() {
                Roles = ["weapon.tip", "blade.edge"],
                Id = "point",
                Surface = "metal",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() { Roles = ["weapon.pommel"], Id = "butt", Surface = "metal", Pivot = [0, 0, 0], UseMatterSurface = true }
        ],
        Anchors = [
            Socket("tip", 2, [0, 0, 4.15f], [0, 0, 1]),
            Socket("butt", 3, [0, 0, -1.81f], [0, 0, -1]),
            Socket("shaft", 0, [0, 0, 1.2f], [1, 0, 0])
        ],
        Held = new() { Groups = ["spear"], Scale = 0.42f },
        Contacts = [
            Strike("tip", 2, [0, 0, 4.04f], [0, 0, 4.13f], 0.018f),
            new() { Id = "shaft", Part = 0, A = [0, 0, -1.54f], B = [0, 0, 2.69f], Radius = 0.055f, HeldMatter = "wood" }
        ],
        Controls = [],
        Motions = [],
    }, 0.11f, ("grip", 0, 0), ("mid", .4f, 1), ("forward", .8f, 2));

    internal static FormDescription StoneShortSword() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "shortSword",
                Parameters = [
                    new() {
                        Id = "stations",
                        Values = [0, -0.088f, 0.086f, 0.048f, 0.16f, -0.139f, 0.117f, 0.058f, 0.52f, -0.111f, 0.146f, 0.067f, 0.8f, -0.114f, 0.107f, 0.043f, 1.02f, -0.035f, 0.058f, 0.023f, 1.19f, 0.021f, 0.026f, 0.0018f]
                    },
                    new() { Id = "handle", Values = [0.147f, 0.39f, 0.176f] }
                ]
            },
            Connections = [
                new() { Id = "grip/guard", Parent = "grip", Child = "guard", Position = [0, 0, -0.04f], Detachable = true },
                new() { Id = "guard/blade", Parent = "guard", Child = "blade", Position = [0, 0, 0], Detachable = true }
            ],
            Changes = ["transform", "material", "separate"]
        },
        ConformToGround = false,
        Id = "stone_short_sword",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["blade.edge", "blade.spine"],
                Id = "blade",
                Surface = "stone",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() { Roles = ["weapon.guard"], Id = "guard", Surface = "leather", Pivot = [0, 0, 0] },
            new() { Roles = ["weapon.grip"], Id = "grip", Surface = "leather", Pivot = [0, 0, 0] }
        ],
        Anchors = [
            Socket("tip", 0, [0.0235f, 0, 1.19f], [0, 0, 1]),
            Socket("grip", 2, [0, 0, -0.205f], [0, 0, 1]),
            Socket("choke", 2, [0, 0, -0.103f], [0, 0, 1])
        ],
        Grips = [Hold("grip", 0.147f, [0, 1, 0], [0.25f, 0.55f]), Hold("choke", 0.142f, [0, 1, 0], [0.25f, 0.55f])],
        Held = new() { Groups = ["sword"], EquipmentIds = ["sword_stone"], Scale = 0.38f },
        Contacts = [
            Strike("tip", 0, [0.0235f, 0, 1.16f], [0.0235f, 0, 1.182f], 0.009f),
            Strike("edge/cut/0", 0, [0.146f, 0, 0.52f], [0.107f, 0, 0.8f], 0.016f),
            Strike("edge/cut/1", 0, [0.107f, 0, 0.8f], [0.058f, 0, 1.02f], 0.016f),
            Strike("edge/sweep/0", 0, [-0.139f, 0, 0.16f], [-0.111f, 0, 0.52f], 0.016f),
            Strike("edge/sweep/1", 0, [0.117f, 0, 0.16f], [0.146f, 0, 0.52f], 0.016f)
        ],
        Controls = [],
        Motions = [],
    };

    internal static FormDescription Sword() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "sword",
                Parameters = [
                    new() {
                        Id = "bladeSections",
                        Values = [0, 0.135f, 0.035f, 0.13f, 0.155f, 0.038f, 1.7f, 0.13f, 0.032f, 2.15f, 0.105f, 0.028f, 2.5f, 0.003f, 0.003f]
                    },
                    new() { Id = "grip", Values = [0.055f, 0.064f, 0.576f] },
                    new() { Id = "guardDepth", Values = [0.08f] }
                ]
            },
            Connections = [
                new() { Id = "grip/guard", Parent = "grip", Child = "guard", Position = [0, 0, -0.035f], Detachable = true },
                new() { Id = "guard/blade", Parent = "guard", Child = "blade", Position = [0, 0, 0], Detachable = true },
                new() { Id = "grip/pommel", Parent = "grip", Child = "pommel", Position = [0, 0, -0.64f], Detachable = true }
            ],
            Changes = ["transform", "material", "separate"]
        },
        ConformToGround = false,
        Id = "sword",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["blade.edge", "blade.spine"],
                Id = "blade",
                Surface = "metal",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() { Roles = ["weapon.guard"], Id = "guard", Surface = "metal", Pivot = [0, 0, 0], UseMatterSurface = true },
            new() { Roles = ["weapon.grip"], Id = "grip", Surface = "leather", Pivot = [0, 0, 0] },
            new() { Roles = ["weapon.pommel"], Id = "pommel", Surface = "metal", Pivot = [0, 0, 0], UseMatterSurface = true }
        ],
        Anchors = [
            Socket("grip", 2, [0, 0, -0.34f], [0, 0, 1]),
            Socket("choke", 2, [0, 0, -0.14f], [0, 0, 1]),
            Socket("edge", 0, [0.13f, 0, 1.3f], [1, 0, 0]),
            Socket("tip", 0, [0, 0, 2.5f], [0, 0, 1])
        ],
        Grips = [Hold("grip", 0.13f, [0, 1, 0], [0.2f, 0.6f]), Hold("choke", 0.12f, [0, 1, 0], [0.2f, 0.6f])],
        Held = new() { Groups = ["sword"], Scale = 0.42f },
        Contacts = [
            Strike("edge", 0, [0, 0, 0.05f], [0, 0, 2.35f], 0.035f),
            Strike("edge/left/0", 0, [-0.135f, 0, 0.012f], [-0.155f, 0, 0.118f], 0.012f),
            Strike("edge/left/1", 0, [-0.155f, 0, 0.142f], [-0.13f, 0, 1.688f], 0.012f),
            Strike("edge/left/2", 0, [-0.13f, 0, 1.712f], [-0.105f, 0, 2.138f], 0.012f),
            Strike("edge/left/3", 0, [-0.105f, 0, 2.162f], [-0.003f, 0, 2.488f], 0.012f),
            Strike("edge/right/0", 0, [0.135f, 0, 0.012f], [0.155f, 0, 0.118f], 0.012f),
            Strike("edge/right/1", 0, [0.155f, 0, 0.142f], [0.13f, 0, 1.688f], 0.012f),
            Strike("edge/right/2", 0, [0.13f, 0, 1.712f], [0.105f, 0, 2.138f], 0.012f),
            Strike("edge/right/3", 0, [0.105f, 0, 2.162f], [0.003f, 0, 2.488f], 0.012f),
            Strike("tip", 0, [0, 0, 2.43f], [0, 0, 2.49f], 0.01f)
        ],
        Controls = [],
        Motions = [],
    };

    internal static FormDescription WarAxe() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "war_axe",
                Parameters = [new() { Id = "handle", Values = [0.124f, 2.48f] }, new() { Id = "bladeWidth", Values = [1.42f] }]
            },
            Connections = [
                new() { Id = "haft/socket", Parent = "haft", Child = "socket", Position = [0, 0, 1.4f], Detachable = true },
                new() { Id = "socket/blade", Parent = "socket", Child = "blade", Position = [0, 0, 1.59f], Detachable = true },
                new() { Id = "haft/heel", Parent = "haft", Child = "heel", Position = [0, 0, -0.71f], Detachable = true }
            ],
            Changes = ["transform", "material", "separate"]
        },
        ConformToGround = false,
        Id = "war_axe",
        Forward = [1, 0, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["weapon.shaft", "weapon.grip"],
                Id = "haft",
                Surface = "wood",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() { Roles = ["blade.edge"], Id = "blade", Surface = "metal", Pivot = [0, 0, 0], UseMatterSurface = true },
            new() { Roles = ["weapon.socket"], Id = "socket", Surface = "metal", Pivot = [0, 0, 0], UseMatterSurface = true },
            new() { Roles = ["weapon.pommel"], Id = "heel", Surface = "metal", Pivot = [0, 0, 0], UseMatterSurface = true }
        ],
        Anchors = [
            Socket("grip", 0, [0, 0, -0.35f], [0, 0, 1]),
            Socket("short", 0, [0, 0, 0.63f], [0, 0, 1]),
            Socket("edge", 1, [1.045f, 0, 1.5175f], [1, 0, 0])
        ],
        Grips = [Hold("grip", 0.124f, [0, 1, 0], [0.2f, 0.6f]), Hold("short", 0.124f, [0, 1, 0], [0.2f, 0.6f])],
        Held = new() { Groups = ["axe"], Scale = 0.42f },
        Contacts = [
            Strike("edge/0", 1, [0.84f, 0, 1.06f], [0.97625f, 0, 1.271875f], 0.052f),
            Strike("edge/1", 1, [0.97625f, 0, 1.271875f], [1.045f, 0, 1.5175f], 0.052f),
            Strike("edge/2", 1, [1.045f, 0, 1.5175f], [1.04625f, 0, 1.796875f], 0.052f),
            Strike("edge/3", 1, [1.04625f, 0, 1.796875f], [0.98f, 0, 2.11f], 0.052f),
            new() { Id = "shaft", Part = 0, A = [0, 0, -0.68f], B = [0, 0, 1.31f], Radius = 0.062f, HeldMatter = "wood" }
        ],
        Controls = [],
        Motions = [],
    };

    internal static FormDescription Warhammer() => GripBand(new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "warhammer",
                Parameters = [new() { Id = "head", Values = [1.2f, 0.45f, 0.63f] }, new() { Id = "handle", Values = [0.12f, 2.4f] }]
            },
            Connections = [
                new() { Id = "handle/head", Parent = "handle", Child = "head", Position = [0, 0, 1.4f], Detachable = true },
                new() { Id = "handle/collar", Parent = "handle", Child = "collar", Position = [0, 0, 1.35f], Detachable = true },
                new() { Id = "handle/pommel", Parent = "handle", Child = "pommel", Position = [0, 0, -0.6f], Detachable = true }
            ],
            Changes = ["transform", "material", "separate"]
        },
        ConformToGround = false,
        Id = "warhammer",
        Forward = [1, 0, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["weapon.shaft", "weapon.grip"],
                Id = "handle",
                Surface = "wood",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["weapon.hammer.face"],
                Id = "head",
                Surface = "metal",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() { Roles = ["weapon.socket"], Id = "collar", Surface = "metal", Pivot = [0, 0, 0], UseMatterSurface = true },
            new() { Roles = ["weapon.pommel"], Id = "pommel", Surface = "metal", Pivot = [0, 0, 0], UseMatterSurface = true }
        ],
        Anchors = [
            Socket("face/right", 1, [0.575f, 0, 1.72f], [1, 0, 0]),
            Socket("face/left", 1, [-0.575f, 0, 1.72f], [-1, 0, 0]),
            Socket("face", 1, [0.575f, 0, 1.72f], [1, 0, 0]),
            Socket("pommel", 3, [0, 0, -0.71f], [0, 0, -1])
        ],
        Held = new() { Groups = ["hammer"], Scale = 0.42f },
        Contacts = [
            .. Faces(1, .56f, 7, .06f, 1.49f, 1.95f, .035f),
            Strike("shaft", 0, [0, 0, -0.65f], [0, 0, 1.3f], 0.06f),
            Strike("pommel", 3, [0, 0, -0.743f], [0, 0, -0.677f], 0.095f)
        ],
        Controls = [],
        Motions = [],
    }, 0.12f, ("grip", -.35f, 0), ("mid", .125f, 2), ("short", .65f, 1));
}
