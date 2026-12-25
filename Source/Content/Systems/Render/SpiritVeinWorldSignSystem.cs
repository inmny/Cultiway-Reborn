using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.MapModeVisuals;
using Cultiway.Content.SpiritVeins;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.WorldEffects;
using Cultiway.Content.Visuals;
using Cultiway.Core;
using Cultiway.Core.Visuals;
using Friflo.Engine.ECS.Systems;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Systems.Render;

/// <summary>普通地图上的灵穴征兆跟随蓄灵、纯度和穴中主元素。</summary>
internal sealed class SpiritVeinWorldSignSystem : BaseSystem, IWorldStateClearable
{
    /// <summary>脚下灵穴和修士法印占用不同的遮挡顺序。</summary>
    private readonly MapSpriteEffects drawing = new(-8);
    /// <summary>天命和器影要在树冠和门户之前可读，地面的气脉仍然在脚下。</summary>
    private readonly MapSpriteEffects signsAbove = new(-1);
    /// <summary>地面反射和投影位于原版物体之后，地图模式借远景批次。</summary>
    private readonly MapSpriteEffects ground = new(1, ground: true);
    /// <summary>每个显示世界独占的环境光。</summary>
    private readonly WorldIllumination light = new();
    private readonly MapSpriteEffects horizon = new(60, true);
    /// <summary>灵脉地形变化时重建位置与材质，储量单独读当前值。</summary>
    private readonly List<WorldSign> signs = new();
    /// <summary>已画出位置的灵脉拓扑版本。</summary>
    private int topologyRevision = -1;

    /// <summary>灵脉专用地图开启时收起普通地图的征兆。</summary>
    protected override void OnUpdateGroup()
    {
        var manager = WorldboxGame.I?.SpiritVeins;
        bool mapModeActive = MapModes.SpiritVein != null && PlayerConfig.optionBoolEnabled(MapModes.SpiritVein.toggle_name);
        Core.Visuals.Forms.FormDrawBatch.Projection.Sweep();
        drawing.Begin();
        if (manager?.IsReady == true && !mapModeActive && MapBox.isRenderGameplay() && !MapBox.isRenderMiniMap())
        {
            if (topologyRevision != manager.TopologyRevision) Rebuild(manager);
            float time = (float)(World.world.getCurWorldTime() % 4096d);
            foreach (WorldSign sign in signs)
                if (SpatialVisualEffects.IsRelevant(sign.Position, sign.Width)) Draw(sign, time);
        }
        signsAbove.Begin();
        horizon.Begin();
        ground.Begin();
        bool map = MapBox.isRenderMiniMap();
        if (manager?.IsReady == true)
        {
            if (ModClass.I.SubWorldManager.FocusedInstanceId == null)
                OmenDrawing.Weather(map ? horizon : ground, map ? horizon : signsAbove, light, OpportunityWorld.Current, map);
            OmenDrawing.DrawSigns(map ? horizon : ground, map ? horizon : signsAbove, light, OpportunityWorld.Current, map);
            if (map) OmenDrawing.Horizon(horizon,OpportunityWorld.Current,(float)(World.world.getCurWorldTime()%6283.1853));
            else OmenDrawing.Draw(drawing,signsAbove);
        }
        light.Publish(PixelWorldCast.WorldEffectRoot(World.world), map);
        ground.Publish();
        horizon.Publish();
        signsAbove.Publish();
        drawing.Publish();
    }

    /// <summary>保留主穴、交龙地和上品以上副穴，原址枯竭时由实际余量压低画面。</summary>
    private void Rebuild(SpiritVeinManager manager)
    {
        signs.Clear();
        topologyRevision = manager.TopologyRevision;
        foreach (GatheringGround ground in manager.Grounds)
        {
            if (ground.Kind == GatheringGroundKind.Remnant) continue;
            if (ground.Kind is not (GatheringGroundKind.Main or GatheringGroundKind.Crossing) &&
                ground.Quality < GatheringGroundQuality.Upper) continue;
            SpiritVeinEye eye = manager.GetEye(ground.EyeId);
            signs.Add(new WorldSign(ground, eye, manager.GetSection(ground.SectionId)));
        }
    }

    /// <summary>脚下留下地纹，穴中冒出与地脉材质对应的短纹，满溢时亮一些。</summary>
    private void Draw(in WorldSign sign, float time)
    {
        float pulse = time * .71f + sign.Phase;
        float state = Mathf.Lerp(.08f, 1f, sign.Ground.FillRatio) * Mathf.Lerp(.2f, 1f, sign.Ground.Purity);
        ElementComposition composition = sign.Eye?.Composition ?? sign.Section?.Composition ?? default;
        Color ink = SpiritVeinMapRenderer.ResolveInkColor(composition, sign.Ground.Purity);
        Color bed = Color.Lerp(ink, Color.white, .18f);
        bed.a = .45f * state;
        drawing.Stamp(CultivationInk.RealmSeal(sign.Ground.Kind == GatheringGroundKind.Main ? 3 : 1),
            sign.Position, sign.Width, bed);
        for (int i = 0; i < 3; i++)
        {
            float age = Mathf.Repeat(pulse * .32f + i / 3f, 1f);
            float offset = Mathf.Sin(pulse + i * 2.2f) * sign.Width * (.14f + age * .23f);
            Vector2 at = sign.Position + new Vector2(offset, age * sign.Width * .46f);
            Color tint = Color.Lerp(ink, Color.white, .36f);
            tint.a = Mathf.Sin(age * Mathf.PI) * state * .69f;
            drawing.Stamp(sign.Material, at, sign.Width * (.25f - age * .09f), tint, Mathf.Sin(pulse + i) * 22f);
        }
    }

    /// <summary>清除旧世界的画稿和地脉引用。</summary>
    void IWorldStateClearable.ClearWorldState()
    {
        signs.Clear();
        topologyRevision = -1;
        drawing.Clear();
        signsAbove.Clear();
        ground.Clear();
        light.Clear();
        horizon.Clear();
        Core.Visuals.Forms.FormDrawBatch.Projection.Reset();
    }

    /// <summary>一处灵穴的稳定位置和画面素材。</summary>
    private readonly struct WorldSign
    {
        internal readonly GatheringGround Ground;
        internal readonly SpiritVeinEye Eye;
        internal readonly SpiritVeinSection Section;
        internal readonly Vector2 Position;
        internal readonly PixelImage Material;
        internal readonly float Width, Phase;

        /// <summary>按穴型选择不同轮廓，地块位置和品级取自灵脉本身。</summary>
        internal WorldSign(GatheringGround ground, SpiritVeinEye eye, SpiritVeinSection section)
        {
            Ground = ground;
            Eye = eye;
            Section = section;
            int tile = eye?.TileId ?? ground.CenterTileId;
            Position = new Vector2(tile % MapBox.width + .5f, tile / MapBox.width + .5f);
            Width = Mathf.Clamp(1.5f + (int)ground.Quality * .47f, 1.6f, 3.7f);
            Phase = PixelMotion.Noise(tile, ground.Id) * 6.28f;
            Material = eye?.Manifestation switch
            {
                SpiritEyeManifestation.SpiritSpring => CultivationInk.Element(ElementIndex.Water),
                SpiritEyeManifestation.StoneMarrow => CultivationInk.Element(ElementIndex.Earth),
                SpiritEyeManifestation.WoodBloom => CultivationInk.Element(ElementIndex.Wood),
                SpiritEyeManifestation.WindEye => CultivationInk.Stream,
                SpiritEyeManifestation.FireCave => CultivationInk.Element(ElementIndex.Fire),
                SpiritEyeManifestation.YinPool => CultivationInk.Element(ElementIndex.Neg),
                SpiritEyeManifestation.YangPool => CultivationInk.Element(ElementIndex.Pos),
                SpiritEyeManifestation.ChaosBreath => CultivationInk.Element(ElementIndex.Entropy),
                _ => CultivationInk.Star
            };
        }
    }
}
