using System;
using System.Collections.Generic;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Usage;

namespace Cultiway.Content.Skills;

/// <summary>每次为动作编辑和编译提供独立的部位、阶段和关键帧。</summary>
internal static partial class MartialActions
{
    /// <summary>破甲突刺。</summary>
    internal static AbilityDefinition KnightArmorPiercingThrust() => new() {
        Version = 1,
        Id = "Cultiway.KnightTechnique.ArmorPiercingThrust",
        Name = "破甲突刺",
        Revision = 1,
        Lifetime = 0.34f,
        Cooldown = 3,
        Resource = "vigor",
        Cost = 5,
        Power = 1.2f,
        Use = new() { Target = ActiveAbilityTargetMode.ObjectOrPoint, Channels = ActiveAbilityChannel.Combat },
        Impact = new() {
            Targets = SkillUseTargetRelation.Hostile,
            SelectedTargetOnly = true,
            Statuses = [
                new() {
                    Id = "KnightArmorBreak",
                    Duration = 3,
                    Application = ConstructionStatusApplication.Refresh,
                    AfterDamage = true
                }
            ]
        },
        Body = new() {
            Effector = "hand.right",
            WeaponForm = "spear",
            WeaponObstacle = true,
            Grip = "forward",
            SlideGrip = "grip",
            ReleaseAt = 0.09f,
            ActiveFrom = 0.112f,
            ActiveUntil = 0.161f,
            StopMovement = true,
            ImpactRecoil = 0.055f,
            RecoilSeconds = 0.075f,
            Contact = new() { Mode = ConstructionContactMode.Once },
            Construction = new() {
                Footwork = new() {
                    Space = ConstructionPathSpace.Local,
                    Forward = null,
                    Keys = [
                        new() { At = 0, Point = [0, 0, 0] },
                        new() { At = 0.074f, Point = [0, 0, 0] },
                        new() { At = 0.14f, Point = [0.32f, 0, 0] },
                        new() { At = 0.34f, Point = [0.32f, 0, 0] }
                    ]
                },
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
                new() { Id = "ready", At = 0, Support = new() {  }, Hand = [0.18f, 0.25f, 0.61f], Rotation = [-12, -21, 7] },
                new() {
                    Id = "gather",
                    At = 0.045f,
                    Support = new() {  },
                    Hand = [0.12f, 0.24f, 0.64f],
                    Torso = [-0.03f, 0.021f, -0.025f],
                    Turn = -12,
                    GripSlide = 0.28f,
                    Rotation = [-9, -13, 6]
                },
                new() {
                    Id = "rear",
                    At = 0.09f,
                    Support = new() {  },
                    Hand = [0.06f, 0.22f, 0.6f],
                    Torso = [-0.064f, 0.016f, -0.055f],
                    Turn = -22,
                    GripSlide = 1,
                    Rotation = [-4, -6, 4]
                },
                new() {
                    At = 0.112f,
                    Support = new() {  },
                    Hand = [0.26f, 0.14f, 0.6f],
                    Torso = [0.014f, -0.009f, -0.036f],
                    Turn = 1,
                    GripSlide = 1,
                    Rotation = [-2, -4, 1]
                },
                new() {
                    Id = "point",
                    At = 0.138f,
                    Support = new() {  },
                    Hand = [0.53f, 0.09f, 0.6f],
                    Torso = [0.096f, -0.016f, -0.04f],
                    Turn = 17,
                    GripSlide = 1,
                    Rotation = [0, -2, 0]
                },
                new() {
                    At = 0.164f,
                    Support = new() {  },
                    Hand = [0.47f, 0.103f, 0.599f],
                    Torso = [0.081f, -0.01f, -0.036f],
                    Turn = 15,
                    GripSlide = 1,
                    Rotation = [1, -3, 2]
                },
                new() {
                    Id = "withdraw",
                    At = 0.234f,
                    Support = new() {  },
                    Hand = [0.23f, 0.19f, 0.62f],
                    Torso = [0.032f, 0.002f, -0.018f],
                    Turn = 6,
                    GripSlide = 0.42f,
                    Rotation = [-4, -13, 4]
                },
                new() { Id = "rest", At = 0.34f, Support = new() {  }, Hand = [0.18f, 0.25f, 0.61f], Rotation = [-12, -21, 7] }
            ],
            Responses = [new() { Result = BodyActionResult.Blocked, RecoverFrom = "withdraw", Seconds = 0.055f }]
        }
    };

    /// <summary>蓄势重击。</summary>
    internal static AbilityDefinition KnightCommittedStrike() => new() {
        Version = 1,
        Id = "Cultiway.KnightTechnique.CommittedStrike",
        Name = "蓄势重击",
        Revision = 1,
        Lifetime = 0.47f,
        Cooldown = 2.5f,
        Resource = "vigor",
        Cost = 5,
        Power = 1,
        Use = new() { Target = ActiveAbilityTargetMode.ObjectOrPoint, Channels = ActiveAbilityChannel.Combat },
        Impact = new() {
            Targets = SkillUseTargetRelation.Hostile,
            SelectedTargetOnly = true,
            DamageScale = 1.25f,
            IsolationRadius = 1.8f,
            IsolatedDamageMultiplier = 1.24f
        },
        Body = new() {
            Effector = "hand.right",
            WeaponForm = "sword",
            Grip = "grip",
            WeaponObstacle = true,
            StopMovement = true,
            ReleaseAt = 0.22f,
            ActiveFrom = 0.272f,
            ActiveUntil = 0.352f,
            Contact = new() { Mode = ConstructionContactMode.Once },
            ImpactRecoil = 0.044f,
            RecoilSeconds = 0.07f,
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
                    new() { Id = "strike", Kind = BodyRelationKind.Touch, From = "sword", To = "target", FromAnchor = "edge" }
                ]
            },
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.2f, 0.19f, 0.57f], Rotation = [-9, -24, 11] },
                new() {
                    At = 0.105f,
                    Hand = [0.18f, 0.27f, 0.67f],
                    Torso = [-0.035f, 0.021f, -0.034f],
                    Turn = -19,
                    Rotation = [-20, -49, 12]
                },
                new() {
                    Id = "loaded",
                    At = 0.22f,
                    Hand = [0.15f, 0.31f, 0.73f],
                    Torso = [-0.066f, 0.045f, -0.061f],
                    Turn = -36,
                    Rotation = [-37, -78, 14]
                },
                new() {
                    At = 0.272f,
                    Hand = [0.32f, 0.16f, 0.65f],
                    Torso = [0.012f, 0.032f, -0.037f],
                    Turn = -16,
                    Rotation = [-13, -29, 7]
                },
                new() {
                    Id = "through",
                    At = 0.31f,
                    Hand = [0.46f, 0.032f, 0.58f],
                    Torso = [0.066f, -0.016f, -0.035f],
                    Turn = 12,
                    Rotation = [5, 8, 2]
                },
                new() {
                    At = 0.355f,
                    Hand = [0.33f, -0.17f, 0.49f],
                    Torso = [0.054f, -0.049f, -0.04f],
                    Turn = 38,
                    Rotation = [22, 53, -11]
                },
                new() {
                    Id = "withdraw",
                    At = 0.407f,
                    Hand = [0.23f, -0.013f, 0.52f],
                    Torso = [0.022f, -0.02f, -0.02f],
                    Turn = 16,
                    Rotation = [11, 25, -6]
                },
                new() { Id = "rest", At = 0.47f, Hand = [0.2f, 0.19f, 0.57f], Rotation = [-9, -24, 11] }
            ],
            Responses = [new() { Result = BodyActionResult.Blocked, RecoverFrom = "withdraw", Seconds = 0.05f }]
        }
    };

    /// <summary>反击架势。</summary>
    internal static AbilityDefinition KnightCounterStance() => new() {
        Version = 1,
        Id = "Cultiway.KnightTechnique.CounterStance",
        Name = "反击架势",
        Lifetime = 0.49f,
        Cooldown = 4,
        Resource = "vigor",
        Cost = 14,
        Use = new() { Target = ActiveAbilityTargetMode.Object, Channels = ActiveAbilityChannel.Combat },
        Impact = new() { Targets = SkillUseTargetRelation.Hostile, DamageScale = 0 },
        Body = new() {
            Effector = "hand.right",
            WeaponForm = "sword",
            Grip = "grip",
            ActorAction = "SwordParry",
            StopMovement = true,
            ReleaseAt = 0.08f,
            ActiveFrom = 0.096f,
            ActiveUntil = 0.34f,
            Guard = new() { Capacity = 65, Normal = [0.79f, 0, 0.61f], HalfAngle = 65 },
            Construction = new() {
                Parts = [
                    new() { Id = "hand.right", Part = "hand.right" },
                    new() { Id = "sword", Subject = BodyPartSubject.Held, Part = "item" },
                    new() { Id = "incoming", Subject = BodyPartSubject.Target, Part = "surface" }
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
                    new() { Id = "parry", Kind = BodyRelationKind.Touch, From = "sword", To = "incoming", FromAnchor = "edge" }
                ]
            },
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.2f, 0.19f, 0.57f], Rotation = [-9, -24, 11] },
                new() { At = 0.08f, Hand = [0.26f, 0.18f, 0.68f], Rotation = [-26, 24, 5] },
                new() { Id = "brace", At = 0.14f, Hand = [0.36f, 0.05f, 0.59f], Rotation = [-36, -53, 8] },
                new() { At = 0.33f, Hand = [0.35f, 0.1f, 0.57f], Rotation = [-31, -58, 8] },
                new() { Id = "lower", At = 0.43f, Hand = [0.25f, 0.14f, 0.58f], Rotation = [-11, -48, 11] },
                new() { Id = "rest", At = 0.49f, Hand = [0.2f, 0.19f, 0.57f], Rotation = [-9, -24, 11] }
            ],
            Responses = [
                new() { Result = BodyActionResult.Contact, RecoverFrom = "lower", Seconds = 0.065f },
                new() { Result = BodyActionResult.Blocked, RecoverFrom = "lower", Seconds = 0.08f }
            ]
        }
    };

    /// <summary>破阵冲锋。</summary>
    internal static AbilityDefinition KnightFormationCharge() => new() {
        Version = 1,
        Id = "Cultiway.KnightTechnique.FormationCharge",
        Name = "破阵冲锋",
        Lifetime = 0.9f,
        Cooldown = 7,
        Resource = "vigor",
        Cost = 45,
        Power = 1,
        TargetRange = 6,
        Use = new() { Target = ActiveAbilityTargetMode.ObjectOrPoint, Channels = ActiveAbilityChannel.Combat },
        Impact = new() {
            Targets = SkillUseTargetRelation.Hostile,
            DamageScale = 1.1f,
            Impulse = [1.8f, 0, 0],
            SlideSeconds = 0.24f,
            ForceAfterDamage = true,
            Statuses = [
                new() { Id = "Stagger", Duration = 0.4f, Application = ConstructionStatusApplication.Refresh, AfterDamage = true }
            ],
            Spreads = [
                new() {
                    Radius = 0.9f,
                    GroundPlane = true,
                    ExcludeContactActor = true,
                    AfterDamage = true,
                    VisualSeconds = 0.14f,
                    Outcome = new() { Knockback = new() { Distance = 0.2f } }
                }
            ]
        },
        Body = new() {
            ActorAction = "SpearCharge",
            Effector = "hand.right",
            WeaponForm = "spear",
            WeaponObstacle = true,
            GroundActorsOnly = true,
            ContactHostileBuildings = true,
            StopMovement = true,
            ReleaseAt = 0.12f,
            ActiveFrom = 0.12f,
            ActiveUntil = 0.735f,
            Stages = [new() { Id = "advance", From = 0.12f, Until = 0.735f }],
            Contact = new() { Mode = ConstructionContactMode.Once, MaximumTotal = 1 },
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
                    new() { Id = "point", Kind = BodyRelationKind.Touch, From = "spear", To = "target", FromAnchor = "tip" }
                ],
                FootworkTargetDistance = 6,
                Footwork = new() {
                    Space = ConstructionPathSpace.Local,
                    Forward = null,
                    Keys = [
                        new() { At = 0, Point = [0, 0, 0] },
                        new() { At = 0.12f, Point = [0, 0, 0] },
                        new() { At = 0.25f, Point = [0.15f, 0, 0] },
                        new() { At = 0.44f, Point = [0.52f, 0, 0] },
                        new() { At = 0.64f, Point = [0.88f, 0, 0] },
                        new() { At = 0.735f, Point = [1, 0, 0] },
                        new() { At = 0.9f, Point = [1, 0, 0] }
                    ]
                }
            },
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.18f, 0.25f, 0.61f], Rotation = [-9, -17, 5], Support = new() {  } },
                new() {
                    Id = "coil",
                    At = 0.08f,
                    Hand = [0.1f, 0.23f, 0.6f],
                    Torso = [-0.06f, 0.01f, -0.105f],
                    Turn = -13,
                    Rotation = [-4, -9, 3],
                    Support = new() {  }
                },
                new() {
                    Id = "launch",
                    At = 0.12f,
                    Hand = [0.35f, 0.13f, 0.59f],
                    Torso = [0.07f, -0.01f, -0.066f],
                    Turn = 6,
                    Rotation = [0, -3, 0],
                    Support = new() { LeftFoot = [0.15f, -0.11f, 0.028f], RightFoot = [-0.155f, 0.11f, 0.054f] }
                },
                new() {
                    At = 0.28f,
                    Hand = [0.41f, 0.11f, 0.59f],
                    Torso = [0.1f, -0.012f, -0.076f],
                    Turn = 11,
                    Rotation = [0, -2, 0],
                    Support = new() { LeftFoot = [-0.11f, -0.11f, 0.065f], RightFoot = [0.13f, 0.11f, 0.012f] }
                },
                new() {
                    At = 0.43f,
                    Hand = [0.43f, 0.1f, 0.59f],
                    Torso = [0.1f, -0.012f, -0.069f],
                    Turn = 13,
                    Rotation = [0, -2, 0],
                    Support = new() { LeftFoot = [0.14f, -0.11f, 0.012f], RightFoot = [-0.12f, 0.11f, 0.066f] }
                },
                new() {
                    At = 0.6f,
                    Hand = [0.43f, 0.1f, 0.59f],
                    Torso = [0.095f, -0.012f, -0.075f],
                    Turn = 11,
                    Rotation = [0, -2, 0],
                    Support = new() { LeftFoot = [-0.1f, -0.11f, 0.061f], RightFoot = [0.14f, 0.11f, 0.013f] }
                },
                new() {
                    At = 0.735f,
                    Hand = [0.4f, 0.12f, 0.58f],
                    Torso = [0.082f, -0.01f, -0.09f],
                    Turn = 7,
                    Rotation = [0, -2, 0],
                    Support = new() { LeftFoot = [0.13f, -0.11f, 0.018f], RightFoot = [-0.13f, 0.11f, 0.012f] }
                },
                new() {
                    Id = "brake",
                    At = 0.77f,
                    Hand = [0.29f, 0.16f, 0.57f],
                    Torso = [0.031f, -0.01f, -0.105f],
                    Rotation = [-4, -6, 2],
                    Support = new() {  }
                },
                new() { Id = "rest", At = 0.9f, Hand = [0.18f, 0.25f, 0.61f], Rotation = [-9, -17, 5], Support = new() {  } }
            ],
            Responses = [
                new() { Result = BodyActionResult.Contact, RecoverFrom = "rest", Seconds = 0.15f },
                new() { Result = BodyActionResult.Blocked, RecoverFrom = "rest", Seconds = 0.14f }
            ]
        }
    };

    /// <summary>格挡架势。</summary>
    internal static AbilityDefinition KnightGuardStance() => new() {
        Version = 1,
        Id = "Cultiway.KnightTechnique.GuardStance",
        Name = "格挡架势",
        Lifetime = 0.14f,
        Cooldown = 4,
        Resource = "vigor",
        Cost = 5,
        Use = new() {
            Target = ActiveAbilityTargetMode.Self,
            SelfStatus = new() { Id = "KnightGuardStance", Duration = 2.5f, Application = ConstructionStatusApplication.Refresh }
        },
        Impact = new() { Targets = SkillUseTargetRelation.Self, DamageScale = 0 },
        Body = new() {
            Effector = "hand.right",
            WeaponForm = "warhammer",
            Grip = "grip",
            ActiveFrom = 0.06f,
            ActiveUntil = 0.095f,
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.21f, 0.2f, 0.54f], Rotation = [-12, -26, 5] },
                new() { Id = "brace", At = 0.055f, Hand = [0.37f, 0.07f, 0.68f], Rotation = [-18, 26, -8] },
                new() { At = 0.096f, Hand = [0.35f, 0.085f, 0.66f], Rotation = [-15, 20, -6] },
                new() { Id = "rest", At = 0.14f, Hand = [0.21f, 0.2f, 0.54f], Rotation = [-12, -26, 5] }
            ]
        }
    };

    /// <summary>守护壁垒。</summary>
    internal static AbilityDefinition KnightGuardianBulwark() => new() {
        Version = 1,
        Id = "Cultiway.KnightTechnique.GuardianBulwark",
        Name = "守护壁垒",
        Lifetime = 0.68f,
        Cooldown = 12,
        Resource = "vigor",
        Cost = 360,
        Use = new() { Target = ActiveAbilityTargetMode.Self },
        Binding = new() { Anchor = AbilityAnchor.Source, Follow = true },
        Body = new() {
            Effector = "hand.right",
            WeaponForm = "warhammer",
            Grip = "grip",
            StopMovement = true,
            ReleaseAt = 0.34f,
            ActiveFrom = 0.5f,
            ActiveUntil = 0.57f,
            Impact = new() { Targets = SkillUseTargetRelation.Self, DamageScale = 0 },
            Stages = [new() { Id = "seal", From = 0.5f, Until = 0.57f }],
            Construction = new() {
                Parts = [
                    new() { Id = "hand.right", Part = "hand.right" },
                    new() { Id = "weapon", Subject = BodyPartSubject.Held, Part = "item" }
                ],
                Relations = [
                    new() {
                        Id = "hold",
                        Kind = BodyRelationKind.Grip,
                        From = "hand.right",
                        To = "weapon",
                        FromAnchor = "grip",
                        ToAnchor = "grip",
                        FromMarker = "start",
                        UntilMarker = "end"
                    }
                ]
            },
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.21f, 0.2f, 0.53f], Rotation = [23, -23, 10] },
                new() {
                    Id = "gather",
                    At = 0.14f,
                    Hand = [0.1f, -0.24f, 0.71f],
                    Torso = [-0.06f, -0.024f, -0.04f],
                    Turn = 36,
                    Rotation = [-18, 78, -12]
                },
                new() {
                    Id = "sweep",
                    At = 0.34f,
                    Hand = [0.38f, 0.27f, 0.66f],
                    Torso = [0.076f, 0.023f, -0.06f],
                    Turn = -33,
                    Rotation = [15, -66, 15]
                },
                new() {
                    At = 0.42f,
                    Hand = [0.26f, 0.17f, 0.8f],
                    Torso = [0.02f, 0.02f, -0.036f],
                    Turn = -17,
                    Rotation = [-35, -38, 12]
                },
                new() {
                    Id = "seal",
                    At = 0.52f,
                    Hand = [0.34f, 0.12f, 0.46f],
                    Torso = [0.095f, 0.005f, -0.11f],
                    Turn = 7,
                    Rotation = [69, -4, -12]
                },
                new() {
                    At = 0.58f,
                    Hand = [0.29f, 0.14f, 0.46f],
                    Torso = [0.065f, 0.008f, -0.088f],
                    Turn = 6,
                    Rotation = [77, -8, -8]
                },
                new() { Id = "rest", At = 0.68f, Hand = [0.21f, 0.2f, 0.53f], Rotation = [23, -23, 10] }
            ]
        },
        Root = new() {
            Id = "seal",
            Form = "purification_surge",
            Matter = "physical",
            Surface = "gold",
            Scale = 1.4f,
            AppearAt = 0.52f,
            ActiveFrom = 0.52f,
            ActiveUntil = 0.524f,
            ContactActorCenter = true,
            PreferWoundedAllies = true,
            IgnoreFormClashes = true,
            BodyWindow = true,
            ContactGroup = "body",
            Contact = new() { Mode = ConstructionContactMode.Pulse, Interval = 0.52f, MaximumPerTarget = 1, MaximumTotal = 4 },
            Impact = new() {
                Targets = SkillUseTargetRelation.Friendly,
                DamageScale = 0,
                Statuses = [new() { Id = "KnightGuardianBulwark", Duration = 4, Application = ConstructionStatusApplication.Refresh }]
            },
            Operations = [new() { Kind = ConstructionOperationKind.Animate, Clip = "dissolve", At = 0.52f, Seconds = 0.16f }]
        }
    };

    /// <summary>传奇连斩。</summary>
    internal static AbilityDefinition KnightLegendaryFlurry() => new() {
        Version = 1,
        Id = "Cultiway.KnightTechnique.LegendaryFlurry",
        Name = "传奇连斩",
        Revision = 1,
        Lifetime = 0.7f,
        Cooldown = 12,
        Resource = "vigor",
        Cost = 360,
        Power = 1,
        Use = new() { Target = ActiveAbilityTargetMode.ObjectOrPoint, Channels = ActiveAbilityChannel.Combat },
        Impact = new() { Targets = SkillUseTargetRelation.Hostile, SelectedTargetOnly = true, DamageScale = 0.9f },
        Body = new() {
            Effector = "hand.right",
            WeaponForm = "sword",
            Grip = "grip",
            WeaponObstacle = true,
            StopMovement = true,
            ReleaseAt = 0.066f,
            ActiveFrom = 0.091f,
            ActiveUntil = 0.526f,
            Contact = new() { Mode = ConstructionContactMode.Once },
            Stages = [
                new() {
                    Id = "forehand",
                    From = 0.091f,
                    Until = 0.153f,
                    Impact = new() { Targets = SkillUseTargetRelation.Hostile, SelectedTargetOnly = true, DamageScale = 0.55f }
                },
                new() {
                    Id = "backhand",
                    From = 0.237f,
                    Until = 0.313f,
                    Impact = new() { Targets = SkillUseTargetRelation.Hostile, SelectedTargetOnly = true, DamageScale = 0.65f }
                },
                new() { Id = "finisher", From = 0.427f, Until = 0.526f }
            ],
            ImpactRecoil = 0.032f,
            RecoilSeconds = 0.045f,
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
                    new() { Id = "slash", Kind = BodyRelationKind.Touch, From = "sword", To = "target", FromAnchor = "edge" }
                ]
            },
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.2f, 0.19f, 0.57f], Rotation = [-9, -24, 11] },
                new() {
                    Id = "coil",
                    At = 0.066f,
                    Hand = [0.18f, 0.3f, 0.57f],
                    Torso = [-0.043f, 0.03f, -0.048f],
                    Turn = -29,
                    Rotation = [-6, -64, 19]
                },
                new() {
                    At = 0.091f,
                    Hand = [0.32f, 0.18f, 0.57f],
                    Torso = [0.01f, 0.031f, -0.04f],
                    Turn = -16,
                    Rotation = [-3, -34, 10]
                },
                new() {
                    Id = "first",
                    At = 0.12f,
                    Hand = [0.45f, 0.046f, 0.56f],
                    Torso = [0.051f, -0.011f, -0.04f],
                    Turn = 7,
                    Rotation = [1, 4, 7]
                },
                new() {
                    At = 0.157f,
                    Hand = [0.31f, -0.16f, 0.55f],
                    Torso = [0.038f, -0.047f, -0.037f],
                    Turn = 37,
                    Rotation = [4, 43, -8]
                },
                new() {
                    At = 0.203f,
                    Hand = [0.18f, -0.22f, 0.55f],
                    Torso = [-0.028f, -0.04f, -0.053f],
                    Turn = 39,
                    Rotation = [8, 73, -16]
                },
                new() {
                    At = 0.237f,
                    Hand = [0.32f, -0.14f, 0.57f],
                    Torso = [0.011f, -0.024f, -0.038f],
                    Turn = 22,
                    Rotation = [3, 37, -10]
                },
                new() {
                    Id = "second",
                    At = 0.276f,
                    Hand = [0.46f, 0.04f, 0.58f],
                    Torso = [0.058f, -0.005f, -0.035f],
                    Turn = -7,
                    Rotation = [0, -2, 1]
                },
                new() {
                    At = 0.321f,
                    Hand = [0.3f, 0.25f, 0.66f],
                    Torso = [0.02f, 0.04f, -0.042f],
                    Turn = -33,
                    Rotation = [-11, -52, 8]
                },
                new() {
                    Id = "raise",
                    At = 0.374f,
                    Hand = [0.17f, 0.27f, 0.77f],
                    Torso = [-0.057f, 0.037f, -0.055f],
                    Turn = -35,
                    Rotation = [-38, -81, 21]
                },
                new() {
                    At = 0.427f,
                    Hand = [0.31f, 0.19f, 0.68f],
                    Torso = [0.014f, 0.031f, -0.042f],
                    Turn = -20,
                    Rotation = [-23, -38, 13]
                },
                new() {
                    Id = "third",
                    At = 0.477f,
                    Hand = [0.48f, 0.037f, 0.59f],
                    Torso = [0.081f, -0.022f, -0.046f],
                    Turn = 15,
                    Rotation = [7, 8, 6]
                },
                new() {
                    At = 0.533f,
                    Hand = [0.33f, -0.17f, 0.48f],
                    Torso = [0.058f, -0.053f, -0.048f],
                    Turn = 42,
                    Rotation = [35, 67, -11]
                },
                new() {
                    Id = "withdraw",
                    At = 0.612f,
                    Hand = [0.22f, -0.025f, 0.52f],
                    Torso = [0.02f, -0.022f, -0.023f],
                    Turn = 18,
                    Rotation = [12, 24, -6]
                },
                new() { Id = "rest", At = 0.7f, Hand = [0.2f, 0.19f, 0.57f], Rotation = [-9, -24, 11] }
            ]
        }
    };

    /// <summary>knight-repulse-axe-motion。</summary>
    internal static BodyActionDefinition KnightRepulseAxeMotion() => new() {
        Effector = "hand.right",
        WeaponForm = "war_axe",
        Grip = "grip",
        StopMovement = true,
        ReleaseAt = 0.12f,
        ActiveFrom = 0.16f,
        ActiveUntil = 0.26f,
        Impact = new() { Targets = SkillUseTargetRelation.Self, DamageScale = 0 },
        Construction = new() {
            Parts = [
                new() { Id = "hand.right", Part = "hand.right" },
                new() { Id = "weapon", Subject = BodyPartSubject.Held, Part = "item" }
            ],
            Relations = [
                new() {
                    Id = "hold",
                    Kind = BodyRelationKind.Grip,
                    From = "hand.right",
                    To = "weapon",
                    FromAnchor = "grip",
                    ToAnchor = "grip",
                    FromMarker = "start",
                    UntilMarker = "end"
                }
            ]
        },
        Keys = [
            new() { Id = "ready", At = 0, Hand = [0.23f, 0.15f, 0.57f], Rotation = [5, -27, 5] },
            new() {
                Id = "gather",
                At = 0.108f,
                Hand = [0.09f, -0.28f, 0.66f],
                Torso = [-0.04f, -0.04f, -0.03f],
                Turn = 31,
                Rotation = [4, 79, -17]
            },
            new() {
                Id = "drive",
                At = 0.18f,
                Hand = [0.42f, -0.035f, 0.53f],
                Torso = [0.08f, 0.01f, -0.085f],
                Turn = -5,
                Rotation = [18, 2, 10]
            },
            new() {
                At = 0.25f,
                Hand = [0.32f, 0.25f, 0.48f],
                Torso = [0.067f, 0.02f, -0.09f],
                Turn = -32,
                Rotation = [31, -70, 16]
            },
            new() {
                At = 0.34f,
                Hand = [0.23f, 0.27f, 0.55f],
                Torso = [0.025f, 0.015f, -0.045f],
                Turn = -17,
                Rotation = [12, -47, 8]
            },
            new() { Id = "rest", At = 0.43f, Hand = [0.23f, 0.15f, 0.57f], Rotation = [5, -27, 5] }
        ]
    };

    /// <summary>震退。</summary>
    internal static AbilityDefinition KnightRepulse() => new() {
        Version = 1,
        Id = "Cultiway.KnightTechnique.Repulse",
        Name = "震退",
        Lifetime = 0.43f,
        Cooldown = 6,
        Resource = "vigor",
        Cost = 45,
        Use = new() { Target = ActiveAbilityTargetMode.Self },
        Binding = new() { Anchor = AbilityAnchor.Source, Follow = true },
        Body = new() {
            Effector = "hand.right",
            WeaponForm = "warhammer",
            Grip = "grip",
            StopMovement = true,
            ReleaseAt = 0.12f,
            ActiveFrom = 0.16f,
            ActiveUntil = 0.26f,
            Impact = new() { Targets = SkillUseTargetRelation.Self, DamageScale = 0 },
            Construction = new() {
                Parts = [
                    new() { Id = "hand.right", Part = "hand.right" },
                    new() { Id = "weapon", Subject = BodyPartSubject.Held, Part = "item" }
                ],
                Relations = [
                    new() {
                        Id = "hold",
                        Kind = BodyRelationKind.Grip,
                        From = "hand.right",
                        To = "weapon",
                        FromAnchor = "grip",
                        ToAnchor = "grip",
                        FromMarker = "start",
                        UntilMarker = "end"
                    }
                ]
            },
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.2f, 0.21f, 0.52f], Rotation = [20, -13, 11] },
                new() {
                    Id = "raise",
                    At = 0.11f,
                    Hand = [0.16f, 0.18f, 0.86f],
                    Torso = [-0.07f, 0, -0.035f],
                    Turn = -9,
                    Rotation = [-38, -12, 6]
                },
                new() {
                    Id = "drive",
                    At = 0.18f,
                    Hand = [0.37f, 0.11f, 0.46f],
                    Torso = [0.12f, 0, -0.11f],
                    Turn = 8,
                    Rotation = [72, 4, -4]
                },
                new() {
                    At = 0.238f,
                    Hand = [0.35f, 0.09f, 0.42f],
                    Torso = [0.1f, 0, -0.13f],
                    Turn = 12,
                    Rotation = [94, 13, -10]
                },
                new() { At = 0.33f, Hand = [0.24f, 0.16f, 0.61f], Torso = [0.04f, 0, -0.05f], Turn = 6, Rotation = [48, 4, -4] },
                new() { Id = "rest", At = 0.43f, Hand = [0.2f, 0.21f, 0.52f], Rotation = [20, -13, 11] }
            ]
        },
        Root = new() {
            Id = "burst",
            Form = "rift_burst",
            Matter = "earth",
            Surface = "stone",
            Scale = 1.1f,
            AppearAt = 0.18f,
            ActiveFrom = 0.18f,
            ActiveUntil = 0.184f,
            ContactActorCenter = true,
            GroundActorsOnly = true,
            BodyWindow = true,
            BorrowedWeaponDamage = true,
            ContactGroup = "body",
            Contact = new() { Mode = ConstructionContactMode.Pulse, Interval = 0.18f, MaximumPerTarget = 1 },
            Impact = new() {
                Targets = SkillUseTargetRelation.Hostile,
                DamageScale = 0.65f,
                Impulse = [1.3f, 0, 0],
                SlideSeconds = 0.16f,
                Origin = ConstructionForceOrigin.Shape,
                ForceAfterDamage = true,
                Statuses = [
                    new() {
                        Id = "Stagger",
                        Duration = 0.35f,
                        Application = ConstructionStatusApplication.Refresh,
                        AfterDamage = true
                    }
                ]
            },
            Operations = [new() { Kind = ConstructionOperationKind.Animate, Clip = "dissolve", At = 0.18f, Seconds = 0.25f }]
        }
    };

    /// <summary>苍穹坠击。</summary>
    internal static AbilityDefinition KnightSkyfallStrike() => new() {
        Version = 1,
        Id = "Cultiway.KnightTechnique.SkyfallStrike",
        Name = "苍穹坠击",
        Lifetime = 0.86f,
        Cooldown = 10,
        Resource = "vigor",
        Cost = 360,
        TargetRange = 9,
        Use = new() { Target = ActiveAbilityTargetMode.ObjectOrPoint, Channels = ActiveAbilityChannel.Combat },
        Binding = new() { Anchor = AbilityAnchor.Source, Follow = true },
        Body = new() {
            ActorAction = "SpearSkyfall",
            Effector = "hand.right",
            WeaponForm = "spear",
            Grip = "grip",
            StopMovement = true,
            ReleaseAt = 0.16f,
            ActiveFrom = 0.62f,
            ActiveUntil = 0.69f,
            Impact = new() { Targets = SkillUseTargetRelation.Self, DamageScale = 0 },
            Stages = [new() { Id = "landing", From = 0.62f, Until = 0.69f }],
            Construction = new() {
                Parts = [
                    new() { Id = "hand.right", Part = "hand.right" },
                    new() { Id = "spear", Subject = BodyPartSubject.Held, Part = "item" }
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
                    }
                ],
                FootworkTargetDistance = 9,
                RiseInWorldUnits = true,
                Footwork = new() {
                    Space = ConstructionPathSpace.Local,
                    Forward = null,
                    Keys = [
                        new() { At = 0, Point = [0, 0, 0] },
                        new() { At = 0.16f, Point = [0, 0, 0] },
                        new() { At = 0.29f, Point = [0.25f, 0, 0] },
                        new() { At = 0.4f, Point = [0.5f, 0, 0] },
                        new() { At = 0.53f, Point = [0.78f, 0, 0] },
                        new() { At = 0.64f, Point = [1, 0, 0] },
                        new() { At = 0.86f, Point = [1, 0, 0] }
                    ]
                }
            },
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.22f, 0.22f, 0.56f], Rotation = [5, -25, 10], Support = new() {  } },
                new() {
                    Id = "burden",
                    At = 0.09f,
                    Hand = [0.11f, 0.22f, 0.59f],
                    Torso = [-0.06f, 0.01f, -0.137f],
                    Turn = -9,
                    Rotation = [-12, -31, 13],
                    Support = new() {  }
                },
                new() {
                    Id = "takeoff",
                    At = 0.16f,
                    Hand = [0.22f, 0.16f, 0.75f],
                    Torso = [0.06f, 0, -0.044f],
                    Rotation = [-29, -23, 9],
                    Support = new() {  }
                },
                new() {
                    At = 0.29f,
                    Hand = [0.24f, 0.13f, 0.81f],
                    Torso = [0.06f, 0.01f, -0.025f],
                    Turn = 5,
                    Rotation = [-39, -10, 5],
                    Support = new() { Rise = 2.35f, LeftFoot = [0.14f, -0.11f, 0.12f], RightFoot = [-0.12f, 0.11f, 0.08f] }
                },
                new() {
                    Id = "crest",
                    At = 0.4f,
                    Hand = [0.2f, 0.17f, 0.76f],
                    Torso = [0.037f, 0.01f, -0.06f],
                    Turn = 8,
                    Rotation = [-22, -7, 5],
                    Support = new() { Rise = 3.35f, LeftFoot = [0.21f, -0.11f, 0.13f], RightFoot = [-0.14f, 0.11f, 0.125f] }
                },
                new() {
                    At = 0.53f,
                    Hand = [0.26f, 0.12f, 0.68f],
                    Torso = [0.094f, 0.012f, -0.06f],
                    Turn = 14,
                    Rotation = [33, -8, -6],
                    Support = new() { Rise = 2.4f, LeftFoot = [0.16f, -0.11f, 0.038f], RightFoot = [-0.08f, 0.11f, 0.06f] }
                },
                new() {
                    Id = "land",
                    At = 0.64f,
                    Hand = [0.38f, 0.1f, 0.47f],
                    Torso = [0.13f, 0, -0.155f],
                    Turn = 10,
                    Rotation = [80, -2, -9],
                    Support = new() {  }
                },
                new() {
                    At = 0.72f,
                    Hand = [0.34f, 0.13f, 0.48f],
                    Torso = [0.087f, 0, -0.12f],
                    Turn = 8,
                    Rotation = [61, -6, -7],
                    Support = new() {  }
                },
                new() { Id = "rest", At = 0.86f, Hand = [0.22f, 0.22f, 0.56f], Rotation = [5, -25, 10], Support = new() {  } }
            ]
        },
        Root = new() {
            Id = "landing",
            Form = "pivot",
            ContactRole = ConstructionContactRole.Decoration,
            Children = [
                new() {
                    Id = "pointed",
                    Form = "purification_surge",
                    Matter = "physical",
                    Surface = "bronze",
                    Scale = 0.48f,
                    AppearAt = 0.64f,
                    ActiveFrom = 0.64f,
                    ActiveUntil = 0.644f,
                    BodyWindow = true,
                    GroundedBodyRequired = true,
                    ContactActorCenter = true,
                    GroundCircleAddsTargetSize = true,
                    GroundActorsOnly = true,
                    BorrowedWeaponDamage = true,
                    ContactGroup = "body",
                    Contact = new() { Mode = ConstructionContactMode.Pulse, Interval = 0.64f, MaximumPerTarget = 1 },
                    Impact = new() { Targets = SkillUseTargetRelation.Hostile, SelectedTargetOnly = true, DamageScale = 1.6f },
                    Operations = [new() { Kind = ConstructionOperationKind.Animate, Clip = "dissolve", At = 0.64f, Seconds = 0.12f }]
                },
                new() {
                    Id = "shock",
                    Scale = 1.5f,
                    Form = "rift_burst",
                    Matter = "earth",
                    Surface = "stone",
                    AppearAt = 0.64f,
                    ActiveFrom = 0.64f,
                    ActiveUntil = 0.644f,
                    BodyWindow = true,
                    GroundedBodyRequired = true,
                    ContactActorCenter = true,
                    GroundActorsOnly = true,
                    BorrowedWeaponDamage = true,
                    ContactGroup = "body",
                    Contact = new() { Mode = ConstructionContactMode.Pulse, Interval = 0.64f, MaximumPerTarget = 1 },
                    Impact = new() {
                        Targets = SkillUseTargetRelation.Hostile,
                        DamageScale = 0.45f,
                        Impulse = [1, 0, 0],
                        SlideSeconds = 0.18f,
                        Origin = ConstructionForceOrigin.Shape,
                        ForceAfterDamage = true
                    },
                    Operations = [new() { Kind = ConstructionOperationKind.Animate, Clip = "dissolve", At = 0.64f, Seconds = 0.22f }]
                }
            ]
        }
    };

    /// <summary>贯阵刺。</summary>
    internal static AbilityDefinition KnightSpearBreach() => new() {
        Version = 1,
        Id = "Cultiway.KnightTechnique.SpearBreach",
        Name = "贯阵刺",
        Lifetime = 0.72f,
        Cooldown = 0,
        Resource = "vigor",
        Cost = 0,
        Power = 1,
        TargetRange = 7,
        Use = new() { Target = ActiveAbilityTargetMode.Object, Channels = ActiveAbilityChannel.Combat },
        Impact = new() {
            Targets = SkillUseTargetRelation.Hostile,
            DamageScale = 1.25f,
            Impulse = [2.05f, 0, 0],
            ForceAfterDamage = true,
            StaggerSeconds = 0.18f,
            SlideSeconds = 0.16f
        },
        Body = new() {
            Effector = "hand.right",
            WeaponForm = "spear",
            WeaponObstacle = true,
            GroundActorsOnly = true,
            StopMovement = true,
            ReleaseAt = 0.096f,
            ActiveFrom = 0.096f,
            ActiveUntil = 0.588f,
            Stages = [new() { Id = "advance", From = 0.096f, Until = 0.588f }],
            Contact = new() { Mode = ConstructionContactMode.Once, MaximumTotal = 10 },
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
                    new() { Id = "point", Kind = BodyRelationKind.Touch, From = "spear", To = "target", FromAnchor = "tip" }
                ],
                FootworkTargetDistance = 7,
                Footwork = new() {
                    Space = ConstructionPathSpace.Local,
                    Forward = null,
                    Keys = [
                        new() { At = 0, Point = [0, 0, 0] },
                        new() { At = 0.096f, Point = [0, 0, 0] },
                        new() { At = 0.2f, Point = [0.16f, 0, 0] },
                        new() { At = 0.352f, Point = [0.56f, 0, 0] },
                        new() { At = 0.512f, Point = [1.02f, 0, 0] },
                        new() { At = 0.588f, Point = [1.17f, 0, 0] },
                        new() { At = 0.72f, Point = [1.17f, 0, 0] }
                    ]
                }
            },
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.18f, 0.25f, 0.61f], Rotation = [-9, -17, 5], Support = new() {  } },
                new() {
                    Id = "coil",
                    At = 0.064f,
                    Hand = [0.1f, 0.23f, 0.6f],
                    Torso = [-0.06f, 0.01f, -0.105f],
                    Turn = -13,
                    Rotation = [-4, -9, 3],
                    Support = new() {  }
                },
                new() {
                    Id = "launch",
                    At = 0.096f,
                    Hand = [0.35f, 0.13f, 0.59f],
                    Torso = [0.07f, -0.01f, -0.066f],
                    Turn = 6,
                    Rotation = [0, -3, 0],
                    Support = new() { LeftFoot = [0.15f, -0.11f, 0.028f], RightFoot = [-0.155f, 0.11f, 0.054f] }
                },
                new() {
                    At = 0.224f,
                    Hand = [0.41f, 0.11f, 0.59f],
                    Torso = [0.1f, -0.012f, -0.076f],
                    Turn = 11,
                    Rotation = [0, -2, 0],
                    Support = new() { LeftFoot = [-0.11f, -0.11f, 0.065f], RightFoot = [0.13f, 0.11f, 0.012f] }
                },
                new() {
                    At = 0.344f,
                    Hand = [0.43f, 0.1f, 0.59f],
                    Torso = [0.1f, -0.012f, -0.069f],
                    Turn = 13,
                    Rotation = [0, -2, 0],
                    Support = new() { LeftFoot = [0.14f, -0.11f, 0.012f], RightFoot = [-0.12f, 0.11f, 0.066f] }
                },
                new() {
                    At = 0.48f,
                    Hand = [0.43f, 0.1f, 0.59f],
                    Torso = [0.095f, -0.012f, -0.075f],
                    Turn = 11,
                    Rotation = [0, -2, 0],
                    Support = new() { LeftFoot = [-0.1f, -0.11f, 0.061f], RightFoot = [0.14f, 0.11f, 0.013f] }
                },
                new() {
                    At = 0.588f,
                    Hand = [0.4f, 0.12f, 0.58f],
                    Torso = [0.082f, -0.01f, -0.09f],
                    Turn = 7,
                    Rotation = [0, -2, 0],
                    Support = new() { LeftFoot = [0.13f, -0.11f, 0.018f], RightFoot = [-0.13f, 0.11f, 0.012f] }
                },
                new() {
                    Id = "brake",
                    At = 0.616f,
                    Hand = [0.29f, 0.16f, 0.57f],
                    Torso = [0.031f, -0.01f, -0.105f],
                    Rotation = [-4, -6, 2],
                    Support = new() {  }
                },
                new() { Id = "rest", At = 0.72f, Hand = [0.18f, 0.25f, 0.61f], Rotation = [-9, -17, 5], Support = new() {  } }
            ],
            Responses = [new() { Result = BodyActionResult.Blocked, RecoverFrom = "rest", Seconds = 0.11f }],
            ActorAction = "SpearBreach"
        }
    };

    /// <summary>落地震枪。</summary>
    internal static AbilityDefinition KnightSpearGroundbreak() => new() {
        Version = 1,
        Id = "Cultiway.KnightTechnique.SpearGroundbreak",
        Name = "落地震枪",
        Lifetime = 0.59f,
        Cooldown = 0,
        Resource = "vigor",
        Cost = 0,
        TargetRange = 3.3f,
        Use = new() { Target = ActiveAbilityTargetMode.Object, Channels = ActiveAbilityChannel.Combat },
        Binding = new() { Anchor = AbilityAnchor.Source, Follow = true },
        Body = new() {
            Effector = "hand.right",
            MotionAnchor = "butt",
            WeaponForm = "spear",
            Grip = "grip",
            StopMovement = true,
            ReleaseAt = 0.095f,
            ActiveFrom = 0.35f,
            ActiveUntil = 0.52f,
            Impact = new() { Targets = SkillUseTargetRelation.Self, DamageScale = 0 },
            Stages = [new() { Id = "landing", From = 0.35f, Until = 0.52f }],
            Construction = new() {
                Parts = [
                    new() { Id = "hand.right", Part = "hand.right" },
                    new() { Id = "spear", Subject = BodyPartSubject.Held, Part = "item" }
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
                    }
                ],
                FootworkTargetDistance = 2.6f,
                RiseInWorldUnits = true,
                Footwork = new() {
                    Space = ConstructionPathSpace.Local,
                    Forward = null,
                    Keys = [
                        new() { At = 0, Point = [0, 0, 0] },
                        new() { At = 0.095f, Point = [0, 0, 0] },
                        new() { At = 0.2f, Point = [0.19f, 0, 0] },
                        new() { At = 0.35f, Point = [0.43f, 0, 0] },
                        new() { At = 0.58f, Point = [0.43f, 0, 0] }
                    ]
                }
            },
            Keys = [
                new() { At = 0, Hand = [0.21f, 0.2f, 0.56f], Rotation = [4, -22, 0], Support = new() {  } },
                new() { At = 0.095f, Hand = [0.19f, 0.13f, 0.71f], Rotation = [-36, -9, 0], Support = new() {  } },
                new() { At = 0.19f, Hand = [0.17f, 0.1f, 0.76f], Rotation = [-43, -8, 0], Support = new() { Rise = 0.9f } },
                new() { At = 0.26f, Hand = [0.24f, 0.07f, 0.71f], Rotation = [-61, 0, 0], Support = new() { Rise = 0.63f } },
                new() { At = 0.35f, Hand = [0.32f, 0.03f, 0.46f], Rotation = [-84, 0, 0], Support = new() {  } },
                new() { At = 0.42f, Hand = [0.29f, 0.06f, 0.46f], Rotation = [-72, 0, 0], Support = new() {  } },
                new() { At = 0.58f, Hand = [0.2f, 0.18f, 0.58f], Rotation = [13, -18, 0], Support = new() {  } }
            ],
            ActorAction = "SpearSlam",
            WeaponObstacle = true
        },
        Root = new() {
            Id = "landing",
            Form = "pivot",
            ContactRole = ConstructionContactRole.Decoration,
            Children = [
                new() {
                    Id = "shock",
                    Form = "rift_burst",
                    Matter = "earth",
                    Surface = "stone",
                    AppearAt = 0.368f,
                    ActiveFrom = 0.368f,
                    ActiveUntil = 0.4f,
                    BodyWindow = true,
                    GroundedBodyRequired = true,
                    ContactActorCenter = true,
                    GroundActorsOnly = true,
                    BorrowedWeaponDamage = true,
                    ContactGroup = "body",
                    Contact = new() { Mode = ConstructionContactMode.Pulse, Interval = 0.368f, MaximumPerTarget = 1, MaximumTotal = 18 },
                    Impact = new() {
                        Targets = SkillUseTargetRelation.Hostile,
                        DamageScale = 1.29f,
                        Impulse = [3.5f, 0, 0],
                        ForceAfterDamage = true,
                        StaggerSeconds = 0.18f,
                        SlideSeconds = 0.16f,
                        Origin = ConstructionForceOrigin.Shape
                    },
                    Operations = [new() { Kind = ConstructionOperationKind.Animate, Clip = "dissolve", At = 0.368f, Seconds = 0.24f }],
                    Scale = 1.7f
                }
            ]
        },
        Power = 1
    };

    /// <summary>挑飞追刺。</summary>
    internal static AbilityDefinition KnightSpearPursuit() => new() {
        Version = 1,
        Id = "Cultiway.KnightTechnique.SpearPursuit",
        Name = "挑飞追刺",
        Revision = 1,
        Lifetime = 0.75f,
        Cooldown = 0,
        Resource = "vigor",
        Cost = 0,
        Power = 1,
        Body = new() {
            ActorAction = "SpearLift",
            Effector = "hand.right",
            WeaponForm = "spear",
            WeaponObstacle = true,
            Grip = "grip",
            ReleaseAt = 0.095f,
            ActiveFrom = 0.115f,
            ActiveUntil = 0.505f,
            RequireLiftAt = 0.274f,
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
                        ToAnchor = "grip",
                        FromMarker = "start",
                        UntilMarker = "end"
                    },
                    new() {
                        Id = "hook",
                        Kind = BodyRelationKind.Touch,
                        From = "spear",
                        To = "target",
                        FromAnchor = "shaft",
                        FromMarker = "hook",
                        UntilMarker = "lifted"
                    },
                    new() {
                        Id = "pierce",
                        Kind = BodyRelationKind.Touch,
                        From = "spear",
                        To = "target",
                        FromAnchor = "tip",
                        FromMarker = "chase",
                        UntilMarker = "thrust"
                    }
                ],
                FootworkTargetDistance = 2.7f,
                RiseInWorldUnits = true,
                Footwork = new() {
                    Space = ConstructionPathSpace.Local,
                    Forward = null,
                    Keys = [
                        new() { At = 0, Point = [0, 0, 0] },
                        new() { At = 0.07f, Point = [0, 0, 0] },
                        new() { At = 0.173f, Point = [0.15f, 0, 0] },
                        new() { At = 0.245f, Point = [0.19f, 0, 0] },
                        new() { At = 0.34f, Point = [0.275f, 0, 0] },
                        new() { At = 0.46f, Point = [0.58f, 0, 0] },
                        new() { At = 0.59f, Point = [0.75f, 0, 0] },
                        new() { At = 0.69f, Point = [0.83f, 0, 0] }
                    ]
                }
            },
            Keys = [
                new() { At = 0, Hand = [0.19f, 0.15f, 0.53f], Rotation = [10, -17, 0], Support = new() {  } },
                new() { At = 0.09f, Hand = [0.29f, 0.07f, 0.47f], Rotation = [24, -4, 0], Support = new() {  } },
                new() { Id = "hook", At = 0.115f, Hand = [0.36f, 0.04f, 0.51f], Rotation = [13, 0, 0], Support = new() {  } },
                new() { At = 0.175f, Hand = [0.42f, 0, 0.59f], Rotation = [-16, 0, 0], Support = new() {  } },
                new() { Id = "lifted", At = 0.245f, Hand = [0.36f, 0.02f, 0.75f], Rotation = [-29, 0, 0], Support = new() {  } },
                new() { At = 0.275f, Hand = [0.18f, 0.08f, 0.72f], Rotation = [-28, -4, 0], Support = new() {  } },
                new() { At = 0.32f, Hand = [0.11f, 0.12f, 0.63f], Rotation = [-14, -12, 0], Support = new() { Rise = 0.32f } },
                new() {
                    Id = "chase",
                    At = 0.34f,
                    Hand = [0.115f, 0.07f, 0.57f],
                    Rotation = [-9, 0, 0],
                    Support = new() { Rise = 0.55f }
                },
                new() { At = 0.41f, Hand = [0.48f, 0.035f, 0.58f], Rotation = [-16, 0, 0], Support = new() { Rise = 0.94f } },
                new() {
                    Id = "thrust",
                    At = 0.505f,
                    Hand = [0.51f, 0.04f, 0.61f],
                    Rotation = [1, 0, 0],
                    Support = new() { Rise = 0.77f }
                },
                new() { At = 0.59f, Hand = [0.32f, 0.07f, 0.68f], Rotation = [42, 0, 0], Support = new() { Rise = 0.58f } },
                new() {
                    Id = "land-recover",
                    At = 0.69f,
                    Hand = [0.25f, 0.14f, 0.5f],
                    Rotation = [50, -4, 0],
                    Support = new() {  }
                },
                new() { At = 0.75f, Hand = [0.18f, 0.18f, 0.57f], Rotation = [16, -21, 0], Support = new() {  } }
            ],
            Responses = [
                new() { Result = BodyActionResult.Blocked, RecoverFrom = "land-recover", Seconds = 0.17f },
                new() { Result = BodyActionResult.Missed, RecoverFrom = "land-recover", Seconds = 0.16f }
            ],
            Stages = [
                new() {
                    Id = "lift",
                    From = 0.115f,
                    Until = 0.245f,
                    ActorAction = "SpearLift",
                    Impact = new() {
                        Targets = SkillUseTargetRelation.Hostile,
                        DamageScale = 0.27f,
                        // 先向上挑，留出追枪时的横向接触距离。
                        Impulse = [2.15f, 0, 5.5f],
                        ForceAfterDamage = true,
                        StaggerSeconds = 0.18f,
                        SelectedTargetOnly = true
                    }
                },
                new() {
                    Id = "air-thrust",
                    From = 0.34f,
                    Until = 0.505f,
                    ActorAction = "SpearAirThrust",
                    Impact = new() {
                        Targets = SkillUseTargetRelation.Hostile,
                        DamageScale = 1.45f,
                        Impulse = [1.4f, 0, -3.7f],
                        ForceAfterDamage = true,
                        StaggerSeconds = 0.18f,
                        SelectedTargetOnly = true
                    }
                }
            ],
            StopMovement = true
        },
        TargetRange = 2.7f,
        Use = new() { Target = ActiveAbilityTargetMode.Object, Channels = ActiveAbilityChannel.Combat }
    };

    /// <summary>回马枪。</summary>
    internal static AbilityDefinition KnightSpearRidingReturn() => new() {
        Version = 1,
        Id = "Cultiway.KnightTechnique.SpearRidingReturn",
        Name = "回马枪",
        Revision = 1,
        Lifetime = 0.636f,
        Cooldown = 0,
        Resource = "vigor",
        Cost = 0,
        Power = 1,
        Body = new() {
            ActorAction = "SpearReturn",
            Effector = "hand.right",
            WeaponForm = "spear",
            WeaponObstacle = true,
            Grip = "forward",
            SlideGrip = "grip",
            ReleaseAt = 0.174f,
            ActiveFrom = 0.21f,
            ActiveUntil = 0.3f,
            ImpactRecoil = 0.055f,
            RecoilSeconds = 0.105f,
            Contact = new() { Mode = ConstructionContactMode.Once },
            Impact = new() {
                Targets = SkillUseTargetRelation.Hostile,
                DamageScale = 1.52f,
                Impulse = [2.8f, 0, 0],
                ForceAfterDamage = true,
                StaggerSeconds = 0.18f,
                SlideSeconds = 0.16f
            },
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
                ],
                FootworkTargetDistance = 4,
                Footwork = new() {
                    Space = ConstructionPathSpace.Local,
                    Forward = null,
                    Keys = [
                        new() { At = 0, Point = [0, 0, 0] },
                        new() { At = 0.075f, Point = [-0.13f, -0.26f, 0] },
                        new() { At = 0.151f, Point = [0.03f, -0.35f, 0] },
                        new() { At = 0.223f, Point = [0.3f, -0.15f, 0] },
                        new() { At = 0.38f, Point = [0.57f, -0.1f, 0] }
                    ]
                }
            },
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.18f, 0.25f, 0.61f], Rotation = [-52, 120, 7], Support = new() {  } },
                new() {
                    Id = "gather",
                    At = 0.084f,
                    Hand = [0.12f, 0.24f, 0.64f],
                    Torso = [-0.03f, 0.021f, -0.025f],
                    Turn = -12,
                    GripSlide = 0.28f,
                    Rotation = [-34, 100, 6],
                    Support = new() { LeftFoot = [0.14f, -0.11f, 0.06f], RightFoot = [-0.155f, 0.11f, 0.035f] }
                },
                new() {
                    Id = "rear",
                    At = 0.168f,
                    Hand = [0.06f, 0.22f, 0.6f],
                    Torso = [-0.064f, 0.016f, -0.055f],
                    Turn = -22,
                    GripSlide = 0.03f,
                    Rotation = [-24, 65, 4],
                    Support = new() { LeftFoot = [0.12f, -0.11f, 0.026f], RightFoot = [-0.1f, 0.11f, 0.065f] }
                },
                new() {
                    At = 0.21f,
                    Hand = [0.26f, 0.14f, 0.6f],
                    Torso = [0.014f, -0.009f, -0.036f],
                    Turn = 1,
                    GripSlide = 1,
                    Rotation = [-2, 18, 1],
                    Support = new() { LeftFoot = [-0.1f, -0.11f, 0.065f], RightFoot = [0.13f, 0.11f, 0.025f] }
                },
                new() {
                    Id = "point",
                    At = 0.258f,
                    Hand = [0.53f, 0.09f, 0.6f],
                    Torso = [0.096f, -0.016f, -0.04f],
                    Turn = 17,
                    GripSlide = 1,
                    Rotation = [0, 0, 0],
                    Support = new() { LeftFoot = [0.11f, -0.11f, 0.027f], RightFoot = [-0.095f, 0.11f, 0.055f] }
                },
                new() {
                    At = 0.306f,
                    Hand = [0.47f, 0.103f, 0.599f],
                    Torso = [0.081f, -0.01f, -0.036f],
                    Turn = 15,
                    GripSlide = 1,
                    Rotation = [1, -3, 2],
                    Support = new() { LeftFoot = [-0.09f, -0.11f, 0.035f], RightFoot = [0.085f, 0.11f, 0.027f] }
                },
                new() {
                    Id = "withdraw",
                    At = 0.438f,
                    Hand = [0.23f, 0.19f, 0.62f],
                    Torso = [0.032f, 0.002f, -0.018f],
                    Turn = 6,
                    GripSlide = 0.42f,
                    Rotation = [-31, -24, 4],
                    Support = new() {  }
                },
                new() { Id = "rest", At = 0.636f, Hand = [0.18f, 0.25f, 0.61f], Rotation = [-52, -39, 7], Support = new() {  } }
            ],
            Responses = [new() { Result = BodyActionResult.Blocked, RecoverFrom = "withdraw", Seconds = 0.13f }],
            StopMovement = true
        },
        TargetRange = 4,
        Use = new() { Target = ActiveAbilityTargetMode.Object, Channels = ActiveAbilityChannel.Combat }
    };

    /// <summary>旋身横扫。</summary>
    internal static AbilityDefinition KnightSpearWheel() => new() {
        Version = 1,
        Id = "Cultiway.KnightTechnique.SpearWheel",
        Name = "旋身横扫",
        Revision = 1,
        Lifetime = 0.6664f,
        Cooldown = 0,
        Resource = "vigor",
        Cost = 0,
        Power = 1,
        Body = new() {
            Effector = "hand.right",
            WeaponForm = "spear",
            WeaponObstacle = true,
            Grip = "grip",
            ReleaseAt = 0.145f,
            ActiveFrom = 0.153f,
            ActiveUntil = 0.418f,
            Stages = [new() { Id = "sweep", From = 0.153f, Until = 0.418f }],
            ImpactRecoil = 0.067f,
            RecoilSeconds = 0.12f,
            Contact = new() { Mode = ConstructionContactMode.Once, MaximumTotal = 12 },
            Impact = new() {
                Targets = SkillUseTargetRelation.Hostile,
                DamageScale = 1.34f,
                Impulse = [3.1f, 0, 0],
                ForceAfterDamage = true,
                StaggerSeconds = 0.18f,
                SlideSeconds = 0.16f
            },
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
                    new() { Id = "sweep", Kind = BodyRelationKind.Touch, From = "spear", To = "target", FromAnchor = "shaft" },
                    new() { Id = "edge", Kind = BodyRelationKind.Touch, From = "spear", To = "target", FromAnchor = "tip" }
                ],
                FootworkTargetDistance = 2.7f,
                Footwork = new() {
                    Space = ConstructionPathSpace.Local,
                    Forward = null,
                    Keys = [
                        new() { At = 0, Point = [0, 0, 0] },
                        new() { At = 0.122f, Point = [0, 0, 0] },
                        new() { At = 0.29f, Point = [0.3f, 0.42f, 0] },
                        new() { At = 0.4f, Point = [0.28f, 0.76f, 0] },
                        new() { At = 0.51f, Point = [0.22f, 0.92f, 0] }
                    ]
                }
            },
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.18f, 0.25f, 0.61f], Rotation = [-12, -64, 7], Support = new() {  } },
                new() {
                    Id = "coil",
                    At = 0.1512f,
                    Hand = [0.15f, 0.32f, 0.56f],
                    Torso = [-0.045f, 0.029f, -0.052f],
                    Turn = -30,
                    Rotation = [-6, -111, 13],
                    Support = new() {  }
                },
                new() {
                    At = 0.224f,
                    Hand = [0.33f, 0.24f, 0.55f],
                    Torso = [0.025f, 0.022f, -0.059f],
                    Turn = -13,
                    Rotation = [-5, -72, 12],
                    Support = new() { LeftFoot = [0.12f, -0.14f, 0.06f] }
                },
                new() {
                    Id = "cross",
                    At = 0.2744f,
                    Hand = [0.46f, 0.045f, 0.55f],
                    Torso = [0.07f, -0.018f, -0.05f],
                    Turn = 14,
                    Rotation = [0, -28, 8],
                    Support = new() { RightFoot = [0.06f, 0.19f, 0.05f] }
                },
                new() {
                    At = 0.3192f,
                    Hand = [0.365f, -0.12f, 0.58f],
                    Torso = [0.049f, -0.035f, -0.052f],
                    Turn = 35,
                    Rotation = [2, 34, -5],
                    Support = new() { LeftFoot = [0.1f, -0.03f, 0.05f] }
                },
                new() {
                    Id = "through",
                    At = 0.364f,
                    Hand = [0.245f, -0.19f, 0.62f],
                    Torso = [0.026f, -0.05f, -0.044f],
                    Turn = 44,
                    Rotation = [0, 84, -13],
                    Support = new() { RightFoot = [0, 0.17f, 0.05f] }
                },
                new() {
                    Id = "withdraw",
                    At = 0.4648f,
                    Hand = [0.23f, 0.03f, 0.65f],
                    Torso = [0.018f, -0.008f, -0.025f],
                    Turn = 19,
                    Rotation = [-8, 110, -5],
                    Support = new() { LeftFoot = [0, -0.14f, 0.035f] }
                },
                new() { Id = "rest", At = 0.6664f, Hand = [0.18f, 0.25f, 0.61f], Rotation = [-12, 45, 7], Support = new() {  } }
            ],
            Responses = [new() { Result = BodyActionResult.Blocked, RecoverFrom = "withdraw", Seconds = 0.04f }],
            ActorAction = "SpearWheel",
            StopMovement = true
        },
        TargetRange = 2.7f,
        Use = new() { Target = ActiveAbilityTargetMode.Object, Channels = ActiveAbilityChannel.Combat }
    };
}
