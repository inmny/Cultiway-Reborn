using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Visuals;
using Cultiway.Core;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Utils.Extension;
using Cultiway.Core.Components;
using Cultiway.Core.Progression;
using Cultiway.Core.SubWorlds.Runtime;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Systems.Render;

/// <summary>按人物的实际境界、金丹元婴和灵根作画，三个设置可分别开关。</summary>
internal sealed partial class RealmDisplayRenderSystem : QuerySystem<ActorBinder>, IWorldStateClearable
{
    /// <summary>法印贴脚、灵根星点绕身、境界标记在头顶。</summary>
    private readonly MapSpriteEffects aura = new(-5, ground: true), indicators = new(5);
    /// <summary>绕身灵根保留轨道与离地高度。</summary>
    private readonly WorldEffectBatch elements = new();

    /// <summary>复用本帧逐个角色收集到的修炼体系，避免每个角色分配新列表。</summary>
    private readonly List<RealmMark> owned = new();
    /// <summary>只放本人的有效头顶标记，靠拢后以本人的头顶为中心重新排列。</summary>
    private readonly List<(int Index, bool Breaking)> stamps = new(4);

    /// <summary>同一小块屏幕只给少量角色画完整随身细节。</summary>
    private readonly Dictionary<Vector2Int, int> occupied = new();
    /// <summary>只在上帧近景超过额度时分区，沿用已有入镜统计，不再遍历一次人口。</summary>
    private readonly HashSet<Vector2Int> detailedCells = new();
    /// <summary>沿用上帧入镜格数。分区越密，随身纹样越收敛，所在位置与物件尺寸不变。</summary>
    private int subdivision;
    private float detailScale;
    private long focus;
    private bool showBreakthrough;
    private readonly Presence presence = new();
    private float pixels;
    private bool drawAura, drawRoots, drawIndicators;

    /// <summary>只读取属于当前世界的有效人物。</summary>
    internal RealmDisplayRenderSystem() => Filter.WithoutAnyTags(Tags.Get<TagPrefab, TagInactive, TagRecycle>());

    /// <summary>显示退出或换世界时一起归还三层画面。</summary>
    void IWorldStateClearable.ClearWorldState()
    {
        aura.Clear();
        elements.Clear();
        indicators.Clear();
        owned.Clear();
        occupied.Clear();
        detailedCells.Clear();
        presence.Clear();
    }

    /// <summary>在一个遍历中读取每个角色的三个独立显示设置。</summary>
    protected override void OnUpdate()
    {
        aura.Begin();
        indicators.Begin();
        var manager = RealmVisualManager.Instance;
        var camera = World.world.camera;
        var worlds = ModClass.I.SubWorldManager;
        long space = worlds.FocusedInstanceId ?? 0;
        subdivision = space == focus && pixels >= 18 && occupied.Count > Presence.Limit
            ? Mathf.CeilToInt(Mathf.Sqrt((float)occupied.Count / Presence.Limit)) : 1;
        detailScale = Mathf.Max(.56f, 1 / Mathf.Sqrt(subdivision));
        focus = space;
        elements.Begin(PixelWorldCast.WorldEffectRoot(World.world), space);
        occupied.Clear();
        detailedCells.Clear();
        showBreakthrough = BreakthroughVisualManager.Instance.Enabled;
        presence.Begin(space);
        if (manager?.VisualEnabled == true && camera != null && camera.orthographicSize > 0)
        {
            pixels = camera.pixelHeight / (2 * camera.orthographicSize);
            drawAura = manager.AuraEnabled && pixels >= 9;
            drawRoots = manager.ParticleEnabled && pixels >= 22;
            drawIndicators = manager.IndicatorEnabled && pixels >= 6;
            if (drawAura || drawRoots || drawIndicators)
            {
                if (worlds.FocusedInstanceId is long id && worlds.TryGet(id, out var room))
                {
                    Vector2 offset = worlds.EffectOrigin(id).position;
                    Vector2 center = camera.transform.position;
                    Vector2 half = new Vector2(camera.aspect, 1) * camera.orthographicSize + Vector2.one * 7;
                    foreach (var (actor, local) in worlds.GetVisitors(room))
                    {
                        if (!actor.isAlive() || LocalRides.Carrying(room, actor.id) ||
                            !worlds.Locate(actor, out _, out var foot)) continue;
                        if (LocalRides.Passenger(room, actor.id, out var seat)) foot += seat;
                        Vector2 at = offset + new Vector2(foot.x, foot.y + foot.z);
                        if (Mathf.Abs(at.x - center.x) > half.x || Mathf.Abs(at.y - center.y) > half.y ||
                            !actor.TryGetExtend(out var owner)) continue;
                        var body = room.Combat?.ReadBody(local);
                        var ride = body?.Ride ?? default;
                        if (ride.Companion == 0) LocalRides.Read(room, actor.id, out ride);
                        DrawPerson(owner, at - Vector2.up * foot.z, foot.z + (ride.Companion > 0 ? ride.Clearance : 0), room.Clock.LocalTime, body);
                    }
                }
                else if (MapBox.isRenderGameplay() && !MapBox.isRenderMiniMap())
                {
                    double time = World.world.getCurWorldTime();
                    Query.ForEachEntity((ref ActorBinder binder, Entity entity) =>
                    {
                        Actor actor = binder.Actor;
                        if (actor?.data == null || RidingSystem.Carrying(actor.id) ||
                            !EffectAnchor.Person(actor.id).Project(0, default, out var foot)) return;
                        float rise = entity.TryGetComponent(out Riding ride) ? ride.Back.Height : 0;
                        DrawPerson(binder.AE, foot, rise, time);
                    });
                }
            }
        }
        presence.Publish();
        aura.Publish();
        elements.Publish();
        indicators.Publish();
    }

    /// <summary>不占用修炼体系的身份由所属玩法提供。登记表不保存施术者或场地。</summary>
    private static readonly List<System.Func<Actor, AspectView>> sources = new();

    /// <summary>接入共用的地图、远景和卷内显示。</summary>
    /// <param name="read">仅在游戏线程取得当前人物的一份形体。</param>
    internal static void RegisterAppearance(System.Func<Actor, AspectView> read)
    {
        if (!sources.Contains(read)) sources.Add(read);
    }

    /// <summary>地图与人物志读取同一份境界和体系资料。</summary>
    private static void ReadMarks(ActorExtend owner, List<RealmMark> owned)
    {
        owned.Clear();
        foreach (var system in ProgressionService.RegisteredCultisyses)
        {
            int level = system.GetCurrentLevel(owner);
            if (level < 0) continue;
            var profile = CultivationVisualProfile.For(system);
            owned.Add(new RealmMark(system.id, level, profile, profile.Realm(system, level)));
        }
        if (owned.Count == 0)
        {
            foreach (var read in sources)
            {
                var view = read(owner.Base);
                if (view.Style == null) continue;
                var style = view.Style;
                int level = view.State.Step;
                owned.Add(new RealmMark(style.Id, level, style.Profile, style.Profile.Stage(level / 2), view));
                return;
            }
        }
        if (owned.Count < 2) return;
        var primary = Ways.Primary(owner);
        for (int i = 1; i < owned.Count; i++)
            if (owned[i].SystemId == primary?.id)
            {
                var first = owned[i];
                owned.RemoveAt(i);
                owned.Insert(0, first);
                break;
            }
    }

    /// <summary>主图与访客只在选取脚点和时钟时分开，体系、修法和境界始终取同一身份。</summary>
    private void DrawPerson(ActorExtend owner, Vector2 foot, float rise, double time, SubWorldCombat.Fighter body = null)
    {
        if (owner == null) return;
        var cell = Vector2Int.FloorToInt(foot / Mathf.Max(1.4f, 22 / pixels));
        occupied.TryGetValue(cell, out int nearby);
        if (nearby >= 2) return;
        ReadMarks(owner, owned);
        if (owned.Count == 0 || owned[0].Aspect.State.Veiled) return;

        occupied[cell] = nearby + 1;
        // 密集时大形在各片人群中散开，小格内仍有境界和灵根身份。坐标随世界，镜头平移不换人。
        bool featured = nearby == 0 && (subdivision == 1 || pixels < 18 ||
            detailedCells.Add(Vector2Int.FloorToInt(foot / (1.4f * subdivision))));
        bool detailed = featured && pixels >= 18;
        var actor = owner.Base;
        var entity = owner.E;
        float scale = Mathf.Max(actor.actor_scale, .08f);
        float height = Mathf.Max(5f, actor.getAnimationFrameData()?.size_unit.y ?? 8f) * scale;
        float moment = (float)(time % 4096d) + (actor.id & 255) * .17f;
        var cues = showBreakthrough &&
            entity.TryGetComponent(out CultivationBreakthroughState state) ? state.Cues : null;
        int rootDetail = 0;
        string shown = null;
        stamps.Clear();
        bool natural = detailed && drawAura && presence.Submit(owner, owned, foot + Vector2.up * rise, height, time, cues, body, detailScale, rise, out shown);
        for (int i = 0; i < owned.Count; i++)
        {
            var mark = owned[i];
            bool breaking = false;
            if (cues != null)
                foreach (var cue in cues)
                    if (cue.SystemId == mark.SystemId) { breaking = true; break; }
            if (natural && i == 0)
            {
                // 仅垫一笔贴地的柔影；原有境界刻印留给远景。
                aura.Stamp(CultivationInk.Stream, foot - Vector2.up * .06f, height * 1.24f,
                    new Color(.13f, .11f, .21f, .35f));
            }
            if (!natural && drawAura && featured)
                DrawAura(actor, mark.Definition, mark.Profile, foot, scale, moment, breaking, i);
            // 近景已有一主一旁，余下各路、真实丹体和正在渡劫的一路仍留凭据。
            if (drawIndicators && (!natural || breaking || i != 0 && mark.SystemId != shown || mark.Profile.Drawing == CultivationVisualProfile.Form.Xian &&
                entity.HasComponent<Jindan>() && !entity.HasComponent<Yuanying>() ||
                mark.Profile.Drawing == CultivationVisualProfile.Form.Yao && entity.HasComponent<YaoCore>()))
                stamps.Add((i, breaking));
            rootDetail = Mathf.Max(rootDetail, mark.Definition.BaseParticleCount);
        }
        if (stamps.Count > 0)
        {
            float spacing = Mathf.Max(.54f, height * .68f);
            for (int n = 0; n < stamps.Count; n++)
            {
                var (i, breaking) = stamps[n];
                var lift = rise + (natural && stamps.Count > 2 ? .45f : 0);
                var at = foot + new Vector2((n - (stamps.Count - 1) * .5f) * spacing, lift);
                DrawIndicator(entity, owned[i], at, height, moment + i * .7f, breaking);
            }
        }
        if (drawRoots && detailed && entity.TryGetComponent(out ElementRoot root))
            DrawRoots(root, rootDetail, foot, height, moment, rise, actor.id);
    }

    /// <summary>从炼气的断续气痕到化神的内外双印，气息很轻，交战时再压低亮度。</summary>
    private void DrawAura(Actor actor, RealmVisualDefinition def, CultivationVisualProfile profile, Vector2 foot,
        float scale, float time, bool breaking, int lane)
    {
        float breath = Mathf.Sin(time * def.BreathSpeed * 3f);
        float width = 11f * scale * (def.ScaleMultiplier + lane * .38f) * (1f + breath * def.BreathAmplitude * .5f);
        Color color = def.AuraColor;
        color.a *= Mathf.Lerp(def.AlphaMin, def.AlphaMax, (breath + 1f) * .5f)
            * (actor.has_attack_target ? .51f : 1f) * (breaking ? .63f : 1f);
        foot.y -= scale;
        aura.Stamp(CultivationInk.RealmSeal(def.RealmLevel), foot, width, color);
        int glints = def.RealmLevel / 2 + 1;
        for (int i = 0; i < glints; i++)
        {
            float angle = time * .7f + i * 2.4f + lane * 1.4f;
            aura.Stamp(profile.Emblem, foot + CultivationInk.Orbit(angle, width * .43f), scale * 2.6f, color);
        }
    }

    /// <summary>有正权重的灵根各留一枚形状。额外大小体现占比，避免给角色补出不存在的金灵根。</summary>
    private void DrawRoots(in ElementRoot root, int count, Vector2 foot, float height, float time, float rise, long owner)
    {
        if (count == 0) return;
        float total = 0f;
        int kinds = 0;
        for (int i = 0; i < ElementIndex.Count; i++)
        {
            if (root[i] <= 0f) continue;
            total += root[i];
            kinds++;
        }
        Vector3 center = new(foot.x, foot.y, rise + height * .35f);
        int lane = 0;
        for (int i = 0; i < ElementIndex.Count; i++)
        {
            if (root[i] <= 0f) continue;
            float weight = root[i] / total;
            float angle = time * 1.58f + lane++ * (2f * Mathf.PI / kinds);
            float reach = Mathf.Max(.46f, height * .77f) * (1f + Mathf.Sin(angle * 2f) * .12f);
            float size = Mathf.Clamp(height, .75f, 2.1f) * (.13f + Mathf.Sqrt(weight) * .16f);
            Color color = CultivationInk.ElementColor(i);
            color.a = (.62f + .28f * Mathf.Sin(angle)) * Mathf.Lerp(.78f, 1f, Mathf.Clamp01(count / 9f));
            elements.Stamp(CultivationInk.Element(i), center + (Vector3)CultivationInk.Orbit(angle, reach, .58f), size, color, owner,
                Mathf.Sin(angle) * 26f);
        }
    }

    /// <summary>形状代表体系，高阶印记多出短刻度；仙道和妖修用真实金丹、元婴或妖丹。</summary>
    private void DrawIndicator(Entity entity, in RealmMark mark, Vector2 foot, float height, float time, bool breaking)
    {
        var profile = mark.Profile;
        PixelImage emblem = profile.Emblem;
        Color color = profile.Highlight;
        float strength = 0f;
        float width = Mathf.Max(.36f, height * .48f);
        if (profile.Drawing == CultivationVisualProfile.Form.Xian)
        {
            if (entity.TryGetComponent(out Yuanying soul))
            {
                emblem = CultivationInk.Soul;
                strength = soul.strength;
                color = new Color(.80f, .66f, 1f);
                width = Mathf.Max(.37f, height * .55f);
            }
            else if (entity.TryGetComponent(out Jindan core))
            {
                emblem = CultivationInk.Pill;
                strength = core.strength;
                color = new Color(1f, .79f, .25f);
            }
        }
        else if (profile.Drawing == CultivationVisualProfile.Form.Yao && entity.TryGetComponent(out YaoCore core))
        {
            emblem = core.Cracks > 0 ? CultivationInk.CrackedPill : CultivationInk.Pill;
            color = CultivationVisualProfile.YaoCoreColor(core.CorePatternId);
            strength = core.Strength;
        }
        float alpha = Mathf.Clamp(.66f + Mathf.Log10(1f + Mathf.Max(strength, 0f)) * .16f, .66f, 1f);
        color.a = breaking ? alpha * .55f : alpha;
        Vector2 above = foot + Vector2.up * (height + .29f + Mathf.Sin(time * 2f) * .09f);
        indicators.Stamp(emblem, above, width, color);
        for (int i = 0; i < mark.Definition.RealmLevel; i++)
        {
            Vector2 at = above + new Vector2((i - (mark.Definition.RealmLevel - 1) * .5f) * width * .23f, -width * .62f);
            indicators.Stamp(CultivationInk.Stream, at, width * .17f, color, 90f);
        }
    }

    /// <summary>当前角色一套体系的常驻画稿。</summary>
    private readonly struct RealmMark(string systemId, int level, CultivationVisualProfile profile, RealmVisualDefinition definition, AspectView aspect = default)
    {
        /// <summary>由外部身份提供的主形和实际掌握的权柄。</summary>
        internal readonly AspectView Aspect = aspect;
        internal readonly string SystemId = systemId;
        internal readonly int Level = level;
        internal readonly CultivationVisualProfile Profile = profile;
        internal readonly RealmVisualDefinition Definition = definition;
    }
}
