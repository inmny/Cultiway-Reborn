using System.Collections.Generic;
using UnityEngine;

namespace Cultiway.Content.Visuals;

/// <summary>露天建筑分层显示。地面图与原图共用像素原点，人物和原版阴影处在铺地与前景之间。</summary>
internal static class BuildingGround
{
    /// <summary>建筑资产只登记图片路径。世界切换后不保留建筑对象或人物。</summary>
    private static readonly Dictionary<BuildingAsset, string> paths = new();

    /// <summary>贴图与建筑主图用相同的画幅和像素密度。</summary>
    internal static void Register(BuildingAsset building, string path) => paths[building] = path;

    /// <summary>只在原版已完成可见建筑采样后取图，不参与后台寻路和人物位置计算。</summary>
    internal static void Draw(QuantumSpriteAsset asset)
    {
        if (paths.Count == 0) return;
        var manager = World.world.buildings;
        var visible = manager.getVisibleBuildings();
        int count = manager.countVisibleBuildings();
        for (int i = 0; i < count; i++)
        {
            var building = visible[i];
            if (!paths.TryGetValue(building.asset, out string path) || !building.isNormal() || building.isOnRemove()) continue;
            DrawLayer(asset, i, path);
        }
    }

    /// <summary>以可见建筑主图为准叠放同画幅的像素图层，地面、灯火共用定位。</summary>
    internal static void DrawLayer(QuantumSpriteAsset asset, int i, string path)
    {
        var data = World.world.buildings.render_data;
        Sprite face = data.main_sprites[i];
        if (face == null || SpriteTextureLoader.getSprite(path) is not { } overlay) return;

        // 不同加载目录的轴心和单位可能不同，按同一像素位置对齐，保留翻转、旋转和建筑缩放。
        var shift = (overlay.pivot - face.pivot) / face.pixelsPerUnit;
        if (data.flip_x_states[i]) shift.x = -shift.x;
        var scale = data.scales[i];
        var origin = data.positions[i] + Quaternion.Euler(data.rotations[i]) * Vector3.Scale(shift, scale);
        scale *= overlay.pixelsPerUnit / face.pixelsPerUnit;
        var layer = asset.group_system.getNext();
        layer.setSprite(overlay);
        layer.setSharedMat(data.materials[i]);
        layer.setScale(ref scale);
        layer.setPosOnly(ref origin);
        layer.setRotation(ref data.rotations[i]);
        layer.setFlipX(data.flip_x_states[i]);
        layer.setColor(ref data.colors[i]);
    }
}
