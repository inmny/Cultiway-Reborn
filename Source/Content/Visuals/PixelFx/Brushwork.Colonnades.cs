using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>把悬阁、门阵和天阶接到各自的阵位。缺一格就断一段，阵眼不另占判定。</summary>
internal static partial class Brushwork
{
    /// <summary>按原位取本拍的张力。飞出的部件逐步松开，已毁的阵位留下缺口。</summary>
    private readonly struct RankLine
    {
        private readonly InkFormation formation;
        private readonly Vector2 anchor;
        private readonly float phase;
        internal readonly int Slots;
        private readonly int released;

        /// <summary>纹样可以合并一组相邻的阵位。组宽按当初的满阵计算，不随零落而重排。</summary>
        internal RankLine(in InkPose p,int limit=24)
        {
            formation=p.Formation;
            Slots=Clamp(formation?.Length??p.Contents,1,Max(1,limit));
            anchor=p.At;
            phase=p.Phase;
            released=(int)p.Extrusion.y;
        }

        private int Start(int index)=>formation==null?index:index*formation.Length/Slots;
        internal bool Present(int index)
        {
            if(formation==null)return true;
            int end=Start(index+1);
            for(int i=Start(index);i<end;i++)if(formation[i].Present)return true;
            return false;
        }

        internal bool Waiting(int index)
        {
            if(formation==null)return index>=released;
            int end=Start(index+1);
            for(int i=Start(index);i<end;i++)
                if(formation[i].Present&&!formation[i].Released)return true;
            return false;
        }

        private InkFormation.Member Representative(int index)
        {
            int end=Start(index+1);
            InkFormation.Member selected=default;
            for(int i=Start(index);i<end;i++)
            {
                var member=formation[i];
                if(!member.Present)continue;
                if(!member.Released)return member;
                selected=member;
            }
            return selected;
        }
        internal float Open(int index)
        {
            if(formation==null)return phase;
            var member=Representative(index);
            return member.Released?1-.74f*Window(member.Progress,.05f,1):.19f+.81f*member.Progress;
        }
        internal Vector2 Lean(int index,float length)
        {
            if(formation==null)return default;
            var member=Representative(index);
            var delta=InkPose.Project(member.Point)-anchor;
            return Vector2.ClampMagnitude(delta*.36f,length);
        }
    }

    /// <summary>相邻两处都有根脚时才能相连。桥心、亮边和斜撑都从同一对端点求出。</summary>
    private static void Gallery(InkLines l,Vector2 from,Vector2 to,float r,float sag,in Pigment c,float a)
    {
        var middle=(from+to)*.5f+Vector2.down*sag;
        var rise=Vector2.up*(.19f*r);
        Plane(l,from,middle,rise,c.Base,a,true);
        Plane(l,middle,to,rise,c.Mid,a,true);
        l.Line(from+rise,middle+rise,.088f*r,c.Core,a,true);
        l.Line(middle+rise,to+rise,.088f*r,c.Lit,a,true);
        if(l.Detail<.37f)return;
        for(int j=0;j<2;j++)
        {
            var end=j==0?from:to;
            var foot=Vector2.Lerp(end,middle,.47f);
            l.Line(end-rise*.82f,foot,.091f*r,c.Edge,a,true);
            l.Line(foot,foot+rise,.124f*r,c.Lit,a,true);
        }
    }

    /// <summary>门钹随门扇转动。铜环从门上掀开再回撞，撞到才在门面扬起亮边。</summary>
    private static void Knocker(InkLines l,Vector2 face,float r,float angle,float a)
    {
        float swing=.5f+.5f*Cos(angle);
        var x=Vector2.right*(r*.32f);
        var low=Vector2.down*(r*(.36f-.29f*swing));
        var seat=face+x*.33f*swing;
        Gloss(l,face,r*.24f,.84f,Pigment.Bronze,a);
        Arc(l,seat+low,x,low,0,PI*2,.116f*r,Pigment.Bronze,a);
        if(swing<.26f)Glint(l,seat+low*2,r*(1-.81f*Window(swing,0,.27f)),angle,Pigment.Bronze,a);
    }
}
