using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>连续形体沿实测折线附着。每个阵位只交一条完整的脊线，近景水光不反过来改变判定。</summary>
internal static partial class Brushwork
{
    /// <summary>早期水术的画布把一格离地画作一格屏幕纵深。附着物随原件一起投影。</summary>
    private static Vector2 OnCurtain(Vector3 knot)=>new(knot.x,knot.y+knot.z);

    /// <summary>涌潮的外弧分层翻卷。中段先鼓起，越接近两翼越迟，细沫沿真正的弧边洒下。</summary>
    internal static void AdvancingFoam(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path==null)return;
        float a=p.Working,r=p.Scale;
        float drive=p.ActionAge<0?.21f*p.Phase:1;
        float t=p.Time;
        int count=p.Path.Knots;
        for(int i=1;i<count;i++)
        {
            var before=p.Path[i-1];
            var after=p.Path[i];
            var left=OnCurtain(before);
            var right=OnCurtain(after);
            var foot=(left+right)*.5f;
            float lean=Abs((2f*i-1)/(count-1)-1);
            float roll=Repeat(t*2.67f-lean*.37f+.17f*Sin(7*i),1);
            float foam=Sin(PI*roll);
            float h=(.33f+.23f*foam)*p.Extrusion.x*drive;
            var turn=foot-p.X*(r*(.26f-.16f*roll))+Vector2.up*h;
            var lip=turn+p.X*(.14f*r)+Vector2.down*(.17f*roll*h);
            l.Part(.5f*(before.y+after.y)-p.Ground);
            l.Face(left,right,turn,c.Mid,a*.59f);
            l.Line(left,turn,.113f,c.Lit,a*.76f);
            l.Line(turn,lip,.137f,c.Core,a*(.43f+.41f*foam));
            if(i%2==0)Drop(l,lip,right,p.X*(.23f*r)+Vector2.up*h,roll,.11f*r,c,a*foam);
        }
    }

    /// <summary>横瀑下坠把珠子连成线，线到折角处逐段压进水膜。不同面反出深浅两色。</summary>
    internal static void HangingWeft(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path==null)return;
        float t=p.Phase,a=p.Working;
        bool held=p.ActionAge<0;
        float tall=held?.56f*t:.56f+t*.31f;
        tall*=Min(2.17f,Sqrt(p.Extrusion.y));
        for(int i=1;i<p.Path.Knots;i++)
        {
            var v=p.Path[i-1];
            var w=p.Path[i];
            var left=OnCurtain(v);
            var right=OnCurtain(w);
            var edge=right-left;
            var lift=Vector2.up*tall;
            l.Part((v.y+w.y)*.5f-p.Ground);
            var colour=i%2==0?c.Core:c.Lit;
            float width=.071f+.043f*Sin(t*PI);
            l.Line(left+lift,right+lift,width,colour,a);
            for(int j=0;j<3;j++)
            {
                float u=Repeat(j*.33f+i*.29f+t*(held?.63f:1.39f),1);
                var q=left+edge*(.07f+.34f*j)+lift*(1-u);
                l.Line(q,q+lift*(held?.13f:.31f),width,colour,a*Sin(PI*u));
                if(j==0)Gloss(l,q,.104f,.69f,c,a);
            }
            if(!held)
                l.Line(left,left+lift,.073f,c.Core,a*.73f);
        }
    }

    /// <summary>水鞭从手根沿曲率逐节绞紧。梢节收劲才亮白，转弯处抖开两点余水。</summary>
    internal static void TwinedLash(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path==null)return;
        float r=p.Scale,a=p.Working;
        int n=p.Path.Knots;
        float send=p.ActionAge<0?0:p.Phase;
        var last=OnCurtain(p.Path[0]);
        for(int j=1;j<n;j++)
        {
            var q=OnCurtain(p.Path[j]);
            var d=q-OnCurtain(p.Path[j-1]);
            float v=(float)j/(n-1);
            float pull=Window(send,v*.47f,.41f+v*.47f);
            float phase=v*14.37f-send*5.89f;
            var tip=q+Vector2.Perpendicular(d.normalized)*(.17f*Cos(phase)*(1-.71f*pull)*r);
            l.Part(p.Path[j].y-p.Ground);
            l.Line(last,tip,r*(.11f-.053f*v),Sin(phase)<0?c.Base:c.Lit,a);
            if(j%4==0)
            {
                var off=Turn(d.normalized,.81f)*pull*.29f*r;
                Gloss(l,tip+off,.119f*r,.77f,c,a*pull);
            }
            last=tip;
        }
        Glint(l,last,.231f*r,send*PI,c,a*send);
    }
}
