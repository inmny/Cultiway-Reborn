using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Visuals;
using Cultiway.Core.Components;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Systems.Render;

/// <summary>按人物的实际境界、金丹元婴和灵根作画，三个设置可分别开关。</summary>
internal sealed class RealmDisplayRenderSystem : QuerySystem<ActorBinder, Xian>, IWorldStateClearable
{
    /// <summary>法印贴脚、灵根星点绕身、境界标记在头顶。</summary>
    private readonly MapSpriteEffects aura = new(-5), elements = new(-3), indicators = new(5);

    /// <summary>只读取属于当前世界的有效人物。</summary>
    internal RealmDisplayRenderSystem() => Filter.WithoutAnyTags(Tags.Get<TagPrefab, TagInactive, TagRecycle>());

    /// <summary>显示退出或换世界时一起归还三层画面。</summary>
    void IWorldStateClearable.ClearWorldState()
    {
        aura.Clear();
        elements.Clear();
        indicators.Clear();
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
                Query.ForEachEntity((ref ActorBinder binder, ref Xian xian, Entity entity) =>
                {
                    Actor actor = binder.Actor;
                    if (actor == null || !actor.isAlive() || !actor.is_visible || actor.isInsideSomething()) return;
                    var def = manager.GetDefinitionForLevel(xian.CurrLevel);
                    if (def == null) return;

                    Vector2 foot = actor.cur_transform_position;
                    float scale = Mathf.Max(actor.actor_scale, .08f);
                    float height = Mathf.Max(5f, actor.getAnimationFrameData()?.size_unit.y ?? 8f) * scale;
                    float moment = time + (actor.data.id & 255) * .17f;
                    bool breaking = BreakthroughVisualManager.Instance.Enabled && entity.HasComponent<XianBreakthroughState>();
                    if (drawAura) DrawAura(actor, def, foot, scale, moment, breaking);
                    if (drawRoots && entity.HasComponent<ElementRoot>())
                        DrawRoots(entity.GetComponent<ElementRoot>(), def.BaseParticleCount, foot, height, moment);
                    if (drawIndicators) DrawIndicator(entity, foot, height, moment, breaking);
                });
        }
        aura.Publish();
        elements.Publish();
        indicators.Publish();
    }

    /// <summary>从炼气的断续气痕到化神的内外双印，气息很轻，交战时再压低亮度。</summary>
    private void DrawAura(Actor actor, RealmVisualDefinition def, Vector2 foot, float scale, float time, bool breaking)
    {
        float breath = Mathf.Sin(time * def.BreathSpeed * 3f);
        float width = 11f * scale * def.ScaleMultiplier * (1f + breath * def.BreathAmplitude * .5f);
        Color color = def.AuraColor;
        color.a *= Mathf.Lerp(def.AlphaMin, def.AlphaMax, (breath + 1f) * .5f)
            * (actor.has_attack_target ? .51f : 1f) * (breaking ? .63f : 1f);
        foot.y -= scale;
        aura.Stamp(CultivationInk.RealmSeal(def.RealmLevel), foot, width, color);
        int glints = def.RealmLevel / 2 + 1;
        for (int i = 0; i < glints; i++)
        {
            float angle = time * .7f + i * 2.4f;
            aura.Stamp(CultivationInk.Star, foot + CultivationInk.Orbit(angle, width * .43f), scale * 2.1f, color);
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

    /// <summary>实际力量控制亮度，金丹的圆形丹纹与元婴的盘坐轮廓分别绘制。</summary>
    private void DrawIndicator(Entity entity, Vector2 foot, float height, float time, bool breaking)
    {
        bool isSoul = entity.HasComponent<Yuanying>();
        if (!isSoul && !entity.HasComponent<Jindan>()) return;
        float strength = isSoul ? entity.GetComponent<Yuanying>().strength : entity.GetComponent<Jindan>().strength;
        float alpha = Mathf.Clamp(.66f + Mathf.Log10(1f + Mathf.Max(strength, 0f)) * .16f, .66f, 1f);
        if (breaking) alpha *= .55f;
        Vector2 above = foot + Vector2.up * (height + .29f + Mathf.Sin(time * 2f) * .09f);
        float width = Mathf.Max(.37f, height * (isSoul ? .55f : .44f));
        Color color = isSoul ? new Color(.80f, .66f, 1f, alpha) : new Color(1f, .79f, .25f, alpha);
        indicators.Stamp(isSoul ? CultivationInk.Soul : CultivationInk.Pill, above, width, color);
        float gleam = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(time * 2f)), 8f);
        Color spark = new(1f, .95f, .80f, gleam * alpha);
        indicators.Stamp(CultivationInk.Star, above + new Vector2(width * .35f, width * .33f), width * .6f, spark);
    }
}
