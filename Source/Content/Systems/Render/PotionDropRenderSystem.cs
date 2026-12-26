using Cultiway.Abstract;
using Cultiway.Content.ExternalPotions;
using Cultiway.Content.MapModeVisuals;
using Cultiway.Content.Visuals;
using Cultiway.Core;
using Cultiway.Core.Visuals;
using Friflo.Engine.ECS.Systems;
using UnityEngine;

namespace Cultiway.Content.Systems.Render;

/// <summary>只在主地图当前能看见的落点绘制药瓶或特性，一处叠放只绘制一次。</summary>
internal sealed class PotionDropRenderSystem : BaseSystem, IWorldStateClearable
{
    /// <summary>复用地图物件图层，不为每个落点新建物体。</summary>
    private readonly MapSpriteEffects drawing = new(-1);
    /// <summary>药袋与地图共用的两张物品图。</summary>
    internal const string Crystal = "cultiway/icons/artifact_atoms/crystal";
    /// <summary>已装瓶的液体。</summary>
    internal const string Flask = "cultiway/icons/item_shapes/liquid/玉液琼浆";

    /// <inheritdoc/>
    protected override void OnUpdateGroup()
    {
        drawing.Begin();
        if (MapBox.isRenderGameplay() && !MapBox.isRenderMiniMap() &&
            ModClass.I.SubWorldManager?.FocusedInstanceId == null)
        {
            foreach (var pair in PotionWorld.Book.Ground)
            {
                if ((uint)pair.Key >= World.world.tiles_list.Length) continue;
                var tile = World.world.tiles_list[pair.Key];
                if (!WarFogRenderer.CanSee(tile) || !SpatialVisualEffects.IsRelevant(tile.posV3, 1f)) continue;
                var sprite = SpriteTextureLoader.getSprite(pair.Value[0].Bottled ? Flask : Crystal);
                if (sprite == null || sprite.bounds.size.y <= 0) continue;
                drawing.Add(sprite, tile.posV3, 1.15f / sprite.bounds.size.y, Color.white);
            }
        }
        drawing.Publish();
    }

    /// <inheritdoc/>
    void IWorldStateClearable.ClearWorldState() => drawing.Clear();
}
