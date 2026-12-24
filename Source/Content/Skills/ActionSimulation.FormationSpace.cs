using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Core.Visuals.WorldEffects;
using PixelFx;
using UnityEngine;
using Fighter = Cultiway.Core.SubWorlds.Runtime.SubWorldCombat.Fighter;

namespace Cultiway.Content.Skills;

public sealed partial class ActionSimulation
{
    /// <summary>复用主图已经组好的构造和作用份额，场景只提供身份、碰撞候选、时钟和画层。</summary>
    internal static SkillEmissionResult StartLocalFormation(SkillEmission emission, AbilityDefinition definition,
        GetHitEvent damage, FormationTargetContact contact = default, FormationAreaContact? area = null,
        float radius = 0f, bool cue = false)
    {
        var scene = emission.Scene;
        var source = scene.FindPerson(emission.Source.id);
        var target = scene.FindPerson(emission.Target.id);
        if (!scene.Owns(source) || !scene.Owns(target) || !source.Alive || !target.Alive ||
            source.Person != emission.Source || target.Person != emission.Target ||
            area.HasValue && area.Value.Kind != FormationAreaKind.DragonMight) return SkillEmissionResult.Rejected;
        var plan = ValidateDefinition(definition, cache: false);
        var start = source.Foot + Vector3.forward * (source.Height * .5f);
        var end = target.Foot + Vector3.forward * (target.Height * .5f);
        var forward = end == start ? Vector3.right : (end - start).normalized;
        var inputs = new AbilityInputs(start, end, forward, source.Height);
        var cast = new AbilityCast(plan, Matrix4x4.identity, inputs: inputs, force: Mathf.Max(.001f, damage.Damage));
        var owner = new CastAuthority(source.Person, damage, target.Person, emission.AttackKingdom);
        var view = new LocalFormView(scene);
        bool stopped = false, delivered = false;
        double previous = scene.Time;
        bool Valid() => scene.Owns(source) && scene.Owns(target) && source.Alive && target.Alive &&
                        source.Person == emission.Source && target.Person == emission.Target;
        void Contact(Fighter victim, Vector3 point)
        {
            if (stopped || delivered) return;
            delivered = true;
            if (!Valid() || victim != target)
            {
                stopped = true;
                return;
            }
            if (area is { } pulse)
            {
                foreach (var body in scene.Fighters)
                {
                    if (!InRange(body, point, radius)) continue;
                    var force = DragonImpulse(body.Person, source.Person, point, pulse, body.Foot);
                    body.Push(scene.Time, force, 0f, .20f);
                }
                return;
            }
            var hit = LocalDamage(scene, source, target, damage.Damage * definition.Impact.DamageScale, damage.Element);
            ApplyFormationTargetContact(null, owner, target.Person, owner.TargetId, contact, hit, scene);
            if (definition.Impact.Spreads != null)
                foreach (var spread in definition.Impact.Spreads)
                    foreach (var body in scene.Fighters)
                    {
                        if (!InRange(body, point, spread.Radius)) continue;
                        foreach (var rule in spread.Outcome.Damage)
                            LocalDamage(scene, source, body, damage.Damage * rule.PerForce, damage.Element);
                    }
            if (contact.TracksTarget) stopped = true;
        }
        bool InRange(Fighter body, Vector3 centre, float reach) =>
            scene.Owns(body) && body.Alive && !source.Allied(body) &&
            ((Vector2)(body.Foot - centre)).sqrMagnitude <= reach * reach;
        void Step()
        {
            if (!Valid()) { stopped = true; return; }
            float dt = (float)(scene.Time - previous);
            previous = scene.Time;
            if (dt <= 0f || scene.FrozenAt(source)) return;
            var from = cast.ContactOrigin(0);
            cast.Advance(dt, target.Foot + Vector3.forward * (target.Height * .5f));
            if (!cue && !delivered)
            {
                if (contact.TracksTarget)
                    SceneFlight.Sweep(scene, source, from, cast.ContactOrigin(0), definition.Root.Scale,
                        damage.Damage, 0, Contact, selected: target);
                else
                    scene.Casts.Timeline.Schedule(scene.Time, ContactTimeline.Order.Contact, source.Id, 0,
                        () => Contact(target, emission.TargetPos));
            }
            view.Draw(cast, scene.Time);
        }
        scene.Casts.Enroll(Step, () => stopped || cast.Finished, view);
        return SkillEmissionResult.Accepted;
    }

    /// <summary>场内形体的绘制只读同一个动作姿态，共用像素绘制器，场地关闭时一并归还。</summary>
    private sealed class LocalFormView : IDisposable
    {
        private readonly PixelWorldCanvas canvas;
        private readonly List<FormVisualInstance> forms = new();
        private readonly List<PixelDraw> pixels = new();

        internal LocalFormView(SubWorldCombat scene)
        {
            var root = ModClass.I.SubWorldManager.EffectOrigin(scene.Runtime.InstanceId);
            int width = scene.Grid.Width, height = scene.Grid.Height;
            canvas = new PixelWorldCanvas(root, "场内构造", RenderSortingLayerNames.EffectsTop_5, 8, width * 16, height * 16, 16);
            canvas.Place(new Vector2(width, height) * .5f, false);
            canvas.Figures = pixels;
        }

        internal void Draw(AbilityCast cast, double now)
        {
            forms.Clear();
            pixels.Clear();
            cast.AppendVisuals(forms);
            foreach (var form in forms) PixelFxPresentation.TryPaint(form, now, pixels);
            canvas.Publish();
        }

        public void Dispose() => canvas.Dispose();
    }

    /// <summary>沿用四代场内伤害结算，反应不能引出下一次命中被动。</summary>
    private static DamageSettlement LocalDamage(SubWorldCombat scene, Fighter source, Fighter victim,
        float amount, ElementComposition element)
    {
        if (amount <= 0f || !scene.Owns(source) || !scene.Owns(victim)) return default;
        using var scope = DamageResolutionContext.Enter(DamageOrigin.Reaction);
        return WorldSpellCast.ResolveLocal(scene, victim, amount, element, source.Power, victim.Foot, source);
    }
}
