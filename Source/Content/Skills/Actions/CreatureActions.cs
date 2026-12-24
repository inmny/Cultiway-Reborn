using System;
using System.Collections.Generic;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Usage;

namespace Cultiway.Content.Skills;

/// <summary>每次为动作编辑和编译提供独立的部位、阶段和关键帧。</summary>
internal static partial class MartialActions
{
    /// <summary>狐火吐息。</summary>
    internal static AbilityDefinition FoxfireBreath() => new() {
        Version = 1,
        Id = "Cultiway.FoxfireBreath",
        Name = "狐火吐息",
        Resource = "none",
        Cost = 0,
        Cooldown = 1.15f,
        Lifetime = 1.18f,
        Power = 1,
        TargetRange = 6,
        Use = new() { Channels = ActiveAbilityChannel.Combat, Target = ActiveAbilityTargetMode.Object },
        Binding = new() { Anchor = AbilityAnchor.Source, FaceTarget = true },
        Root = new() {
            Id = "breath",
            Form = "fox_breath",
            Matter = "fire",
            State = "energy",
            Contact = new() { Mode = ConstructionContactMode.Once },
            ActiveFrom = 0.13f,
            ActiveUntil = 0.79f,
            Impact = new() { Targets = SkillUseTargetRelation.Hostile, DamageScale = 0.92f, Force = 0.85f },
            Operations = [
                new() { Kind = ConstructionOperationKind.Grow, Seconds = 0.27f },
                new() { Kind = ConstructionOperationKind.Spin, Vector = [0, 0, 79] }
            ]
        },
        Steps = [
            new() {
                Id = "exhaust",
                Operation = new() { Kind = ConstructionOperationKind.Grow, At = 0.79f, Seconds = 0.32f, TargetScale = 0 },
                Inputs = new() { ["part"] = new() { Node = "root" } }
            }
        ]
    };

    /// <summary>伏首雷角刺。</summary>
    internal static AbilityDefinition BeastHornThrust() => new() {
        Version = 1,
        Id = "Cultiway.Body.BeastHornThrust",
        Name = "伏首雷角刺",
        Resource = "stamina",
        Cost = 3,
        Cooldown = 1.35f,
        Lifetime = 1.24f,
        Power = 1.4f,
        TargetRange = 3,
        Body = new() {
            Effector = "organ:yao.horn.thunder",
            ReleaseAt = 0.3f,
            ActiveFrom = 0.41f,
            ActiveUntil = 0.8f,
            Contact = new() { Mode = ConstructionContactMode.Once },
            Impact = new() { Targets = SkillUseTargetRelation.Hostile, DamageScale = 1.15f, Force = 1.2f, StaggerSeconds = 0.14f },
            Keys = [
                new() { Id = "idle", At = 0, PartRotation = [0, 0, 0] },
                new() { Id = "takeweight", At = 0.24f, PartRotation = [-13.5f, 0, 0] },
                new() { Id = "strike", At = 0.56f, PartRotation = [45, 0, 0] },
                new() { Id = "pullback", At = 0.83f, PartRotation = [24.75f, 0, 0] },
                new() { Id = "rest", At = 1.24f, PartRotation = [0, 0, 0] }
            ]
        }
    };

    /// <summary>伏地扑。</summary>
    internal static AbilityDefinition BeastPounce() => new() {
        Version = 1,
        Id = "Cultiway.Body.BeastPounce",
        Name = "伏地扑",
        Resource = "stamina",
        Cost = 4,
        Cooldown = 1.4f,
        Lifetime = 1.24f,
        Power = 1.35f,
        TargetRange = 4,
        Body = new() {
            Effector = "claw",
            ReleaseAt = 0.3f,
            ActiveFrom = 0.42f,
            ActiveUntil = 0.92f,
            Contact = new() { Mode = ConstructionContactMode.Once },
            Impact = new() { Targets = SkillUseTargetRelation.Hostile, DamageScale = 1.05f, Force = 1.5f, StaggerSeconds = 0.18f },
            Keys = [
                new() {
                    Id = "rest",
                    At = 0,
                    PartRotation = [0, 0, 0],
                    Support = new() {
                        Rise = 0,
                        Parts = new() {
                            ["part:leg_fl"] = [0, 0, 0],
                            ["part:leg_fr"] = [0, 0, 0],
                            ["part:leg_bl"] = [0, 0, 0],
                            ["part:leg_br"] = [0, 0, 0]
                        }
                    }
                },
                new() {
                    Id = "brace",
                    At = 0.18f,
                    PartRotation = [-15, 0, 0],
                    Support = new() {
                        Rise = 0,
                        Parts = new() {
                            ["part:leg_fl"] = [0, 0, 0],
                            ["part:leg_fr"] = [0, 0, 0],
                            ["part:leg_bl"] = [0, 0, 0],
                            ["part:leg_br"] = [0, 0, 0]
                        }
                    }
                },
                new() {
                    Id = "gather",
                    At = 0.31f,
                    PartRotation = [-38, 0, 0],
                    Support = new() {
                        Rise = 0.16f,
                        Parts = new() {
                            ["part:leg_fl"] = [0, 0, 0],
                            ["part:leg_fr"] = [0, 0, 0],
                            ["part:leg_bl"] = [0, 0, 0],
                            ["part:leg_br"] = [0, 0, 0]
                        }
                    }
                },
                new() {
                    Id = "fall",
                    At = 0.55f,
                    PartRotation = [-65, 0, 0],
                    Support = new() {
                        Rise = 0.25f,
                        Parts = new() {
                            ["part:leg_fl"] = [0, 0, 0],
                            ["part:leg_fr"] = [0, 0, 0],
                            ["part:leg_bl"] = [0, 0, 0],
                            ["part:leg_br"] = [0, 0, 0]
                        }
                    }
                },
                new() {
                    Id = "reach",
                    At = 0.72f,
                    PartRotation = [-48, 0, 0],
                    Support = new() {
                        Rise = 0.2f,
                        Parts = new() {
                            ["part:leg_fl"] = [0, 0, 0],
                            ["part:leg_fr"] = [0, 0, 0],
                            ["part:leg_bl"] = [0, 0, 0],
                            ["part:leg_br"] = [0, 0, 0]
                        }
                    }
                },
                new() {
                    Id = "land",
                    At = 0.93f,
                    PartRotation = [-13, 0, 0],
                    Support = new() {
                        Rise = 0,
                        Parts = new() {
                            ["part:leg_fl"] = [0, 0, 0],
                            ["part:leg_fr"] = [0, 0, 0],
                            ["part:leg_bl"] = [0, 0, 0],
                            ["part:leg_br"] = [0, 0, 0]
                        }
                    }
                },
                new() {
                    Id = "settled",
                    At = 1.24f,
                    PartRotation = [0, 0, 0],
                    Support = new() {
                        Rise = 0,
                        Parts = new() {
                            ["part:leg_fl"] = [0, 0, 0],
                            ["part:leg_fr"] = [0, 0, 0],
                            ["part:leg_bl"] = [0, 0, 0],
                            ["part:leg_br"] = [0, 0, 0]
                        }
                    }
                }
            ],
            Construction = new() {
                Parts = [
                    new() { Id = "claw", Part = "part:leg_fl", Subject = BodyPartSubject.Source },
                    new() { Id = "target", Part = "surface", Subject = BodyPartSubject.Target }
                ],
                Relations = [new() { Id = "pounce_contact", From = "claw", To = "target", Kind = BodyRelationKind.Touch }],
                Footwork = new() {
                    Forward = null,
                    Keys = [
                        new() { At = 0, Point = [0, 0, 0] },
                        new() { At = 0.18f, Point = [0.04f, 0, 0] },
                        new() { At = 0.55f, Point = [0.6f, 0, 0] },
                        new() { At = 0.9f, Point = [0.98f, 0, 0] },
                        new() { At = 1.24f, Point = [1, 0, 0] }
                    ]
                }
            }
        }
    };

    /// <summary>卷尾横扫。</summary>
    internal static AbilityDefinition BeastTailSweep() => new() {
        Version = 1,
        Id = "Cultiway.Body.BeastTailSweep",
        Name = "卷尾横扫",
        Resource = "stamina",
        Cost = 4,
        Cooldown = 1.53f,
        Lifetime = 1.34f,
        Power = 1.4f,
        TargetRange = 3,
        Body = new() {
            Effector = "organ:yao.crown.tails",
            ReleaseAt = 0.43f,
            ActiveFrom = 0.48f,
            ActiveUntil = 0.9f,
            Contact = new() { Mode = ConstructionContactMode.Once },
            Impact = new() { Targets = SkillUseTargetRelation.Hostile, DamageScale = 1.05f, Force = 1.6f, StaggerSeconds = 0.16f },
            Keys = [
                new() { Id = "idle", At = 0, PartRotation = [0, 0, 0] },
                new() { Id = "gather", At = 0.22f, PartRotation = [9, -24, -5] },
                new() { Id = "coil", At = 0.4f, PartRotation = [-6, -49, -10] },
                new() { Id = "uncoil", At = 0.53f, PartRotation = [8, 42, 8] },
                new() { Id = "strike", At = 0.66f, PartRotation = [23, 153, 30] },
                new() { Id = "follow", At = 0.78f, PartRotation = [25, 160, 33] },
                new() { Id = "withdraw", At = 0.99f, PartRotation = [12, 83, 16] },
                new() { Id = "settle", At = 1.19f, PartRotation = [-4, 15, 3] },
                new() { Id = "rest", At = 1.34f, PartRotation = [0, 0, 0] }
            ]
        }
    };

    /// <summary>敛翼斜切。</summary>
    internal static AbilityDefinition BeastWingCut() => new() {
        Version = 1,
        Id = "Cultiway.Body.BeastWingCut",
        Name = "敛翼斜切",
        Resource = "stamina",
        Cost = 5,
        Cooldown = 1.86f,
        Lifetime = 1.71f,
        Power = 1.35f,
        TargetRange = 3.3f,
        Body = new() {
            Effector = "organ:yao.wing.fierce",
            ReleaseAt = 0.52f,
            ActiveFrom = 0.6f,
            ActiveUntil = 1.12f,
            Contact = new() { Mode = ConstructionContactMode.Once },
            Impact = new() { Targets = SkillUseTargetRelation.Hostile, DamageScale = 1.15f, Force = 1.05f, StaggerSeconds = 0.13f },
            Keys = [
                new() { Id = "idle", At = 0, PartRotation = [0, 0, 0] },
                new() { Id = "fold", At = 0.28f, PartRotation = [-22, -28, -17] },
                new() { Id = "load", At = 0.47f, PartRotation = [-29, -47, -20] },
                new() { Id = "beat", At = 0.68f, PartRotation = [35, 104, 27] },
                new() { Id = "edge", At = 0.86f, PartRotation = [26, 151, 34] },
                new() { Id = "feather", At = 1.12f, PartRotation = [9, 105, 19] },
                new() { Id = "close", At = 1.46f, PartRotation = [-7, 24, 3] },
                new() { Id = "rest", At = 1.71f, PartRotation = [0, 0, 0] }
            ]
        }
    };
}
