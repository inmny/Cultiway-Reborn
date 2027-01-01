using System;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using A = Cultiway.Content.Combat.SkillV4.SpellV4Catalog;
using E = Cultiway.Core.ElementComposition.Static;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;
using R = Cultiway.Core.Skills.Spells.SpellRepeat;
using G = Cultiway.Core.Skills.Spells.SpellGesture;
using Body = Cultiway.Core.Visuals.ActorActions.ActorActionId;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>解析一段出手中的可组合动作，术名不参与几何、时钟和碰撞判断。</summary>
internal readonly struct Measure(string[] terms)
{
    /// <summary>交替出手或分成左右两路。</summary>
    internal bool Cross => Array.IndexOf(terms,A.Crossing)>=0;
    /// <summary>在前一拍之后追击。</summary>
    internal bool Again => Array.IndexOf(terms,A.Answer)>=0;
    /// <summary>增宽实际接触区域。</summary>
    internal bool Wide => Array.IndexOf(terms,A.Widen)>=0;
    /// <summary>延长在场时间。</summary>
    internal bool Hold => Array.IndexOf(terms,A.Bide)>=0;
    /// <summary>折回已经走过的区域。</summary>
    internal bool Back => Array.IndexOf(terms,A.Returning)>=0;
    /// <summary>横扫替代正面直击。</summary>
    internal bool Sweep => Array.IndexOf(terms,A.Rake)>=0;
    /// <summary>将依托显化为参与结算的大形体。</summary>
    internal bool Giant => Array.IndexOf(terms,A.Manifest)>=0;
}

internal static partial class ImmortalArts
{
    /// <summary>一行一套原术。起手、回应和收势仍由四代执行，后招和变阵在卷册登记。</summary>
    internal static void RegisterMeasures()
    {
        A.Arrange("ridge_fist",[A.Crossing,A.Answer,A.Rake,A.Manifest],m=>
            new BeatShape(Front.Thrust,m, m.Giant?4.45f:m.Sweep?2.62f:2.1f,
                1+(m.Cross?1:0)+(m.Again?2:0)+(m.Giant?1:0),m.Giant?.66f:m.Again?.33f:.48f,
                SectInk.Handwork,Pigment.Bronze)
            .Compose(G.Strike,m.Sweep?Body.FoldedElbow:Body.Unarmed,m.Giant?.59f:.29f,0,
                WorldSpellEffects.Damage(m.Giant?15:m.Again?7:m.Cross?10:17,E.Earth,true,R.EveryEvent),
                ArtFlight.Move(m.Giant?1.6f:.56f)));

        A.Arrange("plucked_string",[A.Answer,A.Widen,A.Bide,A.Returning,A.Manifest],m=>
            new BeatShape(Front.Ripple,m,m.Giant?9.6f:m.Wide?8.65f:7.55f,
                2+(m.Again?2:0)+(m.Hold?1:0)+(m.Giant?1:0),m.Again?.64f:.93f,
                Brushwork.Pluck,Pigment.Arc)
            .Compose(G.Barrage,Body.Channel,.41f,0,
                WorldSpellEffects.Damage(m.Again?6:9,E.Water,false,R.EveryEvent),
                ArtFlight.Bind(()=>m.Back?StatusEffects.Silence:StatusEffects.Slow)));

        A.Arrange("eat_spell",[A.Answer,A.Widen,A.Bide,A.Manifest],m=>
            new BeatShape(Front.Well,m,m.Giant?5.5f:m.Wide?4.55f:3.7f,
                (m.Hold?8:5)+(m.Again?3:0),m.Again?.29f:.46f,Brushwork.Catch,Pigment.Spirit)
            .Compose(G.Vortex,Body.Channel,.31f,m.Giant?56:m.Hold?39:24,
                new(K.Intercepted,ConsumeImpact,R.EveryEvent,emits:K.ResourceRestored|K.ResourceDrained),
                WorldSpellEffects.Damage(6,new ElementComposition(entropy:1),repeat:R.OncePerTarget),
                new(K.Actor,DrawToCentre,R.EveryEvent,emits:K.Pulled)));

        A.Arrange("blood_river",[A.Crossing,A.Widen,A.Answer,A.Bide,A.Returning,A.Manifest],m=>
            new BeatShape(Front.Ground,m, m.Giant?10:8, m.Hold?16:13,m.Again?.14f:.185f,
                SectInk.Stream,new Pigment("#41142b","#661729","#a51b39","#df3446","#ff8575","#ffe0b0"))
            .Compose(G.Lash,Body.PalmPush,.45f,0,
                WorldSpellEffects.Damage(m.Giant?8:6,E.Neg,false,R.EveryEvent),
                new(K.Damage,e=>
                {
                    var pulse=((WorldSpellCast)e.World).PulseFor(e.Part);
                    pulse.Loss=Mathf.Min(40,pulse.Loss+e.Result.Amount);
                    ArtFlight.Feed(e);
                },emits:K.Healed)));

        A.Arrange("play_stone",[A.Crossing,A.Widen,A.Answer,A.Bide,A.Manifest],m=>
        {
            int sides=m.Giant?8:m.Cross?6:4;
            var recipe=PlacedArt.Course(G.Seal,Brushwork.Point,Pigment.Bronze,
                m.Giant?2.65f:m.Wide?2.56f:2.14f,.39f,m.Again?.27f:m.Hold?.64f:.47f,
                sides,m.Wide?.74f:.6f,sides,
                WorldSpellEffects.Damage(m.Again||sides>4?3:5,E.Earth,repeat:R.EveryEvent),
                ArtFlight.Bind(()=>m.Cross?StatusEffects.Bound:StatusEffects.Slow));
            recipe.ActorAction=Body.Cast;
            return PlacedArt.Link(recipe,m.Hold?32:18,m.Giant?3:0);
        });
    }
}
