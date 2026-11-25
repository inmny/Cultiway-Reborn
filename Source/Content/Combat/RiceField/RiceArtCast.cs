using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Systems;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.RiceField.RiceArtDrawing;

namespace Cultiway.Content.Combat.RiceField;

/// <summary>三份网页原式的实际施放入口，使用原版人物、地形和受击结算。</summary>
internal sealed class RiceArtCast : PixelWorldCast
{
    /// <summary>每式自行组合接触、动作、画法和原稿时钟。</summary>
    private sealed class Art(Vector2 origin, float hold, Func<float, float> foot,
        Func<float, (float Lean, float Crouch)> pose, Action<RiceArtCast> contact,
        Action<RiceArtCast> draw, ElementComposition element)
    {
        internal readonly Vector2 Origin = origin;
        internal readonly float Hold = hold;
        internal readonly Func<float, float> Foot = foot;
        internal readonly Func<float, (float Lean, float Crouch)> Pose = pose;
        internal readonly Action<RiceArtCast> Contact = contact;
        internal readonly Action<RiceArtCast> Draw = draw;
        internal readonly ElementComposition Element = element;
    }

    private readonly Art art;
    private readonly HashSet<long> struck = new();
    private readonly List<Reaction> reactions = new();
    private PixelWorldCanvas ground, front;
    private Kingdom attackKingdom;
    private Vector2 start, origin;
    private float direction, previous = -1f, time, distance;
    private bool palmHit;

    private RiceArtCast(Art art) => this.art = art;

    /// <summary>分别声明三个独立动作，原稿时点按各自用途组装。</summary>
    internal static void Register()
    {
        Register("palm", new Art(PalmOrigin, .068f, t => PalmBody(t).X,
            t => (PalmBody(t).Lean, PalmBody(t).Crouch), cast => cast.TouchPalm(),
            cast => Palm(cast.ground, cast.front, cast.time, cast.palmHit), ElementComposition.Static.Earth));
        Register("sword", new Art(SwordOrigin, .079f, t => SwordOrigin.x + 4f * Brace(t) - 2f * Ease(t, .57f, 1.18f),
            t => (.27f * Brace(t), 0f), cast => cast.TouchSword(),
            cast => Sword(cast.ground, cast.front, cast.time), ElementComposition.Static.Iron));
        Register("thunder", new Art(ThunderOrigin, .107f, t => ThunderOrigin.x + 3f * Collect(t),
            t => (-.17f * Collect(t), 1.5f * Collect(t)), cast => cast.TouchThunder(),
            cast => Thunder(cast.ground, cast.front, cast.time), ElementComposition.Static.Lightning));
    }

    /// <summary>使用公共入口登记一份原稿的正式编号。</summary>
    private static void Register(string name, Art art) =>
        Algorithms.Register("rice-field." + name, _ => new RiceArtCast(art));

    /// <summary>使用同一份局部坐标摆放透明画层和实际施放位置。</summary>
    protected override void Begin(PixelWorldCastInput input)
    {
        attackKingdom = input.Opponents;
        start = Source.current_position;
        origin = art.Origin;
        direction = input.Right ? 1f : -1f;
        ground = Own(new PixelWorldCanvas(Root, "Ground", RenderSortingLayerNames.Objects_4, -100));
        front = Own(new PixelWorldCanvas(Root, "Effect", RenderSortingLayerNames.EffectsTop_5, 0));
        Vector2 center = ToWorld(P(PixelWorldCanvas.Width * .5f, PixelWorldCanvas.Height * .5f));
        ground.Place(center, direction < 0f);
        front.Place(center, direction < 0f);
        Source.stopMovement();
        Source.lookTowardsPosition(start + new Vector2(direction, 0));
        Source.updateFlipRotation(.3f);
    }

    /// <summary>先推进真实动作和伤害，再从同一时刻画当前像素。</summary>
    protected override void Advance(float elapsed)
    {
        time = elapsed <= Impact ? elapsed : Mathf.Max(Impact, elapsed - art.Hold);
        if (time == previous) return;

        if (time < 3f) Move(Source, ToWorld(P(art.Foot(time), origin.y)));
        art.Contact(this);
        if (time >= 4.2f)
        {
            Complete();
            return;
        }

        foreach (Reaction reaction in reactions)
        {
            float age = time - reaction.At;
            if (age < 0f || age > .57f || reaction.Data != reaction.Target.data || !reaction.Target.isAlive()) continue;
            float knock = Out(age / .53f);
            Move(reaction.Target, reaction.Foot + new Vector2(direction * reaction.Travel, -.25f) * knock);
        }

        ground.Clear();
        front.Clear();
        art.Draw(this);
        ground.Publish();
        front.Publish();
        previous = time;
    }

    /// <summary>掌面只在落脚已到位时递出。挥空保留动作。</summary>
    private void TouchPalm()
    {
        if (!ReachedImpact) return;
        if (Mathf.Abs(Source.current_position.x - ToWorld(P(PalmBody(Impact).X, origin.y)).x) < .17f)
            palmHit = Hit(PalmContact, PalmContact, .95f, "palm", 28f);
        Note(palmHit ? "掌面接触" : "挥空", PalmContact);
    }

    /// <summary>剑尖入地和低位剑刃使用同一份原稿剑姿。</summary>
    private void TouchSword()
    {
        if (ReachedImpact)
        {
            Note("剑尖入地", SwordEnd);
            Hit(SwordEnd, SwordEnd, .96f, "tip", 24f);
        }

        if (time < 1.54f || previous >= Impact) return;
        var pose = BladePose(Mathf.Min(Impact, time));
        if (pose.Tip.y >= 79)
            Hit(P(pose.Grip.x, SwordEnd.y), P(pose.Tip.x, SwordEnd.y), .5f, "blade", 24f);
    }

    /// <summary>先有锤击，再从锤面沿实际扫过的雷路查找目标。</summary>
    private void TouchThunder()
    {
        if (ReachedImpact) Note("锤面凿地", HammerPoint);
        float edge = CurrentFront(time);
        if (edge <= distance) return;
        if (distance == 0f) Note("雷路出发", HammerPoint);
        Hit(HammerPoint + P(distance, 0f), HammerPoint + P(edge, 0f), .53f, "current", 20f);
        distance = edge;
    }

    /// <summary>本次世界更新是否首次跨过主要接触时点。</summary>
    private bool ReachedImpact => time >= Impact && previous < Impact;

    /// <summary>从真实地表寻找当前接触段上的敌人，再获得正式受击结果。</summary>
    private bool Hit(Vector2 a, Vector2 b, float radius, string phase, float push)
    {
        Vector2 startPoint = ToWorld(a), endPoint = ToWorld(b), axis = endPoint - startPoint;
        float length = axis.sqrMagnitude;
        bool contacted = false;
        foreach (Actor target in Map.units.getSimpleList().ToArray())
        {
            if (struck.Contains(target.id) || target.position_height > .5f ||
                !SkillTargetRelationResolver.IsHostile(Source, target, attackKingdom)) continue;
            Vector2 point = target.current_position;
            float along = length > 0f ? Mathf.Clamp01(Vector2.Dot(point - startPoint, axis) / length) : 0f;
            Vector2 contact = startPoint + axis * along;
            bool inside = (point - contact).sqrMagnitude <= radius * radius;
            if (phase == "current") inside = Mathf.Abs(point.y - contact.y) <= radius &&
                (point.x - startPoint.x) * direction >= 0f && (endPoint.x - point.x) * direction >= 0f;
            if (!inside) continue;

            struck.Add(target.id);
            contacted = true;
            var request = CombatDamageEffects.PrepareDamage(Source, 32f, art.Element, attackType: AttackType.Other);
            request.TargetID = target.id;
            request.ContactPoint = new Vector3(contact.x, contact.y, 0f);
            var result = GetHitEventSystem.Resolve(request);
            PublishFact(phase, contact, target.id, result.HealthLost, result.ShieldAbsorbed);
            if (result.HealthLost > 0 && target.isAlive())
                reactions.Add(new Reaction(target, time, point, push / 8f));
        }

        return contacted;
    }

    /// <summary>原版当前完整贴图只做重心变化和受击侧倾。</summary>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor == Source)
        {
            (float lean, float crouch) = art.Pose(time);
            if (Mathf.Abs(lean) + Mathf.Abs(crouch) < .01f) return false;
            Pose(renderer, direction > 0f, lean * direction, crouch, 0f);
            return true;
        }

        foreach (Reaction reaction in reactions)
        {
            if (reaction.Target != actor || reaction.Data != actor.data) continue;
            float age = time - reaction.At;
            if (age < 0 || age >= .88f) continue;
            float recovery = 1f - Ease(age, .25f, .88f);
            float lean = .47f * Ease(age, 0, .12f) * recovery * direction;
            float lift = Mathf.Max(0, (18 - age * 38) * age) * (reaction.Travel / 2.5f);
            Pose(renderer, reaction.FacingRight, lean, 3f * Out(age / .53f) * recovery, lift / 8f);
            return true;
        }

        return false;
    }

    /// <summary>复用原版整身图片的显示接入口。</summary>
    private static void Pose(SpriteRenderer renderer, bool facingRight, float lean, float crouch, float lift)
    {
        Vector3 root = renderer.transform.position + Vector3.up * lift;
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .64f;
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(lean, 0, -crouch / 8f),
            shoulder, root, scale, null, Vector2.zero, flipX: facingRight);
    }

    /// <summary>真实落脚点仍须是地图上的可站地面。</summary>
    private void Move(Actor actor, Vector2 point)
    {
        WorldTile cell = Map.GetTileSimple(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        if (cell == null || cell.Type.liquid || cell.Type.block || cell.Type.lava) return;
        actor.stopMovement();
        actor.current_position = point;
        if (actor.current_tile != cell) actor.setCurrentTile(cell);
        actor.updatePos();
    }

    /// <summary>原稿的纵坐标向下，原版地图纵坐标向上。</summary>
    private Vector2 ToWorld(Vector2 point) => start + new Vector2(direction * (point.x - origin.x), origin.y - point.y) / 8f;

    /// <summary>御剑下压时身体短暂撑住。</summary>
    private static float Brace(float t) => Ease(t, 1.39f, 1.63f) * (1f - Ease(t - Impact, .3f, 1f));

    /// <summary>雷法收手时整身回正。</summary>
    private static float Collect(float t) => Ease(t, .27f, .85f) * (1f - Ease(t - Impact, .3f, .82f));

    /// <summary>记录实际触地或挥空位置。</summary>
    private void Note(string phase, Vector2 point) =>
        PublishFact(phase, ToWorld(point), 0L, 0, 0f);

    /// <summary>记录已确认的接触和伤害。</summary>
    private void PublishFact(string phase, Vector2 point, long target, int health, float shield) =>
        Report(phase, point, time, new Vector2(direction, 0f), target, health, shield);

    /// <summary>仅已确认扣血触发的实际退步。</summary>
    private readonly struct Reaction
    {
        internal readonly Actor Target;
        internal readonly ActorData Data;
        /// <summary>受击时人物的实际朝向，退步过程中按这一面绘制。</summary>
        internal readonly bool FacingRight;
        internal readonly float At, Travel;
        internal readonly Vector2 Foot;

        internal Reaction(Actor target, float at, Vector2 foot, float travel)
        {
            Target = target;
            Data = target.data;
            FacingRight = target.flip;
            At = at;
            Foot = foot;
            Travel = travel;
        }
    }
}
