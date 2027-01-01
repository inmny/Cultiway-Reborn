using System.Collections.Generic;
using System.Linq;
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
        List<PotionItem> hover = null;
        if (MapBox.isRenderGameplay() && !MapBox.isRenderMiniMap() &&
            ModClass.I.SubWorldManager?.FocusedInstanceId == null)
        {
            var mouse = PotionWorld.Book.Ground.Count > 0 && !World.world.isOverUI() &&
                !Input.GetMouseButton(0) && !Input.GetMouseButton(1) && !Input.GetMouseButton(2) &&
                Input.mouseScrollDelta.y == 0 ? World.world.getMouseTilePosCachedFrame() : null;
            foreach (var pair in PotionWorld.Book.Ground)
            {
                if ((uint)pair.Key >= World.world.tiles_list.Length) continue;
                var tile = World.world.tiles_list[pair.Key];
                if (!WarFogRenderer.CanSee(tile) || !SpatialVisualEffects.IsRelevant(tile.posV3, 1f)) continue;
                var sprite = SpriteTextureLoader.getSprite(pair.Value[0].Bottled ? Flask : Crystal);
                if (sprite == null || sprite.bounds.size.y <= 0) continue;
                if (tile == mouse) hover = pair.Value;
                drawing.Add(sprite, tile.posV3, 1.15f / sprite.bounds.size.y, Color.white);
            }
        }
        drawing.Publish();
        Hover(hover);
    }

    private List<PotionItem> shown;
    private int count;
    private int remaining;

    /// <summary>只在鼠标指向可见物品时合并同类原件，优先保留人物与菜单提示。</summary>
    private void Hover(List<PotionItem> pile)
    {
        if (shown == null && pile == null) return;
        var asset = Content.Tooltips.PotionDrop;
        if (asset == null) return;
        var active = Tooltip.findActive(t => t.asset == asset);
        if (pile == null || Tooltip.findActive(t => t.asset != asset) != null)
        {
            shown = null;
            active?.hide();
            return;
        }
        double today = WorldCalendar.Today;
        double oldest = today;
        foreach (var item in pile)
            if (item.GroundDay >= 0 && item.GroundDay < oldest) oldest = item.GroundDay;
        int days = System.Math.Max(0, (int)System.Math.Ceiling(PotionItem.AwakeningDays - (today - oldest)));
        if (active != null && shown == pile && count == pile.Count && days == remaining) return;
        remaining = days;
        shown = pile;
        count = pile.Count;
        string T(string key) => LocalizedTextManager.getText("Cultiway.Potion." + key);
        var lines = new List<string>();
        foreach (var group in pile.GroupBy(item => (item.Key, item.Bottled)))
        {
            var path = (Pathway)(group.Key.Key / 10);
            int rank = group.Key.Key % 10;
            string name = T(path.ToString() + rank + (rank == 0 ? "" : ".Name"));
            lines.Add(string.Format(T("DropLine"), T(path.ToString()), rank, name,
                T(rank == 0 ? "UniqueDrop" : group.Key.Bottled ? "Bottle" : "Material"), group.Count()));
        }
        lines.Add(days > 0 ? string.Format(T("AwakenWait"), days) : T("AwakenReady"));
        Tooltip.show(pile, asset.id, new TooltipData
        {
            tip_name = string.Format(T("DropTitle"), count),
            tip_description = string.Join("\n", lines) + "\n" + T("Draw"),
            tooltip_scale = .78f, is_sim_tooltip = false, sound_allowed = false
        });
    }

    /// <inheritdoc/>
    void IWorldStateClearable.ClearWorldState()
    {
        Hover(null);
        drawing.Clear();
    }
}
