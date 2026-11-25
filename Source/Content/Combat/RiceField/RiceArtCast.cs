using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Systems;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Patch;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.RiceField.RiceArtDrawing;

namespace Cultiway.Content.Combat.RiceField;

/// <summary>三份网页原式的实际施放入口，使用原版人物、地形和受击结算。</summary>
public sealed class RiceArtCast : MonoBehaviour
{
    private static readonly Dictionary<long, RiceArtCast> running = new();
    private static bool observesWorld;
    private readonly HashSet<long> struck = new();
    private readonly List<Reaction> reactions = new();
    private RiceArtCanvas ground, front;
    private Actor source;
    private Kingdom attackKingdom;
    private MapBox world;
    private Vector2 start, origin;
    private string art;
    private double started;
    private float direction, hold, previous = -1f, time, distance;
    private bool palmHit;

    /// <summary>本次实际发生的动作与扣血，供实机录制读取。</summary>
    public IReadOnlyList<RiceArtFact> Facts => facts;
    private readonly List<RiceArtFact> facts = new();

    /// <summary>正常收势结束。</summary>
    public bool Finished { get; private set; }

    /// <summary>从真实人物施放网页原式，方向沿稻地横轴，可反向。</summary>
    /// <param name="key">原稿编号 palm、sword 或 thunder。</param>
    /// <param name="actor">当前世界可行动的施术者。</param>
    /// <param name="right">是否向右施放。</param>
    /// <param name="opponents">选择真实敌对关系时使用的阵营。</param>
    public static RiceArtCast StartCast(string key, Actor actor, bool right, Kingdom opponents = null)
    {
        if (key is not ("palm" or "sword" or "thunder") || actor == null || !actor.isAlive() ||
            World.world == null || !MapBox.isRenderGameplay() || running.ContainsKey(actor.id)) return null;
        if (!observesWorld)
        {
            PatchMapBox.RegisterActionOnClearWorld(ClearWorld);
            observesWorld = true;
        }

        var node = new GameObject("Cultiway.RiceArt." + key);
        node.transform.SetParent(World.world.transform, false);
        var cast = node.AddComponent<RiceArtCast>();
        cast.Begin(key, actor, right ? 1f : -1f, opponents);
        return cast;
    }

    /// <summary>使用同一份局部坐标摆放透明画层和实际施放位置。</summary>
    private void Begin(string key, Actor actor, float side, Kingdom opponents)
    {
        source = actor;
        world = World.world;
        art = key;
        attackKingdom = opponents;
        start = actor.current_position;
        origin = art == "palm" ? PalmOrigin : art == "sword" ? SwordOrigin : ThunderOrigin;
        direction = side;
        hold = art == "palm" ? .068f : art == "sword" ? .079f : .107f;
        started = world.getCurWorldTime();
        running.Add(source.id, this);
        ground = new RiceArtCanvas(transform, "Ground", RenderSortingLayerNames.Objects_4, -100);
        front = new RiceArtCanvas(transform, "Effect", RenderSortingLayerNames.EffectsTop_5, 0);
        Vector2 center = ToWorld(P(RiceArtCanvas.Width * .5f, RiceArtCanvas.Height * .5f));
        ground.Place(center, side < 0f);
        front.Place(center, side < 0f);
        source.stopMovement();
        source.lookTowardsPosition(start + new Vector2(direction, 0));
        source.updateFlipRotation(.3f);
    }

    /// <summary>先推进真实动作和伤害，再从同一时刻画当前像素。</summary>
    private void LateUpdate()
    {
        if (World.world != world || source == null || !source.isAlive())
        {
            Cancel();
            return;
        }

        float elapsed = (float)(world.getCurWorldTime() - started);
        time = elapsed <= Impact ? elapsed : Mathf.Max(Impact, elapsed - hold);
        if (time == previous) return;
        if (time >= 4.2f)
        {
            Finished = true;
            Cancel();
            return;
        }

        AdvanceBody();
        if (time >= Impact && previous < Impact)
        {
            if (art == "palm")
            {
                if (Mathf.Abs(source.current_position.x - ToWorld(P(PalmBody(Impact).X, origin.y)).x) < .17f)
                    palmHit = Hit(PalmContact, PalmContact, .95f, "palm", 28f);
                Note(palmHit ? "掌面接触" : "挥空", PalmContact);
            }
            else if (art == "sword")
            {
                Note("剑尖入地", SwordEnd);
                Hit(SwordEnd, SwordEnd, .96f, "tip", 24f);
            }
            else Note("锤面凿地", HammerPoint);
        }

        if (art == "sword" && time >= 1.54f && previous < Impact)
        {
            var pose = BladePose(Mathf.Min(Impact, time));
            if (pose.Tip.y >= 79)
                Hit(P(pose.Grip.x, SwordEnd.y), P(pose.Tip.x, SwordEnd.y), .5f, "blade", 24f);
        }

        if (art == "thunder")
        {
            float edge = CurrentFront(time);
            if (edge > distance)
            {
                if (distance == 0) Note("雷路出发", HammerPoint);
                Hit(HammerPoint + P(distance, 0f), HammerPoint + P(edge, 0f), .53f, "current", 20f);
                distance = edge;
            }
        }

        foreach (Reaction reaction in reactions)
        {
            float age = time - reaction.At;
            if (age < 0f || age > .57f || !reaction.Target.isAlive()) continue;
            float knock = Out(age / .53f);
            Move(reaction.Target, reaction.Foot + new Vector2(direction * reaction.Travel, -.25f) * knock);
        }

        ground.Clear();
        front.Clear();
        if (art == "palm") Palm(ground, front, time, palmHit);
        else if (art == "sword") Sword(ground, front, time);
        else Thunder(ground, front, time);
        ground.Publish();
        front.Publish();
        previous = time;
    }

    /// <summary>踏地阶段的真实脚底位置与原稿的步幅保持一致。</summary>
    private void AdvanceBody()
    {
        float x = art == "palm" ? PalmBody(time).X :
            art == "sword" ? SwordOrigin.x + 4f * Brace(time) - 2f * Ease(time, .57f, 1.18f) :
            ThunderOrigin.x + 3f * Collect(time);
        if (time < 3f) Move(source, ToWorld(P(x, origin.y)));
    }

    /// <summary>从真实地表寻找当前接触段上的敌人，再获得正式受击结果。</summary>
    private bool Hit(Vector2 a, Vector2 b, float radius, string phase, float push)
    {
        Vector2 startPoint = ToWorld(a), endPoint = ToWorld(b), axis = endPoint - startPoint;
        float length = axis.sqrMagnitude;
        bool contacted = false;
        foreach (Actor target in world.units.getSimpleList().ToArray())
        {
            if (struck.Contains(target.id) || target.position_height > .5f ||
                !SkillTargetRelationResolver.IsHostile(source, target, attackKingdom)) continue;
            Vector2 point = target.current_position;
            float along = length > 0f ? Mathf.Clamp01(Vector2.Dot(point - startPoint, axis) / length) : 0f;
            Vector2 contact = startPoint + axis * along;
            bool inside = (point - contact).sqrMagnitude <= radius * radius;
            if (phase == "current") inside = Mathf.Abs(point.y - contact.y) <= radius &&
                (point.x - startPoint.x) * direction >= 0f && (endPoint.x - point.x) * direction >= 0f;
            if (!inside) continue;

            struck.Add(target.id);
            contacted = true;
            ElementComposition element = art == "palm" ? ElementComposition.Static.Earth :
                art == "sword" ? ElementComposition.Static.Iron : ElementComposition.Static.Lightning;
            var request = CombatDamageEffects.PrepareDamage(source, 32f, element,
                attackType: AttackType.Other);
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
    internal static bool PaintBody(Actor actor, SpriteRenderer renderer)
    {
        if (running.TryGetValue(actor.id, out RiceArtCast owned))
        {
            var palm = PalmBody(owned.time);
            float lean = owned.art == "palm" ? palm.Lean :
                owned.art == "sword" ? .27f * Brace(owned.time) : -.17f * Collect(owned.time);
            float crouch = owned.art == "palm" ? palm.Crouch : owned.art == "thunder" ? 1.5f * Collect(owned.time) : 0f;
            if (Mathf.Abs(lean) + Mathf.Abs(crouch) < .01f) return false;
            Pose(renderer, owned.direction > 0f, lean * owned.direction, crouch, 0f);
            return true;
        }

        foreach (RiceArtCast cast in running.Values)
            foreach (Reaction reaction in cast.reactions)
            {
                if (reaction.Target != actor) continue;
                float age = cast.time - reaction.At;
                if (age < 0 || age >= .88f) continue;
                float recovery = 1f - Ease(age, .25f, .88f);
                float lean = .47f * Ease(age, 0, .12f) * recovery * cast.direction;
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
        WorldTile cell = world.GetTileSimple(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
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

    /// <summary>以同一次结算写入可查的实际录像时点。</summary>
    private void PublishFact(string phase, Vector2 point, long target, int health, float shield)
    {
        double now = world.getCurWorldTime();
        facts.Add(new RiceArtFact(phase, time, now, target, point, health, shield));
        var value = new EffectEvent(target == 0 ? EffectEventKind.Marker : EffectEventKind.Contact, now,
            new System.Numerics.Vector3(point.x, point.y, 0f), new System.Numerics.Vector3(direction, 0, 0),
            health, -1, facts.Count, source.id, target, phase);
        PixelFxExport.Note("rice-field." + art, source.id, in value);
    }

    /// <summary>结束本次施放，人物下一帧回到原版姿态。</summary>
    public void Cancel()
    {
        if (source != null) running.Remove(source.id);
        enabled = false;
        Destroy(gameObject);
    }

    /// <summary>换世界时退出本世界的演出。</summary>
    private static void ClearWorld()
    {
        foreach (RiceArtCast cast in running.Values.ToArray()) cast.Cancel();
    }

    /// <summary>回收像素图和对应世界的注册。</summary>
    private void OnDestroy()
    {
        if (source != null && running.TryGetValue(source.id, out RiceArtCast current) && current == this)
            running.Remove(source.id);
        ground?.Dispose();
        front?.Dispose();
    }

    /// <summary>仅已确认扣血触发的实际退步。</summary>
    private readonly struct Reaction
    {
        internal readonly Actor Target;
        /// <summary>受击时人物的实际朝向，退步过程中按这一面绘制。</summary>
        internal readonly bool FacingRight;
        internal readonly float At, Travel;
        internal readonly Vector2 Foot;

        internal Reaction(Actor target, float at, Vector2 foot, float travel)
        {
            Target = target;
            FacingRight = target.flip;
            At = at;
            Foot = foot;
            Travel = travel;
        }
    }
}

/// <summary>实机观察到的一次接触或出手时点。</summary>
public readonly struct RiceArtFact
{
    public readonly string Phase;
    public readonly float Time;
    public readonly double WorldTime;
    public readonly long Target;
    public readonly Vector2 Point;
    public readonly int HealthLost;
    public readonly float ShieldAbsorbed;

    internal RiceArtFact(string phase, float time, double worldTime, long target, Vector2 point,
        int healthLost, float shieldAbsorbed)
    {
        Phase = phase;
        Time = time;
        WorldTime = worldTime;
        Target = target;
        Point = point;
        HealthLost = healthLost;
        ShieldAbsorbed = shieldAbsorbed;
    }
}
