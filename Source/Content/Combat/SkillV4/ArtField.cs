using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;
using Kind = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class ArtField
{
    /// <summary>取样按场内时间，低帧率下执行器会补齐跨过的拍子。</summary>
    private const float Tick = .09f;
    /// <summary>每次出锋留出回气与散形的空隙。</summary>
    private int Steps => beats == 1 ? 16 : 8;
    /// <summary>最后一拍之后只留短促余势。</summary>
    private float Lifetime => Tick * (Steps * beats + 3);
    /// <summary>弦拍从实修记录支出。</summary>
    internal bool PaysRhythm => Root.Rhythm;
    /// <summary>按已登记的八术筛选新线索。现能出手者优先。</summary>
    internal static List<string> Lessons(ActorExtend actor, HashSet<string> known, PracticeLine line)
    {
        var choices = new List<string>();
        int best = 0;
        foreach (var (id, root) in SpellV4Catalog.Traditions)
        {
            if (known.Contains(id) || !root.Knows(actor, line)) continue;
            int score = (root.Ready(actor.Base) ? 2 : 0) + (root.Matches(line) ? 1 : 0);
            if (score < best) continue;
            if (score > best) choices.Clear();
            best = score;
            choices.Add(id);
        }
        return choices;
    }

    /// <summary>主图与洞天认现场本人，演武替身只用场内临时份额。</summary>
    internal bool CanOpen(WorldSpellCast cast, SpellInstance part)
    {
        if (cast.Order.WorldScope != null || cast.PresentAuthor == null && cast.Local == null ||
            cast.PresentAuthor != null && !Root.Ready(cast.PresentAuthor)) return false;
        return creature == null || SummonAndPortalV4.Vacant(cast, part.Step.Aim);
    }

    /// <summary>取势遵循巨相真实面积，与画法共用一份宽度。</summary>
    public override SpellVolume Measure(in SpellFrame frame) =>
        new(frame.Position, new Vector3(radius, radius, 1) * frame.DetailScale, frame.Forward, true);

    /// <summary>从实际位置到第一处阻断。定点术不能越墙借位。</summary>
    private void Open(SpellEffectContext effect, WorldSpellCast cast, FieldPulse pulse)
    {
        var part = effect.Part;
        pulse.Start = part.Step.Origin;
        pulse.End = part.Step.Aim;
        bool placed = path is Path.Site or Path.Enclose;
        Vector2 delta = pulse.End - pulse.Start;
        int steps = Mathf.Max(1, Mathf.CeilToInt(delta.magnitude * 3));
        Vector2 previous = pulse.Start;
        for (int i = 1; i <= steps; i++)
        {
            Vector2 next = pulse.Start + delta * ((float)i / steps);
            if (!cast.Allows(next, part.Step.FollowPermission) || !GroundCoverageV4.Clear(cast, previous, next, direct: true))
            {
                if (placed || i == 1) return;
                pulse.End = previous;
                break;
            }
            previous = next;
        }
        // 只对实际无遮挡的路段求交。屏障受力一次，后方不再受击。
        Vector3 lift = Vector3.forward * .48f;
        if (cast.FindScreen((Vector3)pulse.Start + lift, (Vector3)pulse.End + lift, .06f, out var block))
        {
            block.Confirm(damage * part.Step.EffectShare);
            if (placed) return;
            pulse.End = Vector2.MoveTowards(block.Point, pulse.Start, .32f);
        }
        if (cast.PresentAuthor is { } author)
        {
            pulse.Mask = Root.Take(author.GetExtend(), true);
            if (pulse.Mask == 0) return;
        }
        else pulse.Mask = 1;
        pulse.Fired = true;
        if (creature != null) SummonAndPortalV4.Call(effect, creature(), pulse.End, 4 + 2 * part.Frame.DetailScale);
        if (work != null && cast.Local == null &&
            work.Locate(cast.PresentAuthor, cast.Side, pulse.End, part.Volume.Half.x, out var who,
                unit => cast.Allows(unit.current_position), cast))
        {
            var receipt = work.Commit(cast.PresentAuthor, who, pulse.End);
            if (receipt.Amount > 0) effect.Emit(receipt);
        }
    }

    /// <summary>每拍的半宽。收网只在最后合围，血气只按实际伤损拓宽。</summary>
    private float Width(FieldPulse pulse, float width, int beat) => width *
        (1 + Mathf.Min(.65f, pulse.Delivered * .015f)) *
        (path == Path.Enclose ? 1 - .14f * beat : 1);

    /// <summary>把目标脚点投影到本拍覆盖。声浪由窄而宽，血流走过后仍留在河中。</summary>
    internal static bool Covers(float along, float across, float length, float width, float low, float high,
        bool fan, bool round)
    {
        if (round) return along * along + across * across <= width * width;
        if (along < low - .28f || along > high + .28f) return false;
        return Mathf.Abs(across) <= width * (fan ? .24f + .76f * Mathf.Clamp01(along / Mathf.Max(.01f, length)) : 1);
    }

    /// <summary>先在离手时支取一次，再按波前取本界敌人。每一拍只对同一受术者生效一次。</summary>
    private void Advance(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        var part = effect.Part;
        var pulse = cast.PulseFor(part);
        if (effect.Result.Kind == Kind.Released) Open(effect, cast, pulse);
        if (!pulse.Fired || pulse.Count >= beats * Steps) return;
        int beat = pulse.Count / Steps, step = pulse.Count++ % Steps;
        if (step == 0) pulse.Contacts?.Clear();
        bool site = path is Path.Site or Path.Enclose;
        if (site && step != 2) return;
        // 蓄势后临时筑起的护面也能接住下一截波锋。
        if (!site)
        {
            Vector3 start = Vector2.Lerp(pulse.Start, pulse.End, (float)step / Steps);
            Vector3 end = Vector2.Lerp(pulse.Start, pulse.End, (step + 1f) / Steps);
            start.z = end.z = .48f;
            if (cast.FindScreen(start, end, .06f, out var block))
            {
                block.Confirm(damage * part.Step.EffectShare);
                pulse.Fired = false;
                return;
            }
        }
        float width = Width(pulse, part.Volume.Half.x, beat);
        Vector2 route = pulse.End - pulse.Start;
        float length = route.magnitude;
        Vector2 axis = length > .001f ? route / length : part.Step.Forward;
        float high = length * (step + 1f) / Steps;
        float low = path == Path.Stream ? 0 : length * step / Steps;
        Vector2 centre = site ? pulse.End : pulse.Start + axis * ((low + high) * .5f);
        float reach = width + (site ? 0 : (high - low) * .5f + .4f);
        foreach (var enemy in cast.Opponents(centre, reach, part.Step.TargetId))
        {
            Vector2 pos = enemy.Foot;
            Vector2 diff = pos - (site ? pulse.End : pulse.Start);
            float u = Vector2.Dot(diff, axis);
            bool covered = path == Path.Enclose ? Mathf.Max(Mathf.Abs(diff.x), Mathf.Abs(diff.y)) <= .7071f * width :
                Covers(u, diff.x * axis.y - diff.y * axis.x, length, width, low, high, path == Path.Fan, site);
            if (!covered ||
                !cast.Allows(pos, part.Step.FollowPermission) ||
                !GroundCoverageV4.Clear(cast, site ? pulse.End : pulse.Start, pos, direct: true) ||
                !(pulse.Contacts ??= new()).Add(enemy.Id)) continue;
            effect.Emit(new SpellEvent(Kind.Actor, enemy.Foot, enemy.Id, direction: axis,
                subject: SpellSubject.Actor, recipientFoot: enemy.Foot));
        }
    }

    /// <summary>统一伤害、抗性、位移和状态服务，已付的剑器只给有限的协力。</summary>
    private void Strike(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        var pulse = cast.ReadPulse(effect.Part.Step.Index);
        if (pulse is not { Fired: true }) return;
        float force = Mathf.Min(3, pulse.Mask - 1) * .18f + 1;
        WorldSpellEffects.ApplyDamage(effect, damage * force * effect.Part.Step.EffectShare, element);
        if (status != null)
        {
            var apply = status();
            SpellOperations.Affect(effect, apply.id, .94f,
                actor => CombatStatusEffects.ApplyStatusResult(actor, apply, .94f, cast.PresentAuthor));
        }
        if (displacement == 0) return;
        var target = new SpellOperations.Recipient(cast, effect.Result.Target);
        Vector2 delta = pulse.End - (Vector2)effect.Result.Point;
        bool pulling = displacement < 0;
        float distance = Mathf.Abs(displacement) * effect.Part.Frame.DetailScale;
        SpellOperations.Slide(effect, target, pulling ? delta.normalized : effect.Result.Direction,
            pulling ? Mathf.Min(distance, delta.magnitude) : distance, .4f, .12f, .05f, pull: pulling);
    }

    /// <summary>只收确认扣血的份量，截住、空挥与重复碰撞不会养大河势。</summary>
    private void Receive(SpellEffectContext effect)
    {
        if (!feed || effect.Result.Amount <= 0) return;
        var pulse = ((WorldSpellCast)effect.World).ReadPulse(effect.Part.Step.Index);
        if (pulse != null) pulse.Delivered += effect.Result.Amount;
    }

    /// <summary>蓄势时点出将要生效的方位。</summary>
    public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
    {
        var centre = path is Path.Site or Path.Enclose ? frame.Aim : frame.Position;
        float size = radius * frame.DetailScale;
        for (int i = 0; i < 12; i++)
        {
            float angle = i * Mathf.PI / 6 + frame.Progress * .6f;
            var dir = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle));
            brush.Line(centre + dir * size, centre + dir * (size - .22f), .08f, color.Lit, frame.Progress);
        }
    }

    /// <summary>画稿只取得本场出手的冻结位置、宽度、拍数和已交付的依托数量。</summary>
    public override void Draw(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is not WorldSpellBrush world || world.Cast?.ReadPulse(frame.Seed) is not { Fired: true } pulse) return;
        float t = frame.Age / (Tick * Steps);
        int beat = Mathf.Min(beats - 1, (int)t);
        float width = Width(pulse, radius * frame.DetailScale, beat);
        Vector2 from = pulse.Start, delta = pulse.End - from;
        Vector2 side = new Vector2(-delta.y, delta.x).normalized;
        if (side.sqrMagnitude < .01f) side = frame.Side;
        bool placed = path is Path.Site or Path.Enclose;
        var origin = placed ? pulse.End : from;
        var pose = new InkPose(origin, delta, side * width, frame.Age, Mathf.Clamp01(t - beat + 1f / Steps),
            width, frame.Seed, new Vector2(beat, pulse.Mask), ground: origin.y, working: Mathf.Clamp01((Lifetime - frame.Age) / .27f));
        world.Paint(paint, pose, color, width * 2.6f + 2);
    }
}
