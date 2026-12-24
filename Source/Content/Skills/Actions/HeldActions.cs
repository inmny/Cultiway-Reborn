using System;
using System.Collections.Generic;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Usage;

namespace Cultiway.Content.Skills;

/// <summary>每次为动作编辑和编译提供独立的部位、阶段和关键帧。</summary>
internal static partial class MartialActions
{
    /// <summary>伏腰落锤。</summary>
    internal static AbilityDefinition HeavyHammerDrop() => new() {
        Version = 1,
        Id = "Cultiway.Body.HeavyHammerDrop",
        Name = "伏腰落锤",
        Revision = 2,
        Lifetime = 1.68f,
        Cooldown = 1.94f,
        Resource = "stamina",
        Cost = 11,
        Power = 1.7f,
        Body = new() {
            Effector = "hand.right",
            WeaponForm = "warhammer",
            WeaponObstacle = true,
            WeaponGround = true,
            Grip = "grip",
            ReleaseAt = 0.57f,
            ActiveFrom = 0.62f,
            ActiveUntil = 0.97f,
            ImpactRecoil = 0.115f,
            RecoilSeconds = 0.16f,
            Contact = new() { Mode = ConstructionContactMode.Once },
            Impact = new() {
                Targets = SkillUseTargetRelation.Hostile,
                DamageScale = 1.3f,
                Impulse = [2.8f, 0, -3.2f],
                StaggerSeconds = 0.35f
            },
            Construction = new() {
                Parts = [
                    new() { Id = "hand.right", Part = "hand.right" },
                    new() { Id = "hand.left", Part = "hand.left" },
                    new() { Id = "pelvis", Part = "pelvis" },
                    new() { Id = "foot.left", Part = "foot.left" },
                    new() { Id = "foot.right", Part = "foot.right" },
                    new() { Id = "hammer", Subject = BodyPartSubject.Held, Part = "item" },
                    new() { Id = "target", Subject = BodyPartSubject.Target, Part = "surface" }
                ],
                Support = new() {
                    Center = "pelvis",
                    Points = [
                        new() { Part = "foot.left", Position = [0.14f, -0.11f, 0] },
                        new() { Part = "foot.right", Position = [-0.14f, 0.11f, 0] }
                    ]
                },
                Relations = [
                    new() {
                        Id = "hold",
                        Kind = BodyRelationKind.Grip,
                        From = "hand.right",
                        To = "hammer",
                        FromAnchor = "grip",
                        ToAnchor = "grip",
                        FromMarker = "start",
                        UntilMarker = "end"
                    },
                    new() {
                        Id = "support",
                        Kind = BodyRelationKind.Grip,
                        From = "hand.left",
                        To = "hammer",
                        FromAnchor = "grip",
                        ToAnchor = "short",
                        FromMarker = "start",
                        UntilMarker = "end"
                    },
                    new() { Id = "face", Kind = BodyRelationKind.Touch, From = "hammer", To = "target", FromAnchor = "face/right" }
                ]
            },
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.13f, 0.22f, 0.52f], Rotation = [35, -10, 15] },
                new() {
                    Id = "haul",
                    At = 0.35f,
                    Hand = [0.07f, 0.19f, 0.77f],
                    Torso = [-0.05f, 0.016f, -0.02f],
                    Turn = -14,
                    Rotation = [-25, -17, 22]
                },
                new() {
                    Id = "poised",
                    At = 0.57f,
                    Hand = [0.11f, 0.18f, 0.86f],
                    Torso = [-0.057f, 0.02f, -0.026f],
                    Turn = -14,
                    Rotation = [-36, -16, 20]
                },
                new() {
                    Id = "drive",
                    At = 0.68f,
                    Hand = [0.23f, 0.16f, 0.79f],
                    Torso = [0.095f, 0.004f, -0.073f],
                    Turn = -3,
                    Rotation = [16, -7, 15]
                },
                new() {
                    Id = "drop",
                    At = 0.84f,
                    Hand = [0.38f, 0.09f, 0.55f],
                    Torso = [0.14f, -0.014f, -0.09f],
                    Turn = 14,
                    Rotation = [87, -4, 7]
                },
                new() {
                    Id = "follow",
                    At = 0.98f,
                    Hand = [0.32f, 0.1f, 0.43f],
                    Torso = [0.12f, -0.02f, -0.12f],
                    Turn = 20,
                    Rotation = [108, 9, 6]
                },
                new() {
                    Id = "gather",
                    At = 1.26f,
                    Hand = [0.26f, 0.12f, 0.72f],
                    Torso = [0.09f, -0.014f, -0.092f],
                    Turn = 8,
                    Rotation = [10, -4, 8]
                },
                new() { Id = "rest", At = 1.68f, Hand = [0.13f, 0.22f, 0.52f], Rotation = [35, -10, 15] }
            ],
            Responses = [new() { Result = BodyActionResult.Blocked, RecoverFrom = "gather", Seconds = 0.26f }]
        }
    };

    /// <summary>架杆拨锋。</summary>
    internal static AbilityDefinition LongSpearDeflect() => new() {
        Version = 1,
        Id = "Cultiway.Body.LongSpearDeflect",
        Name = "架杆拨锋",
        Revision = 2,
        Lifetime = 1.17f,
        Cooldown = 1.43f,
        Resource = "stamina",
        Cost = 6,
        Body = new() {
            Effector = "hand.right",
            WeaponForm = "spear",
            WeaponObstacle = true,
            Grip = "grip",
            ReleaseAt = 0.27f,
            ActiveFrom = 0.34f,
            ActiveUntil = 0.71f,
            Impact = new() { Targets = SkillUseTargetRelation.Hostile, DamageScale = 0 },
            Construction = new() {
                Parts = [
                    new() { Id = "hand.right", Part = "hand.right" },
                    new() { Id = "hand.left", Part = "hand.left" },
                    new() { Id = "spear", Subject = BodyPartSubject.Held, Part = "item" },
                    new() { Id = "incoming", Subject = BodyPartSubject.Target, Part = "item" }
                ],
                Relations = [
                    new() {
                        Id = "hold",
                        Kind = BodyRelationKind.Grip,
                        From = "hand.right",
                        To = "spear",
                        FromAnchor = "grip",
                        ToAnchor = "grip",
                        FromMarker = "start",
                        UntilMarker = "end"
                    },
                    new() {
                        Id = "support",
                        Kind = BodyRelationKind.Grip,
                        From = "hand.left",
                        To = "spear",
                        FromAnchor = "grip",
                        ToAnchor = "forward",
                        FromMarker = "start",
                        UntilMarker = "end"
                    },
                    new() {
                        Id = "parry",
                        Kind = BodyRelationKind.Deflect,
                        From = "spear",
                        To = "incoming",
                        FromAnchor = "shaft",
                        ControlStrength = 1.9f
                    }
                ]
            },
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.18f, 0.24f, 0.61f], Rotation = [-12, -21, 7] },
                new() {
                    Id = "raise",
                    At = 0.13f,
                    Hand = [0.12f, 0.24f, 0.69f],
                    Torso = [-0.03f, 0.014f, -0.026f],
                    Turn = -18,
                    Rotation = [-6, -34, 8]
                },
                new() {
                    Id = "meet",
                    At = 0.24f,
                    Hand = [0.264f, 0.116f, 0.586f],
                    Torso = [0.039f, -0.005f, -0.037f],
                    Turn = 4,
                    Rotation = [3.4f, 3.3f, 3.7f]
                },
                new() {
                    Id = "brace",
                    At = 0.31f,
                    Hand = [0.264f, 0.116f, 0.586f],
                    Torso = [0.039f, -0.005f, -0.037f],
                    Turn = 4,
                    Rotation = [3.4f, 3.3f, 3.7f]
                },
                new() {
                    Id = "press",
                    At = 0.625f,
                    Hand = [0.35f, 0.116f, 0.586f],
                    Torso = [0.093f, -0.005f, -0.037f],
                    Turn = 4,
                    Rotation = [0.6f, 3.3f, 3.7f]
                },
                new() {
                    At = 0.73f,
                    Hand = [0.253f, 0.082f, 0.622f],
                    Torso = [0.025f, -0.012f, -0.043f],
                    Turn = 10,
                    Rotation = [-3, 11, 1]
                },
                new() {
                    Id = "withdraw",
                    At = 0.93f,
                    Hand = [0.19f, 0.08f, 0.6f],
                    Torso = [0.008f, -0.009f, -0.02f],
                    Turn = 7,
                    Rotation = [-4, 14, 2]
                },
                new() { Id = "rest", At = 1.17f, Hand = [0.18f, 0.24f, 0.61f], Rotation = [-12, -21, 7] }
            ]
        }
    };

    /// <summary>压杆横摆。</summary>
    internal static AbilityDefinition LongSpearSweep() => new() {
        Version = 1,
        Id = "Cultiway.Body.LongSpearSweep",
        Name = "压杆横摆",
        Revision = 1,
        Lifetime = 1.19f,
        Cooldown = 1.43f,
        Resource = "stamina",
        Cost = 7,
        Power = 1.25f,
        Body = new() {
            Effector = "hand.right",
            WeaponForm = "spear",
            WeaponObstacle = true,
            Grip = "grip",
            ReleaseAt = 0.31f,
            ActiveFrom = 0.4f,
            ActiveUntil = 0.62f,
            ImpactRecoil = 0.067f,
            RecoilSeconds = 0.12f,
            Contact = new() { Mode = ConstructionContactMode.Once },
            Impact = new() { Targets = SkillUseTargetRelation.Hostile, DamageScale = 0.92f, Force = 1.8f, StaggerSeconds = 0.23f },
            Construction = new() {
                Parts = [
                    new() { Id = "hand.right", Part = "hand.right" },
                    new() { Id = "hand.left", Part = "hand.left" },
                    new() { Id = "spear", Subject = BodyPartSubject.Held, Part = "item" },
                    new() { Id = "target", Subject = BodyPartSubject.Target, Part = "surface" }
                ],
                Relations = [
                    new() {
                        Id = "hold",
                        Kind = BodyRelationKind.Grip,
                        From = "hand.right",
                        To = "spear",
                        FromAnchor = "grip",
                        ToAnchor = "grip",
                        FromMarker = "start",
                        UntilMarker = "end"
                    },
                    new() {
                        Id = "support",
                        Kind = BodyRelationKind.Grip,
                        From = "hand.left",
                        To = "spear",
                        FromAnchor = "grip",
                        ToAnchor = "forward",
                        FromMarker = "start",
                        UntilMarker = "end"
                    },
                    new() { Id = "sweep", Kind = BodyRelationKind.Touch, From = "spear", To = "target", FromAnchor = "shaft" }
                ]
            },
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.18f, 0.25f, 0.61f], Rotation = [-12, -21, 7] },
                new() {
                    Id = "coil",
                    At = 0.27f,
                    Hand = [0.15f, 0.32f, 0.56f],
                    Torso = [-0.045f, 0.029f, -0.052f],
                    Turn = -30,
                    Rotation = [-6, -75, 13]
                },
                new() {
                    At = 0.4f,
                    Hand = [0.33f, 0.24f, 0.55f],
                    Torso = [0.025f, 0.022f, -0.059f],
                    Turn = -13,
                    Rotation = [-5, -48, 12]
                },
                new() {
                    Id = "cross",
                    At = 0.49f,
                    Hand = [0.46f, 0.045f, 0.55f],
                    Torso = [0.07f, -0.018f, -0.05f],
                    Turn = 14,
                    Rotation = [0, 0, 8]
                },
                new() {
                    At = 0.57f,
                    Hand = [0.365f, -0.12f, 0.58f],
                    Torso = [0.049f, -0.035f, -0.052f],
                    Turn = 35,
                    Rotation = [2, 40, -5]
                },
                new() {
                    Id = "through",
                    At = 0.65f,
                    Hand = [0.245f, -0.19f, 0.62f],
                    Torso = [0.026f, -0.05f, -0.044f],
                    Turn = 44,
                    Rotation = [0, 72, -13]
                },
                new() {
                    Id = "withdraw",
                    At = 0.83f,
                    Hand = [0.23f, 0.03f, 0.65f],
                    Torso = [0.018f, -0.008f, -0.025f],
                    Turn = 19,
                    Rotation = [-8, 36, -5]
                },
                new() { Id = "rest", At = 1.19f, Hand = [0.18f, 0.25f, 0.61f], Rotation = [-12, -21, 7] }
            ],
            Responses = [new() { Result = BodyActionResult.Blocked, RecoverFrom = "withdraw", Seconds = 0.18f }]
        }
    };

    /// <summary>引杆送锋。</summary>
    internal static AbilityDefinition LongSpearThrust() => new() {
        Version = 1,
        Id = "Cultiway.Body.LongSpearThrust",
        Name = "引杆送锋",
        Revision = 1,
        Lifetime = 1.06f,
        Cooldown = 1.31f,
        Resource = "stamina",
        Cost = 6,
        Power = 1.25f,
        Body = new() {
            ActorAction = "LongSpearThrust",
            Effector = "hand.right",
            WeaponForm = "spear",
            WeaponObstacle = true,
            Grip = "forward",
            SlideGrip = "grip",
            ReleaseAt = 0.29f,
            ActiveFrom = 0.35f,
            ActiveUntil = 0.5f,
            ImpactRecoil = 0.055f,
            RecoilSeconds = 0.105f,
            Contact = new() { Mode = ConstructionContactMode.Once },
            Impact = new() { Targets = SkillUseTargetRelation.Hostile, DamageScale = 1.36f, Force = 1.14f, StaggerSeconds = 0.17f },
            Construction = new() {
                Parts = [
                    new() { Id = "hand.right", Part = "hand.right" },
                    new() { Id = "spear", Subject = BodyPartSubject.Held, Part = "item" },
                    new() { Id = "target", Subject = BodyPartSubject.Target, Part = "surface" }
                ],
                Relations = [
                    new() {
                        Id = "hold",
                        Kind = BodyRelationKind.Grip,
                        From = "hand.right",
                        To = "spear",
                        FromAnchor = "grip",
                        ToAnchor = "forward",
                        FromMarker = "start",
                        UntilMarker = "end"
                    },
                    new() { Id = "pierce", Kind = BodyRelationKind.Touch, From = "spear", To = "target", FromAnchor = "tip" }
                ]
            },
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.18f, 0.25f, 0.61f], Rotation = [-52, -22, 7] },
                new() {
                    Id = "gather",
                    At = 0.14f,
                    Hand = [0.12f, 0.24f, 0.64f],
                    Torso = [-0.03f, 0.021f, -0.025f],
                    Turn = -12,
                    GripSlide = 0.28f,
                    Rotation = [-34, -35, 6]
                },
                new() {
                    Id = "rear",
                    At = 0.28f,
                    Hand = [0.06f, 0.22f, 0.6f],
                    Torso = [-0.064f, 0.016f, -0.055f],
                    Turn = -22,
                    GripSlide = 0.03f,
                    Rotation = [-24, -28, 4]
                },
                new() {
                    At = 0.35f,
                    Hand = [0.26f, 0.14f, 0.6f],
                    Torso = [0.014f, -0.009f, -0.036f],
                    Turn = 1,
                    GripSlide = 1,
                    Rotation = [-2, -4, 1]
                },
                new() {
                    Id = "point",
                    At = 0.43f,
                    Hand = [0.53f, 0.09f, 0.6f],
                    Torso = [0.096f, -0.016f, -0.04f],
                    Turn = 17,
                    GripSlide = 1,
                    Rotation = [0, -2, 0]
                },
                new() {
                    At = 0.51f,
                    Hand = [0.47f, 0.103f, 0.599f],
                    Torso = [0.081f, -0.01f, -0.036f],
                    Turn = 15,
                    GripSlide = 1,
                    Rotation = [1, -3, 2]
                },
                new() {
                    Id = "withdraw",
                    At = 0.73f,
                    Hand = [0.23f, 0.19f, 0.62f],
                    Torso = [0.032f, 0.002f, -0.018f],
                    Turn = 6,
                    GripSlide = 0.42f,
                    Rotation = [-31, -18, 4]
                },
                new() { Id = "rest", At = 1.06f, Hand = [0.18f, 0.25f, 0.61f], Rotation = [-52, -22, 7] }
            ],
            Responses = [new() { Result = BodyActionResult.Blocked, RecoverFrom = "withdraw", Seconds = 0.17f }]
        }
    };

    /// <summary>沉肩架盾。</summary>
    internal static AbilityDefinition ShieldGuard() => new() {
        Version = 1,
        Id = "Cultiway.Body.ShieldGuard",
        Name = "沉肩架盾",
        Revision = 1,
        Lifetime = 1.76f,
        Cooldown = 2.12f,
        Resource = "stamina",
        Cost = 8,
        TargetRange = 4,
        Use = new() { Target = ActiveAbilityTargetMode.ObjectOrPoint },
        Body = new() {
            Effector = "hand.right",
            WeaponForm = "shield",
            Grip = "grip",
            ReleaseAt = 0.18f,
            ActiveFrom = 0.26f,
            ActiveUntil = 1.18f,
            ImpactRecoil = 0.09f,
            RecoilSeconds = 0.16f,
            Guard = new() { Capacity = 70, Normal = [0, 0, 1], HalfAngle = 60 },
            Impact = new() { Targets = SkillUseTargetRelation.Hostile, DamageScale = 0 },
            Construction = new() {
                Parts = [
                    new() { Id = "hand.right", Part = "hand.right" },
                    new() { Id = "pelvis", Part = "pelvis" },
                    new() { Id = "left.foot", Part = "foot.left" },
                    new() { Id = "right.foot", Part = "foot.right" },
                    new() { Id = "shield", Subject = BodyPartSubject.Held, Part = "item" },
                    new() { Id = "incoming", Subject = BodyPartSubject.Target, Part = "surface" }
                ],
                Support = new() {
                    Center = "pelvis",
                    Points = [
                        new() { Part = "left.foot", Position = [0.12f, -0.11f, 0] },
                        new() { Part = "right.foot", Position = [-0.14f, 0.12f, 0] }
                    ]
                },
                Relations = [
                    new() {
                        Id = "hold",
                        Kind = BodyRelationKind.Grip,
                        From = "hand.right",
                        To = "shield",
                        FromAnchor = "grip",
                        ToAnchor = "grip",
                        FromMarker = "start",
                        UntilMarker = "end"
                    },
                    new() { Id = "guard", Kind = BodyRelationKind.Touch, From = "shield", To = "incoming", FromAnchor = "face" }
                ]
            },
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.15f, 0.22f, 0.48f], Rotation = [0, 86, 16] },
                new() {
                    Id = "lift",
                    At = 0.15f,
                    Hand = [0.105f, 0.15f, 0.66f],
                    Torso = [-0.025f, 0, -0.032f],
                    Rotation = [0, 90, -12]
                },
                new() {
                    Id = "brace",
                    At = 0.26f,
                    Hand = [0.13f, 0.12f, 0.76f],
                    Torso = [-0.028f, 0.003f, -0.04f],
                    Rotation = [0, 90, -35]
                },
                new() {
                    Id = "hold",
                    At = 1.02f,
                    Hand = [0.13f, 0.12f, 0.76f],
                    Torso = [-0.028f, 0.003f, -0.04f],
                    Rotation = [0, 90, -35]
                },
                new() {
                    Id = "lower",
                    At = 1.44f,
                    Hand = [0.11f, 0.19f, 0.54f],
                    Torso = [-0.04f, 0.013f, -0.019f],
                    Rotation = [0, 85, 5]
                },
                new() { Id = "rest", At = 1.76f, Hand = [0.15f, 0.22f, 0.48f], Rotation = [0, 86, 16] }
            ],
            Responses = [new() { Result = BodyActionResult.Blocked, RecoverFrom = "lower", Seconds = 0.22f }]
        }
    };

    /// <summary>压锋斜切。</summary>
    internal static AbilityDefinition ShortBladeCut() => new() {
        Version = 1,
        Id = "Cultiway.Body.ShortBladeCut",
        Name = "压锋斜切",
        Revision = 1,
        Lifetime = 0.82f,
        Cooldown = 1.04f,
        Resource = "stamina",
        Cost = 5,
        Power = 1.2f,
        Body = new() {
            Effector = "hand.right",
            WeaponForm = "iron_short_sword",
            Grip = "grip",
            ReleaseAt = 0.21f,
            ActiveFrom = 0.285f,
            ActiveUntil = 0.43f,
            ImpactRecoil = 0.048f,
            RecoilSeconds = 0.1f,
            Contact = new() { Mode = ConstructionContactMode.Once },
            Impact = new() { Targets = SkillUseTargetRelation.Hostile, DamageScale = 1.27f, Force = 1.05f, StaggerSeconds = 0.14f },
            Construction = new() {
                Parts = [
                    new() { Id = "hand.right", Part = "hand.right" },
                    new() { Id = "sword", Subject = BodyPartSubject.Held, Part = "item" },
                    new() { Id = "target", Subject = BodyPartSubject.Target, Part = "surface" }
                ],
                Relations = [
                    new() {
                        Id = "hold",
                        Kind = BodyRelationKind.Grip,
                        From = "hand.right",
                        To = "sword",
                        FromAnchor = "grip",
                        ToAnchor = "grip",
                        FromMarker = "start",
                        UntilMarker = "end"
                    },
                    new() { Id = "cut", Kind = BodyRelationKind.Touch, From = "sword", To = "target", FromAnchor = "edge/cut" }
                ]
            },
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.2f, 0.19f, 0.57f], Rotation = [-9, -24, 11] },
                new() {
                    Id = "raise",
                    At = 0.2f,
                    Hand = [0.19f, 0.24f, 0.82f],
                    Torso = [-0.027f, 0.021f, 0.008f],
                    Turn = -23,
                    Rotation = [-36, -49, -19]
                },
                new() {
                    At = 0.285f,
                    Hand = [0.34f, 0.16f, 0.75f],
                    Torso = [0.025f, 0.014f, 0.014f],
                    Turn = -9,
                    Rotation = [-17, -20, -9]
                },
                new() {
                    Id = "cut",
                    At = 0.36f,
                    Hand = [0.44f, 0.03f, 0.6f],
                    Torso = [0.066f, -0.016f, -0.019f],
                    Turn = 13,
                    Rotation = [10, 10, 4]
                },
                new() {
                    At = 0.44f,
                    Hand = [0.35f, -0.12f, 0.46f],
                    Torso = [0.054f, -0.041f, -0.042f],
                    Turn = 25,
                    Rotation = [36, 41, 26]
                },
                new() {
                    Id = "withdraw",
                    At = 0.61f,
                    Hand = [0.23f, 0.06f, 0.48f],
                    Torso = [0.017f, -0.008f, -0.015f],
                    Turn = 7,
                    Rotation = [13, 14, 17]
                },
                new() { Id = "rest", At = 0.82f, Hand = [0.2f, 0.19f, 0.57f], Rotation = [-9, -24, 11] }
            ],
            Responses = [new() { Result = BodyActionResult.Blocked, RecoverFrom = "withdraw", Seconds = 0.15f }]
        }
    };

    /// <summary>转胯横扫。</summary>
    internal static AbilityDefinition ShortBladeSweep() => new() {
        Version = 1,
        Id = "Cultiway.Body.ShortBladeSweep",
        Name = "转胯横扫",
        Revision = 1,
        Lifetime = 0.94f,
        Cooldown = 1.22f,
        Resource = "stamina",
        Cost = 6,
        Power = 1.2f,
        Body = new() {
            Effector = "hand.right",
            WeaponForm = "iron_short_sword",
            Grip = "grip",
            ReleaseAt = 0.25f,
            ActiveFrom = 0.34f,
            ActiveUntil = 0.54f,
            ImpactRecoil = 0.063f,
            RecoilSeconds = 0.13f,
            Contact = new() { Mode = ConstructionContactMode.Once },
            Impact = new() { Targets = SkillUseTargetRelation.Hostile, DamageScale = 1.18f, Force = 1.36f, StaggerSeconds = 0.19f },
            Construction = new() {
                Parts = [
                    new() { Id = "hand.right", Part = "hand.right" },
                    new() { Id = "sword", Subject = BodyPartSubject.Held, Part = "item" },
                    new() { Id = "target", Subject = BodyPartSubject.Target, Part = "surface" }
                ],
                Relations = [
                    new() {
                        Id = "hold",
                        Kind = BodyRelationKind.Grip,
                        From = "hand.right",
                        To = "sword",
                        FromAnchor = "grip",
                        ToAnchor = "grip",
                        FromMarker = "start",
                        UntilMarker = "end"
                    },
                    new() { Id = "sweep", Kind = BodyRelationKind.Touch, From = "sword", To = "target", FromAnchor = "edge/sweep" }
                ]
            },
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.2f, 0.19f, 0.57f], Rotation = [-9, -24, 11] },
                new() {
                    Id = "coil",
                    At = 0.23f,
                    Hand = [0.17f, 0.3f, 0.55f],
                    Torso = [-0.043f, 0.03f, -0.055f],
                    Turn = -32,
                    Rotation = [-5, -70, 26]
                },
                new() {
                    At = 0.34f,
                    Hand = [0.31f, 0.21f, 0.56f],
                    Torso = [0.007f, 0.036f, -0.05f],
                    Turn = -19,
                    Rotation = [-5, -46, 18]
                },
                new() {
                    Id = "cross",
                    At = 0.43f,
                    Hand = [0.47f, 0.04f, 0.55f],
                    Torso = [0.055f, -0.012f, -0.044f],
                    Turn = 7,
                    Rotation = [1, 4, 10]
                },
                new() {
                    At = 0.55f,
                    Hand = [0.31f, -0.18f, 0.55f],
                    Torso = [0.038f, -0.053f, -0.046f],
                    Turn = 41,
                    Rotation = [4, 63, -12]
                },
                new() {
                    Id = "withdraw",
                    At = 0.74f,
                    Hand = [0.22f, 0.01f, 0.53f],
                    Torso = [0.019f, -0.012f, -0.018f],
                    Turn = 17,
                    Rotation = [6, 23, -5]
                },
                new() { Id = "rest", At = 0.94f, Hand = [0.2f, 0.19f, 0.57f], Rotation = [-9, -24, 11] }
            ],
            Responses = [new() { Result = BodyActionResult.Blocked, RecoverFrom = "withdraw", Seconds = 0.17f }]
        }
    };

    /// <summary>含锋短刺。</summary>
    internal static AbilityDefinition ShortBladeThrust() => new() {
        Version = 1,
        Id = "Cultiway.Body.ShortBladeThrust",
        Name = "含锋短刺",
        Revision = 1,
        Lifetime = 0.74f,
        Cooldown = 0.94f,
        Resource = "stamina",
        Cost = 4,
        Power = 1.2f,
        Body = new() {
            Effector = "hand.right",
            WeaponForm = "iron_short_sword",
            Grip = "choke",
            ReleaseAt = 0.19f,
            ActiveFrom = 0.245f,
            ActiveUntil = 0.365f,
            ImpactRecoil = 0.043f,
            RecoilSeconds = 0.095f,
            Contact = new() { Mode = ConstructionContactMode.Once },
            Impact = new() { Targets = SkillUseTargetRelation.Hostile, DamageScale = 1.18f, Force = 0.85f, StaggerSeconds = 0.125f },
            Construction = new() {
                Parts = [
                    new() { Id = "hand.right", Part = "hand.right" },
                    new() { Id = "sword", Subject = BodyPartSubject.Held, Part = "item" },
                    new() { Id = "target", Subject = BodyPartSubject.Target, Part = "surface" }
                ],
                Relations = [
                    new() {
                        Id = "hold",
                        Kind = BodyRelationKind.Grip,
                        From = "hand.right",
                        To = "sword",
                        FromAnchor = "grip",
                        ToAnchor = "choke",
                        FromMarker = "start",
                        UntilMarker = "end"
                    },
                    new() { Id = "point", Kind = BodyRelationKind.Touch, From = "sword", To = "target", FromAnchor = "tip" }
                ]
            },
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.2f, 0.19f, 0.57f], Rotation = [-9, -24, 11] },
                new() {
                    Id = "load",
                    At = 0.17f,
                    Hand = [0.09f, 0.24f, 0.59f],
                    Torso = [-0.038f, 0.012f, -0.048f],
                    Turn = -16,
                    Rotation = [2, -9, 7]
                },
                new() {
                    At = 0.245f,
                    Hand = [0.29f, 0.17f, 0.62f],
                    Torso = [0.023f, 0.005f, -0.029f],
                    Turn = -3,
                    Rotation = [1, -5, 3]
                },
                new() {
                    Id = "point",
                    At = 0.31f,
                    Hand = [0.52f, 0.12f, 0.62f],
                    Torso = [0.079f, -0.009f, -0.025f],
                    Turn = 14,
                    Rotation = [0, 0, 0]
                },
                new() {
                    At = 0.37f,
                    Hand = [0.485f, 0.13f, 0.61f],
                    Torso = [0.067f, -0.01f, -0.03f],
                    Turn = 13,
                    Rotation = [2, 4, 1]
                },
                new() {
                    Id = "withdraw",
                    At = 0.54f,
                    Hand = [0.25f, 0.19f, 0.58f],
                    Torso = [0.014f, 0, -0.018f],
                    Turn = 3,
                    Rotation = [-5, -13, 8]
                },
                new() { Id = "rest", At = 0.74f, Hand = [0.2f, 0.19f, 0.57f], Rotation = [-9, -24, 11] }
            ],
            Responses = [new() { Result = BodyActionResult.Blocked, RecoverFrom = "withdraw", Seconds = 0.15f }]
        }
    };

    /// <summary>持剑刺击。</summary>
    internal static AbilityDefinition SwordThrust() => new() {
        Version = 1,
        Id = "Cultiway.Body.SwordThrust",
        Name = "持剑刺击",
        Revision = 2,
        Lifetime = 0.6f,
        Cost = 0,
        Cooldown = 0.6f,
        Power = 1,
        Body = new() {
            Effector = "hand.right",
            WeaponForm = "sword",
            Grip = "grip",
            ActiveFrom = 0.19f,
            ActiveUntil = 0.33f,
            StopMovement = true,
            Keys = [
                new() { At = 0, Hand = [0.21f, 0.19f, 0.52f], Torso = [0, 0, 0], Turn = 0, Rotation = [0, 0, 0] },
                new() { At = 0.13f, Hand = [0.12f, 0.24f, 0.57f], Torso = [-0.025f, 0, 0], Turn = -10, Rotation = [0, 0, 0] },
                new() { At = 0.27f, Hand = [0.49f, 0.13f, 0.61f], Torso = [0.05f, 0, -0.015f], Turn = 12, Rotation = [0, 0, 0] },
                new() { At = 0.33f, Hand = [0.47f, 0.13f, 0.61f], Torso = [0.04f, 0, -0.01f], Turn = 10, Rotation = [0, 0, 0] },
                new() { At = 0.6f, Hand = [0.21f, 0.19f, 0.52f], Torso = [0, 0, 0], Turn = 0, Rotation = [0, 0, 0] }
            ],
            ImpactRecoil = 0.018f
        },
        Resource = "none"
    };
}
