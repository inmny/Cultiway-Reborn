using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Visuals;
using Cultiway.Core.Components;
using Cultiway.Core.Progression;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Systems.Render;

/// <summary>按人物的实际境界、金丹元婴和灵根作画，三个设置可分别开关。</summary>
internal sealed class RealmDisplayRenderSystem : QuerySystem<ActorBinder>, IWorldStateClearable
{
    /// <summary>法印贴脚、灵根星点绕身、境界标记在头顶。</summary>
    private readonly MapSpriteEffects aura = new(-5), elements = new(-3), indicators = new(5);

    /// <summary>复用本帧逐个角色收集到的修炼体系，避免每个角色分配新列表。</summary>
    private readonly List<RealmMark> owned = new();

    /// <summary>只读取属于当前世界的有效人物。</summary>
    internal RealmDisplayRenderSystem() => Filter.WithoutAnyTags(Tags.Get<TagPrefab, TagInactive, TagRecycle>());

    /// <summary>显示退出或换世界时一起归还三层画面。</summary>
    void IWorldStateClearable.ClearWorldState()
    {
        aura.Clear();
        elements.Clear();
        indicators.Clear();
        owned.Clear();
    }

    /// <summary>在一个遍历中读取每个角色的三个独立显示设置。</summary>
    protected override void OnUpdate()
    {
        aura.Begin();
        elements.Begin();
        indicators.Begin();
        var manager = RealmVisualManager.Instance;
        if (manager != null && manager.VisualEnabled && MapBox.isRenderGameplay() && !MapBox.isRenderMiniMap())
        {
            bool drawAura = manager.AuraEnabled, drawRoots = manager.ParticleEnabled, drawIndicators = manager.IndicatorEnabled;
            float time = (float)(World.world.getCurWorldTime() % 4096d);
            if (drawAura || drawRoots || drawIndicators)
                Query.ForEachEntity((ref ActorBinder binder, Entity entity) =>
                {
                    Actor actor = binder.Actor;
                    if (actor == null || !actor.isAlive() || !actor.is_visible || actor.isInsideSomething()) return;

                    if (RidingSystem.Carrying(actor.id)) return;
                    owned.Clear();
                    foreach (var system in ProgressionService.RegisteredCultisyses)
                    {
                        int level = system.GetCurrentLevel(binder.AE);
                        if (level < 0) continue;
                        var profile = CultivationVisualProfile.For(system);
                        owned.Add(new RealmMark(system.id, profile, profile.Realm(system, level)));
                    }
                    if (owned.Count == 0) return;

                    if (!EffectAnchor.Person(actor.id).Project(0, default, out var foot)) return;
                    float scale = Mathf.Max(actor.actor_scale, .08f);
                    float height = Mathf.Max(5f, actor.getAnimationFrameData()?.size_unit.y ?? 8f) * scale;
                    float moment = time + (actor.data.id & 255) * .17f;
                    float rise = entity.TryGetComponent(out Riding ride) ? ride.Back.Height : 0;

                    var cues = BreakthroughVisualManager.Instance.Enabled &&
                        entity.TryGetComponent(out CultivationBreakthroughState state) ? state.Cues : null;
                    int rootDetail = 0;
                    float spacing = Mathf.Max(.54f, height * .68f);
                    for (int i = 0; i < owned.Count; i++)
                    {
                        var mark = owned[i];
                        bool breaking = false;
                        if (cues != null)
                            foreach (var cue in cues)
                                if (cue.SystemId == mark.SystemId) { breaking = true; break; }
                        if (drawAura) DrawAura(actor, mark.Definition, mark.Profile, foot, scale, moment, breaking, i);
                        if (drawIndicators)
                        {
                            Vector2 at = foot + Vector2.right * ((i - (owned.Count - 1) * .5f) * spacing);
                            DrawIndicator(entity, mark, at + Vector2.up * rise, height, moment + i * .7f, breaking);
                        }
                        rootDetail = Mathf.Max(rootDetail, mark.Definition.BaseParticleCount);
                    }
                    if (drawRoots && entity.TryGetComponent(out ElementRoot root))
                        DrawRoots(root, rootDetail, foot, height + rise, moment);
                });
        }
        aura.Publish();
        elements.Publish();
        indicators.Publish();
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
    private void DrawRoots(in ElementRoot root, int count, Vector2 foot, float height, float time)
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
        Vector2 center = foot + Vector2.up * (height * .35f);
        int lane = 0;
        for (int i = 0; i < ElementIndex.Count; i++)
        {
            if (root[i] <= 0f) continue;
            float weight = root[i] / total;
            float angle = time * 1.58f + lane++ * (2f * Mathf.PI / kinds);
            float reach = Mathf.Max(.46f, height * .77f) * (1f + Mathf.Sin(angle * 2f) * .12f);
            float size = Mathf.Clamp(height, .75f, 2.1f) * (.21f + Mathf.Sqrt(weight) * .21f);
            Color color = CultivationInk.ElementColor(i);
            color.a = (.62f + .28f * Mathf.Sin(angle)) * Mathf.Lerp(.78f, 1f, Mathf.Clamp01(count / 9f));
            elements.Stamp(CultivationInk.Element(i), center + CultivationInk.Orbit(angle, reach, .58f), size, color,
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
    private readonly struct RealmMark(string systemId, CultivationVisualProfile profile, RealmVisualDefinition definition)
    {
        internal readonly string SystemId = systemId;
        internal readonly CultivationVisualProfile Profile = profile;
        internal readonly RealmVisualDefinition Definition = definition;
    }
}
