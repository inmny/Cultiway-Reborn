using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Visuals;
using Cultiway.Core.Components;
using Cultiway.Core.Libraries;
using Cultiway.Core.Visuals;
using Cultiway.Core.WorldTools;
using Friflo.Engine.ECS.Systems;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Systems.Render;

/// <summary>收集闭关、渡劫余势与灵根雨事件，用实际发生的位置画出短时反馈。</summary>
internal sealed class CultivationPulseRenderSystem : BaseSystem, IWorldStateClearable
{
    /// <summary>落地特效和飞行中的雨滴分别按原有遮挡顺序绘制。</summary>
    private readonly MapSpriteEffects ground = new(-4), rain = new(2);
    /// <summary>本世界中还没有收尾的画面。</summary>
    private static readonly List<Pulse> Pulses = new();
    /// <summary>在空中的真实雨滴。编号在原版回收后可辨认旧雨滴。</summary>
    private readonly List<RainDrop> falling = new();

    /// <summary>监听灵根雨的实际投放与落地结果。</summary>
    internal CultivationPulseRenderSystem()
    {
        ElementRootRainService.DropLaunched += (drop, composition) => falling.Add(new RainDrop(drop, composition));
        ElementRootRainService.RootApplied += (actor, root) =>
            Pulses.Add(new Pulse(actor.current_position, .85f, 1.45f, root, PulseKind.Root));
    }

    /// <summary>闭关、操练或小层次修成后，在真实位置画一次对应体系的短反馈。</summary>
    internal static void ShowPractice(Actor actor, BaseCultisysAsset system, float size = 0f)
    {
        // 近景由随身形体响应，地面只留一圈很短的起势，不再遮盖人物和法器。
        bool formed = RealmDisplayRenderSystem.Exert(actor);
        if (RealmVisualManager.Instance?.VisualEnabled != true || !actor.is_visible || actor.isInsideSomething() ||
            ModClass.I.SubWorldManager.IsAway(actor)) return;
        float radius = (size > 0f ? size : Mathf.Clamp(actor.actor_scale, .35f, .8f)) * 2.6f;
        Pulses.Add(new Pulse(actor.current_position, radius, 1.16f, default, PulseKind.Practice,
            CultivationVisualProfile.For(system), formed));
    }

    /// <summary>真实转机或祈福成功才升起金色灵流。</summary>
    internal static void ShowFortune(Actor actor)
    {
        if (!actor.is_visible || actor.isInsideSomething() || RealmVisualManager.Instance?.VisualEnabled != true ||
            ModClass.I.SubWorldManager.IsAway(actor)) return;
        Pulses.Add(new Pulse(actor.current_position, 1.65f, 1.3f, default, PulseKind.Fortune));
    }

    /// <summary>最后一股煞风结算以后才显示退云与碎光。</summary>
    internal static void ShowTribulationEnd(Actor actor, float size) =>
        Pulses.Add(new Pulse(actor.current_position, size * 5.3f, 1.95f, default, PulseKind.Tribulation));

    /// <summary>从当前地图读取雨滴位置。镜头隐藏时，已经开始的过程照常到期。</summary>
    protected override void OnUpdateGroup()
    {
        double now = World.world.getCurWorldTime();
        bool draw = MapBox.isRenderGameplay() && !MapBox.isRenderMiniMap();
        ground.Begin();
        rain.Begin();
        falling.RemoveAll(entry => entry.Drop == null || !entry.Drop.active || entry.Drop.getCasterId() != entry.Token);
        Pulses.RemoveAll(entry => now - entry.Started >= entry.Duration);
        if (draw)
        {
            foreach (RainDrop entry in falling) DrawRain(entry);
            bool showPractice = RealmVisualManager.Instance.VisualEnabled;
            foreach (Pulse entry in Pulses)
                if ((entry.Kind != PulseKind.Practice || showPractice) &&
                    SpatialVisualEffects.IsRelevant(entry.Center, entry.Radius * 2f))
                    DrawPulse(entry, Mathf.Clamp01((float)(now - entry.Started) / entry.Duration));
        }
        ground.Publish();
        rain.Publish();
    }

    /// <summary>一枚带八种灵气颜色的雨滴沿真实原版轨迹下落。</summary>
    private void DrawRain(in RainDrop entry)
    {
        Vector2 center = entry.Drop.transform.position;
        rain.Stamp(CultivationInk.Element(ElementIndex.Water), center, .50f, entry.Tint, 180f);
        rain.Stamp(CultivationInk.Stream, center + Vector2.up * .43f, .88f,
            BreakthroughDrawing.WithAlpha(entry.Tint, .65f), -90f);
        rain.Stamp(CultivationInk.Star, center + new Vector2(.19f, .64f), .23f, new Color(1f, .99f, .85f, .77f));
    }

    /// <summary>取真实效果的位置和经过时间，画出聚拢或散开的方向。</summary>
    private void DrawPulse(in Pulse entry, float progress)
    {
        Vector2 at = entry.Center;
        float radius = entry.Radius;
        float step = PixelMotion.EaseOut(progress);
        float alpha = BreakthroughDrawing.Rise(progress, 0f, .13f) * (1f - BreakthroughDrawing.Rise(progress, .45f, 1f));
        switch (entry.Kind)
        {
            case PulseKind.Root:
                ground.Stamp(CultivationInk.RealmSeal(2), at, radius * (.90f + step * 2.15f), new Color(.71f, 1f, .89f, alpha));
                int lane = 0;
                for (int i = 0; i < ElementIndex.Count; i++)
                {
                    float weight = entry.Root[i];
                    if (weight <= 0f) continue;
                    float angle = Mathf.PI * 2f * lane++ / entry.RootCount + progress * .86f;
                    Vector2 point = at + CultivationInk.Orbit(angle, radius * step, .50f);
                    point.y += Mathf.Sin(step * Mathf.PI) * .95f;
                    float width = (.28f + Mathf.Sqrt(weight / entry.RootWeight) * .31f) * (1f - step * .27f);
                    ground.Stamp(CultivationInk.Element(i), point, width,
                        BreakthroughDrawing.WithAlpha(CultivationInk.ElementColor(i), alpha), angle * 20f);
                }
                break;
            case PulseKind.Fortune:
                var gold = new Color(1f,.82f,.35f,alpha);
                ground.Stamp(CultivationInk.RealmSeal(2), at, radius * (2f - step), gold);
                for (int j = 0; j < 5; j++)
                {
                    float angle = j * Mathf.PI * .4f + step * 1.7f;
                    var mote = at + CultivationInk.Orbit(angle, radius * (1 - step), .43f);
                    mote.y += progress * .8f;
                    ground.Stamp(CultivationInk.Stream, mote, radius * .37f, gold, angle * Mathf.Rad2Deg);
                }
                break;
            case PulseKind.Tribulation:
                ground.Stamp(CultivationInk.RealmSeal(4), at, radius * (1.2f + step * 2.2f), new Color(.76f, .91f, .99f, alpha));
                for (int i = 0; i < 7; i++)
                {
                    float angle = i * .898f;
                    Vector2 point = at + CultivationInk.Orbit(angle, radius * step * 1.46f);
                    point.y += .31f + Mathf.Sin(step * Mathf.PI) * radius * .37f;
                    Color color = i % 2 == 0 ? new Color(.77f, .91f, 1f, alpha) : new Color(.76f, .64f, 1f, alpha);
                    ground.Stamp(CultivationInk.Stream, point, radius * (.83f - step * .56f), color, angle * Mathf.Rad2Deg);
                }
                break;
            default:
                if (entry.Formed)
                {
                    ground.Stamp(CultivationInk.RealmSeal(0), at, (1 + step) * Mathf.Min(1, radius),
                        BreakthroughDrawing.WithAlpha(entry.Profile.Highlight, alpha * .48f));
                    break;
                }
                Color baseTint = BreakthroughDrawing.WithAlpha(entry.Profile.Primary, alpha * .64f);
                Color tipTint = BreakthroughDrawing.WithAlpha(entry.Profile.Highlight, alpha);
                ground.Stamp(CultivationInk.RealmSeal(1), at, radius * (2.1f - step), baseTint);
                Vector2 rim = at + Vector2.up * (step * .45f);
                float span = radius * (1.1f - step * .63f);
                CultivationInk.Arc(ground, rim, span, .40f, step * 1.8f, 4.6f, 8, radius * .51f, tipTint);
                if (entry.Profile.Drawing != CultivationVisualProfile.Form.Xian)
                    for (int i = 0; i < 2; i++)
                        ground.Stamp(entry.Profile.Emblem, rim + CultivationInk.Orbit(step * 3f + i * Mathf.PI, span),
                            radius * .37f, tipTint);
                break;
        }
    }

    /// <summary>离开世界时丢弃所有旧位置和原版雨滴引用。</summary>
    void IWorldStateClearable.ClearWorldState()
    {
        falling.Clear();
        Pulses.Clear();
        ground.Clear();
        rain.Clear();
    }

    /// <summary>共享画层上各自拥有短演出的三种修炼事件。</summary>
    private enum PulseKind { Practice, Tribulation, Root, Fortune }

    /// <summary>只保存作画所需的落点和实际应用的灵根组成。</summary>
    private readonly struct Pulse
    {
        internal readonly Vector2 Center;
        internal readonly float Radius, Duration, RootWeight;
        internal readonly double Started;
        internal readonly ElementRoot Root;
        internal readonly int RootCount;
        internal readonly PulseKind Kind;
        internal readonly bool Formed;
        /// <summary>练习反馈使用的体系画风。</summary>
        internal readonly CultivationVisualProfile Profile;

        /// <summary>当实际事件发生时记录时间，并统计参与落地画面的元素。</summary>
        internal Pulse(Vector2 center, float radius, float duration, ElementRoot root, PulseKind kind,
            CultivationVisualProfile profile = null, bool formed = false)
        {
            Center = center;
            Formed = formed;
            Radius = radius;
            Duration = duration;
            Root = root;
            Kind = kind;
            Profile = profile;
            Started = World.world.getCurWorldTime();
            RootCount = 0;
            RootWeight = 0f;
            for (int i = 0; i < ElementIndex.Count; i++)
            {
                if (root[i] <= 0f) continue;
                RootWeight += root[i];
                RootCount++;
            }
        }
    }

    /// <summary>跟随原版雨滴的真实位置，按投放时冻结的配方染色。</summary>
    private readonly struct RainDrop
    {
        internal readonly Drop Drop;
        internal readonly long Token;
        internal readonly Color Tint;

        /// <summary>在投放时记录占比最高的主色，落地后再逐一展开。</summary>
        internal RainDrop(Drop drop, float[] composition)
        {
            Drop = drop;
            Token = drop.getCasterId();
            int strongest = 0;
            for (int i = 1; i < ElementIndex.Count; i++)
                if (composition[i] > composition[strongest]) strongest = i;
            Tint = Color.Lerp(CultivationInk.ElementColor(strongest), Color.white, .28f);
        }
    }
}
