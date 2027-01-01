using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>天魔外相从声、目、影与心念四处显形，受体与失效由实际事件给出。</summary>
internal static partial class Brushwork
{
    /// <summary>白面与暗面交错。鼻梁先转，眼角和下颌稍后才离开正面。</summary>
    private static void Mask(InkLines l,Vector2 at,float r,float yaw,float blink,in Pigment c,float a)
    {
        var h=Vector2.up*r;var n=Vector2.right*r;
        var chin=at-h*.64f+n*yaw*.19f;
        var bridge=at+n*(yaw*.34f);
        var crown=at+h*.66f;
        for(int i=-1;i<=1;i+=2)
        {
            var side=at+n*(i*.47f)+h*.18f;
            bool lit=(i<0)==(yaw<.1f);
            l.Face(crown,side,bridge,lit?c.Core:c.Lit,a);
            l.Face(bridge,side,chin,lit?c.Lit:c.Base,a);
            var corner=Vector2.Lerp(side,bridge,.41f);
            l.Line(bridge+h*.11f,corner+h*(.13f*blink),.081f*r,c.Edge,a);
            l.Line(corner,corner-h*(.34f+.13f*blink),.076f*r,c.Mid,a);
            Spine(l,crown,side-h*.31f,n*(i*.13f),.103f*r,c,a);
        }
        l.Line(bridge-h*.28f,chin+h*.16f,.096f*r,c.Edge,a);
    }

    /// <summary>魔音先沿实有声波露出断续的笑纹，过半才翻出人面。</summary>
    internal static void Murmur(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase;
        if(p.ActionAge<0)
        {
            var at=p.At+Vector2.up*.95f+p.X*(.64f+.19f*t);
            var axis=Turn(Vector2.right,-.17f+p.X.y*.31f);
            float force=Window(t,.14f,.79f);
            var stalk=Vector2.Perpendicular(axis)*(.15f+.28f*force);
            var side=axis*(.27f+.39f*t);
            l.Part(-.1f);
            // 先露一张未发声的笑口，临发前才见面具上的獠牙。
            Arc(l,at,side,stalk,3.27f,2.91f,.129f,c,a);
            Arc(l,at+stalk*.13f,side,stalk*.61f,3.27f,2.91f,.078f,Pigment.Bronze,a);
            for(int j=-1;j<=1;j+=2)
            {
                var fang=at+side*(.56f*j);
                l.Face(fang,fang+side*(.22f*j),fang-stalk*(.54f+force*.64f),c.Core,a);
            }
            return;
        }
        float span=Acos(Clamp(p.Section.x,-1,1));
        float wave=BeatShape.Wave(t,(p.Contents&4)!=0);
        float r=wave*p.Scale;
        int faces=span<1.2f?3:7;
        float seat=Min(1.26f,.5f+.16f*Sqrt(p.Scale));
        for(int i=0;i<faces;i++)
        {
            float theta=Lerp(-span,span,(i+.5f)/faces);
            var dir=Turn(p.X,theta);
            var toe=p.At+dir*r;
            float arc=i*(PI*2/faces);
            float pitch=Cos(t*8-i*2.71f);
            float stagger=.065f*Abs(i-faces/2);
            float grow=Window(wave,.051f+stagger,.38f+stagger)*(1-Window(t,.86f,1));
            float h=.57f+.47f*grow+.18f*pitch;
            var eye=toe+Vector2.up*h;
            l.Part(toe.y-p.Ground);
            Arc(l,p.At+Vector2.up*.49f,p.X*r,p.Y*r,theta-.81f*span/faces,
                span*1.62f/faces,.143f,c,a,false,true);
            if(grow<.027f)continue;
            float radius=seat*grow;
            Shade(l,toe,radius*.63f,a);
            var flick=Vector2.Perpendicular(dir);
            float yaw=.54f*Sin(arc+t*6)+PI*(1-grow)+.36f*pitch;
            var tongue=eye-Vector2.up*(.74f*radius);
            var back=tongue-dir*(radius*(.68f+.41f*grow));
            l.Line(tongue,back,.139f*radius,c.Edge,a);
            if(l.Detail>.17f)
                Spine(l,tongue,back+flick*pitch*.15f,flick*(.31f*radius*Sin(arc+t*14)),
                    radius*.127f,c,.91f*a);
            VotiveFace(l,eye+Vector2.up*(.29f*radius),radius,yaw,.67f+.27f*pitch,c,a);
            var grin=eye-Vector2.up*(.27f*radius);
            if(Cos(yaw)>.27f)
                Arc(l,grin,Vector2.right*(radius*.395f),Vector2.up*(radius*(.144f+.076f*pitch)),3.36f,2.72f,
                    .09f,c,.93f*a);
        }
    }

    /// <summary>一眼钉在纱中央，侧面保持空隙。</summary>
    internal static void GazeVeil(InkLines l,in InkPose p,in Pigment c)
    {
        float open=p.ActionAge<0?0:Window(p.Phase,0,.31f);
        var end=p.At+p.Section*open;var at=end+Vector2.up*.88f;
        l.Part(end.y-p.Ground);
        Drape(l,at+new Vector2(-.69f,.34f),Vector2.right*1.38f,Vector2.down*.79f,.17f,p.Time,c,.56f*p.Working,3);
        Pupil(l,at,Vector2.right,.76f,open,-p.X.x,c,p.Working);
        if(open>0)Strand(l,p.At+Vector2.up*.78f,at,p.Y*.094f,.043f,p.Time*4,.067f,c.Fleck,p.Working*.68f);
    }

    /// <summary>一副空面具降到影身面前，出现替身后面具从侧面解开。</summary>
    internal static void PutOnMask(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        float y=p.ActionAge<0?1.7f-.81f*t:.89f;
        var at=p.At+Vector2.up*y;
        Shade(l,p.At,.64f,p.Working,y);
        if(p.ActionAge<0)
            Mask(l,at,.76f,1-t,t,c,p.Working);
        else
            for(int i=-1;i<=1;i+=2)
                Drape(l,at+Vector2.right*(i*t*.71f),Vector2.right*(i*.24f),Vector2.down*.73f,.12f,p.Time,c,(1-t)*.73f);
    }

    /// <summary>被转交的念头如双股结。施术人原有的束缚只在解除成功时散掉。</summary>
    internal static void TossCare(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time;
        for(int j=-1;j<=1;j+=2)
        {
            var root=p.At+p.Y*(.31f*j);
            var n=Turn(p.X,j*t*3);
            Arc(l,root,n*r,Vector2.Perpendicular(n)*(r*.54f),t*7,5.81f,.123f,c,p.Working,p.Behind);
        }
        Trail(l,p,r*1.78f,.111f,c,p.Working,.27f);
    }

    /// <summary>心魔引从敌方的倒影里伸手回勾。有无旧念由清除回执判断。</summary>
    internal static void Lure(InkLines l,in InkPose p,in Pigment c)
    {
        float q=p.ActionAge<0?0:Window(p.Phase,.07f,.29f);
        var end=p.At+p.Section*q;
        float curl=Window(p.Phase,.29f,.54f);
        var axis=-p.X;
        var wrist=end+Vector2.up*.67f;
        l.Part(end.y-p.Ground);
        Palm(l,wrist,axis,.68f,curl,-1,c,p.Working);
        var root=p.At+Vector2.up*.76f;
        for(int j=-1;j<=1;j+=2)
            Strand(l,root,wrist,p.Y*(j*.41f*(1-curl)),.13f,p.Time*11+j,.082f,j<0?c.Lit:c.Base,p.Working);
    }

    /// <summary>倒刺的种子，不能提前生根。</summary>
    internal static void BarbSeed(InkLines l,in InkPose p,in Pigment c)
    {
        var root=p.At-p.X*p.Scale*.41f;
        Gloss(l,root,.41f*p.Scale,.79f,c,p.Working,p.Behind);
        Spine(l,root,p.At+p.X*p.Scale,p.Y*.14f,.11f,c,p.Working,p.Behind);
        for(int j=-1;j<=1;j+=2)
            Spine(l,root,root-p.X*p.Scale*.36f+p.Y*j*.47f,-p.Y*j*.31f,.094f,c,p.Working,p.Behind);
        Trail(l,p,p.Scale*1.83f,.077f,c,p.Working,.21f);
    }

    /// <summary>面具向内翻，一前一后遮住撤去时的边缘。</summary>
    internal static void StolenFace(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        for(int j=-1;j<=1;j+=2)
        {
            var offset=Oval(t*PI+j*PI*.5f)*.89f;
            l.Part(offset.y);
            Mask(l,p.At+offset+Vector2.up*.97f,.58f,j*Cos(t*PI),t,c,a*(1-t*.78f));
        }
    }

    /// <summary>幻境三换面，阵中的假身依旧由短命友军自己受击。</summary>
    internal static void Masks(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=0;j<3;j++)
        {
            var d=Ray(j*2.094f+p.Time*.74f);
            var foot=p.At+d*(p.Scale*.86f);
            float active=(int)p.Extrusion.x==j+1?1:.47f;
            var pos=foot+Vector2.up*(.82f+Sin(j+p.Time*7)*.24f);
            l.Part(foot.y-p.Ground);
            Shade(l,foot,.61f,p.Working);
            Mask(l,pos,.44f+active*.42f,-d.x,p.Phase,c,p.Working*active);
            Spine(l,pos,pos-d*.77f-Vector2.up*.72f,Vector2.down*.21f,.087f,c,.61f*p.Working);
        }
    }

    /// <summary>小傩面侧转。窄到只剩鼻梁时露出反面的沉木，正面才有两道眼缝。</summary>
    private static void VotiveFace(InkLines l,Vector2 brow,float r,float turn,float open,in Pigment c,float a)
    {
        if(a<.02f)return;
        var h=Vector2.up*r;
        var x=Vector2.right*r;
        float tilt=Cos(turn);
        var ear=x*(.15f+.61f*Abs(tilt));
        var chin=brow-h*1.17f+x*(.17f*Sin(turn));
        var ridge=brow+x*(.43f*Sin(turn))-h*.31f;
        l.Face(brow+ear,brow-ear,brow+h*.33f,c.Edge,a);
        for(int j=-1;j<=1;j+=2)
        {
            var side=brow+ear*j;
            l.Face(side,brow,ridge,tilt<0?c.Mid:c.Lit,a);
            l.Face(side,ridge,chin,tilt<0?c.Base:j<0?c.Core:c.Mid,a);
            l.Line(side,chin,.074f,c.Edge,a);
            if(tilt>.19f)
            {
                var pupil=Vector2.Lerp(side,ridge,.57f);
                l.Line(side-h*.11f,pupil-h*open*.16f,.087f,c.Edge,a);
                if(l.Detail>.47f)l.Spot(pupil,.089f,c.Fleck,open*a);
            }
        }
        l.Line(chin,ridge,.086f,tilt<0?c.Edge:c.Lit,a);
    }

    /// <summary>私语先俯向耳畔。八张傩面循帷翻动，借面时合幕，乱世时再把幕向两侧揭开。</summary>
    internal static void FalseThrone(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Time;
        var h=Vector2.up*r;
        var d=Vector2.right*r;
        var at=p.At+h*1.73f;
        float breath=Sin(t*4);
        l.Part(.91f);
        if(p.Seed==1)
        {
            var ear=at+d*.69f-h*.19f;
            var whisper=at-d*(.18f-.24f*breath)+h*(.17f-.14f*breath);
            EarShell(l,ear,Vector2.right,.25f*r,.23f*breath,c,a);
            Mask(l,whisper,r*.81f,.54f+.29f*breath,p.Phase,Pigment.Bronze,a);
            return;
        }
        if(p.Seed==2)
        {
            for(int i=0;i<8;i++)
            {
                float yaw=i*PI*.25f+t*.79f;
                float reveal=Window(a,.071f*i,.071f*i+.43f);
                var axis=Oval(yaw,.55f);
                var radial=axis*(r*(.61f+reveal*.84f));
                l.Part(.61f+radial.y);
                var brow=at+radial+h*(.19f+.139f*Sin(yaw*3+t));
                VotiveFace(l,brow,.48f*r,yaw*2+Sin(t*3)*1.7f,.56f,c,a*reveal);
            }
            return;
        }
        float draw=Window(p.Phase,.04f,.59f);
        float opening=p.Seed==3?1-draw:.28f+.72f*draw;
        Robe(l,p.At,Vector2.right,2.71f*r,Sin(t*3),.58f,c,.57f*a);
        if(p.Seed>=4)
        {
            var pillar=at+h*.69f;
            for(int j=-2;j<=2;j++)
            {
                var lift=Turn(h,-j*.43f);
                var end=pillar+lift*(1.14f-.13f*Abs(j)+.11f*Sin(6*t+j));
                Facet(l,pillar+d*j*.13f,end,Vector2.Perpendicular(lift)*.23f,Pigment.Bronze,a);
                Gloss(l,end,.119f*r,.79f,c,a);
            }
            Pupil(l,pillar+h*.43f,Vector2.right,r*.37f,opening,-breath,c,a);
        }
        for(int i=-1;i<=1;i+=2)
        {
            var root=at+d*i*(.39f+opening*.61f)+h*(.19f+.14f*Sin(3*t+i));
            Drape(l,root,d*i*(.61f+.47f*opening),-h*1.21f,.23f,t,c,a*.78f,2,true);
            if(p.Seed>=4)
            {
                var hand=root+d*(i*(.31f+.38f*opening))+h*(.21f+.57f*opening);
                SilkArm(l,root-h*.54f,hand,.56f*r,i,t,opening,c,a);
                Palm(l,hand,Vector2.up,.47f*r,1-opening,i,c,a);
            }
            Mask(l,root,r*.52f,-i*opening,1-p.Phase,c,a);
        }
        l.Part(.37f);
        Mask(l,at,r*.81f,.46f*breath,p.Phase,Pigment.Bronze,a);
    }

    /// <summary>有了真实的虚弱状态才长出一根黑芽。</summary>
    internal static void MalignBud(InkLines l,in InkPose p,in Pigment c)
    {
        var at=p.At+Vector2.up*.52f;
        var tip=at+Vector2.up*(.59f*p.Phase);
        Spine(l,at,tip,Vector2.right*.16f,.13f,c,1-p.Phase);
        for(int i=-1;i<=1;i+=2)
            Facet(l,tip,tip+new Vector2(i*.29f,.11f),Vector2.up*.11f,c,1-p.Phase);
    }
}
