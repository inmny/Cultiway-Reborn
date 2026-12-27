using Cultiway.Core.SubWorlds.Generation;
using Cultiway.Core.SubWorlds.Model;
using Cultiway.Core.SubWorlds.Objects;

namespace Cultiway.Content.SubWorlds;

/// <summary>岛台内部。仓库、居屋和工坊朝向同一条主街，边缘沿用浮峰的断崖和云海。</summary>
internal sealed class SettlementGenerator : SubWorldGeneratorAsset
{
    internal const int Size = 32;
    private static int At(int x, int y) => y*Size+x;
    internal override SubWorldGeneratedScene Generate(SubWorldTemplateAsset template,int seed,SubWorldAnchor anchor,
        SubWorldCreationParameters parameters)
    {
        var tiles = new SubWorldTile[Size*Size];
        bool Land(int x, int y) => (x-16)*(x-16) + (y-16)*(y-16)*1.25 < 195;
        for (int y=0; y<Size; y++)
        for (int x=0; x<Size; x++)
        {
            bool road = x == 16 && y <= 21 || y == 15 && x >= 7 && x <= 25 || y == 9 && x >= 9 && x <= 23;
            var clouds = Land(x,y+2) ? TopTileTypes.CloudCliff : Land(x-1,y+4) ? TopTileTypes.CloudChasm :
                UnityEngine.Mathf.PerlinNoise((x+(seed&15))*.18f,y*.16f) < .53f ? TopTileTypes.SkyMist : TopTileTypes.SkyFoam;
            tiles[At(x,y)] = Land(x,y) ? new SubWorldTile("soil_low",road ? TopTileLibrary.road.id : "grass_low") :
                new SubWorldTile("mountains",clouds.id) { AirOnly = true };
        }
        int gate = At(16,6);
        return new SubWorldGeneratedScene(new SubWorldMapData
        {
            Width=Size, Height=Size, Tiles=tiles, EntryTileIndices=[gate], ExitTileIndices=[gate]
        },[new(SubWorldSpawnPointNames.Entry,gate),new(SubWorldSpawnPointNames.Exit,gate)],
        buildingPlacements:[
            new(new LocalObjectId(1),"stockpile",At(9,16)),
            new(new LocalObjectId(2),Buildings.Conduit.id,At(21,17)),
            new(new LocalObjectId(3),"house_human_1",At(10,10)),
            new(new LocalObjectId(4),"house_human_2",At(22,10)),
            new(new LocalObjectId(5),"pine_tree",At(6,13)),
            new(new LocalObjectId(6),"pine_tree",At(13,22)),
            new(new LocalObjectId(7),"pine_tree",At(26,14))
        ]);
    }
}
