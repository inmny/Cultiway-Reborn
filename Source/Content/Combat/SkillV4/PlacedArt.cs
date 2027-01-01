using System;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using Kind = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>独立落区。每一手可增加一道边界，或改变热区半径。实体召唤交还世界管理。</summary>
internal sealed partial class PlacedArt(InkPattern ink, Pigment color, float radius, int steps, float interval,
    float finalWidth, int sides, Func<ActorAsset> creature = null) : SpellShape, IInkBody
{
    /// <summary>逐拍落下的阵眼占同一个阵位，外围可再换阵或编入后招。</summary>
    internal static SpellRecipe Course(SpellGesture gesture, InkPattern ink, Pigment color, float radius,
        float windup, float interval, int steps, float finalWidth, int sides, params EffectRule[] effects)
    {
        var shape = new PlacedArt(ink, color, radius, steps, interval, finalWidth, sides);
        return new SpellRecipe(shape)
        {
            Gesture = gesture, Origin = SpellOrigins.AtSlot, Windup = windup, Duration = interval * (steps - .21f),
            PulseInterval = interval, ContactEvents = [new(Kind.Released | Kind.Pulse, shape.Place, emits:Kind.Actor)],
            Effects = effects
        };
    }

    /// <summary>同一人只维持一只临时友军。</summary>
    internal static SpellRecipe Summon(InkPattern ink, Pigment color, Func<ActorAsset> species)
    {
        var shape = new PlacedArt(ink, color, 1.22f, 1, .47f, 1, 0, species);
        return new SpellRecipe(shape)
        {
            SingleActivation = true, Gesture = SpellGesture.Summon, Origin = SpellOrigins.AtSlot,
            Windup = .79f, Duration = .47f, Effects = [new(Kind.Released, shape.Place, SpellRepeat.OncePerCast, emits:Kind.Arrived)]
        };
    }

    /// <summary>现场复查落脚点与遮挡，不能隔山落笔。有外部出口时由投送器检查通路。</summary>
    internal bool Accessible(WorldSpellCast cast, SpellInstance part, bool release)
    {
        Vector2 centre = part.Step.Origin;
        if (creature != null && !SummonAndPortalV4.Vacant(cast, centre)) return false;
        if (part.Recipe.Source != null || part.IsFollowUp) return true;
        if (!GroundCoverageV4.Clear(cast, cast.Foot, centre, direct:true)) return false;
        Vector3 lift = Vector3.forward * .48f;
        if (!release || !cast.FindScreen(cast.Foot + lift, (Vector3)centre + lift, .06f, out var block)) return true;
        block.Confirm(part.ContactForce);
        return false;
    }

    /// <summary>一手封一向，已落子才封路。无边界的热区随火候逐拍收拢。</summary>
    internal static bool Inside(float x, float y, float width, float fraction, int sides, int placed,int mask=0)
    {
        if (sides == 0) return x * x + y * y <= width * width * fraction * fraction;
        if (x * x + y * y > width * width) return false;
        for (int i = 0; i < placed; i++)
        {
            if ((mask & 1<<i)!=0) continue;
            var face = Radial(i, sides);
            if (x * face.x + y * face.y > width * fraction) return false;
        }
        return true;
    }

    /// <summary>需要全部阵边仍在场才能发作的收束式。</summary>
    internal bool WaitForClosure;

    /// <summary>画面和生效区域取同一个步进半径。</summary>
    private float Coverage(int placed) => Mathf.Lerp(1, finalWidth, (placed - 1f) / Mathf.Max(1, steps - 1));

    /// <summary>每拍重新读取在场单位。离开落区、走出合围或退到墙后均可避开下一手。</summary>
    private void Place(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        var part = effect.Part;
        var pulse = cast.PulseFor(part);
        if (pulse.Count >= steps) return;
        int placed = ++pulse.Count;
        if (WaitForClosure && (placed<steps || pulse.Mask!=0)) return;
        Vector2 centre = part.Frame.Position;
        if (creature != null)
        {
            SummonAndPortalV4.Call(effect, pulse.Likeness??creature(), centre, 4 + 1.75f * part.Frame.DetailScale);
            return;
        }
        float width = part.Volume.Half.x;
        float fraction = sides > 0 ? finalWidth : Coverage(placed);
        foreach (var enemy in cast.Opponents(centre, width, part.Step.TargetId))
        {
            Vector2 delta = (Vector2)enemy.Foot - centre;
            if (!Held(pulse,delta) || !Inside(delta.x, delta.y, width, fraction, sides, placed,Linked?pulse.Mask:0) ||
                !cast.Allows(enemy.Foot, part.Step.FollowPermission) ||
                !GroundCoverageV4.Clear(cast, centre, enemy.Foot, direct:true)) continue;
            effect.Emit(new SpellEvent(Kind.Actor, enemy.Foot, enemy.Id, direction:delta.normalized,
                subject:SpellSubject.Actor, recipientFoot:enemy.Foot));
        }
    }

    /// <inheritdoc />
    public override SpellVolume Measure(in SpellFrame frame) =>
        new(frame.Position, new Vector3(radius, radius, .38f) * frame.DetailScale, frame.Forward, true);

    /// <summary>落子后才有阵脚可托住后招。断边之后立即熄去，圆阵的收缩仍沿用同一拍的半径。</summary>
    internal override SpellVolume? Ornament(in SpellFrame frame,ISpellBrush brush)
    {
        if(brush is not WorldSpellBrush {Cast:{ } cast} || cast.ReadPulse(frame.Seed) is not { Count:>0 } pulse)
            return null;
        if(Linked)
        {
            if(cast.PartAt(frame.Seed) is not { } member || !Post(member,pulse,out var point))return null;
            return new SpellVolume(point,new(.27f,.14f,.34f),Normal((pulse.Count-1)%Size),true);
        }
        float w=Mathf.Min(.51f,radius*frame.DetailScale*.31f*(sides>0?finalWidth:Coverage(pulse.Count)));
        return new SpellVolume(frame.Position+Vector3.forward*.27f,new(w,w,.22f),frame.Forward,true);
    }

    /// <inheritdoc />
    public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, true);
    /// <inheritdoc />
    public override void Draw(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, false);

    /// <summary>失守与夺位均取实际断点。未闭合的重心随断角一同崩解。</summary>
    public override void DrawFeedback(in SpellFrame frame,in SpellEvent result,ISpellBrush brush)
    {
        if (!Linked || result.Kind!=Kind.Intercepted || brush is not WorldSpellBrush world) return;
        float r=Mathf.Clamp(radius*frame.DetailScale*.21f,.44f,1.2f);
        var hit=new InkPose(result.Point,frame.Forward,frame.Side,0,0,r,frame.Seed);
        world.After(Brushwork.Chips,hit,color,.35f,3);
        if (WaitForClosure && world.Cast.ReadPulse(frame.Seed)?.Count<steps)
            world.After(Brushwork.Chips,new InkPose((Vector2)frame.Position+Vector2.up*r*2.4f,
                frame.Forward,frame.Side,0,0,r*2,frame.Seed),color,.38f,5);
    }

    /// <summary>已落子数取自落区，下一枚可提前悬起。</summary>
    internal void Paint(in SpellFrame frame, ISpellBrush brush, bool preparing,
        InkPattern draw = null, Pigment? tint = null, bool relief = false)
    {
        if (brush is not WorldSpellBrush world) return;
        var pulse = world.Cast?.ReadPulse(frame.Seed);
        int count = preparing ? 0 : pulse?.Count ?? 0;
        float active = preparing ? Brushwork.Wind(frame.Progress,frame.Tension) : Mathf.Clamp01(frame.Age / interval - count + 1);
        float width = radius * frame.DetailScale * (sides == 0 ? Coverage(count) : 1);
        float strength = preparing ? frame.Progress : Mathf.Clamp01((interval * steps - frame.Age) * 5);
        var pose = new InkPose(InkPose.Project(frame.Position), frame.Forward, frame.Side * width,
            frame.Age, active, width, frame.Seed, new Vector2(Standing(count), staves>0?1:finalWidth),
            actionAge:preparing ? -1 : frame.Age, working:strength,section:new Vector2(Size,interval), tension:frame.Tension,contents:(pulse?.Mask??0)|((pulse?.Mounts??0)<<16),
            token:new InkToken(null,0,pulse?.Tools??0),stroke:new Vector2(count,steps),
            path:relief?world.Landscape(frame.Seed,frame.Position,width):null);
        world.Figure(draw ?? ink, pose, tint ?? color, width * 2.6f + 2);
    }
}
