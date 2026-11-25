using System;
using System.Collections.Generic;
using Cultiway.Core;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.Fireball;

/// <summary>推进火核的真实运动与作用，然后由同一个当前状态生成画面。</summary>
internal sealed partial class FireballCast(FireballSpec spec, FireballRequest order) : PixelWorldCast
{
    private const float Step = .025f;
    private readonly List<Orb> flights = new();
    private readonly List<Orb> circling = new();
    private readonly List<Burst> bursts = new();
    private readonly List<Landing> landings = new();
    private readonly HashSet<WorldTile> changed = new();
    private readonly HashSet<long> burnedHouses = new();
    private readonly HashSet<long> pulled = new();
    private Vector2 target, direction, stance;
    private Vector3 origin;
    private Kingdom kingdom;
    private long casterId, namedTarget;
    private bool fueled, released, interrupted, sourceLost, armed;
    private bool advancedOrbit;
    private int nextLanding;
    private float time, fadeAt, readyShot, finishAfter, size;
    private FireballDrawing drawing;
    private float Windup => order.Prepaid ? .12f : spec.Windup * (spec.Broad ? 1f :
        order.Has(FireballResearch.QuickGather) ? .77f : order.Temper == 3 ? .86f : 1f);
    private float Radius => spec.Radius * (order.Temper == 2 ? 1.12f : 1f);

    /// <summary>离手的火球及爆心能够自行收势。</summary>
    protected override bool SurvivesSource => flights.Count != 0 || bursts.Count != 0 || circling.Count != 0;

    /// <summary>环火已实际成环并且还留有可射出的火核。</summary>
    internal bool CanShootOrbit => SourceAlive && circling.Count > 0 && time >= readyShot;
    internal bool CanVolley => CanShootOrbit && advancedOrbit && circling.Count >= 2;
    private bool ReinforcedOrbit => order.Has(FireballResearch.HardOrbit);

    /// <summary>在真实位置取得出手方向及本招使用的画层。</summary>
    protected override void Begin(PixelWorldCastInput input)
    {
        stance = Source.current_position;
        target = input.Target;
        origin = order.Origin ?? new Vector3(stance.x, stance.y, .34f + Source.position_height);
        direction = (target - (Vector2)origin).normalized;
        if (direction.sqrMagnitude < .5f) direction = Source.flip ? Vector2.right : Vector2.left;
        kingdom = input.Opponents ?? Source.kingdom;
        casterId = Source.id;
        namedTarget = order.Chosen?.data?.id ?? 0L;
        size = spec.Path switch
        {
            FireballPath.Sun => 2.65f, FireballPath.Charged => .9f, FireballPath.Pierce => .37f, _ => .57f
        };
        if (order.Has(FireballResearch.DenseCore) &&
            spec.Path is FireballPath.Straight or FireballPath.Arc or FireballPath.Pierce or FireballPath.Charged)
            size *= 1.19f;
        if (!order.Origin.HasValue)
        {
            Source.stopMovement();
            Source.lookTowardsPosition(stance + direction);
            Source.updateFlipRotation(.3f);
        }
        drawing = Own(new FireballDrawing(Root, spec, stance, target));
        if (spec.Path == FireballPath.Rain) PlanRain();
        Report("凝火", stance, 0f, direction, kind: EffectEventKind.Preparing);
    }

    /// <summary>实际扣血打断尚在维持的这段凝火。</summary>
    internal void Interrupt()
    {
        if (interrupted || released) return;
        interrupted = true;
        fadeAt = time;
        Report("凝火中断", spec.Path == FireballPath.Ember ? target : stance, time, direction,
            kind: EffectEventKind.Interrupted);
    }

    /// <summary>按固定最长步推进，保持大帧间隔时的扫掠命中和分批顺序。</summary>
    protected override void Advance(float elapsed)
    {
        if (order.Scope?.IsValid() == false)
        {
            Complete();
            return;
        }
        if (!SourceAlive && !sourceLost)
        {
            sourceLost = true;
            Interrupt();
            foreach (Orb orb in circling) Fade(orb.Point, orb.Direction, orb.Size, "环火失源熄散");
            circling.Clear();
        }
        if (elapsed <= time) return;
        float end = Mathf.Min(elapsed, time + .5f);
        while (time < end)
        {
            float delta = Mathf.Min(Step, end - time);
            time += delta;
            StepWorld(delta);
        }

        Render();
        if (flights.Count == 0 && circling.Count == 0 && bursts.Count == 0 &&
            (interrupted ? time >= fadeAt + .38f : released && time >= finishAfter))
            Complete();
    }

    /// <summary>先处理起势后开始各形态的运动，再推进已经离手和已命中的火焰。</summary>
    private void StepWorld(float delta)
    {
        if (!interrupted)
        {
            switch (spec.Path)
            {
                case FireballPath.Ember: PrepareEmber(delta); break;
                case FireballPath.Rain: ReleaseRain(); break;
                default:
                    if (!released && time >= Windup) Release();
                    break;
            }
        }
        if (circling.Count != 0) Orbit(delta);
        for (int i = flights.Count - 1; i >= 0; i--)
            if (AdvanceOrb(flights[i], delta)) flights.RemoveAt(i);
        for (int i = bursts.Count - 1; i >= 0; i--)
            if (AdvanceBurst(bursts[i])) bursts.RemoveAt(i);
    }

    /// <summary>首次实际作用时结算费用，随后才正式发布出手和掌握。</summary>
    private bool Fuel()
    {
        if (fueled) return true;
        if (!SourceAlive) return false;
        if (!order.Prepaid)
        {
            using var payment = ConstructionResources.TryBegin(order.Owner, "wakan", spec.Cost);
            if (payment == null) { Interrupt(); return false; }
            payment.Commit();
            FireballSkills.RecordRelease(order.Owner, spec);
        }
        fueled = true;
        return true;
    }

    /// <summary>普通出手与蓄劲脱离来自同一实际挂点。</summary>
    private void Release()
    {
        if (!Fuel()) return;
        released = true;
        finishAfter = time + .24f;
        if (SourceAlive && !order.Origin.HasValue)
        {
            TryMove(Source, Source.current_position + direction * .23f);
            origin = LaunchPoint();
        }
        Report("火核离手", origin, time, direction, kind: EffectEventKind.Released);
        if (spec.Path == FireballPath.Orbit)
        {
            advancedOrbit = order.Owner.TryGetComponent(out FireballStudy state) && state.Uses >= 18;
            int count = advancedOrbit ? 5 : 3;
            for (int i = 0; i < count; i++)
            {
                Orb orb = MakeOrb(origin, direction, FireballPath.Straight, .47f, 1.45f, spec.Damage);
                orb.Angle = i * Mathf.PI * 2f / count;
                orb.Resistance = ReinforcedOrbit ? 32f : advancedOrbit ? 25f : 22f;
                circling.Add(orb);
            }
            finishAfter = time + (count == 5 ? 5.6f : 3.9f);
            readyShot = time + .16f;
            Orbits.Add(this);
            return;
        }

        var flight = MakeOrb(origin, direction, spec.Path, size, Radius, spec.Damage);
        if (spec.Path is FireballPath.Arc or FireballPath.Sun)
        {
            flight.Goal = target;
            flight.Lift = spec.Path == FireballPath.Sun ? 7.2f : order.Temper == 1 ? 3.8f : 3.15f;
            flight.Duration = Mathf.Clamp(Vector2.Distance(origin, target) / 12f, .4f, 1.65f);
        }
        flights.Add(flight);
    }

    /// <summary>从当前真实身体前缘取得出手挂点。</summary>
    private Vector3 LaunchPoint()
    {
        if (order.Origin is Vector3 fixedPoint) return fixedPoint;
        Vector2 point = Source.current_position + direction * .56f;
        return new Vector3(point.x, point.y, .30f + Source.position_height);
    }

    /// <summary>先画同一条战线的轻重错落落点，释放时沿原位置落下。</summary>
    private void PlanRain()
    {
        var side = new Vector2(-direction.y, direction.x);
        bool city = order.Owner.TryGetComponent(out FireballStudy state) && state.Uses >= 28;
        int count = city ? 9 : 5;
        float stride = city ? 3.45f : 1.85f;
        for (int i = 0; i < count; i++)
        {
            float along = (i - (count - 1) * .5f) * stride;
            float cross = (i % 3 - 1) * stride * .72f;
            Vector2 point = target + direction * along + side * cross;
            if (Tile(point) != null) landings.Add(new Landing(point, spec.Windup + .18f * i, i));
        }
    }

    /// <summary>已出手的单颗沿原目标坠落；其余在动作被打断时保留在预告阶段之外。</summary>
    private void ReleaseRain()
    {
        while (nextLanding < landings.Count && time >= landings[nextLanding].At)
        {
            if (!Fuel()) return;
            Landing landing = landings[nextLanding++];
            Vector2 foot = landing.Point - direction * (2.7f + .26f * landing.Seed);
            var start = new Vector3(foot.x, foot.y, 5.1f + landing.Seed * .28f);
            var orb = MakeOrb(start, direction, FireballPath.Rain, .77f + .11f * (landing.Seed % 3),
                Radius, spec.Damage);
            orb.Goal = landing.Point;
            orb.Duration = .43f + .03f * (landing.Seed % 4);
            flights.Add(orb);
            Report("火雨离云", landing.Point, time, direction, kind: EffectEventKind.Released);
        }
        if (nextLanding < landings.Count) return;
        if (!released) finishAfter = time + .35f;
        released = true;
    }

    /// <summary>牵引只在实际火核蓄势期间生效；被打断后松手。</summary>
    private void PrepareEmber(float delta)
    {
        if (released || time < .43f || !Fuel()) return;
        float progress = Mathf.InverseLerp(.43f, Windup, time);
        if (!armed)
        {
            armed = true;
            Report("烬星开始牵引", target, time, direction, kind: EffectEventKind.Active);
        }
        if (time < Windup)
        {
            foreach (Actor unit in Nearby(target, 6.4f))
            {
                if (!Enemy(unit, casterId, kingdom, namedTarget) || unit.isFlying() ||
                    unit.isImmovable()) continue;
                Vector2 pull = target - unit.current_position;
                if (pull.sqrMagnitude <= .72f * .72f || pull.sqrMagnitude > 6.4f * 6.4f) continue;
                float speed = Mathf.Lerp(2.0f, 5.8f, progress) * Mathf.Clamp01(1.25f - pull.magnitude / 7.5f);
                if (!TryMove(unit, unit.current_position + pull.normalized * (speed * delta))) continue;
                if (pulled.Add(unit.id)) Report("烬星牵引", unit.current_position, time, direction, unit.id);
            }
            GroundWeaponService.ApplyAirflow(new Vector3(target.x, target.y, 0f), 5f, -6f, 4);
            return;
        }
        released = true;
        finishAfter = time + .3f;
        var star = MakeOrb(new Vector3(target.x, target.y, 1.5f), direction, spec.Path, 2.15f, Radius, spec.Damage);
        Explode(star, new Vector3(target.x, target.y, .2f), "烬星爆开");
    }

    /// <summary>绕身的每一颗都有自己的位置、接触体与剩余强度。</summary>
    private void Orbit(float delta)
    {
        if (!SourceAlive || time >= finishAfter)
        {
            if (circling.Count > 0)
            {
                foreach (Orb orb in circling) Fade(orb.Point, orb.Direction, orb.Size, "环火熄散");
                circling.Clear();
            }
            return;
        }

        foreach (Orb orb in circling)
        {
            orb.Previous = orb.Point;
            orb.Angle += 2.8f * delta;
            Vector2 step = new Vector2(Mathf.Cos(orb.Angle), Mathf.Sin(orb.Angle)) * 2.1f;
            Vector2 xy = Source.current_position + step;
            orb.Point = new Vector3(xy.x, xy.y, .48f + Source.position_height);
            orb.Direction = new Vector2(-step.y, step.x).normalized;
            if (!orb.InOrbit) { orb.Previous = orb.Point; orb.InOrbit = true; }
        }
    }

    /// <summary>放出靠近所选方向的那一颗，保留离手当下的真实位置。</summary>
    internal bool ShootOrbit(Vector2 aim, FireballPath path, bool volley = false)
    {
        if (!CanShootOrbit || volley && !CanVolley) return false;
        LaunchOrbit(aim, path);
        if (volley) LaunchOrbit(aim, path);
        readyShot = time + .28f;
        if (circling.Count == 0) finishAfter = time + .3f;
        return true;
    }

    private void LaunchOrbit(Vector2 aim, FireballPath path)
    {
        Vector2 forward = (aim - Source.current_position).normalized;
        int selected = 0;
        float nearest = float.NegativeInfinity;
        for (int i = 0; i < circling.Count; i++)
        {
            float projection = Vector2.Dot(circling[i].Point - (Vector3)Source.current_position, forward);
            if (projection <= nearest) continue;
            nearest = projection;
            selected = i;
        }
        Orb orb = circling[selected];
        Vector3 start = orb.Point;
        circling.RemoveAt(selected);
        var shot = MakeOrb(start, (aim - (Vector2)start).normalized, path, orb.Size, orb.Radius,
            orb.Damage * Mathf.Clamp01(orb.Resistance / 22f));
        if (path == FireballPath.Arc)
        {
            shot.Goal = aim;
            shot.Lift = 2.5f;
            shot.Duration = Mathf.Clamp(Vector2.Distance(start, aim) / 12f, .32f, 1.05f);
        }
        flights.Add(shot);
        Report("环火射出", start, time, shot.Direction, kind: EffectEventKind.Released);
    }

    /// <summary>停止动画后释放环火登记。飞出去的火由本次真实世界状态处理。</summary>
    protected override void OnCancel() => Orbits.Remove(this);

    private void Render()
    {
        drawing.Begin(spec.Self && SourceAlive ? Source.current_position : null);
        if (!interrupted && SourceAlive)
        {
            if (spec.Path == FireballPath.Ember && !released)
                drawing.Ember(target, time, Mathf.InverseLerp(.43f, Windup, time));
            else if (spec.Path == FireballPath.Rain && nextLanding < landings.Count)
                drawing.Gather(origin, direction, size, Mathf.Clamp01(time / spec.Windup), time);
            else if (!released)
                drawing.Gather(LaunchPoint(), direction, size, Mathf.Clamp01(time / Windup), time);
        }
        else if (interrupted && time < fadeAt + .38f)
            drawing.Dissolve(spec.Path == FireballPath.Ember ? target : origin, time - fadeAt, size);
        if (!interrupted && spec.Path == FireballPath.Rain)
            for (int i = nextLanding; i < landings.Count; i++)
                drawing.Warn(landings[i].Point, Radius, Mathf.Clamp01((landings[i].At - time) / .9f));
        foreach (Orb orb in flights)
        {
            if (orb.Goal is Vector2 aim)
                drawing.Warn(aim, orb.Radius, Mathf.Clamp01(1f - orb.Age / orb.Duration), orb.Direction, orb.BlastWidth);
            drawing.Orb(orb.Point, orb.Direction, orb.Velocity, orb.Size, orb.Age, orb.Seed, orb.Path);
        }
        foreach (Orb orb in circling)
            drawing.Orb(orb.Point, orb.Direction, default, orb.Size, time, orb.Seed, FireballPath.Orbit,
                rear: SourceAlive && orb.Point.y > Source.current_position.y);
        foreach (Burst burst in bursts)
            drawing.Impact(burst.Point, burst.Direction, burst.Radius, burst.Front, time - burst.At,
                burst.Seed, burst.Kind, burst.Hot, burst.Footprint.Width);
        drawing.Publish();
    }

    /// <summary>施术动作只改动当前原版整身贴图。</summary>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (!SourceAlive || actor != Source || order.Origin.HasValue) return false;
        float recovery = Mathf.Clamp01(1f - (time - Windup) / .25f);
        if (interrupted) recovery = Mathf.Clamp01(1f - (time - fadeAt) / .18f);
        if (recovery <= 0f) return false;
        float press = Mathf.Sin(Mathf.Clamp01(time / Windup) * Mathf.PI * .75f) * recovery;
        float push = Mathf.Clamp01((time - Windup + .045f) / .085f) * recovery;
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .64f;
        bool right = Mathf.Abs(direction.x) > .01f ? direction.x > 0f : Source.flip;
        FormNativeSpriteDeformation.SetAction(renderer,
            new Vector3((.28f * push - .13f * press) * (right ? 1f : -1f), 0f, -.13f * press),
            shoulder, renderer.transform.position, scale, null, Vector2.zero, flipX: right);
        return true;
    }

    private WorldTile Tile(Vector2 p) => Map.GetTileSimple(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y));
    private readonly struct Landing(Vector2 point, float at, int seed)
    {
        internal readonly Vector2 Point = point;
        internal readonly float At = at;
        internal readonly int Seed = seed;
    }
}
