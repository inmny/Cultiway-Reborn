using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>贴身器物按受力点分成四拍。随身停留的部分以人物为尺度，抽出的长杆和散开的叶片可以长成巨相。</summary>
internal static partial class Brushwork
{
    private readonly struct TouchMotion
    {
        internal readonly float Cock,Travel,Turn,Slip,Fade,Force;
        internal TouchMotion(in InkPose p)
        {
            bool hold=p.ActionAge<0;
            Cock=hold?p.Phase:1;
            Travel=hold?0:p.Contents==0?p.Phase:p.Contents>0?1:p.Working;
            Turn=p.Contents>0?p.Phase:0;
            Slip=p.Contents<0?p.Phase:0;
            Fade=p.Contents==0?p.Working:1-Window(p.Phase,p.Contents>0?.58f:0,1);
            Force=InverseLerp(1,2.72f,p.Scale);
        }
    }

    /// <summary>短柱保留柱头、前立面与偏心铆钉。侧面暗纹止于厚度边界。</summary>
    private static void Cap(InkLines l,Vector2 top,float r,float flat,float thick,float roll,
        in Pigment c,float a,bool back=false)
    {
        var down=Vector2.down*thick;
        l.Spot(top+down,r*1.06f,c.Edge,a,back,flat);
        var start=top-Vector2.right*r;
        for(int i=1;i<=8;i++)
        {
            float t=PI+i*(PI/8);
            var end=top+Oval(t,flat)*r;
            string tone=i==2?c.Lit:i<=4?c.Mid:c.Base;
            l.Face(start,start+down,end,tone,a,back);
            l.Face(end,start+down,end+down,tone,a,back);
            if((i&1)==1&&l.Detail>.35f)l.Line(start,start+down,.057f,c.Edge,a,back);
            start=end;
        }
        l.Spot(top,r,c.Lit,a,back,flat);
        l.Spot(top,r*.81f,c.Mid,a,back,flat);
        for(int i=0;i<3;i++)
        {
            var q=top+Oval(roll+i*2.0944f,flat)*(.69f*r);
            l.Spot(q,Max(.058f,r*.108f),c.Core,a,back,.77f);
        }
    }

    /// <summary>沉钉悬在足侧，小钉与巨钉都先露钉眼。触地时螺纹被压没，回震从钉根沿地皮传开。</summary>
    internal static void DriveSpike(InkLines l,in InkPose p,in Pigment c)
    {
        var u=new TouchMotion(p);
        float r=p.Scale*(.51f+.49f*u.Cock),a=u.Fade;
        float k=1-u.Travel*u.Travel;
        float bounce=u.Turn>0?Sin(4.7f*PI*u.Turn)*Exp(-5.5f*u.Turn):0;
        float lift=(.53f+.64f*u.Cock)*k*r+.34f*u.Slip;
        float roll=1.72f*u.Travel+.81f*u.Cock-.49f*u.Turn;
        var at=p.At+Vector2.up*lift;
        var axis=new Vector2((p.X.x<0?-1:1)*(.13f*k+.27f*u.Slip),1).normalized;
        var peak=at+axis*r*(1.18f-.23f*u.Travel+.27f*bounce);
        Shade(l,p.At,.72f*r,a,lift);
        var bronze=Pigment.Bronze;
        l.Part(-.08f);
        Spine(l,peak,at,Vector2.zero,.21f*r,c,a);
        for(int i=0;i<(u.Force>.37f?5:3);i++)
        {
            float height=.16f+i*.135f;
            Vector2 collar=Vector2.Lerp(peak,at,height);
            var x=Vector2.right*(r*(.216f-.087f*height));
            var v=Vector2.up*r*(.111f-.047f*height);
            Arc(l,collar,x-axis*.045f*r,v,PI+.11f,PI*.96f,.063f*r,i==0?bronze:c,a);
        }
        Cap(l,peak,.44f*r,.49f,.179f*r,roll,c,a);
        var ring=peak+Vector2.up*.015f;
        l.Spot(ring,.21f*r,bronze.Lit,a,false,.55f);
        l.Spot(ring,.141f*r,c.Edge,a,false,.57f);
        if(u.Turn<=0)return;
        int n=u.Force>.45f?9:5;
        for(int j=0;j<n;j++)
        {
            float f=j*2*PI/n+.36f;
            var q=p.At+Oval(f,.62f)*r*(.18f+.91f*Window(u.Turn,0,.75f));
            l.Part(q.y-p.Ground);
            var tip=q+Vector2.up*(.43f*r*Sin(PI*u.Turn)*(.84f+.37f*Cos(j)));
            Facet(l,q,tip,Vector2.right*(.076f*r),Pigment.Rock,a);
        }
    }

    /// <summary>乌金托架的三节从双膝徐徐伸到肩下。震音抵耳之前，关节收成一枚小锁扣。</summary>
    internal static void StraightenSpine(InkLines l,in InkPose p,in Pigment c)
    {
        var u=new TouchMotion(p);
        float a=u.Fade,r=p.Scale;
        var jade=Pigment.Spirit;
        if(p.Contents!=1)
        {
            float bend=.7f+u.Cock*1.39f+u.Travel*1.57f;
            var pin=Vector2.up*.14f*r+Ray(bend)*(.31f*r);
            Bone(l,p.At-pin*.5f,p.At+pin,.111f*r,c,a);
            Gloss(l,p.At+pin,.135f*r,1,jade,a);
            Knot(l,p.At-pin*.5f,.19f*r,u.Cock-.47f*u.Slip,c,a);
            return;
        }
        float brace=Window(u.Turn,0,.33f),sway=Sin(5*PI*u.Turn)*Exp(-4*u.Turn);
        float power=Clamp(r*.52f+.48f,1,2);
        Vector2 foot=new(p.At.x,p.Ground);
        for(int j=-1;j<=1;j+=2)
        {
            var end=foot+new Vector2(j*.34f,-.15f*j)*power;
            var shoulder=end+new Vector2(.14f*j*sway,1.32f+.39f*brace+.15f*sway)*power;
            var arm=Vector2.Lerp(end,shoulder,.48f)+Vector2.right*(j*(.19f+.49f*(1-brace)))*power;
            var q=Vector2.Lerp(shoulder,end,brace);
            l.Part(end.y-p.Ground);
            Bone(l,q,arm,.17f*power,c,a,j<0);
            Bone(l,arm,shoulder,.135f*power,c,a,j<0);
            Gloss(l,arm,.173f*power,.9f,jade,a,j<0);
            Cap(l,q,.212f*power,.39f,.12f*power,u.Turn*3,c,a,j<0);
            var top=shoulder+new Vector2(.57f*j,.27f)*r*brace;
            Spine(l,shoulder,top,Vector2.up*(-.19f*r),.147f*r,c,a,j<0);
            Gloss(l,shoulder,.14f*r,.71f,jade,a,j<0);
            if(u.Force>.18f)
            {
                var start=Vector2.Lerp(shoulder,top,.57f);
                for(int i=0;i<4;i++)
                {
                    var tip=start+new Vector2(j*(.139f+.12f*i),.79f-.099f*i)*r*brace;
                    Leaf(l,start,tip,.104f*r,i*.72f+u.Turn,jade,a,true);
                }
            }
        }
    }

    /// <summary>扫履的拂尘先收束，挨到脚后跟才绕地甩开。长鬃拖半拍，尘粒留在真实的回扫扇面上。</summary>
    internal static void BroomSweep(InkLines l,in InkPose p,in Pigment c)
    {
        var u=new TouchMotion(p);
        float r=p.Scale,a=u.Fade,angle=Atan2(-p.X.y,-p.X.x);
        float phase=Window(u.Turn,0,.87f);
        var coil=Ray(angle-.53f+phase*4.5f+u.Cock*.56f);
        var root=p.At+coil*r*(.33f+.17f*u.Travel)+Vector2.up*(.12f*r);
        var grip=root+Vector2.up*r*.63f+coil*(.51f*r);
        l.Part(root.y-p.Ground);
        Bone(l,root,grip,.09f*r,Pigment.Rock,a);
        var silk=Pigment.Spirit;
        int count=u.Force>.18f?11:7;
        for(int i=0;i<count;i++)
        {
            float v=(i/(float)(count-1)-.5f)*2;
            float wave=Window(u.Turn,.05f+.09f*(1+v),.93f);
            Vector2 comb=Ray(angle+wave*4.63f+v*(.38f+.56f*phase));
            var tip=p.At+comb*r*(.84f+phase*.67f+Sin(i*7)*.12f);
            var bend=Vector2.Perpendicular(comb)*r*(.15f+.27f*phase)*(-1);
            l.Part(tip.y-p.Ground);
            Strand(l,root,tip,bend,.054f,7*p.Time+i*.37f,.096f*r,
                i%4==1?silk.Core:i%3==0?c.Lit:c.Mid,a);
            if(wave>0)
            {
                var mote=tip+comb*r*wave*.4f+Vector2.up*r*(.32f*Sin(PI*wave));
                l.Spot(mote,.084f*r,i%2==0?c.Core:c.Lit,a);
            }
        }
        l.Part(root.y-p.Ground);
        Knot(l,root,.23f*r,.63f,Pigment.Bronze,a);
    }

    /// <summary>解缚让两根翠竹沿足踝交叉探入。只有锁真的解开，才各自翻到两边吐叶。</summary>
    internal static void SplitReed(InkLines l,in InkPose p,in Pigment c)
    {
        var u=new TouchMotion(p);
        float a=u.Fade,r=p.Scale;
        float release=Window(u.Turn,0,.48f),tuck=.19f+.55f*u.Slip+.31f*(1-u.Cock);
        Shade(l,p.At,.83f*r,a);
        for(int j=-1;j<=1;j+=2)
        {
            var axis=new Vector2(.31f*j,-.153f*j);
            var foot=p.At+axis*(r*(.44f+release));
            var tip=p.At+new Vector2(j*(release*1.19f-tuck),.69f+.23f*release+.061f*Sin(u.Turn*PI*5))*r;
            var bow=new Vector2(j*.21f,.08f)*r;
            l.Part(foot.y-p.Ground);
            Spine(l,foot,tip,bow,.115f*r,c,a,j<0,.29f);
            for(int k=1;k<=3;k++)
            {
                float z=k*.23f;
                var joint=Vector2.Lerp(foot,tip,z)+bow*(4*z*(1-z));
                Gloss(l,joint,.092f*r,.71f,c,a,j<0);
                if(u.Turn>0)
                {
                    var twig=joint+Vector2.up*(r*.57f*release)+axis*(k*r*.58f*release);
                    Leaf(l,joint,twig,.139f*r,k*.43f+release,c,a,j<0);
                }
            }
            if(p.Contents>0)
            {
                float f=j*release*.67f;
                Arc(l,foot+Vector2.right*(f*r),Vector2.right*r*.44f,Vector2.up*r*.21f,
                    j<0?PI/2:-PI/2,PI*(1-u.Turn),.081f*r,Pigment.Bronze,a);
            }
        }
    }
}
