using System;
using Friflo.Engine.ECS;

namespace Cultiway.Core.SubWorlds.Objects;

/// <summary>声明一个 Entity 属于小世界 Building 类别，并引用原版 BuildingAsset。</summary>
internal struct SubWorldBuilding : IComponent
{
    internal SubWorldBuilding(LocalObjectId localObjectId, string buildingAssetId, bool flip, string color, double appearanceTime)
    {
        if (!localObjectId.IsValid)
            throw new ArgumentException("Building LocalObjectId 无效", nameof(localObjectId));
        if (string.IsNullOrWhiteSpace(buildingAssetId))
            throw new ArgumentException("BuildingAsset ID 为空", nameof(buildingAssetId));
        LocalObjectId = localObjectId;
        BuildingAssetId = buildingAssetId;
        Flip = flip;
        Color = color;
        AppearanceTime = appearanceTime;
    }

    /// <summary>已受的实伤。沿用当前建筑原型最大耐久，未受损的旧档为零。</summary>
    internal int Damage;
    internal LocalObjectId LocalObjectId;
    internal string BuildingAssetId;
    /// <summary>沿用原版建筑的朝向规则。</summary>
    internal bool Flip;
    /// <summary>可选原版阵营配色编号。</summary>
    internal string Color;
    /// <summary>本地建成时间，场景已有建筑用负值。</summary>
    internal double AppearanceTime;
}
