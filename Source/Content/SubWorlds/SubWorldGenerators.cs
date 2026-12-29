using System.Reflection;
using Cultiway.Abstract;
using Cultiway.Content.SubWorlds.Natural.Generation;
using Cultiway.Content.SubWorlds.Ruins.Generation;
using Cultiway.Core.SubWorlds.Generation;

namespace Cultiway.Content.SubWorlds;

/// <summary>注册内容层的小世界场景生成器。</summary>
public sealed class SubWorldGenerators : ExtendLibrary<SubWorldGeneratorAsset, SubWorldGenerators>
{
    /// <summary>自然小世界地图生成器。</summary>
    public static SubWorldGeneratorAsset NaturalWorld { get; private set; }

    /// <summary>残破古修道场场景生成器。</summary>
    public static SubWorldGeneratorAsset RuinedDaoGround { get; private set; }

    public static SubWorldGeneratorAsset Painted { get; private set; }
    public static SubWorldGeneratorAsset Settlement { get; private set; }

    /// <summary>宗门洞天的泉谷与云台。</summary>
    public static SubWorldGeneratorAsset CloudTerrace { get; private set; }

    /// <summary>由主世界地貌派生的奇观内境。</summary>
    public static SubWorldGeneratorAsset Hinterland { get; private set; }

    protected override bool AutoRegisterAssets() => true;
    protected override string Prefix() => "Cultiway.SubWorld.Generator";

    protected override SubWorldGeneratorAsset CreateAsset(PropertyInfo property)
    {
        return property.Name switch
        {
            nameof(NaturalWorld) => new NaturalWorldGeneratorAsset(),
            nameof(RuinedDaoGround) => new RuinedDaoGroundGeneratorAsset(),
            nameof(Hinterland) => new WonderWorldGenerator(),
            nameof(Painted) => new PaintedLandscape(),
            nameof(Settlement) => new SettlementGenerator(),
            nameof(CloudTerrace) => new CloudTerraceGenerator(),
            _ => base.CreateAsset(property)
        };
    }

    protected override void OnInit()
    {
    }
}
