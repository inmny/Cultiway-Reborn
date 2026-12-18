using UnityEngine;

namespace Cultiway.Content.Visuals;

/// <summary>在车斗内绘制实际乘客和原版仓库货物。</summary>
internal static class WagonLoadVisual
{
    /// <summary>原图中车斗底板到贴图底边的像素距离。</summary>
    private const float LandBedHeight = 8f;
    /// <summary>车斗上每四份货物显示为一层货堆。</summary>
    internal const int BundleSize = 4;

    /// <summary>只为镜头内已经绘制车身的马车显示载荷。</summary>
    /// <param name="asset">借用原版单位图层的贴图组。</param>
    internal static void Draw(QuantumSpriteAsset asset)
    {
        foreach (var wagon in Actors.Wagon.units)
        {
            if (!wagon.is_visible || !wagon.isAlive()) continue;

            var body = wagon.getLastColoredSprite();
            if (body == null) continue;
            var carrier = wagon.getSimpleComponent<Boat>();
            bool hasPassengers = carrier?.hasPassengers() == true;
            bool hasCargo = wagon.inventory.hasResources();
            if (!hasPassengers && !hasCargo) continue;

            // 涉水的四帧里，车斗底板会随水面交替升降一像素。
            float bedHeight = body.rect.height == 12f
                ? (body.name.EndsWith("_1", System.StringComparison.Ordinal) ||
                   body.name.EndsWith("_3", System.StringComparison.Ordinal) ? 4f : 5f)
                : LandBedHeight;
            var rotation = Quaternion.Euler(wagon.current_rotation);
            if (hasCargo)
            {
                int column = 0;
                foreach (var cargo in wagon.inventory.getResources())
                {
                    int amount = cargo.Value.amount;
                    var resource = AssetManager.resources.getSimple(cargo.Key);
                    if (amount <= 0 || resource?.gameplay_sprites is not { Length: > 0 }) continue;

                    var sprite = resource.getGameplaySprite();
                    int layers = (amount - 1) / BundleSize + 1;
                    for (int layer = 0; layer < Mathf.Min(layers, 3); layer++)
                        DrawOnBed(asset, wagon, body, rotation, sprite,
                            new Vector2(20f + column * 3.5f + layer * .25f, bedHeight + layer * 1.45f),
                            new Vector2(4f, 3f), layer);
                    if (++column == 3) break;
                }
            }

            if (!hasPassengers) continue;
            int seat = 0;
            foreach (var passenger in carrier.getPassengers())
            {
                if (!passenger.isAlive()) continue;

                // 前后两排各两个位置，两排稍微错开，让后排的头也露出来。
                bool front = seat >= 2;
                float x = (front ? 21f : 19.5f) + seat % 2 * 4.75f;
                float y = bedHeight + (front ? 0f : 2.75f);
                var sprite = passenger.getSpriteToRender();
                DrawOnBed(asset, wagon, body, rotation, sprite, new Vector2(x, y), new Vector2(4.75f, 7f), seat);
                if (++seat == 4) break;
            }
        }
    }

    /// <summary>把货物或人物的底边贴在车斗里，跟着车体旋转。</summary>
    /// <param name="asset">用来绘制载荷的贴图组。</param>
    /// <param name="wagon">正在绘制的马车。</param>
    /// <param name="body">当前车身帧，用于确定贴图中心。</param>
    /// <param name="rotation">当前车身朝向。</param>
    /// <param name="sprite">实际货物或乘客的贴图。</param>
    /// <param name="point">车斗内距离原图左下角的像素坐标。</param>
    /// <param name="room">在车斗内为这件载荷留出的宽高。</param>
    /// <param name="layer">决定货堆和前后排乘客的覆盖顺序。</param>
    private static void DrawOnBed(QuantumSpriteAsset asset, Actor wagon, Sprite body, Quaternion rotation,
        Sprite sprite, Vector2 point, Vector2 room, int layer)
    {
        if (sprite == null) return;

        var bounds = sprite.bounds;
        float pixelSize = wagon.current_scale.y / body.pixelsPerUnit;
        float scale = pixelSize * Mathf.Min(room.x / bounds.size.x, room.y / bounds.size.y);
        var offset = point - body.pivot;
        offset.x = offset.x * wagon.current_scale.x / body.pixelsPerUnit - bounds.center.x * scale;
        offset.y = offset.y * pixelSize - bounds.min.y * scale;
        Vector3 position = wagon.cur_transform_position + rotation * (Vector3)offset;
        position.z = wagon.cur_transform_position.z - .01f - layer * .001f;

        var rendered = QuantumSpriteLibrary.drawQuantumSprite(asset, position, pForceScaleTo: scale);
        rendered.setSprite(sprite);
        rendered.setLocalEulerAngles(wagon.current_rotation);
        var color = wagon.color;
        rendered.setColor(ref color);
    }
}
