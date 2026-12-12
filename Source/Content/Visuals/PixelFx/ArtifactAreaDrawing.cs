using System.Collections.Generic;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Combat;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Utils.Extension;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.PixelFx;
using Cultiway.Core.Visuals;
using Friflo.Engine.ECS;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>可由不同器形选用的法域与命中轮廓。</summary>
internal enum ArtifactAreaLook { Mirror, Seal, Inward, Furnace, Rampart, Canopy, Shadow, Souls, Banner, Pearl, Veil }

/// <summary>同一种结果在画面上需要表达的区别。</summary>
internal enum ArtifactResultMark { Ordinary, Cleanse, Reveal, Dispel, Bind, Ward, Burn, Store, Heal, Spirit, Return, Follow, GuardBroken, GuardRecovered, Project, Summon, Backlash }

/// <summary>法宝从当前世界的部署、维持与实际接触驱动同一份画面。</summary>
internal static partial class ArtifactAreaDrawing
{
    private static readonly Dictionary<(Entity, string), Area> fields = new();
    private static readonly List<(Entity, string)> expired = new();
    private static readonly List<Flash> flashes = new();
    private static long nextId;

    /// <summary>演武只借用画法和成品配色，局部画稿由预览窗口持有。</summary>
    internal static Area LocalArea(ArtifactAbilityAsset asset, ArtifactAreaLook look, float radius) =>
        new(default, null, asset.id, 0, default, radius, true, false, look, Colors(look), default, default, asset);

    internal static Area Prepare(ArtifactAbilityExecutionContext context, ArtifactAbilityAsset asset,
        string instance, Vector2 center, float radius, bool sustained, bool selected, ElementComposition element)
    {
        if (asset.area_look is not { } look) return null;
        if (sustained && fields.TryGetValue((context.artifact, instance), out var live) && !live.Closing)
            return live;
        var anchor = context.artifact.TryGetComponent(out ArtifactDeployment deployment) ? deployment.ResolveBodyAnchor() : look switch
        {
            ArtifactAreaLook.Inward => ArtifactBodyAnchorRef.Appearance("focus", "center"),
            ArtifactAreaLook.Mirror => ArtifactBodyAnchorRef.Appearance("surface", "center"),
            _ => new ArtifactBodyAnchorRef(ArtifactBodyAnchorKind.Center)
        };
        return new Area(context.artifact, instance, asset.id, context.ResolveCarrierActor()?.id ?? 0,
            center, radius, sustained, selected, look, Colors(look, element), anchor, context, asset);
    }

    /// <summary>原件部署已经落定时，从真实范围预备法域的底纹。</summary>
    internal static void Deploy(ArtifactAbilityExecutionContext context, in ArtifactDeployment deployment)
    {
        var abilities = context.artifact.GetComponent<ArtifactAbilitySet>().abilities;
        foreach (var ability in abilities)
        {
            if (ability.instance_id != deployment.ability_instance_id) continue;
            var asset = Libraries.Manager.ArtifactAbilityLibrary.get(ability.ability_id);
            if (asset?.area_look == null || asset.active_use?.ResolveEffectRadius == null) return;
            float radius = asset.active_use.ResolveEffectRadius(context, ability);
            if (radius > 0f) Prepare(context, asset, ability.instance_id, deployment.origin, radius,
                sustained: true, selected: false, default)?.Begin();
            return;
        }
    }

    /// <summary>停止原活动后，刚结束的底纹只有很短的视觉余势。</summary>
    internal static void End(Entity artifact, string instance)
    {
        ArtifactBodyDrawing.End(artifact, instance);
        if (fields.TryGetValue((artifact, instance), out var area)) area.End();
    }

    /// <summary>画布自行投影离地高度，优先读取原模型未投影的挂点。</summary>
    private static Vector3 ReadAnchor(Entity item, ArtifactBodyAnchorRef anchor, Vector3 fallback)
    {
        if (!item.IsAvailable() || !item.HasComponent<Cultiway.Core.Components.Position>()) return fallback;
        return ArtifactManifestationTools.TryResolveSpatialBodyAnchor(item, anchor, out Vector3 point)
            ? point : ArtifactManifestationTools.ResolveWorldAnchor(item, anchor);
    }

    /// <summary>独立确认的反送、出现和破隐沿同一组反馈画法提交。</summary>
    internal static void Show(ArtifactAbilityExecutionContext context, ArtifactAbilityAsset asset,
        in SpellEvent result, ArtifactResultMark mark = ArtifactResultMark.Ordinary)
    {
        if (asset.area_look is not { } look) return;
        if (World.world == null) return;
        double now = World.world.getCurWorldTime();
        long id = --nextId;
        Note(asset.id, id, now, context.ResolveCarrierActor()?.id ?? 0, 0, result, mark);
        var body = ArtifactBodyDrawing.Find(context.artifact);
        flashes.Add(new Flash(now, look, Colors(look), result, mark, result.From ?? result.Point, id, body: body));
    }

    /// <summary>没有部署法域的原件也可从真实受理或反应开始显化。</summary>
    internal static ArtifactBodyDrawing.Body BeginBody(ArtifactAbilityExecutionContext context, ArtifactAbilityAsset asset,
        string instance, Vector3? aim = null, float duration = 0f, bool reaction = false, ElementComposition element = default)
    {
        if (asset.area_look is not { } look) return null;
        return ArtifactBodyDrawing.Begin(context, asset, instance, new ArtifactBodyAnchorRef(ArtifactBodyAnchorKind.Center),
            Parse(Colors(look, element).Bright), duration, aim, reaction);
    }

    /// <summary>短反应读取已经发生的挡击、恢复或转伤。</summary>
    internal static void React(ArtifactAbilityExecutionContext context, ArtifactAbilityAsset asset, string instance,
        in SpellEvent result, ArtifactResultMark mark = ArtifactResultMark.Ordinary, Vector3? aim = null)
    {
        var body = BeginBody(context, asset, instance, aim, .48f, reaction: true);
        if (body != null)
        {
            double now = World.world.getCurWorldTime();
            if (body.Instance == instance) body.Pulse(now, aim);
            else body.Accent(now);
        }
        Show(context, asset, result, mark);
    }

    /// <summary>形体按实际时间绘制，持续底纹和短反馈共用现有的地面、离地画层。</summary>
    internal static bool Draw(PixelWorldCanvas ground, PixelWorldCanvas behind, PixelWorldCanvas air, double now,
        out bool drewBehind)
    {
        bool drawn = false;
        drewBehind = false;
        foreach (var entry in fields)
        {
            Area area = entry.Value;
            if (!area.Item.IsAvailable()) area.End();
            double closing = area.Closing ? now - area.Ended : 0d;
            if (closing >= FieldTail) expired.Add(entry.Key);
            else if (closing < FieldTail && SpatialVisualEffects.IsRelevant(area.Center, area.Radius + 2f))
            {
                drewBehind |= PaintField(ground, behind, air, area, now);
                drawn = true;
            }
        }
        foreach (var key in expired) fields.Remove(key);
        expired.Clear();
        int detailBudget = 96;
        for (int index = flashes.Count - 1; index >= 0; --index)
        {
            Flash flash = flashes[index];
            float age = (float)(now - flash.At);
            if (age >= flash.Life) flashes.RemoveAt(index);
            else if (detailBudget > 0 && (SpatialVisualEffects.IsRelevant(flash.Result.Point, 3f) ||
                flash.Result.From is { } from && SpatialVisualEffects.IsRelevant(from, 3f) ||
                flash.Body?.Frame is { Sampled: true } frame && SpatialVisualEffects.IsRelevant(frame.Anchor, 3f)))
            {
                detailBudget--;
                drewBehind |= PaintFlash(ground, behind, air, flash, Clamp01(age / flash.Life));
                drawn = true;
            }
        }
        return drawn;
    }

    internal static bool Any => fields.Count != 0 || flashes.Count != 0;
    internal static bool HasFields => fields.Count != 0 || flashes.Count != 0;

    /// <summary>换图时清掉旧活动和余势。</summary>
    internal static void Clear()
    {
        fields.Clear();
        ArtifactBodyDrawing.Clear();
        expired.Clear();
        flashes.Clear();
    }

    /// <summary>让原件在确认发力时带上器身反光，继续用真实模型和挂点。</summary>
    internal static SpatialVisualMeshInstance PaintBody(Entity item, in SpatialVisualMeshInstance pose)
    {
        bool deployed = item.TryGetComponent(out ArtifactDeployment deployment);
        if (ArtifactBodyDrawing.UsesActiveBody(item)) return ArtifactBodyDrawing.Paint(item, pose, World.world.getCurWorldTime());
        if (!deployed || !fields.TryGetValue((item, deployment.ability_instance_id), out var area) || area.Closing) return pose;
        double now = World.world.getCurWorldTime();
        float beat = 1f - Clamp01((float)(now - area.LastPulse) / .27f);
        float opening = 1f - Clamp01((float)(now - area.Started) / .35f);
        float strength = Max(beat, opening);
        Vector3 anchor = area.AnchorPoint;
        Color shine = area.BrightColor;
        shine.a = .15f + strength * .66f;
        float dip = area.Look is ArtifactAreaLook.Seal or ArtifactAreaLook.Rampart ? -.12f : .17f;
        float scale = 1.15f + .55f * strength;
        return pose.WithPixelBody(new SpatialPixelBody(shine, anchor, scale, Vector3.forward * (dip * strength)));
    }

    private static Color Parse(string text) => ColorUtility.TryParseHtmlString(text, out var color) ? color : Color.white;

    /// <summary>记录真实时点与触点供游戏录像复核。</summary>
    private static void Note(string ability, long id, double at, long source, int sequence,
        in SpellEvent result, ArtifactResultMark mark)
    {
        if (!PixelFxExport.Recording) return;
        EffectEventKind kind = result.Kind switch
        {
            SpellEventKind.Damage => EffectEventKind.Damage,
            SpellEventKind.Blocked or SpellEventKind.Intercepted => EffectEventKind.Clash,
            SpellEventKind.Reflected => EffectEventKind.Reflected,
            SpellEventKind.Released => EffectEventKind.Released,
            SpellEventKind.Pulse => EffectEventKind.Active,
            SpellEventKind.Expired => EffectEventKind.Ended,
            _ => EffectEventKind.Contact
        };
        var value = new EffectEvent(kind, at, PixelFxMeshView.Shared(result.Point),
            PixelFxMeshView.Shared(result.Direction), result.Amount, -1, sequence, source, result.Target,
            mark == ArtifactResultMark.Ordinary ? result.Kind.ToString() : mark.ToString());
        PixelFxExport.Note(ability, id, in value);
    }

    /// <summary>一次已受理的法域，记录每拍及其真实出力位置。</summary>
    internal sealed class Area(Entity item, string instance, string ability, long source, Vector2 center, float radius,
        bool sustained, bool selected, ArtifactAreaLook look, ArtPalette palette, ArtifactBodyAnchorRef anchor,
        ArtifactAbilityExecutionContext context, ArtifactAbilityAsset asset)
    {
        internal readonly Entity Item = item;
        internal readonly string Instance = instance;
        internal readonly ArtifactBodyProfile BodyProfile = asset.area_body;
        internal ArtifactBodyDrawing.Body Body { get; private set; }
        internal ArtifactBodyDrawing.BodyFrame Frame => Body?.Frame ?? default;
        internal Vector2 Center { get; private set; } = center;
        internal float Radius { get; private set; } = radius;
        internal readonly ArtifactAreaLook Look = look;
        internal readonly ArtPalette Palette = palette;
        internal readonly long Id = item.IsNull ? -1 : --nextId;
        internal Color BrightColor { get; } = Parse(palette.Bright);
        internal double Started { get; private set; } = double.NaN;
        internal double LastPulse { get; private set; } = double.NegativeInfinity;
        private double firstPulse = double.PositiveInfinity;
        internal double Ended { get; private set; } = double.NaN;
        internal bool Closing => !double.IsNaN(Ended);
        private int sequence;
        private Vector3 lastAnchor = center;

        internal Vector3 AnchorPoint => Item.IsNull ? lastAnchor : ReadAnchor(Item, anchor, lastAnchor);

        internal void DrawLocal(PixelWorldCanvas ground, PixelWorldCanvas air, Vector2 point, Vector3 outlet,
            float now, float began, float pulse, float end)
        {
            Center = point;
            lastAnchor = outlet;
            Started = 0;
            firstPulse = began;
            LastPulse = pulse;
            Ended = now >= end ? end : double.NaN;
            PaintField(ground, air, air, this, now);
        }

        /// <summary>召回后余下的雾仍收向器口最后部署的位置。</summary>
        internal Vector3 DrawAnchor => Frame.Sampled ? Frame.Anchor : Closing ? lastAnchor : AnchorPoint;

        /// <summary>器身先完成起手，铺开和发力等第一拍实际生效再出现。</summary>
        internal float TimeSinceRelease(double now) =>
            (float)(now - System.Math.Max(Started + (BodyProfile?.Motion?.ReadyTime ?? .20f), firstPulse));

        /// <summary>只在正式施放受理后出现，恢复活动后从当前挂点开始。</summary>
        internal void Begin()
        {
            if (!double.IsNaN(Started)) return;
            Started = World.world.getCurWorldTime();
            lastAnchor = AnchorPoint;
            if (sustained) fields[(Item, Instance)] = this;
            if (BodyProfile != null)
                Body = ArtifactBodyDrawing.Begin(context, asset, Instance, anchor, BrightColor,
                    selected ? .52f : 0f, selected ? (Vector3?)Center : null);
            Note(ability, Id, Started, source, 0, new SpellEvent(SpellEventKind.Released, lastAnchor), default);
            if (selected) Add(new SpellEvent(SpellEventKind.Travelled, Center, from: lastAnchor), default);
        }

        /// <summary>定时圆面的接触窗口真正开放后才加强画面。</summary>
        internal void Pulse(Vector2 actualCenter, float actualRadius)
        {
            if (Closing) return;
            Center = actualCenter;
            Radius = actualRadius;
            LastPulse = World.world.getCurWorldTime();
            bool first = double.IsPositiveInfinity(firstPulse);
            firstPulse = System.Math.Min(firstPulse, LastPulse);
            if (Body?.Instance == Instance) Body.Pulse(LastPulse, selected ? (Vector3?)Center : null);
            else Body?.Accent(LastPulse);
            lastAnchor = AnchorPoint;
            sequence++;
            var result = new SpellEvent(SpellEventKind.Pulse, Center, amount: Radius);
            if (!sustained && !selected) Add(result, default);
            else Note(ability, Id, LastPulse, source, sequence, result, default);
            if (first && Look == ArtifactAreaLook.Shadow)
                Add(new SpellEvent(SpellEventKind.Travelled, Center, amount: Radius), ArtifactResultMark.Project);
        }

        /// <summary>同一拍可以取得实际状态、扣血、受力及资源变化。</summary>
        internal void Add(in SpellEvent result, ArtifactResultMark mark = ArtifactResultMark.Ordinary)
        {
            double now = World.world.getCurWorldTime();
            Vector3 origin = AnchorPoint;
            SpellEvent display = mark == ArtifactResultMark.Store
                ? new SpellEvent(result.Kind, origin, result.Target, result.Amount, result.Direction, SpellSubject.Object)
                : result;
            Note(ability, Id, now, source, sequence, display, mark);
            if (display.Kind == SpellEventKind.Released) return;
            var mounted = BodyProfile?.Motion != null || mark == ArtifactResultMark.Store ||
                display.Kind == SpellEventKind.ResourceDrained ? this : null;
            flashes.Add(new Flash(now, Look, Palette, display, mark, origin, Id, mounted, Body));
        }

        /// <summary>活动退出后保留已确认的短反馈，范围底纹收束。</summary>
        internal void End()
        {
            if (Closing) return;
            if (Look == ArtifactAreaLook.Inward) lastAnchor = AnchorPoint;
            Ended = World.world.getCurWorldTime();
            Note(ability, Id, Ended, source, sequence, new SpellEvent(SpellEventKind.Expired, Center), default);
        }
    }

    /// <summary>同一个活动可有多拍。每拍在实际接触阶段只登记一次。</summary>
    internal sealed class Beat(Area area, Vector2 center, float radius)
    {
        private bool confirmed;

        internal void Begin() => area.Begin();

        internal void Confirm()
        {
            if (confirmed) return;
            confirmed = true;
            area.Pulse(center, radius);
        }

        internal void Follow(SpellEvent contact, SpellEvent release) => area.Add(
            new SpellEvent(SpellEventKind.Arrived, release.Point, release.Target, 1f, release.Direction, from: contact.Point),
            ArtifactResultMark.Follow);

        internal void Report(in SpellEvent result, ArtifactResultMark mark = ArtifactResultMark.Ordinary)
        {
            Confirm();
            area.Add(result, mark);
        }
    }

    /// <summary>画面所需的明暗层，材质在登记时选定。</summary>
    internal readonly struct ArtPalette(string dark, string mid, string bright, string core)
    {
        internal readonly string Dark = dark, Mid = mid, Bright = bright, Core = core;
    }

    /// <summary>短反馈只持有数值和已确认的结果。</summary>
    private readonly struct Flash(double at, ArtifactAreaLook look, ArtPalette palette, SpellEvent result,
        ArtifactResultMark mark, Vector3 anchor, long seed, Area mounted = null, ArtifactBodyDrawing.Body body = null)
    {
        internal readonly double At = at;
        internal readonly ArtifactAreaLook Look = look;
        internal readonly ArtPalette Palette = palette;
        internal readonly SpellEvent Result = result;
        internal readonly ArtifactResultMark Mark = mark;
        internal readonly Vector3 Anchor = anchor;
        internal readonly long Seed = seed;
        internal readonly Area Mounted = mounted;
        internal readonly ArtifactBodyDrawing.Body Body = body;
        internal Vector3 Outlet => Body?.Frame is { Sampled: true } frame ? frame.Anchor : Anchor;
        internal Vector3 ReverseOutlet => Body?.Frame is { Sampled: true } frame ? frame.Reverse : Anchor;
        internal float Life => Result.Kind switch
        {
            SpellEventKind.StatusApplied when Mark == ArtifactResultMark.Bind => .56f,
            SpellEventKind.ResourceDrained or SpellEventKind.ResourceRestored or SpellEventKind.Healed => .48f,
            SpellEventKind.StatusCleared or SpellEventKind.Arrived or SpellEventKind.Expired => .46f,
            _ => .30f
        };
    }
}
