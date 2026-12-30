using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Visuals;
using Cultiway.Content.Visuals.PixelFx;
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
    /// <summary>实地点印贴地，风柱、灵流和飞行的雨滴保留高度。</summary>
    private readonly MapSpriteEffects ground = new(-4, ground: true);
    private readonly WorldEffectBatch air = new();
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
            CultivationVisualProfile.For(system), EffectAnchor.Person(actor.id), formed));
    }

    /// <summary>真实转机或祈福成功才升起金色灵流。</summary>
    internal static void ShowFortune(Actor actor)
    {
        if (!actor.is_visible || actor.isInsideSomething() || RealmVisualManager.Instance?.VisualEnabled != true ||
            ModClass.I.SubWorldManager.IsAway(actor)) return;
        Pulses.Add(new Pulse(actor.current_position, 1.65f, 1.3f, default, PulseKind.Fortune, anchor: EffectAnchor.Person(actor.id)));
    }

    /// <summary>最后一股煞风结算以后才显示退云与碎光。</summary>
    internal static void ShowTribulationEnd(Actor actor, float size) =>
        Pulses.Add(new Pulse(actor.current_position, size * 5.3f, 1.95f, default, PulseKind.Tribulation));

    /// <summary>从当前地图读取雨滴位置。镜头隐藏时，已经开始的过程照常到期。</summary>
    protected override void OnUpdateGroup()
    {
        double now = World.world.getCurWorldTime();
        bool draw = MapBox.isRenderGameplay() && !MapBox.isRenderMiniMap() && !ModClass.I.SubWorldManager.FocusedInstanceId.HasValue;
        ground.Begin();
        air.Begin(PixelWorldCast.WorldEffectRoot(World.world), 0);
        falling.RemoveAll(entry => entry.Drop == null || !entry.Drop.active || entry.Drop.getCasterId() != entry.Token);
        Pulses.RemoveAll(entry => now - entry.Started >= entry.Duration);
        if (draw)
        {
            if (BreakthroughVisualManager.Instance?.Enabled == true)
                BalefulWindTribulationSkillService.Visit(Column, Shear);
            foreach (RainDrop entry in falling) DrawRain(entry);
            bool showPractice = RealmVisualManager.Instance.VisualEnabled;
            foreach (Pulse entry in Pulses)
                if ((entry.Kind != PulseKind.Practice || showPractice) &&
                    entry.Anchor.Project(0, entry.Center, out var at) && SpatialVisualEffects.IsRelevant(at, entry.Radius * 2f))
                    DrawPulse(entry, at, Mathf.Clamp01((float)(now - entry.Started) / entry.Duration));
        }
        ground.Publish();
        air.Publish();
    }

    /// <summary>九个风眼依次转亮，外圈标记已经承受的轮次，内侧风带给肉身留出缺口。</summary>
    private void Column(Vector2 at, int completed, int total)
    {
        if (!SpatialVisualEffects.IsRelevant(at, 14)) return;
        float turn = (float)(World.world.getCurWorldTime() % 64) * 3.6f;
        float load = (float)completed / total;
        var cold = new Color(.44f,.95f,.93f,.91f);
        var shade = new Color(.11f,.08f,.23f,.89f);
        for (int i=0; i<total; i++)
        {
            var point = at + CultivationInk.Orbit(i * 6.2831853f / total + turn * .073f, 3.7f, .69f);
            ground.Stamp(CultivationInk.Pill,point,.76f,shade);
            ground.Stamp(CultivationInk.Star,point,i == completed ? .86f : .59f,
                i<completed ? new Color(1,.77f,.39f) : i==completed ? Color.white : cold);
        }
        for (int band=0;band<3;band++)
        {
            float u = Mathf.Repeat(.18f*turn+band/3f,1);
            float r = 1.5f + 1.82f*u + .35f*load;
            Vector3 eye = new(at.x + .36f * Mathf.Sin(turn + u), at.y, 4.85f * u);
            for (int j=0;j<2;j++)
            {
                float angle = turn + u*2.3f + j*Mathf.PI;
                CultivationInk.Arc(air,eye,r,.44f,angle,2.34f,18,1.4f,shade);
                CultivationInk.Arc(air,eye+Vector3.forward*.12f,r,.44f,angle,2.36f,18,.92f,cold);
                var end = eye + (Vector3)CultivationInk.Orbit(angle+2.34f,r,.44f);
                air.Stamp(CultivationInk.Cloud,end,.93f+.8f*u,new Color(.52f,.47f,.79f,.89f));
            }
        }
    }

    /// <summary>刀风沿真实飞行前沿卷起。尾端才允许横向起伏，命中后由原有退云收束。</summary>
    private void Shear(Vector2 tip, Vector2 from, int passed)
    {
        if (!SpatialVisualEffects.IsRelevant(tip,5)) return;
        Vector2 forward = (tip-from).normalized;
        Vector2 across = new(-forward.y,forward.x);
        float angle = Mathf.Atan2(forward.y,forward.x)*Mathf.Rad2Deg;
        for (int side=-1;side<=1;side+=2)
        for (int i=0;i<10;i++)
        {
            float f=i/10f;
            Vector3 pos=tip+across*(side*f*(1.28f+.08f*passed))-forward*(3.9f*f*f);
            air.Stamp(CultivationInk.Stream,pos,.93f,new Color(.085f,.055f,.18f,1-f*.5f),angle-side*61*(1-f));
            air.Stamp(CultivationInk.Stream,pos+(Vector3)across*(.13f*side),.66f,
                new Color(.66f,1,.94f,1-f*.5f),angle-side*61*(1-f));
        }
        air.Stamp(CultivationInk.Star,tip,.61f,Color.white);
    }

    /// <summary>一枚带八种灵气颜色的雨滴沿真实原版轨迹下落。</summary>
    private void DrawRain(in RainDrop entry)
    {
        Vector3 center = entry.Drop.transform.position;
        center.y -= center.z;
        air.Stamp(CultivationInk.Element(ElementIndex.Water), center, .50f, entry.Tint, 180f);
        air.Stamp(CultivationInk.Stream, center + Vector3.forward * .43f, .88f,
            BreakthroughDrawing.WithAlpha(entry.Tint, .65f), -90f);
        air.Stamp(CultivationInk.Star, center + new Vector3(.19f, 0, .64f), .23f, new Color(1f, .99f, .85f, .77f));
    }

    /// <summary>取真实效果的位置和经过时间，画出聚拢或散开的方向。</summary>
    private void DrawPulse(in Pulse entry, Vector2 at, float progress)
    {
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
                    Vector3 point = at + CultivationInk.Orbit(angle, radius * step, .50f);
                    point.z += Mathf.Sin(step * Mathf.PI) * .95f;
                    float width = (.28f + Mathf.Sqrt(weight / entry.RootWeight) * .31f) * (1f - step * .27f);
                    air.Stamp(CultivationInk.Element(i), point, width,
                        BreakthroughDrawing.WithAlpha(CultivationInk.ElementColor(i), alpha), angle * 20f);
                }
                break;
            case PulseKind.Fortune:
                var gold = new Color(1f,.82f,.35f,alpha);
                ground.Stamp(CultivationInk.RealmSeal(2), at, radius * (2f - step), gold);
                for (int j = 0; j < 5; j++)
                {
                    float angle = j * Mathf.PI * .4f + step * 1.7f;
                    Vector3 mote = at + CultivationInk.Orbit(angle, radius * (1 - step), .43f);
                    mote.z += progress * .8f;
                    air.Stamp(CultivationInk.Stream, mote, radius * .37f, gold, angle * Mathf.Rad2Deg);
                }
                break;
            case PulseKind.Tribulation:
                ground.Stamp(CultivationInk.RealmSeal(4), at, radius * (1.2f + step * 2.2f), new Color(.76f, .91f, .99f, alpha));
                for (int i = 0; i < 7; i++)
                {
                    float angle = i * .898f;
                    Vector3 point = at + CultivationInk.Orbit(angle, radius * step * 1.46f);
                    point.z += .31f + Mathf.Sin(step * Mathf.PI) * radius * .37f;
                    Color color = i % 2 == 0 ? new Color(.77f, .91f, 1f, alpha) : new Color(.76f, .64f, 1f, alpha);
                    air.Stamp(CultivationInk.Stream, point, radius * (.83f - step * .56f), color, angle * Mathf.Rad2Deg);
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
                Vector3 rim = new(at.x, at.y, step * .45f);
                float span = radius * (1.1f - step * .63f);
                CultivationInk.Arc(air, rim, span, .40f, step * 1.8f, 4.6f, 8, radius * .51f, tipTint);
                if (entry.Profile.Drawing != CultivationVisualProfile.Form.Xian)
                    for (int i = 0; i < 2; i++)
                        air.Stamp(entry.Profile.Emblem, rim + (Vector3)CultivationInk.Orbit(step * 3f + i * Mathf.PI, span),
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
        air.Clear();
    }

    /// <summary>共享画层上各自拥有短演出的三种修炼事件。</summary>
    private enum PulseKind { Practice, Tribulation, Root, Fortune }

    /// <summary>只保存作画所需的落点和实际应用的灵根组成。</summary>
    private readonly struct Pulse
    {
        /// <summary>以人物为中心的脉冲随人移动，落点事件使用原地。</summary>
        internal readonly EffectAnchor Anchor;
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
            CultivationVisualProfile profile = null, EffectAnchor anchor = default, bool formed = false)
        {
            Center = center;
            Anchor = anchor;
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
