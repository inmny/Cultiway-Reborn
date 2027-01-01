using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>圣剑与战斧各有真实的握点、脊线与刃面。转身反击和落地结果分别采样。</summary>
internal static partial class Brushwork
{
    /// <summary>阔剑的直刃与前后倒角分别上色。剑格跟刃尖保持垂直，剑首随根部回拉。</summary>
    private static void OathBlade(InkLines l,Vector2 handle,Vector2 tip,float r,float roll,
        in Pigment c,float a,bool back=false)
    {
        var d=(tip-handle).normalized;
        if(d.sqrMagnitude<.001f)return;
        var n=Vector2.Perpendicular(d);
        var guard=Vector2.Lerp(handle,tip,.21f);
        var middle=Vector2.Lerp(guard,tip,.74f);
        var rise=n*(r*(.137f+.079f*Abs(Cos(roll))));
        var ridge=n*(r*.071f*Sin(roll));
        l.Line(handle,guard,r*.19f,c.Edge,a,back);
        for(int j=-1;j<=1;j+=2)
        {
            var q=guard+rise*j;
            var h=middle+rise*.73f*j;
            string tint=j>0?c.Lit:c.Mid;
            l.Face(guard+ridge,q,h,tint,a,back);
            l.Face(guard+ridge,middle+ridge,h,tint,a,back);
            l.Face(middle+ridge,h,tip,tint,a,back);
            l.Line(q,h,.079f,c.Base,a,back);
            l.Line(h,tip,.067f,c.Edge,a,back);
            Spine(l,guard,guard+n*(.41f*j*r)+d*r*.087f,n*.049f*j,r*.137f,Pigment.Bronze,a,back);
        }
        l.Line(guard+ridge,middle+ridge,.071f*r,c.Core,a,back);
        l.Line(middle+ridge,tip,.067f*r,c.Core,a,back);
        Gloss(l,guard,.143f*r,.97f,Pigment.Arc,a,back);
        l.Spot(handle,.119f*r,c.Fleck,a,back);
    }

    /// <summary>剑芒从实刃的锋线横切成弧。越到斜侧的两端越薄。</summary>
    internal static void WhiteOverhand(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        float half=Acos(Clamp(p.Section.x,-1,1)),r=p.Scale*BeatShape.Wave(t,(p.Contents&4)!=0);
        var q=p.At+Vector2.up*.91f;
        if(p.ActionAge<0)
        {
            var d=Turn(p.X,1.19f-.79f*t);
            OathBlade(l,q,q+d*1.21f,.67f,t,c,a);
            return;
        }
        var x=p.X*r;
        var y=p.Y*r+Vector2.up*(.47f*Sin(t*PI));
        Crescent(l,q,x,y,-half,2*half,.37f,c,a);
        Arc(l,q,x*.89f,y*.87f,-half*.83f,half*1.39f,.139f,Pigment.Steel,a*.71f,false,true);
        var glint=q+Turn(p.X,half*(2*t-1))*r;
        Glint(l,glint,.39f,t*3,c,a);
    }

    /// <summary>还锋从受力端向握点翻刃，回路有缺口就停在截断面。</summary>
    internal static void SilverReprise(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        var q=p.At+Vector2.up*.91f;
        if(p.Section.sqrMagnitude<.01f)
        {
            OathBlade(l,q,q-p.X*.91f,.51f,t,c,a);return;
        }
        var tip=q+p.Section;
        float slide=Window(t,.34f,.91f);
        var end=Vector2.Lerp(tip,q,slide)+p.Y*(.39f*Sin(PI*slide));
        var d=Turn(-p.X,.61f*Cos(t*7));
        l.Line(q,tip,.073f,c.Mid,a*.61f);
        OathBlade(l,end-d*1.49f,end,.97f,8*t,c,a);
    }

    /// <summary>圣剑先立誓、再判锋、最后落剑。剑尖压住落点后翼纹才沿地面散开。</summary>
    internal static void OathDescent(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working,r=p.Scale;
        int order=(int)p.Extrusion.x;
        float drop=order==0?0:order==1?Window(t,.11f,.81f):1;
        float metal=Clamp(r*.54f,.91f,1.84f);
        var tip=p.At+Vector2.up*((1-drop)*metal*1.47f);
        var grip=tip+Vector2.up*metal*2.67f;
        Shade(l,p.At,r*.49f,a,1-drop);
        for(int j=-1;j<=1;j+=2)
        {
            var shoulder=Vector2.Lerp(grip,tip,.23f);
            Wing(l,shoulder,Vector2.right*j,Vector2.up,metal*.67f,p.Time*5,.41f+.53f*drop,.41f,c,a,true);
            var d=Turn(p.X,j*.31f);
            if(order>=2)
                Arc(l,p.At,d*r,Vector2.Perpendicular(d)*r,0,j*PI,.14f,c,a,true,true);
        }
        OathBlade(l,grip,tip,1.29f*metal,.73f*p.Time,c,a);
        if(order==3)Glint(l,tip,r*.37f,t*7,c,a*(1-t));
    }

    /// <summary>双刃斧以转轴为中心，短刃厚、阔面薄。侧翻的斧头不能离开握柄。</summary>
    private static void BattleAxe(InkLines l,Vector2 grip,Vector2 hub,float r,float roll,
        in Pigment c,float a,bool back=false)
    {
        var x=(hub-grip).normalized;
        var n=Vector2.Perpendicular(x);
        var edge=n*(.47f+.53f*Abs(Cos(roll)));
        l.Line(grip,hub,.19f*r,c.Edge,a,back);
        l.Line(grip+x*.07f*r,hub,.097f*r,c.Fleck,a,back);
        for(int j=-1;j<=1;j+=2)
        {
            float size=j>0?r:.73f*r;
            var side=edge*j;
            var middle=hub+side*size*.83f;
            var front=middle+x*.49f*size-side*.11f*size;
            var beard=middle-x*.61f*size+side*.13f*size;
            l.Face(hub,front,middle,c.Lit,a,back);
            l.Face(hub,beard,middle,c.Base,a,back);
            l.Line(hub,beard,.113f*size,c.Edge,a,back);
            l.Line(front,middle,.119f*size,c.Core,a,back);
            l.Line(middle,beard,.121f*size,c.Lit,a,back);
            l.Line(hub,front,.079f*size,c.Mid,a,back);
        }
        Gloss(l,hub,.19f*r,.91f,Pigment.Bronze,a,back);
    }

    /// <summary>赤刃劈沿命中的直线裂成两道半斧，拖出一条灼热窄缝。</summary>
    internal static void CrescentChop(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase;
        var pivot=p.At+Vector2.up*1.04f;
        if(p.Section.sqrMagnitude<.01f)
        {
            BattleAxe(l,pivot,pivot+Vector2.up*.93f+p.X*.31f,.61f,.49f,c,a);
            return;
        }
        var q=p.At+p.Section*.71f;
        var head=q+Vector2.up*(.17f+1.73f*(1-Window(t,.23f,.59f)));
        BattleAxe(l,head-p.X*1.39f+Vector2.up*.67f,head,1.39f,t*6,c,a);
        l.Line(p.At,p.At+p.Section,.19f,c.Base,a,true);
        if(t>.47f)for(int j=1;j<=8;j++)
        {
            var toe=p.At+p.Section*(j*.117f);
            Blaze(l,toe,Vector2.up,.31f+.19f*Sin(8*t+j),p.Time+.07f*j,c,a*.83f);
        }
    }

    /// <summary>斧轮沿实际弧路翻过斧柄，沉刃和刃背在同一侧交替出现。</summary>
    internal static void RedWhorl(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Time*11;
        var d=Ray(t)*r;
        Trail(l,p,r*3.79f,.19f*r,Pigment.Flame,a,.21f);
        Arc(l,p.At,Vector2.right*r,Vector2.up*r*.91f,t-1.71f,2.39f,.13f*r,c,a,p.Behind,true);
        BattleAxe(l,p.At-d*.71f,p.At+d*.49f,r,t*.49f,c,a,p.Behind);
    }

    /// <summary>开岭先拉开两片岩盘，最后一拍斧柄反弹，露出受力处的裂口。</summary>
    internal static void MountainSplitter(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase,r=p.Scale;
        int stage=(int)p.Extrusion.x;
        var side=p.Y.normalized;
        float hit=stage==0?0:stage==1?Window(t,0,.47f):1;
        for(int j=-1;j<=1;j+=2)
        {
            var q=p.At+side*j*(r*(.21f+.29f*hit));
            for(int i=-1;i<=1;i++)
            {
                var toe=q+p.X*(.37f*r*i);
                l.Part(toe.y-p.At.y);
                Crag(l,toe+Vector2.up*.31f,Min(.97f,r*.23f),.79f*i+j*.61f*hit,c,a);
            }
        }
        l.Part(0);
        float size=Min(1.79f,.39f*r);
        var head=p.At+Vector2.up*(.43f+size*(1-hit)*1.21f);
        BattleAxe(l,head+new Vector2(-.49f,1.47f)*size,head,size,p.Time,Pigment.Flame,a);
        if(stage>0)Fracture(l,p.At,r,stage==1?t:.93f,c,a,p.Seed);
    }
}
