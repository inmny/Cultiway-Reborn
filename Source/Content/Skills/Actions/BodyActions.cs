using System;
using System.Collections.Generic;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Usage;

namespace Cultiway.Content.Skills;

/// <summary>每次为动作编辑和编译提供独立的部位、阶段和关键帧。</summary>
internal static partial class MartialActions
{
    private static readonly Dictionary<string, Func<AbilityDefinition>> Factories = new(StringComparer.Ordinal)
    {
        ["angled-retreat"] = AngledRetreat,
        ["beast-horn-thrust"] = BeastHornThrust,
        ["beast-pounce"] = BeastPounce,
        ["beast-tail-sweep"] = BeastTailSweep,
        ["beast-wing-cut"] = BeastWingCut,
        ["bounding-step"] = BoundingStep,
        ["charging-shoulder"] = ChargingShoulder,
        ["folded-elbow"] = FoldedElbow,
        ["heavy-hammer-drop"] = HeavyHammerDrop,
        ["knight-armor-piercing-thrust"] = KnightArmorPiercingThrust,
        ["knight-committed-strike"] = KnightCommittedStrike,
        ["knight-counter-stance"] = KnightCounterStance,
        ["knight-formation-charge"] = KnightFormationCharge,
        ["knight-guard-stance"] = KnightGuardStance,
        ["knight-guardian-bulwark"] = KnightGuardianBulwark,
        ["knight-legendary-flurry"] = KnightLegendaryFlurry,
        ["knight-repulse"] = KnightRepulse,
        ["knight-skyfall-strike"] = KnightSkyfallStrike,
        ["knight-spear-breach"] = KnightSpearBreach,
        ["knight-spear-groundbreak"] = KnightSpearGroundbreak,
        ["knight-spear-pursuit"] = KnightSpearPursuit,
        ["knight-spear-riding-return"] = KnightSpearRidingReturn,
        ["knight-spear-wheel"] = KnightSpearWheel,
        ["long-spear-deflect"] = LongSpearDeflect,
        ["long-spear-sweep"] = LongSpearSweep,
        ["long-spear-thrust"] = LongSpearThrust,
        ["low-sweep"] = LowSweep,
        ["palm-push"] = PalmPush,
        ["palm-strike-motion"] = PalmStrikeMotion,
        ["palm-strike"] = PalmStrike,
        ["palm-yield"] = PalmYield,
        ["pressing-throw"] = PressingThrow,
        ["rising-knee"] = RisingKnee,
        ["shield-guard"] = ShieldGuard,
        ["short-blade-cut"] = ShortBladeCut,
        ["short-blade-sweep"] = ShortBladeSweep,
        ["short-blade-thrust"] = ShortBladeThrust,
        ["shoulder-drive"] = ShoulderDrive,
        ["straight-punch"] = StraightPunch,
        ["sweeping-palm"] = SweepingPalm,
        ["sword-thrust"] = SwordThrust,
        ["turning-throw"] = TurningThrow,
        ["foxfire-breath"] = FoxfireBreath
    };

    internal static IEnumerable<string> Keys => Factories.Keys;

    internal static AbilityDefinition Create(string key) => Factories.TryGetValue(key, out var factory)
        ? factory() : throw new ArgumentException("未登记的动作 " + key, nameof(key));

    /// <summary>斜撤转身。</summary>
    internal static AbilityDefinition AngledRetreat() => new() {
        Version = 1,
        Id = "Cultiway.Body.AngledRetreat",
        Name = "斜撤转身",
        Lifetime = 1.04f,
        Cooldown = 1.5f,
        Resource = "stamina",
        Cost = 3,
        TargetRange = 4,
        Use = new() { Target = ActiveAbilityTargetMode.Point },
        Body = new() {
            Effector = "lead",
            ReleaseAt = 0.17f,
            ActiveFrom = 0.17f,
            ActiveUntil = 0.81f,
            Impact = new() { DamageScale = 0 },
            Construction = new() {
                Parts = [new() { Id = "lead", Part = "shoulder.left" }],
                Footwork = new() {
                    Space = ConstructionPathSpace.Local,
                    Forward = null,
                    Keys = [
                        new() { At = 0, Point = [0, 0, 0] },
                        new() { At = 0.11f, Point = [0, 0, 0] },
                        new() { At = 0.35f, Point = [-0.24f, 0, 0] },
                        new() { At = 0.45f, Point = [-0.24f, 0, 0] },
                        new() { At = 0.72f, Point = [-0.24f, -0.29f, 0] },
                        new() { At = 1.04f, Point = [-0.24f, -0.29f, 0] }
                    ]
                }
            },
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.14f, -0.19f, 0.64f], Support = new() {  } },
                new() {
                    Id = "gather",
                    At = 0.12f,
                    Hand = [0.12f, -0.12f, 0.71f],
                    Torso = [-0.03f, 0.03f, -0.07f],
                    Support = new() { RightFoot = [-0.08f, 0.1f, 0.04f] }
                },
                new() {
                    Id = "recede",
                    At = 0.26f,
                    Hand = [0.21f, -0.11f, 0.72f],
                    Torso = [-0.055f, 0.025f, -0.065f],
                    Turn = 8,
                    Support = new() { RightFoot = [-0.1f, 0.1f, 0.084f] }
                },
                new() {
                    Id = "rear_plant",
                    At = 0.36f,
                    Hand = [0.18f, -0.15f, 0.7f],
                    Torso = [-0.02f, 0.015f, -0.075f],
                    Turn = 8,
                    Support = new() { RightFoot = [-0.09f, 0.1f, 0] }
                },
                new() {
                    Id = "sidestep",
                    At = 0.53f,
                    Hand = [0.12f, -0.22f, 0.65f],
                    Torso = [-0.015f, -0.045f, -0.07f],
                    Turn = 16,
                    Heading = 25,
                    Support = new() { LeftFoot = [0.06f, -0.13f, 0.088f], RightFoot = [-0.09f, 0.1f, 0] }
                },
                new() {
                    Id = "lateral_plant",
                    At = 0.72f,
                    Hand = [0.1f, -0.2f, 0.63f],
                    Torso = [0.015f, -0.055f, -0.08f],
                    Turn = 11,
                    Heading = 72,
                    Support = new() { RightFoot = [-0.09f, 0.1f, 0] }
                },
                new() {
                    Id = "bring_in",
                    At = 0.85f,
                    Hand = [0.13f, -0.18f, 0.64f],
                    Torso = [0.025f, -0.02f, -0.04f],
                    Heading = 78,
                    Support = new() { RightFoot = [-0.03f, 0.1f, 0.06f] }
                },
                new() { Id = "rest", At = 1.04f, Hand = [0.14f, -0.19f, 0.64f], Heading = 78, Support = new() {  } }
            ]
        }
    };

    /// <summary>越坎落步。</summary>
    internal static AbilityDefinition BoundingStep() => new() {
        Version = 1,
        Id = "Cultiway.Body.BoundingStep",
        Name = "越坎落步",
        Lifetime = 1.16f,
        Cooldown = 1.74f,
        Resource = "stamina",
        Cost = 6,
        TargetRange = 5,
        Use = new() { Target = ActiveAbilityTargetMode.Point },
        Body = new() {
            Effector = "lead",
            ReleaseAt = 0.22f,
            ActiveFrom = 0.22f,
            ActiveUntil = 0.92f,
            Impact = new() { DamageScale = 0 },
            Construction = new() {
                Parts = [new() { Id = "lead", Part = "shoulder.left" }],
                Footwork = new() {
                    Space = ConstructionPathSpace.Local,
                    Forward = null,
                    Keys = [
                        new() { At = 0, Point = [0, 0, 0] },
                        new() { At = 0.22f, Point = [0, 0, 0] },
                        new() { At = 0.42f, Point = [0.29f, 0, 0] },
                        new() { At = 0.67f, Point = [0.67f, 0, 0] },
                        new() { At = 0.84f, Point = [0.89f, 0, 0] },
                        new() { At = 1.16f, Point = [0.89f, 0, 0] }
                    ]
                }
            },
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.15f, -0.2f, 0.62f], Support = new() {  } },
                new() {
                    Id = "crouch",
                    At = 0.16f,
                    Hand = [-0.03f, -0.16f, 0.54f],
                    Torso = [-0.06f, 0, -0.15f],
                    Turn = 14,
                    Support = new() {  }
                },
                new() {
                    Id = "push",
                    At = 0.22f,
                    Hand = [0.11f, -0.18f, 0.75f],
                    Torso = [0.075f, 0, -0.04f],
                    Support = new() {  }
                },
                new() {
                    Id = "lift",
                    At = 0.34f,
                    Hand = [0.29f, -0.19f, 0.88f],
                    Torso = [0.085f, 0, -0.04f],
                    Turn = -12,
                    Support = new() { Rise = 0.28f, LeftFoot = [0.09f, -0.1f, 0.11f], RightFoot = [-0.09f, 0.1f, 0.05f] }
                },
                new() {
                    Id = "crest",
                    At = 0.49f,
                    Hand = [0.28f, -0.22f, 0.83f],
                    Torso = [0.055f, 0, -0.055f],
                    Turn = -19,
                    Support = new() { Rise = 0.43f, LeftFoot = [0.17f, -0.1f, 0.16f], RightFoot = [-0.15f, 0.1f, 0.1f] }
                },
                new() {
                    Id = "extend",
                    At = 0.7f,
                    Hand = [0.2f, -0.22f, 0.76f],
                    Torso = [0.038f, 0, -0.065f],
                    Turn = -11,
                    Support = new() { Rise = 0.22f, LeftFoot = [0.15f, -0.1f, 0.02f], RightFoot = [-0.08f, 0.1f, 0.09f] }
                },
                new() {
                    Id = "land",
                    At = 0.84f,
                    Hand = [0.16f, -0.22f, 0.66f],
                    Torso = [0.065f, 0, -0.15f],
                    Support = new() { RightFoot = [-0.04f, 0.1f, 0.04f] }
                },
                new() {
                    Id = "absorb",
                    At = 0.94f,
                    Hand = [0.09f, -0.2f, 0.57f],
                    Torso = [0.055f, 0, -0.17f],
                    Support = new() {  }
                },
                new() { Id = "rest", At = 1.16f, Hand = [0.15f, -0.2f, 0.62f], Support = new() {  } }
            ]
        }
    };

    /// <summary>沉步撞肩。</summary>
    internal static AbilityDefinition ChargingShoulder() => new() {
        Version = 1,
        Id = "Cultiway.Body.ChargingShoulder",
        Name = "沉步撞肩",
        Lifetime = 1.14f,
        Cooldown = 1.68f,
        Resource = "stamina",
        Cost = 6,
        Power = 1.18f,
        Use = new() { Target = ActiveAbilityTargetMode.ObjectOrPoint },
        Body = new() {
            Effector = "lead",
            ReleaseAt = 0.24f,
            ActiveFrom = 0.32f,
            ActiveUntil = 0.66f,
            ImpactRecoil = 0.02f,
            Contact = new() { Mode = ConstructionContactMode.Once },
            Impact = new() { Targets = SkillUseTargetRelation.Hostile, DamageScale = 0.75f, Force = 4.2f, StaggerSeconds = 0.22f },
            Responses = [
                new() { Result = BodyActionResult.Contact, RecoverFrom = "settle", Seconds = 0.12f },
                new() { Result = BodyActionResult.Blocked, RecoverFrom = "settle", Seconds = 0.12f }
            ],
            Construction = new() {
                Parts = [
                    new() { Id = "lead", Part = "shoulder.left" },
                    new() { Id = "other", Subject = BodyPartSubject.Target, Part = "surface" }
                ],
                Relations = [new() { Id = "shoulder_hit", From = "lead", To = "other", FromAnchor = "shoulder" }],
                Footwork = new() {
                    Space = ConstructionPathSpace.Local,
                    Forward = null,
                    Keys = [
                        new() { At = 0, Point = [0, 0, 0] },
                        new() { At = 0.16f, Point = [0, 0, 0] },
                        new() { At = 0.34f, Point = [0.26f, 0, 0] },
                        new() { At = 0.55f, Point = [0.55f, 0, 0] },
                        new() { At = 0.68f, Point = [0.61f, 0, 0] },
                        new() { At = 1.14f, Point = [0.61f, 0, 0] }
                    ]
                }
            },
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.17f, -0.21f, 0.63f], Support = new() {  } },
                new() {
                    Id = "coil",
                    At = 0.15f,
                    Hand = [0.09f, -0.19f, 0.71f],
                    Torso = [-0.065f, 0.01f, -0.11f],
                    Turn = 22,
                    Support = new() { LeftFoot = [0.06f, -0.1f, 0.042f] }
                },
                new() {
                    Id = "drive",
                    At = 0.26f,
                    Hand = [0.15f, -0.09f, 0.69f],
                    Torso = [0.075f, 0.006f, -0.095f],
                    Turn = -32,
                    Rotation = [14, 35, 22],
                    Support = new() { LeftFoot = [0.12f, -0.1f, 0.1f] }
                },
                new() {
                    Id = "first_plant",
                    At = 0.34f,
                    Hand = [0.16f, -0.06f, 0.68f],
                    Torso = [0.125f, -0.016f, -0.085f],
                    Turn = -56,
                    Rotation = [17, 46, 24],
                    Support = new() { LeftFoot = [0.14f, -0.1f, 0] }
                },
                new() {
                    Id = "drive_through",
                    At = 0.46f,
                    Hand = [0.17f, 0.01f, 0.67f],
                    Torso = [0.15f, -0.01f, -0.09f],
                    Turn = -65,
                    Rotation = [19, 48, 24],
                    Support = new() { LeftFoot = [0.14f, -0.1f, 0], RightFoot = [0.1f, 0.1f, 0.1f] }
                },
                new() {
                    Id = "second_plant",
                    At = 0.56f,
                    Hand = [0.18f, -0.05f, 0.65f],
                    Torso = [0.113f, -0.01f, -0.095f],
                    Turn = -54,
                    Support = new() { LeftFoot = [0.14f, -0.1f, 0] }
                },
                new() {
                    Id = "brake",
                    At = 0.7f,
                    Hand = [0.16f, -0.08f, 0.65f],
                    Torso = [0.05f, -0.02f, -0.1f],
                    Turn = -31,
                    Support = new() { LeftFoot = [0.06f, -0.1f, 0.05f] }
                },
                new() {
                    Id = "settle",
                    At = 0.81f,
                    Hand = [0.14f, -0.14f, 0.64f],
                    Torso = [-0.023f, 0, -0.075f],
                    Turn = -18,
                    Support = new() {  }
                },
                new() { Id = "rest", At = 1.14f, Hand = [0.17f, -0.21f, 0.63f], Support = new() {  } }
            ]
        }
    };

    /// <summary>贴身折肘。</summary>
    internal static AbilityDefinition FoldedElbow() => new() {
        Version = 1,
        Id = "Cultiway.Body.FoldedElbow",
        Name = "贴身折肘",
        Resource = "stamina",
        Cost = 3,
        Cooldown = 0.92f,
        Lifetime = 0.78f,
        Power = 1.3f,
        Body = new() {
            ActorAction = "FoldedElbow",
            Effector = "elbow.right",
            ReleaseAt = 0.2f,
            ActiveFrom = 0.27f,
            ActiveUntil = 0.43f,
            Contact = new() { Mode = ConstructionContactMode.Once },
            Impact = new() {
                Targets = SkillUseTargetRelation.Hostile,
                DamageScale = 1.22f,
                Impulse = [1.75f, 0, 0],
                SlideSeconds = 0.09f,
                StaggerSeconds = 0.2f
            },
            StopMovement = true,
            Strike = new() { Seconds = 0.78f, Near = 0.19f, Far = 0.38f, Radius = 0.13f, Height = 0.71f }
        }
    };

    /// <summary>贴地扫足。</summary>
    internal static AbilityDefinition LowSweep() => new() {
        Version = 1,
        Id = "Cultiway.Body.LowSweep",
        Name = "贴地扫足",
        Resource = "stamina",
        Cost = 4,
        Cooldown = 1.25f,
        Lifetime = 1.04f,
        Power = 1.2f,
        Body = new() {
            ActorAction = "LowSweep",
            Effector = "foot.right",
            ReleaseAt = 0.24f,
            ActiveFrom = 0.31f,
            ActiveUntil = 0.55f,
            Contact = new() { Mode = ConstructionContactMode.Once },
            Impact = new() { Targets = SkillUseTargetRelation.Hostile, DamageScale = 0.96f, StaggerSeconds = 0.28f },
            StopMovement = true,
            Strike = new() { Seconds = 1.04f, Near = 0.5f, Far = 0.5f, Radius = 0.14f, Height = 0.21f, Arc = 86 }
        }
    };

    /// <summary>拦门推掌。</summary>
    internal static AbilityDefinition PalmPush() => new() {
        Version = 1,
        Id = "Cultiway.Body.PalmPush",
        Name = "拦门推掌",
        Resource = "stamina",
        Cost = 3,
        Cooldown = 0.92f,
        Lifetime = 0.79f,
        Power = 1.1f,
        Body = new() {
            ActorAction = "PalmPush",
            Effector = "hand.right",
            ReleaseAt = 0.23f,
            ActiveFrom = 0.28f,
            ActiveUntil = 0.45f,
            Contact = new() { Mode = ConstructionContactMode.Once },
            Impact = new() {
                Targets = SkillUseTargetRelation.Hostile,
                DamageScale = 0.82f,
                Impulse = [3.2f, 0, 0],
                SlideSeconds = 0.34f,
                StaggerSeconds = 0.12f
            },
            StopMovement = true,
            Strike = new() { Seconds = 0.79f, Near = 0.27f, Far = 0.62f, Radius = 0.15f, Height = 0.6f }
        }
    };

    /// <summary>掌击。</summary>
    internal static AbilityDefinition PalmStrikeMotion() => new() {
        Version = 1,
        Id = "Cultiway.PalmStrike",
        Name = "掌击",
        Revision = 6,
        Lifetime = 0.48f,
        Cost = 0,
        Cooldown = 0.48f,
        Power = 1,
        Body = new() {
            Effector = "hand.right",
            WeaponForm = null,
            Grip = "grip",
            ActiveFrom = 0.15f,
            ActiveUntil = 0.255f,
            StopMovement = true,
            Keys = [
                new() { At = 0, Hand = [0.22f, 0.2f, 0.52f], Torso = [0, 0, 0], Turn = 0, Rotation = [0, 0, 0] },
                new() {
                    At = 0.062f,
                    Hand = [0.176f, 0.23f, 0.535f],
                    Torso = [-0.038f, 0.015f, -0.05f],
                    Turn = -8,
                    Rotation = [0, -11, -8]
                },
                new() {
                    At = 0.118f,
                    Hand = [0.106f, 0.259f, 0.56f],
                    Torso = [-0.066f, 0.021f, -0.087f],
                    Turn = -19,
                    Rotation = [0, -18, -12],
                    Id = "loaded"
                },
                new() {
                    At = 0.15f,
                    Hand = [0.228f, 0.219f, 0.575f],
                    Torso = [-0.007f, 0.012f, -0.016f],
                    Turn = -5,
                    Rotation = [0, 4, -5]
                },
                new() {
                    At = 0.175f,
                    Hand = [0.4f, 0.165f, 0.605f],
                    Torso = [0.026f, 0.002f, -0.013f],
                    Turn = 5,
                    Rotation = [0, 19, 0]
                },
                new() {
                    At = 0.205f,
                    Hand = [0.55f, 0.12f, 0.62f],
                    Torso = [0.045f, -0.01f, -0.015f],
                    Turn = 12,
                    Rotation = [0, 25, 0]
                },
                new() {
                    At = 0.25f,
                    Hand = [0.53f, 0.12f, 0.62f],
                    Torso = [0.04f, -0.01f, -0.015f],
                    Turn = 10,
                    Rotation = [0, 25, 0]
                },
                new() {
                    At = 0.283f,
                    Hand = [0.46f, 0.151f, 0.6f],
                    Torso = [0.036f, -0.009f, -0.027f],
                    Turn = 10,
                    Rotation = [0, 22, -3]
                },
                new() {
                    At = 0.333f,
                    Hand = [0.438f, 0.163f, 0.588f],
                    Torso = [0.035f, -0.008f, -0.033f],
                    Turn = 9,
                    Rotation = [0, 21, -4],
                    Id = "unload"
                },
                new() {
                    At = 0.392f,
                    Hand = [0.232f, 0.228f, 0.534f],
                    Torso = [-0.006f, 0.012f, -0.019f],
                    Turn = -2,
                    Rotation = [0, -3, -3]
                },
                new() { At = 0.48f, Hand = [0.22f, 0.2f, 0.52f], Torso = [0, 0, 0], Turn = 0, Rotation = [0, 0, 0], Id = "rest" }
            ],
            ImpactRecoil = 0.035f,
            Responses = [
                new() { Result = (BodyActionResult)0, RecoverFrom = "unload", Seconds = 0.075f },
                new() { Result = (BodyActionResult)1, RecoverFrom = "rest", Seconds = 0.08f },
                new() { Result = (BodyActionResult)2, RecoverFrom = "rest", Seconds = 0.16f }
            ]
        },
        Resource = "none"
    };

    /// <summary>掌击。</summary>
    internal static AbilityDefinition PalmStrike() => new() {
        Version = 1,
        Id = "Cultiway.PalmStrike",
        Name = "掌击",
        Revision = 4,
        Lifetime = 0.48f,
        Cost = 0,
        Cooldown = 0.48f,
        Power = 1,
        Body = new() {
            Effector = "hand.right",
            WeaponForm = null,
            Grip = "grip",
            ActiveFrom = 0.15f,
            ActiveUntil = 0.255f,
            StopMovement = true,
            Keys = [
                new() { At = 0, Hand = [0.22f, 0.2f, 0.52f], Torso = [0, 0, 0], Turn = 0, Rotation = [0, 0, 0] },
                new() { At = 0.12f, Hand = [0.12f, 0.25f, 0.57f], Torso = [-0.025f, 0, 0], Turn = -13, Rotation = [0, 0, 0] },
                new() {
                    At = 0.205f,
                    Hand = [0.55f, 0.12f, 0.62f],
                    Torso = [0.045f, -0.01f, -0.015f],
                    Turn = 12,
                    Rotation = [0, 25, 0]
                },
                new() {
                    At = 0.25f,
                    Hand = [0.53f, 0.12f, 0.62f],
                    Torso = [0.04f, -0.01f, -0.015f],
                    Turn = 10,
                    Rotation = [0, 25, 0]
                },
                new() { At = 0.48f, Hand = [0.22f, 0.2f, 0.52f], Torso = [0, 0, 0], Turn = 0, Rotation = [0, 0, 0], Id = "rest" }
            ],
            ImpactRecoil = 0.035f,
            Responses = [
                new() { Result = (BodyActionResult)0, RecoverFrom = "rest", Seconds = 0.12f },
                new() { Result = (BodyActionResult)1, RecoverFrom = "rest", Seconds = 0.08f },
                new() { Result = (BodyActionResult)2, RecoverFrom = "rest", Seconds = 0.16f }
            ]
        },
        Resource = "none"
    };

    /// <summary>转肩沉掌。</summary>
    internal static AbilityDefinition PalmYield() => new() {
        Version = 1,
        Id = "Cultiway.Body.PalmYield",
        Name = "转肩沉掌",
        Revision = 1,
        Lifetime = 1.62f,
        Cooldown = 1.94f,
        Resource = "stamina",
        Cost = 7,
        TargetRange = 4,
        Use = new() { Target = ActiveAbilityTargetMode.ObjectOrPoint },
        Body = new() {
            Effector = "hand.left",
            ReleaseAt = 0.24f,
            ActiveFrom = 0.34f,
            ActiveUntil = 1.12f,
            Impact = new() { Targets = SkillUseTargetRelation.Hostile, DamageScale = 0 },
            Construction = new() { Parts = [new() { Id = "hand.left", Part = "hand.left" }] },
            ForceResponse = new() {
                Capacity = 2.7f,
                Routing = new() {
                    MaximumDepth = 0,
                    MaximumActors = 1,
                    Routes = [
                        new() { Destination = ConstructionForceDestination.Support, Share = 0.63f },
                        new() { Destination = ConstructionForceDestination.Body, Share = 0.37f, Direction = [0, 1, 0] }
                    ]
                }
            },
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.12f, -0.23f, 0.54f], Support = new() {  } },
                new() {
                    Id = "step",
                    At = 0.13f,
                    Hand = [0.13f, -0.18f, 0.6f],
                    Torso = [-0.04f, 0.033f, -0.032f],
                    Turn = 6,
                    Rotation = [9, 18, 38],
                    Support = new() { LeftFoot = [0.02f, -0.16f, 0.065f] }
                },
                new() {
                    Id = "plant",
                    At = 0.3f,
                    Hand = [0.27f, -0.14f, 0.66f],
                    Torso = [-0.025f, -0.049f, -0.043f],
                    Turn = -9,
                    Rotation = [6, 22, 68],
                    Support = new() { LeftFoot = [-0.06f, -0.22f, 0] }
                },
                new() {
                    Id = "yield",
                    At = 0.68f,
                    Hand = [0.22f, 0.03f, 0.62f],
                    Torso = [-0.072f, -0.088f, -0.044f],
                    Turn = -26,
                    Rotation = [11, 55, 63],
                    Support = new() { LeftFoot = [-0.06f, -0.22f, 0] }
                },
                new() {
                    Id = "clear",
                    At = 1.13f,
                    Hand = [0.14f, 0.08f, 0.55f],
                    Torso = [-0.05f, -0.066f, -0.043f],
                    Turn = -20,
                    Rotation = [18, 63, 38],
                    Support = new() { LeftFoot = [-0.06f, -0.22f, 0] }
                },
                new() {
                    Id = "gather",
                    At = 1.38f,
                    Hand = [0.14f, -0.16f, 0.56f],
                    Torso = [-0.02f, -0.04f, -0.026f],
                    Turn = -6,
                    Rotation = [12, 25, 18],
                    Support = new() { LeftFoot = [-0.02f, -0.15f, 0.07f] }
                },
                new() { Id = "rest", At = 1.62f, Hand = [0.12f, -0.23f, 0.54f], Support = new() {  } }
            ]
        }
    };

    /// <summary>沉身压摔。</summary>
    internal static AbilityDefinition PressingThrow() => new() {
        Version = 1,
        Id = "Cultiway.Body.PressingThrow",
        Name = "沉身压摔",
        Lifetime = 1.64f,
        Cooldown = 2.16f,
        Resource = "stamina",
        Cost = 8,
        Use = new() { Target = ActiveAbilityTargetMode.Object },
        Body = new() {
            Effector = "palm",
            ActiveFrom = 0.15f,
            ActiveUntil = 1.36f,
            Impact = new() { Targets = SkillUseTargetRelation.Hostile, DamageScale = 0 },
            Construction = new() {
                Parts = [
                    new() { Id = "palm", Part = "hand.right" },
                    new() { Id = "opponent", Subject = BodyPartSubject.Target, Part = "surface" }
                ],
                Relations = [
                    new() {
                        Id = "hold",
                        From = "palm",
                        To = "opponent",
                        Kind = BodyRelationKind.Grab,
                        ControlStrength = 4,
                        MoveTarget = true,
                        RotateTarget = true,
                        FromMarker = "catch",
                        UntilMarker = "withdraw"
                    }
                ]
            },
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.22f, 0.2f, 0.52f], Support = new() {  } },
                new() {
                    Id = "weigh",
                    At = 0.12f,
                    Hand = [0.12f, 0.25f, 0.57f],
                    Torso = [-0.025f, 0, 0],
                    Turn = -13,
                    Support = new() {  }
                },
                new() {
                    Id = "reach",
                    At = 0.205f,
                    Hand = [0.55f, 0.12f, 0.62f],
                    Torso = [0.045f, -0.01f, -0.015f],
                    Turn = 12,
                    Rotation = [0, 25, 0],
                    Support = new() {  }
                },
                new() {
                    At = 0.25f,
                    Hand = [0.53f, 0.12f, 0.62f],
                    Torso = [0.04f, -0.01f, -0.015f],
                    Turn = 10,
                    Rotation = [0, 25, 0],
                    Support = new() {  }
                },
                new() {
                    Id = "sink",
                    At = 0.3f,
                    Hand = [0.53f, 0.12f, 0.45f],
                    Torso = [0.04f, -0.01f, -0.015f],
                    Turn = 10,
                    Rotation = [0, 25, 0],
                    Support = new() {  }
                },
                new() {
                    Id = "catch",
                    At = 0.6f,
                    Hand = [0.53f, 0.12f, 0.45f],
                    Torso = [0.04f, -0.01f, -0.015f],
                    Turn = 10,
                    Rotation = [0, 25, 0],
                    Support = new() { Rise = 0.2f }
                },
                new() {
                    Id = "raise",
                    At = 0.9f,
                    Hand = [0.51f, 0.12f, 0.84f],
                    Torso = [0.04f, -0.01f, -0.045f],
                    Turn = 10,
                    Rotation = [0, 25, 0],
                    Support = new() { Rise = 0.34f }
                },
                new() {
                    Id = "drive",
                    At = 1.02f,
                    Hand = [0.49f, 0.13f, 0.59f],
                    Torso = [0.09f, -0.015f, -0.11f],
                    Turn = -17,
                    Rotation = [-12, 34, 12],
                    Support = new() { Rise = 0.16f }
                },
                new() {
                    Id = "compress",
                    At = 1.18f,
                    Hand = [0.42f, 0.13f, 0.29f],
                    Torso = [0.08f, -0.02f, -0.15f],
                    Turn = -24,
                    Rotation = [-23, 38, 17],
                    Support = new() {  }
                },
                new() {
                    Id = "withdraw",
                    At = 1.32f,
                    Hand = [0.33f, 0.17f, 0.35f],
                    Torso = [0.05f, -0.02f, -0.12f],
                    Turn = -13,
                    Rotation = [-7, 22, 5],
                    Support = new() {  }
                },
                new() { Id = "rest", At = 1.64f, Hand = [0.22f, 0.2f, 0.52f], Support = new() {  } }
            ]
        }
    };

    /// <summary>托山提膝。</summary>
    internal static AbilityDefinition RisingKnee() => new() {
        Version = 1,
        Id = "Cultiway.Body.RisingKnee",
        Name = "托山提膝",
        Resource = "stamina",
        Cost = 4,
        Cooldown = 1.2f,
        Lifetime = 1.01f,
        Power = 1.3f,
        Body = new() {
            ActorAction = "RisingKnee",
            Effector = "knee.right",
            ReleaseAt = 0.24f,
            ActiveFrom = 0.32f,
            ActiveUntil = 0.52f,
            Contact = new() { Mode = ConstructionContactMode.Once },
            Impact = new() {
                Targets = SkillUseTargetRelation.Hostile,
                DamageScale = 1.3f,
                Impulse = [0.75f, 0, 8],
                StaggerSeconds = 0.19f
            },
            StopMovement = true,
            Strike = new() { Seconds = 1.01f, Near = 0.19f, Far = 0.43f, Radius = 0.14f, Height = 0.57f, Arc = 0 }
        }
    };

    /// <summary>倚身靠肩。</summary>
    internal static AbilityDefinition ShoulderDrive() => new() {
        Version = 1,
        Id = "Cultiway.Body.ShoulderDrive",
        Name = "倚身靠肩",
        Resource = "stamina",
        Cost = 4,
        Cooldown = 1.22f,
        Lifetime = 0.93f,
        Power = 1.2f,
        Body = new() {
            Effector = "lead",
            ReleaseAt = 0.25f,
            ActiveFrom = 0.32f,
            ActiveUntil = 0.55f,
            ImpactRecoil = 0.023f,
            Contact = new() { Mode = ConstructionContactMode.Once },
            Impact = new() { Targets = SkillUseTargetRelation.Hostile, DamageScale = 0.93f, Force = 3.85f, StaggerSeconds = 0.22f },
            Construction = new() {
                Parts = [
                    new() { Id = "lead", Part = "shoulder.left" },
                    new() { Id = "target", Subject = BodyPartSubject.Target, Part = "surface" }
                ],
                Relations = [new() { Id = "touch", From = "lead", To = "target", FromAnchor = "shoulder" }],
                Footwork = new() {
                    Space = ConstructionPathSpace.Local,
                    Forward = null,
                    Keys = [
                        new() { At = 0, Point = [0, 0, 0] },
                        new() { At = 0.19f, Point = [0, 0, 0] },
                        new() { At = 0.38f, Point = [0.26f, 0, 0] },
                        new() { At = 0.93f, Point = [0.26f, 0, 0] }
                    ]
                }
            },
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.19f, -0.19f, 0.61f], Support = new() {  } },
                new() {
                    Id = "turnaway",
                    At = 0.19f,
                    Hand = [0.11f, -0.21f, 0.68f],
                    Torso = [-0.074f, -0.02f, -0.1f],
                    Turn = 33,
                    Rotation = [12, 18, 12],
                    Support = new() { LeftFoot = [0.015f, -0.1f, 0.085f] }
                },
                new() {
                    At = 0.32f,
                    Hand = [0.15f, -0.13f, 0.69f],
                    Torso = [0.035f, -0.025f, -0.094f],
                    Turn = -12,
                    Rotation = [16, 38, 17],
                    Support = new() { LeftFoot = [0.02f, -0.1f, 0.055f] }
                },
                new() {
                    Id = "plant",
                    At = 0.38f,
                    Hand = [0.17f, -0.045f, 0.7f],
                    Torso = [0.096f, -0.019f, -0.101f],
                    Turn = -42,
                    Rotation = [18, 45, 19],
                    Support = new() {  }
                },
                new() {
                    Id = "drive",
                    At = 0.45f,
                    Hand = [0.18f, 0.005f, 0.71f],
                    Torso = [0.155f, -0.012f, -0.076f],
                    Turn = -64,
                    Rotation = [18, 50, 22],
                    Support = new() { RightFoot = [0, 0.1f, 0.06f] }
                },
                new() {
                    At = 0.565f,
                    Hand = [0.17f, -0.025f, 0.69f],
                    Torso = [0.105f, -0.009f, -0.056f],
                    Turn = -56,
                    Rotation = [16, 46, 19],
                    Support = new() { RightFoot = [0, 0.1f, 0.075f] }
                },
                new() {
                    Id = "unwind",
                    At = 0.73f,
                    Hand = [0.15f, -0.12f, 0.65f],
                    Torso = [0.03f, -0.008f, -0.03f],
                    Turn = -17,
                    Rotation = [6, 20, 8],
                    Support = new() {  }
                },
                new() { Id = "rest", At = 0.93f, Hand = [0.19f, -0.19f, 0.61f], Support = new() {  } }
            ]
        }
    };

    /// <summary>贯锋直拳。</summary>
    internal static AbilityDefinition StraightPunch() => new() {
        Version = 1,
        Id = "Cultiway.Body.StraightPunch",
        Name = "贯锋直拳",
        Resource = "stamina",
        Cost = 4,
        Cooldown = 0.85f,
        Lifetime = 0.68f,
        Power = 1.35f,
        Body = new() {
            ActorAction = "StraightPunch",
            Effector = "fist.right",
            ReleaseAt = 0.2f,
            ActiveFrom = 0.235f,
            ActiveUntil = 0.34f,
            Contact = new() { Mode = ConstructionContactMode.Once },
            Impact = new() { Targets = SkillUseTargetRelation.Hostile, DamageScale = 1.45f, StaggerSeconds = 0.13f },
            StopMovement = true,
            Strike = new() { Seconds = 0.68f, Near = 0.28f, Far = 0.63f, Radius = 0.12f, Height = 0.63f }
        }
    };

    /// <summary>横拍。</summary>
    internal static AbilityDefinition SweepingPalm() => new() {
        Version = 1,
        Id = "Cultiway.Body.SweepingPalm",
        Name = "横拍",
        Revision = 2,
        Lifetime = 0.65f,
        Cost = 0,
        Cooldown = 0.65f,
        Power = 1,
        Body = new() {
            Effector = "hand.right",
            WeaponForm = null,
            Grip = "grip",
            ActiveFrom = 0.21f,
            ActiveUntil = 0.39f,
            StopMovement = true,
            Keys = [
                new() { At = 0, Hand = [0.22f, 0.2f, 0.52f], Torso = [0, 0, 0], Turn = 0, Rotation = [0, 0, 0] },
                new() { At = 0.16f, Hand = [0.23f, 0.4f, 0.61f], Torso = [-0.02f, 0, 0], Turn = -20, Rotation = [0, -15, 0] },
                new() { At = 0.31f, Hand = [0.48f, -0.18f, 0.62f], Torso = [0.035f, 0, -0.01f], Turn = 28, Rotation = [0, 25, 0] },
                new() { At = 0.39f, Hand = [0.25f, -0.26f, 0.54f], Torso = [0.02f, 0, 0], Turn = 35, Rotation = [0, 35, 0] },
                new() { At = 0.65f, Hand = [0.22f, 0.2f, 0.52f], Torso = [0, 0, 0], Turn = 0, Rotation = [0, 0, 0] }
            ],
            ImpactRecoil = 0.022f
        },
        Resource = "none"
    };

    /// <summary>揽身翻投。</summary>
    internal static AbilityDefinition TurningThrow() => new() {
        Version = 1,
        Id = "Cultiway.Body.TurningThrow",
        Name = "揽身翻投",
        Lifetime = 1.72f,
        Cooldown = 2.24f,
        Resource = "stamina",
        Cost = 9,
        Use = new() { Target = ActiveAbilityTargetMode.Object },
        Body = new() {
            Effector = "palm",
            ActiveFrom = 0.15f,
            ActiveUntil = 1.04f,
            Impact = new() { Targets = SkillUseTargetRelation.Hostile, DamageScale = 0 },
            Construction = new() {
                Parts = [
                    new() { Id = "palm", Part = "hand.right" },
                    new() { Id = "opponent", Subject = BodyPartSubject.Target, Part = "surface" }
                ],
                Relations = [
                    new() {
                        Id = "hold",
                        From = "palm",
                        To = "opponent",
                        Kind = BodyRelationKind.Grab,
                        ControlStrength = 4,
                        MoveTarget = true,
                        RotateTarget = true,
                        FromMarker = "catch",
                        UntilMarker = "release_body"
                    }
                ]
            },
            Keys = [
                new() { Id = "ready", At = 0, Hand = [0.22f, 0.2f, 0.52f], Support = new() {  } },
                new() {
                    Id = "weigh",
                    At = 0.12f,
                    Hand = [0.12f, 0.25f, 0.57f],
                    Torso = [-0.025f, 0, 0],
                    Turn = -13,
                    Support = new() {  }
                },
                new() {
                    Id = "reach",
                    At = 0.205f,
                    Hand = [0.55f, 0.12f, 0.62f],
                    Torso = [0.045f, -0.01f, -0.015f],
                    Turn = 12,
                    Rotation = [0, 25, 0],
                    Support = new() {  }
                },
                new() {
                    At = 0.25f,
                    Hand = [0.53f, 0.12f, 0.62f],
                    Torso = [0.04f, -0.01f, -0.015f],
                    Turn = 10,
                    Rotation = [0, 25, 0],
                    Support = new() {  }
                },
                new() {
                    Id = "sink",
                    At = 0.3f,
                    Hand = [0.53f, 0.12f, 0.45f],
                    Torso = [0.04f, -0.01f, -0.015f],
                    Turn = 10,
                    Rotation = [0, 25, 0],
                    Support = new() {  }
                },
                new() {
                    Id = "catch",
                    At = 0.6f,
                    Hand = [0.53f, 0.12f, 0.45f],
                    Torso = [0.04f, -0.01f, -0.015f],
                    Turn = 10,
                    Rotation = [0, 25, 0],
                    Support = new() { Rise = 0.25f }
                },
                new() {
                    Id = "lift",
                    At = 0.9f,
                    Hand = [0.53f, 0.12f, 0.9f],
                    Torso = [0.04f, -0.01f, -0.015f],
                    Turn = 10,
                    Rotation = [0, 25, 0],
                    Support = new() { Rise = 0.5f }
                },
                new() {
                    Id = "release_body",
                    At = 1,
                    Hand = [0.465f, 0.12f, 0.9f],
                    Torso = [0.04f, -0.01f, -0.015f],
                    Turn = 10,
                    Rotation = [30, 47.5f, 0],
                    Support = new() { Rise = 0.5f }
                },
                new() {
                    Id = "follow",
                    At = 1.1f,
                    Hand = [0.4f, 0.12f, 0.9f],
                    Torso = [0.04f, -0.01f, -0.015f],
                    Turn = 21,
                    Heading = 16,
                    Rotation = [37.5f, 70, 0],
                    Support = new() { Rise = 0.2f }
                },
                new() {
                    Id = "land",
                    At = 1.44f,
                    Hand = [0.29f, 0.16f, 0.59f],
                    Torso = [0.02f, -0.02f, -0.105f],
                    Turn = 16,
                    Heading = 32,
                    Rotation = [20, 35, 0],
                    Support = new() {  }
                },
                new() { Id = "rest", At = 1.72f, Hand = [0.22f, 0.2f, 0.52f], Heading = 24, Support = new() {  } }
            ]
        }
    };
}
