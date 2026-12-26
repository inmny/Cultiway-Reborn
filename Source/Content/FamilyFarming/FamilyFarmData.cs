using System.Collections.Generic;
using Newtonsoft.Json;

namespace Cultiway.Content.FamilyFarming;

/// <summary>一个村庄的家庭田块设置与经营记录，作物和粮食仍用原版存档。</summary>
public sealed class FamilyFarmData
{
    /// <summary>本次已结工的日历月份。旧档下次月结重新排班。</summary>
    public long ServiceMonth = -1;
    /// <summary>当前月是否已结过批次，先到的个人工次不阻止全城结算。</summary>
    public bool Settled;
    /// <summary>当前月委托田庄完成劳动的在场人员编号。仅为当月实际参加者留位。</summary>
    public HashSet<long> Crew = new();
    /// <summary>月内只记录实际使用工次的活动人物。整月已付清的编号保留在 Crew。</summary>
    public Dictionary<long, int> Shifts = new();
    /// <summary>一名农民起步田块的宽度。</summary>
    public int Width = 6;
    /// <summary>一名农民起步田块的高度。</summary>
    public int Height = 8;
    /// <summary>同一家庭在本村可以经营的面积上限。</summary>
    public int MaxArea = 48;
    /// <summary>下一块田地的稳定编号。</summary>
    public int NextId = 1;
    /// <summary>已经登记的矩形田地。</summary>
    public List<FamilyFarmPlot> Plots = new();
    /// <summary>开垦前的地表编号，空值表示裸地。</summary>
    public Dictionary<int, string> Grounds = new();
    /// <summary>退耕地格与允许最后收获的当前作物编号。</summary>
    public Dictionary<int, long> Retiring = new();
    /// <summary>因建筑占地等待最后一轮收割的作物地格及其原农户。</summary>
    public Dictionary<int, long> ConstructionCropOwners = new();
    /// <summary>原田被建筑占用、仍在等待另行开垦的农户。</summary>
    public HashSet<long> Relocating = new();

    /// <summary>验证玩家输入的田块尺寸和家庭面积上限。</summary>
    /// <param name="width">起步宽度。</param>
    /// <param name="height">起步高度。</param>
    /// <param name="maxArea">每户面积上限。</param>
    public static bool ValidSettings(int width, int height, int maxArea) =>
        width is >= 1 and <= 12 && height is >= 1 and <= 12 && maxArea >= width * height && maxArea <= 144;
}

/// <summary>一块田在地图上的完整范围和村内编号。</summary>
public class FamilyFarmRectangle
{
    /// <summary>村内唯一田块编号。</summary>
    public int Id;
    /// <summary>矩形左下角横坐标。</summary>
    public int X;
    /// <summary>矩形左下角纵坐标。</summary>
    public int Y;
    /// <summary>矩形宽度。</summary>
    public int Width;
    /// <summary>矩形高度。</summary>
    public int Height;
    /// <summary>矩形包含的地格数。</summary>
    [JsonIgnore] public int Area => Width * Height;

    /// <summary>顺序枚举田块中的地格编号。</summary>
    public IEnumerable<int> Cells()
    {
        for (int y = Y; y < Y + Height; y++)
        for (int x = X; x < X + Width; x++) yield return x + y * MapBox.width;
    }
}

/// <summary>由一个家庭或单人农户经营的矩形，分割后仍记得原田范围。</summary>
public sealed class FamilyFarmPlot : FamilyFarmRectangle
{
    /// <summary>家庭编号，负数为未成家的个人编号，零为无主田。</summary>
    public long Owner;
    /// <summary>第一次分割前的完整田块，未分割的田以自身为准。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public FamilyFarmRectangle Original;

    /// <summary>检查建筑是否占用原田时使用的范围。</summary>
    [JsonIgnore] public FamilyFarmRectangle Footprint => Original ?? this;
}
