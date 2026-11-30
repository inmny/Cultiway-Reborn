using System;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;

namespace Cultiway.Content.Skills;

/// <summary>碎块和剑身各以同一形体供两种用法取用。范围始终由展开后的部位给出。</summary>
internal static class SharedShapeConstructions
{
    /// <summary>把四类用法登记为可在万法阁查看和改造的底稿。</summary>
    internal static void Register()
    {
        RegisterShard("Rock", "飞石", "落石雨", "rock_shared_shard", "earth");
        RegisterShard("Ice", "飞冰", "飞冰雨", "ice_shared_shard", "ice");
        RegisterSword("Gold", "凝金剑", "凝金剑阵", "gold_shared_sword", "gold", .47f);
        RegisterSword("Ice", "凝冰剑", "凝冰剑阵", "ice_shared_sword", "ice", .57f);
        RegisterSword("Fire", "凝火剑", "凝火剑阵", "fire_shared_sword", "fire", .78f);
    }

    /// <summary>飞射和落雨只更换出手位置、方向、数量及落地方式。</summary>
    /// <param name="id">该流派的固定编号。</param>
    /// <param name="shotName">飞射的游戏内名称。</param>
    /// <param name="rainName">落雨的游戏内名称。</param>
    /// <param name="form">两种用法共用的资源。</param>
    /// <param name="matter">影响接触规则的实际材料。</param>
    private static void RegisterShard(string id, string shotName, string rainName, string form, string matter)
    {
        var shot = new ConstructionNode
        {
            Id = "shard", Form = form, Matter = matter, Scale = .72f,
            Offset = new[] { 0f, 0f, .72f },
            OnContact = ConstructionContactResponse.End,
            Operations = new[]
            {
                new ConstructionOperation { Kind = ConstructionOperationKind.Fly, InheritVelocity = false, Vector = new[] { 0f, 0f, 9.6f } }
            }
        };
        ConstructedAbilityService.Register(Create(id + ".Shot", shotName, 6, 9, 1.65f, 12,
            AbilityAnchor.Source, .60f, shot));

        var fall = new ConstructionNode
        {
            Id = "shards", Form = form, Matter = matter, Scale = .85f,
            Distribution = new ConstructionDistribution
            {
                Source = ConstructionDistributionSource.Points,
                Points = RainPositions()
            },
            ContactGroup = "shards",
            Operations = new[]
            {
                new ConstructionOperation { Kind = ConstructionOperationKind.Detach, At = .20f },
                new ConstructionOperation
                {
                    Kind = ConstructionOperationKind.Fly, InheritVelocity = false, WorldVelocity = true,
                    At = .20f, Vector = new[] { 0f, 0f, -1.2f }, Acceleration = new[] { 0f, 0f, -12f },
                    Ground = ConstructionGroundResponse.End
                }
            }
        };
        ConstructedAbilityService.Register(Create(id + ".Rain", rainName, 14, 12, 1.8f, 14,
            AbilityAnchor.Target, 3.25f, Pivot(fall)));
    }

    /// <summary>明确一个中心和六处落点。高低差自然错开落地时刻。</summary>
    private static ConstructionDistributionPoint[] RainPositions()
    {
        var points = new ConstructionDistributionPoint[7];
        points[0] = new ConstructionDistributionPoint
        {
            Id = "centre", Position = new[] { 0f, .2f, 0f }, Direction = new[] { 0f, -1f, .09f }
        };
        for (int i = 1; i < points.Length; ++i)
        {
            double angle = (i - 1) * Math.PI / 3;
            points[i] = new ConstructionDistributionPoint
            {
                Id = "fall_" + i,
                Position = new[] { (float)Math.Sin(angle) * 2f, (i % 3 + 1) * .62f, (float)Math.Cos(angle) * 2f },
                Direction = new[] { .11f * (float)Math.Sin(angle), -1f, .11f * (float)Math.Cos(angle) }
            };
        }
        return points;
    }

    /// <summary>同一剑形和成形动作可单发，也可以沿五点布阵再一同出剑。</summary>
    /// <param name="id">该流派的固定编号。</param>
    /// <param name="swordName">单柄的游戏内名称。</param>
    /// <param name="arrayName">剑阵的游戏内名称。</param>
    /// <param name="form">两种用法共用的剑身资源。</param>
    /// <param name="matter">剑身的实际材料。</param>
    /// <param name="forming">剑身资源从起势到完整成形的秒数。</param>
    private static void RegisterSword(string id, string swordName, string arrayName, string form, string matter, float forming)
    {
        var sword = NewSword(form, matter, forming, .08f);
        sword.Offset = new[] { 0f, 0f, .92f };
        ConstructedAbilityService.Register(Create(id + ".Sword", swordName, 8, 12, 2.35f, 13,
            AbilityAnchor.Source, .64f, sword));

        var branch = NewSword(form, matter, forming, .38f, detach: true);
        branch.Scale = .86f;
        branch.ContactGroup = "sword_array";
        var points = new ConstructionDistributionPoint[5];
        for (int i = 0; i < points.Length; ++i)
        {
            double angle = i * 2 * Math.PI / points.Length;
            points[i] = new ConstructionDistributionPoint
            {
                Id = "sword_" + i,
                Position = new[] { (float)Math.Cos(angle) * 1.87f, (i % 2) * .28f, (float)Math.Sin(angle) * 1.87f },
                Direction = new[] { (float)Math.Cos(angle), 0f, (float)Math.Sin(angle) }
            };
        }
        branch.Distribution = new ConstructionDistribution { Source = ConstructionDistributionSource.Points, Points = points };
        var array = Pivot(branch);
        array.Operations = new[]
        {
            new ConstructionOperation { Kind = ConstructionOperationKind.Spin, Vector = new[] { 0f, 68f, 0f } }
        };
        ConstructedAbilityService.Register(Create(id + ".Array", arrayName, 18, 16, 2.6f, 13,
            AbilityAnchor.Source, .72f, array));
    }

    /// <summary>用同一成形动作提供可见锋面和接触芯，再开始普通飞行。</summary>
    /// <param name="form">本流派的剑身资源。</param>
    /// <param name="matter">剑身的实际材料。</param>
    /// <param name="forming">完整成形的秒数。</param>
    /// <param name="hold">成形后还在原位悬停的秒数。</param>
    /// <param name="detach">是否需要从剑阵挂点脱离。</param>
    private static ConstructionNode NewSword(string form, string matter, float forming, float hold, bool detach = false)
    {
        var animate = new ConstructionOperation { Kind = ConstructionOperationKind.Animate, Clip = "form" };
        var fly = new ConstructionOperation
        {
            Kind = ConstructionOperationKind.Fly, At = forming + hold, Vector = new[] { 0f, 0f, 10f },
            InheritVelocity = false,
            Goal = new ConstructionFlightGoal
            {
                Anchor = ConstructionFlightAnchor.Target, Follow = false, Approach = true,
                Offset = new[] { 0f, 0f, .54f }, Arrival = ConstructionFlightArrival.End
            }
        };
        return new ConstructionNode
        {
            Id = "sword", Form = form, Matter = matter,
            AnimateWhileHeld = matter == "ice",
            Operations = detach
                ? new[] { animate, new ConstructionOperation { Kind = ConstructionOperationKind.Detach, At = fly.At }, fly }
                : new[] { animate, fly }
        };
    }

    /// <summary>集合挂点只承托分布，实际作用由各子形体提供。</summary>
    /// <param name="child">需要沿挂点展开的形体。</param>
    private static ConstructionNode Pivot(ConstructionNode child) => new()
    {
        Id = "layout", Form = "pivot", ContactRole = ConstructionContactRole.Decoration, Children = new[] { child }
    };

    /// <summary>共用正式施放入口，登记规模、消耗和目标方式。</summary>
    /// <param name="id">稳定能力编号的后半段。</param>
    /// <param name="name">游戏内名称。</param>
    /// <param name="cost">每次施放所需的真元。</param>
    /// <param name="power">本次作用的基础量。</param>
    /// <param name="time">单次施放的最长秒数。</param>
    /// <param name="range">允许施放的选目标距离。</param>
    /// <param name="anchor">整招相对人或目标的起点。</param>
    /// <param name="height">起点离地高度。</param>
    /// <param name="root">本次的根形体或分布挂点。</param>
    private static AbilityDefinition Create(string id, string name, float cost, float power, float time, float range,
                                            AbilityAnchor anchor, float height, ConstructionNode root) => new()
    {
        Id = "Cultiway.SharedShape." + id, Name = name, Cost = cost, Power = power,
        Lifetime = time, TargetRange = range, Cooldown = 2.5f,
        Use = new ConstructionUse { Channels = ActiveAbilityChannel.Combat | ActiveAbilityChannel.World,
            Target = ActiveAbilityTargetMode.ObjectOrPoint },
        Binding = new ConstructionBinding { Anchor = anchor, FaceTarget = true, Height = height },
        Root = root
    };
}
