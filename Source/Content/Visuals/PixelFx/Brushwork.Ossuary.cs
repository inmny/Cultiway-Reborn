using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>白骨是骨节与髓，缝补看受益者，骨城沿实际叠起的阵面展开。</summary>
internal static partial class Brushwork
{
    /// <summary>关节骨端外宽内收，暗部留下髓孔。</summary>
    private static void Bone(InkLines l,Vector2 start,Vector2 end,float width,in Pigment c,float a,bool rear=false)
    {
        var d=end-start;var n=Vector2.Perpendicular(d.normalized)*width;
        l.Line(start,end,1.44f*width,c.Edge,a,rear);
        l.Line(start+n*.23f,end+n*.23f,width,c.Lit,a,rear);
        for(int j=-1;j<=1;j+=2)
        {
            var joint=start+n*(.63f*j);
            l.Spot(joint,width*.81f,c.Base,a,rear);
            l.Spot(joint+Vector2.up*(width*.19f),width*.68f,c.Core,a,rear);
        }
    }

    /// <summary>先接脊椎再伸长矛刃，骨刺随实际矛身反向翻开。</summary>
    internal static void Vertebrae(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var d=p.X*r;var n=p.Y;
        float growth=p.ActionAge<0?p.Phase:1;
        var point=p.At+d*(.43f+growth*1.51f);
        for(int i=0;i<3;i++)
        {
            float q=Window(growth,i*.22f,i*.22f+.54f);
            var joint=p.At-d*(.63f*(i+1)*q);
            Bone(l,joint,joint+d*.74f,r*.19f,c,a*q,p.Behind);
            for(int j=-1;j<=1;j+=2)
                Spine(l,joint,joint-d*.29f+n*(j*(.19f+.42f*q)),n*(.13f*j),r*.116f,c,a*q,p.Behind);
        }
        Facet(l,p.At,point,n*.34f,c,a,p.Behind,.27f);
    }

    /// <summary>尸气从五指之间压出，掌根与身体前锋共享扫过的位置。</summary>
    internal static void GravePress(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase;
        int side=((int)p.Extrusion.x&1)==0?1:-1;
        var at=p.At+Vector2.up*.69f;
        var delta=Joint(p)-p.At;
        var wrist=at+delta;
        l.Part(delta.y*.51f);
        Bone(l,at,wrist,.17f,c,p.Working);
        l.Part(delta.y);
        Palm(l,wrist,Turn(p.X,.42f),.72f,1-Sin(PI*t),side,c,p.Working);
        for(int i=0;i<4;i++)
            l.Spot(wrist-p.X*i*.21f+p.Y*(.29f*Sin(i+p.Time*17)),.41f-i*.06f,"#9eaf42",.38f*p.Working,true);
    }

    /// <summary>三对肋弓从背后向胸前合拢，不能遮住脸。</summary>
    internal static void Ribs(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?p.Phase*.3f:.31f+.69f*Window(p.Phase,0,.49f);
        var spine=p.At+Vector2.up*.34f;
        for(int i=0;i<3;i++)
        {
            float span=(.61f+.116f*i)*p.Scale;
            float q=Clamp01(1.38f*t-.19f*i);
            var root=spine+Vector2.up*(i*.18f);
            for(int j=-1;j<=1;j+=2)
            {
                var bent=root+new Vector2(j*span*(1.23f-.24f*q),.23f+.17f*Sin(q*PI));
                var tip=root+Vector2.right*(j*(.83f-q*.74f));
                l.Part(.27f);
                Bone(l,root,bent,.145f,c,a,true);
                if (i==2)
                {
                    var crest=bent+new Vector2(j*(.39f-.19f*q),.57f+.16f*q);
                    Spine(l,bent,crest,Vector2.right*j*.19f,.187f,c,a);
                    Gloss(l,bent,.23f,.79f,c,a);
                }
                l.Part(-.18f);
                Spine(l,bent,tip,Vector2.down*(.17f+.079f*i),.155f,c,a*q);
                if(q>.69f)l.Spot(tip,.104f,"#da3725",a*Window(q,.69f,1));
            }
        }
    }

    /// <summary>符令的红字落到纸上，纸身离手才有风折。</summary>
    internal static void EditedWrit(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working;
        var rod=Turn(p.X,Sin(p.Time*11)*.27f);
        var drop=-rod*(1.83f*p.Scale);var edge=Vector2.Perpendicular(rod)*p.Scale;
        var head=p.At-drop*.51f-edge*.5f;
        Drape(l,head,edge,drop,.17f,p.Time,Pigment.Bronze,a,0,p.Behind);
        var line=head+edge*.51f;
        l.Line(line,line+drop*.79f,.088f,c.Base,a,p.Behind);
        for(int j=1;j<4;j++){
            var at=line+drop*(j*.209f);
            l.Line(at-edge*.31f,at+edge*.21f+drop*.06f,.057f,c.Edge,a,p.Behind);
        }
    }

    /// <summary>针从主人的手中递往本次实疗的尸身。还没有实疗回执时，只穿线。</summary>
    internal static void Suture(InkLines l,in InkPose p,in Pigment c)
    {
        var hand=p.At+Vector2.up*.81f;
        float t=p.ActionAge<0?0:p.Phase;
        float span=Window(t,0,.41f);
        float stitch=Clamp01((t-.41f)/.55f);
        var wound=hand+p.Section;
        var eye=wound+new Vector2(.28f*Sin(PI*6*stitch),.61f*(stitch-.47f));
        var arc=Vector2.up*Lerp(2.11f,.83f,Clamp01(p.Section.magnitude*.13f));
        var joint=Vector2.Lerp(hand,eye,span)+arc*Sin(PI*span);
        // 近身时先抛针越肩，远处把线放长。针尾和收紧的线扣始终围绕实疗处。
        var direction=(p.Section+Vector2.up*(2.9f*Cos(PI*span))).normalized;
        if(span>.96f)direction=Turn(Vector2.right,2.77f*Cos(PI*6*stitch));
        var tail=joint-direction*(.89f*p.Scale);
        var bend=arc*(.36f+.33f*Sin(PI*t));
        l.Part(-.21f);
        Strand(l,hand,tail,bend,.116f,p.Time*12,.06f,"#7b1628",p.Working);
        Strand(l,hand+Vector2.up*.051f,tail,bend,.074f,p.Time*12,.06f,"#ff6843",p.Working);
        l.Part(p.Section.y*span-.25f);
        var hook=Vector2.Perpendicular(direction);
        var point=joint+direction*.369f+hook*.34f;
        Spine(l,tail,joint,-hook*.23f,.118f,c,p.Working,false,.81f);
        Spine(l,joint,point,-hook*.11f,.102f,c,p.Working);
        Gloss(l,tail,.17f,.81f,Pigment.Flame,p.Working);
        if(span>.22f&&span<.81f)Glint(l,point,.31f,span*3,c,p.Working);
        if(stitch<=0)return;
        l.Part(p.Section.y-.31f);
        for(int j=0;j<3;j++)
        {
            float u=Window(stitch,j*.31f,.3f+j*.31f);
            if(u<=0)continue;
            var start=wound+new Vector2(-.33f,.223f*j-.31f);
            var edge=start+new Vector2(.66f*u,.23f*u);
            l.Line(start,edge,.136f,"#6b1724",p.Working);
            l.Line(start+Vector2.up*.061f,edge+Vector2.up*.061f,.081f,"#ffd095",p.Working);
        }
    }

    /// <summary>缚骨的绳扣先勒紧，身契耗去以后碎骨才向落区崩开。</summary>
    internal static void TombRupture(InkLines l,in InkPose p,in Pigment c)
    {
        float u=p.ActionAge<0?0:Clamp01(p.Time*2.2f);
        float r=p.Scale*(p.ActionAge<0?.41f-.25f*p.Phase:Sqrt(u));
        Arc(l,p.At,Vector2.right*r,Vector2.up*r,p.Time*5,5.5f,.21f,Pigment.Flame,p.Working,true);
        if(p.ActionAge<0)return;
        for(int i=0;i<9;i++)
        {
            var d=Ray(i*2.41f);
            var foot=p.At+d*(r*(.57f+.39f*Abs(Cos(i))));
            var bone=foot+Vector2.up*(1.23f*Sin(PI*u));
            l.Part(foot.y-p.Ground);
            Shade(l,foot,.33f,p.Working);
            Bone(l,bone,bone+Turn(d,u*7)*.53f,.124f,c,p.Working);
        }
    }

    /// <summary>起尸的纸钱先在施术处燃起，地缝只在新仆真正落地后张开。</summary>
    internal static void Unearth(InkLines l,in InkPose p,in Pigment c)
    {
        var at=p.At+(p.ActionAge<0?Vector2.zero:p.Section);
        for(int j=0;j<5;j++)
        {
            float t=p.Time*4+j*1.257f;
            var root=at+Oval(t)*.74f;
            var dye=j%2==0?c:Pigment.Bronze;
            l.Part(root.y-p.Ground);
            var top=root+Vector2.up*(.17f+.74f*p.Phase);
            Plane(l,top,top+Vector2.right*.17f,Vector2.up*.24f,dye.Lit,p.Working);
            l.Spot(top,.051f,c.Edge,p.Working);
        }
    }

    /// <summary>按已经落成的面数砌墙。骨刺向外，毒气在实际判定的内部浮动。</summary>
    internal static void BoneParapet(InkLines l,in InkPose p,in Pigment c)
    {
        var rim=new Rim(p);
        int count=rim.Landed;
        float a=p.Working;
        if(count==0){Arc(l,p.At,Vector2.right*p.Scale,Vector2.up*p.Scale,.31f,PI*2,.108f,c,a,true);return;}
        for(int i=0;i<count;i++)
        {
            if(!rim.Live(i)||!rim.Chord(i,out var from,out var to))continue;
            var d=rim.Normal(i);
            var n=Vector2.Perpendicular(d);
            float pulse=i==count-1?p.Phase:1;
            float scale=Clamp(.51f*Sqrt(p.Scale),.68f,1.32f);
            var previous=from;
            rim.Track(l,i,c);
            for(int j=0;j<5;j++)
            {
                float joint=(j+.5f)*.2f;
                float growth=Window(pulse,.113f*Abs(j-2),.51f+.116f*Abs(j-2));
                float rough=.49f*Cos(j*2.41f+i*7);
                var toe=Vector2.Lerp(from,to,joint);
                var top=toe+Vector2.up*((.99f+rough*.37f)*scale*growth+.071f);
                var brace=Vector2.Lerp(toe,top,.39f);
                l.Part(toe.y-p.Ground);
                if(j>0)Bone(l,previous,brace,.143f*scale,c,a);
                previous=brace;
                Spine(l,toe,top+d*(.19f*scale),n*(.14f*scale*rough),.151f*scale,c,a);
                float wind=Sin(p.Time*4.3f+j+i);
                var smoke=Vector2.Lerp(toe,p.At,.19f+.08f*wind);
                l.Spot(smoke,.52f*scale,"#a3b640",a*(.32f+.12f*wind),true,.6f);
                if(l.Detail>.33f)l.Spot(smoke+n*.17f,.093f*scale,"#d7db68",a*growth,true);
            }
        }
    }

    /// <summary>从雁列到城门，两肩的城牙只取仍在场的矛身数量。</summary>
    internal static void WhiteCitadel(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        var at=p.At+Vector2.up*.89f;
        var ranks=new RankLine(p,9);
        int count=ranks.Slots;
        l.Part(1.31f);
        for(int j=0;j<count;j++)
        {
            if(!ranks.Present(j))continue;
            float x=(j-(count-1)*.5f)*.52f;
            var toe=at+Vector2.right*x*r;
            var top=toe+Vector2.up*((2.3f-.39f*Abs(x))*r);
            Bone(l,toe,top,.117f,Pigment.Bronze,a);
            Facet(l,top-Vector2.up*.6f,top+Vector2.up*.61f,Vector2.right*.27f,c,a);
        }
        if(p.Seed>=3)
        {
            for(int i=-1;i<=1;i+=2)
            {
                var toe=at+Vector2.right*(i*1.17f*r);
                var end=at+Vector2.up*(r*2.13f);
                Spine(l,toe,end,Vector2.right*(i*r*.57f),.31f,c,a);
                Gloss(l,toe,.31f,.73f,c,a);
            }
        }
    }

    /// <summary>甲扣落下。</summary>
    internal static void KnitRibs(InkLines l,in InkPose p,in Pigment c)
    {
        var at=p.At+Vector2.up*.63f;
        for(int j=-1;j<=1;j+=2)
            Bone(l,at+Vector2.right*(j*(.69f-.55f*p.Phase)),at,.124f,c,1-p.Phase);
    }

    /// <summary>受命者身上的短促朱笔。</summary>
    internal static void CommandSeal(InkLines l,in InkPose p,in Pigment c)
    {
        var at=p.At+Vector2.up*1.13f;
        for(int j=0;j<3;j++)
            l.Line(at+Ray(j*2.094f)*.36f,at+Ray((j+1)*2.094f)*.36f,.094f,c.Lit,1-p.Phase);
        l.Line(at+Vector2.up*.36f,at-Vector2.up*.41f,.11f,c.Core,1-p.Phase);
    }

    /// <summary>线头交叉处收紧。</summary>
    internal static void ClosedStitch(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=-1;j<=1;j+=2)
        {
            var at=p.At+Vector2.up*.55f;
            var d=new Vector2(.23f,j*.21f)*(1-p.Phase);
            l.Line(at-d,at+d,.088f,c.Lit,1-p.Phase);
        }
    }

    /// <summary>裂土。</summary>
    internal static void UnsealEarth(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=0;j<6;j++)
        {
            var d=Ray(j*1.047f);
            var foot=p.At+d*(.91f*p.Phase);
            l.Line(p.At,foot,.09f,c.Edge,1-p.Phase,true);
            var at=foot+Vector2.up*(.52f*Sin(PI*p.Phase));
            Facet(l,at,at+Turn(d,.61f)*.31f,Vector2.Perpendicular(d)*.14f,Pigment.Rock,1-p.Phase);
        }
    }
    /// <summary>毒息短促上冒。</summary>
    internal static void TaintedBreath(InkLines l,in InkPose p,in Pigment c)
    {
        for(int i=-1;i<=1;i++)
        {
            var at=p.At+Vector2.right*(.23f*i)+Vector2.up*(p.Phase+.51f);
            l.Spot(at,.22f,"#c6dd59",.61f*(1-p.Phase));
        }
    }
}
