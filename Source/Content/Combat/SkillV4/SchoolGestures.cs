using System;
using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>按出手部位装配前后两层。只在登记时查找原式，后招和自创成品随配方复制。</summary>
internal static partial class SchoolGestures
{
    /// <summary>取样位置与原画的关系。补笔保留已有的实物控制，换画只替换可见部分。</summary>
    private enum Anchor { Shape, Skin, Foot, Aid, Passage, Replace, Detail, Source }

    /// <summary>每次只上交一个数值快照。未交割时不得画出回流或易位。</summary>
    private sealed class Figure(Anchor anchor, InkPattern pattern, Pigment dye)
    {
        /// <summary>已装配的动作可在多场战斗共用。</summary>
        internal readonly InkPattern Lines=pattern;

        /// <summary>先找实际位置和交割，再按阵位与本次张力出图。</summary>
        internal bool Render(SpellFrame frame,ISpellBrush brush,bool preparing)
        {
            if (anchor==Anchor.Shape || brush is not WorldSpellBrush world || world.Cast is not { } cast) return false;
            if (preparing && frame.InRing && frame.Seed>0) return false;
            bool replace=anchor is not (Anchor.Source or Anchor.Detail);
            var at=InkPose.Project(frame.Position);
            var axis=frame.Forward;
            Vector2 section=(Vector2)frame.Aim-(Vector2)frame.Position;
            float u=preparing?Brushwork.Wind(frame.Progress,frame.Tension):frame.Progress;
            float a=preparing?SmoothStep(0,1,Clamp01(u*1.8f)):Clamp01((1-u)*5);
            float r=Clamp(Sqrt(frame.DetailScale),.85f,1.73f)*(1+.13f*frame.Tension);
            if(anchor==Anchor.Passage)
            {
                if(preparing)
                {
                    at=frame.Aim;
                    section=(Vector2)cast.Foot-at;
                }
                else
                {
                    if(cast.ReadPulse(frame.Seed) is not {Delivered:>0} receipt)return true;
                    at=receipt.Start;
                    section=receipt.End-at;
                }
            }
            if(anchor==Anchor.Aid)
            {
                if(preparing)at=frame.Aim;
                else if(cast.ReadPulse(frame.Seed) is { Fired:true } response)at=response.End;
                else return true;
                section=at-(Vector2)cast.Foot;
                at=cast.Foot;
            }
            if(anchor is Anchor.Skin or Anchor.Source)
            {
                at=cast.Foot;
                if(anchor==Anchor.Skin)
                    Systems.Render.RealmDisplayRenderSystem.YieldSilhouette(cast.PresentAuthor,cast.Local,a*.86f);
            }
            if(anchor==Anchor.Foot)at=frame.Position;
            var pose=new InkPose(at,axis,Vector2.Perpendicular(axis),frame.Age,u,r,frame.Seed,
                new Vector2(frame.Size.x,frame.Size.y),actionAge:preparing?-1:frame.Age,
                ground:anchor is Anchor.Replace or Anchor.Detail ? frame.Position.y:at.y,
                working:a,section:section,tension:frame.Tension,behind:frame.Behind);
            world.Paint(Lines,pose,dye,Max(4,section.magnitude+2));
            return replace;
        }
    }

    /// <summary>各条路径只存运动尺寸和时间。</summary>
    private static readonly Dictionary<string,TrajectoryRule> curves=new(StringComparer.Ordinal)
    {
        ["v4.chase_sword"]=Course(.63f,1.48f,3,.41f,.69f),
        ["v4.sunder_heart"]=Course(.69f,2.56f,1,.78f,.88f),
        ["v4.blood_arrow"]=Course(.83f,.84f,3,.19f,.28f)
    };

    /// <summary>保留真实飞行，三次掠水、爆开后回收和蛇行都按原阵位取向。</summary>
    internal static TrajectoryRule Course(float duration,float arc,float turns,float height,float speed) =>
        (in CastStep step,float age)=>
        {
            float t=Clamp01(age/duration);
            float u=Lerp(t*t,1-(1-t)*(1-t),speed);
            float lane=step.Member%2==0?1:-1;
            float bend=Sin(PI*u)*Cos(PI*turns*u+step.Member*1.27f)*arc*lane;
            Vector3 across=new(-step.Forward.y,step.Forward.x);
            float lift=Abs(Sin(PI*turns*u))*height;
            return Vector3.Lerp(step.Origin,step.Aim,u)+across*bend+Vector3.forward*lift;
        };

    /// <summary>同种笔法可以换握法、持物、扭身方向和幅度。键只用于装配。</summary>
    private static readonly Dictionary<string,Figure> figures=Register();

    /// <summary>原术与后招使用同一份笔法和轨迹。</summary>
    internal static void Bind(string id, SpellRecipe recipe)
    {
        if (figures.TryGetValue(id,out var figure)) recipe.Illustration=figure.Render;
        if (album.TryGetValue(id,out var page)) page.Attach(recipe);
        if (curves.TryGetValue(id,out var route)) recipe.Trajectory=route;
    }

    /// <summary>原术目录每项对应一处真实动作。给升阶或同源变体保留手势。</summary>
    private static Dictionary<string,Figure> Register()
    {
        var result=new Dictionary<string,Figure>(StringComparer.Ordinal);
        var ink=Pigment.Jade;
        void Add(string key,Anchor anchor=Anchor.Shape,InkPattern draw=null)
            => result.Add("v4."+key,new Figure(anchor,draw,ink));

        ink=Pigment.Bronze;
        Add("play_stone");
        Add("enclose");
        Add("give_stone",Anchor.Passage,Brushwork.Recall);
        Add("stone_swap",Anchor.Passage,Brushwork.Hinge);
        Add("ko_fight");
        Add("close_road");
        Add("end_game");
        Add("settle_board");

        ink=Pigment.Arc;
        Add("plucked_string");
        Add("chord_blade");
        Add("overtone");
        Add("quiet_song",Anchor.Aid,Brushwork.Unravel);
        Add("soul_chime");
        Add("chord_step",Anchor.Foot,Brushwork.StringStep);
        Add("resonate",Anchor.Aid,Brushwork.Duet);
        Add("broken_string");
        Add("battle_song");

        ink=Brushwork.Blood;
        Add("blood_river");
        Add("blood_arrow");
        Add("blood_edge");
        Add("blood_vest",Anchor.Skin,Brushwork.Mantle);
        Add("blood_escape",Anchor.Foot,Brushwork.Mist);
        Add("draw_blood");
        Add("kindle_blood",Anchor.Skin,Brushwork.Incense);
        Add("lotus_host");
        ink=Pigment.Jade;
        Add("flying_blade",Anchor.Replace,Brushwork.Pilot);
        Add("river_edge");
        Add("whet_edge",Anchor.Skin,Brushwork.Scabbard);
        Add("chase_sword");
        Add("sword_vow");
        Add("cross_blades");
        Add("spirit_blade",Anchor.Replace,Brushwork.Crystal);
        Add("hanging_blade",Anchor.Detail,Brushwork.Pendulum);
        Add("back_blade");
        Add("grapple_step",Anchor.Detail,Brushwork.Rope);
        Add("jian_qi");
        Add("sword_guard");
        Add("sword_prison");
        Add("sword_draw");
        Add("sword_ride",Anchor.Foot,Brushwork.Surf);
        Add("sunder_heart");
        Add("sword_tomb");
        ink=Pigment.Bronze;
        Add("ridge_fist");
        Add("gold_bones",Anchor.Skin,Brushwork.Skeleton);
        Add("ground_palm");
        Add("iron_shoulder");
        Add("rock_palm",Anchor.Detail,Brushwork.Knuckles);
        Add("flame_elbow",Anchor.Source,Brushwork.Embers);
        Add("stone_skin",Anchor.Skin,Brushwork.Crust);
        Add("thunder_stomp",Anchor.Detail,Brushwork.Fork);
        Add("gust_palm",Anchor.Source,Brushwork.Draft);
        Add("stone_lift");
        Add("body_guard",Anchor.Skin,Brushwork.Wrap);
        Add("mountain_frame",Anchor.Skin,Brushwork.Titan);
        Add("earth_step",Anchor.Foot,Brushwork.Ridge);
        Add("reverse_elbow");
        Add("giant_stride");
        ink=Pigment.Spirit;
        Add("eat_spell");
        Add("siphon");
        Add("swallow_star");
        Add("refine_meal",Anchor.Skin,Brushwork.Mill);
        Add("eat_flame");
        Add("eat_relic");
        Add("eat_hill",Anchor.Passage,Brushwork.Rubble);
        Add("abyss_mouth");
        return result;
    }
}
