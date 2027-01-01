using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>丹火逐候变化。器腹、三足、液面、火纹与盖钮各照本拍开合，传授给别的工器时也能共用。</summary>
internal static partial class Brushwork
{
    /// <summary>腹、沿和口沿内的液面以同一组椭圆截面连接，倾倒时只改变实际液位。</summary>
    private static void Vessel(InkLines l,Vector2 foot,float r,float height,float throat,float fill,
        in Pigment c,in Pigment liquid,float a)
    {
        int n=l.Detail>.37f?8:5;
        float h=height*r;
        var top=foot+Vector2.up*h;
        var side=Vector2.right*r;
        Shade(l,foot,r,a);
        l.Spot(top,r*throat,c.Edge,a,false,.47f);
        var last=foot-side*.53f;var waist=foot-side+Vector2.up*h*.51f;
        var brim=top-side*throat;
        for(int j=1;j<=n;j++)
        {
            var d=Oval(PI+PI*j/n,.42f)*r;
            var b=foot+d*.53f;
            var mid=foot+d+Vector2.up*h*.51f;
            var next=top+d*throat;
            string tone=j>n*.62f?c.Base:j>n*.23f?c.Mid:c.Edge;
            l.Face(last,waist,mid,tone,a);l.Face(last,b,mid,tone,a);
            l.Face(waist,brim,next,j==2?c.Lit:tone,a);l.Face(waist,next,mid,tone,a);
            l.Line(last,b,.079f,c.Edge,a);
            if(j==3)l.Line(waist,brim,.085f,c.Lit,a*.81f);
            l.Line(brim,next,.14f*r,c.Lit,a);
            last=b;waist=mid;brim=next;
        }
        l.Spot(top,r*.87f*throat,c.Edge,a,false,.41f);
        if(fill>.005f)
        {
            float q=r*throat*(.36f+.42f*fill);
            var surface=top-Vector2.up*(.17f*r*(1-fill));
            l.Spot(surface,q,liquid.Mid,a,false,.42f);
            l.Line(surface-side*.16f*throat,surface+side*.29f*throat,.078f,liquid.Core,a);
        }
    }

    /// <summary>火舌根宽梢窄，错开相位，使炉心与边焰各自舔卷。</summary>
    private static void Blaze(InkLines l,Vector2 root,Vector2 axis,float r,float t,in Pigment c,float a,bool back=false)
    {
        if(r<=.01f)return;
        var y=Vector2.Perpendicular(axis.normalized);
        for(int j=-1;j<=1;j++)
        {
            float u=t*9+4.43f*j;
            var foot=root+y*(j*.24f*r);
            var tip=foot+axis*(r*(1.37f-.29f*Abs(j)+.17f*Sin(u)))+y*(r*.22f*Sin(1.41f*u));
            Spine(l,foot,tip,y*(.16f*r*Sin(u+.27f)),(.17f+.028f*Cos(u))*r,c,a,back);
        }
        l.Spot(root+axis*.21f*r,r*.21f,c.Core,a,back,.96f);
    }

    /// <summary>三足炉有阴阳耳和揭合的盖。盖升起才能看清炉面与火候。</summary>
    private static void Cauldron(InkLines l,Vector2 toe,float r,float t,float lid,float heat,in Pigment c,float a)
    {
        var side=Vector2.right*r;var rise=Vector2.up*r;
        var foot=toe+rise*.63f;
        Shade(l,toe,1.25f*r,a);
        for(int j=-1;j<=1;j++)
        {
            var heel=toe+side*(j*.63f)+rise*(j==0?.18f:-.11f);
            l.Line(heel,foot+rise*.25f+side*(j*.38f),.17f*r,c.Edge,a);
            Gloss(l,heel,.14f*r,.77f,c,a);
            if(j!=0)Arc(l,foot+side*j*.93f+rise*.97f,side*.31f,rise*.37f,-.47f,6.21f,.11f*r,c,a);
        }
        if(heat>.03f)Blaze(l,toe,Vector2.up,r*heat*.81f,t,Pigment.Flame,a);
        Vessel(l,foot,r,1.24f,.76f,heat,c,Pigment.Flame,a);
        var top=foot+rise*1.24f;
        var cover=top+rise*(.16f+lid*.63f)+side*(.073f*lid*Sin(t*8));
        Gloss(l,cover,r*.81f,.52f,c,a);
        Knot(l,cover+rise*.37f,r*.24f,.46f,c,a);
        if(heat>0)l.Spot(foot+rise*.31f,.21f*r,Pigment.Flame.Lit,a*heat);
    }

    /// <summary>离炉的一缕丹火贴着指诀扭转，内焰短，外焰沿飞过的轨迹舒展。</summary>
    internal static void TongueFire(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        Trail(l,p,3.76f*r,.43f*r,c,a,.37f);
        Blaze(l,p.At,-p.X,1.12f*r,p.Time,c,a,p.Behind);
        var x=p.X*r;
        Arc(l,p.At,x*.86f,p.Y,p.Time*8,4.16f,.091f,c,a,p.Behind,true);
        Gloss(l,p.At+x*.37f,.41f*r,.68f,Pigment.Flame,a,p.Behind);
    }

    /// <summary>第一候烧底，第二候走腹，第三候收心。药炉受益走用器的真实回执。</summary>
    internal static void ThreeHeats(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale,u=Clamp01((p.Extrusion.x+p.Phase)/3);
        int n=6;
        for(int i=0;i<n;i++)
        {
            var rim=Ray(PI*2*i/n+p.Time*2.39f);
            var q=p.At+rim*r*.85f;
            l.Part(q.y-p.Ground);
            Blaze(l,q,Vector2.up-rim*u*.42f,.58f*r,p.Time+.31f*i,c,a);
        }
        l.Part(0);
        Gloss(l,p.At+Vector2.up*u,r*.42f,.74f,Pigment.Bronze,a*u);
    }

    /// <summary>温炉与出丹取自手记中不同的工序。只备了药材时，炉中不悬成丹。</summary>
    internal static void TendCauldron(InkLines l,in InkPose p,in Pigment c)
    {
        bool ready=(p.Contents&(int)PracticeStep.Delivered)!=0;
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var toe=p.At-Vector2.right*1.29f;
        float opening=Window(t,.11f,.67f);
        Cauldron(l,toe,.89f,p.Time,ready?opening:1-opening,ready?1-t:t,c,a);
        if(ready)
            Gloss(l,toe+Vector2.up*(1.81f+.98f*opening),.27f*opening,.95f,c,a);
        else if(t>0)
        {
            var q=Vector2.Lerp(p.At+Vector2.up*.82f,toe+Vector2.up*1.68f,opening)+Vector2.up*(.61f*Sin(PI*opening));
            Twig(l,q-Vector2.right*.39f,q+Vector2.up*.57f,.067f,1,p.Time,Pigment.Spirit,a*(1-opening));
        }
    }

    /// <summary>一丸入雾，药雾沿受药范围铺开。只在真有疗效处才见气色回转。</summary>
    internal static void PowderMists(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        float spent=Clamp01(p.Extrusion.x-.97f+p.Phase);
        Gloss(l,p.At+Vector2.up*(1.17f-spent),.43f*(1-spent),.96f,Pigment.Bronze,a);
        for(int j=0;j<8;j++)
        {
            var v=Ray(j*2.41f+p.Time*.74f);
            var d=v*r*(.41f+.36f*Repeat(p.Phase+j*.13f,1));
            var q=p.At+d+Vector2.up*.29f;
            l.Part(d.y);
            l.Spot(q,.29f*r,c.Mid,a*.31f,false,.71f);
            Spine(l,q,q+v*.63f,Vector2.up*.21f,.091f,c,a*.91f);
        }
    }

    /// <summary>实药入腹只画吞服。日后药力如何，听凭当日原方的疗效。</summary>
    internal static void PearlDown(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var palm=p.At+new Vector2(.86f,.86f);
        var delta=Vector2.Lerp(palm,p.At+Vector2.up*1.14f,Window(t,0,.43f));
        var q=delta-Vector2.up*(.74f*Window(t,.43f,.87f));
        Gloss(l,q,.24f*(1-Window(t,.41f,.89f)),1,c,a);
        for(int j=-1;j<=1;j+=2)
            Strand(l,q,q+new Vector2(j*.48f*t,.62f*t),new(.14f*j,.19f),.083f,p.Time,.082f,c.Lit,a*t);
    }

    /// <summary>从袖边生出的药藤先着左叶，右侧倒刺抵住后才有真正的牵力。</summary>
    internal static void GrappleSprig(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase;
        var root=p.At+Vector2.up*.83f;
        var end=root+p.Section;
        if(p.Section.sqrMagnitude<.01f){Twig(l,root,root+Vector2.up*.59f,.097f,t,p.Time,c,a);return;}
        float slack=.65f*Cos(t*PI);
        var bow=p.Y*slack;
        Spine(l,root,end,bow,.123f,c,a,false,.81f);
        for(int i=1;i<6;i++)
        {
            float u=i/6f;
            var bud=root+p.Section*u+bow*(4*u*(1-u));
            var tip=bud-p.X*.52f+p.Y*(i%2==1?.49f:-.51f);
            Facet(l,bud,tip,p.Y*.19f,c,a);
        }
        Arc(l,end,p.X*.57f,p.Y*.47f,1.73f,4.21f,.097f,c,a,false,true);
    }

    /// <summary>成丹飞坠时沿红纹开缝，只有实伤才见内核崩飞。</summary>
    internal static void SplitPearl(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        float u=p.ActionAge<0?0:Window(p.Phase,.33f,1);
        Shade(l,new(p.At.x,p.Ground),r,a,Max(0,p.At.y-p.Ground));
        Trail(l,p,r*2.12f,.31f*r,c,a,.13f);
        Gloss(l,p.At,r*.88f,1,Pigment.Bronze,a,p.Behind);
        for(int i=0;i<4;i++)
        {
            Vector2 x=Ray(i*1.57f+3*p.Time),y=Vector2.Perpendicular(x);
            var q=p.At+(x+y*.29f)*r*u*.47f;
            l.Line(p.At,q,.116f,c.Core,a*u,p.Behind);
            l.Line(q,p.At+x*r*u*.91f,.092f,c.Mid,a*u,p.Behind);
        }
    }

    /// <summary>弧瓦从同一口沿切出。外沿露出厚度，铜脊从瓦趾向上收，合紧后才围成完整的盖。</summary>
    private static void CastLeaf(InkLines l,Vector2 at,float direction,float arc,float r,float flare,
        float pitch,in Pigment c,float a)
    {
        int cuts=l.Detail>.37f?4:2;
        float raised=Min(.52f,.23f*r);
        float lip=Min(.32f,.19f*r);
        float inset=Clamp01(flare);
        var up=Vector2.up;
        Vector2 Section(float angle,float u)
        {
            var shift=Oval(direction,.71f)*(.31f*inset*r);
            float roll=pitch*u;
            float radius=.176f+.827f*u;
            radius+=inset*(1-u)*.25f;
            return at+shift*.37f+Oval(angle,.71f)*(r*radius)+up*(raised*(1-u*u)+roll);
        }
        float start=direction-arc;
        var peak=Section(start,0);var ridge=Section(start,.68f);var edge=Section(start,1);
        var lower=up*lip;
        for(int j=1;j<=cuts;j++)
        {
            float v=start+2*arc*j/cuts;
            var p=Section(v,0);var m=Section(v,.68f);var e=Section(v,1);
            float light=Sin(v-.43f);
            string patina=light>.31f?c.Lit:light>-.51f?c.Mid:c.Base;
            if(edge.x<e.x)
            {
                l.Face(edge,edge-lower,e,c.Base,a);l.Face(e,e-lower,edge-lower,c.Edge,a);
                l.Line(edge-lower,e-lower,.084f,c.Edge,a);
            }
            l.Face(peak,ridge,m,patina,a);l.Face(peak,p,m,patina,a);
            l.Face(ridge,edge,m,c.Mid,a);l.Face(edge,e,m,light>.51f?c.Lit:c.Base,a);
            l.Line(ridge,m,.068f,c.Fleck,a);
            l.Line(edge,e,.14f,c.Edge,a);
            l.Line(edge+up*.056f,e+up*.056f,.079f,light<-.83f?c.Mid:c.Lit,a);
            if(j==1)
            {
                l.Line(peak,ridge,.099f,c.Edge,a);
                l.Line(ridge,edge,.093f,c.Edge,a);
            }
            peak=p;ridge=m;edge=e;
        }
        var rib=Section(direction,.23f);
        var nail=Section(direction,.76f);
        l.Line(rib,nail,.16f,c.Base,a);l.Line(rib+up*.07f,nail+up*.07f,.088f,c.Core,a);
        Gloss(l,nail,Min(.22f,.116f*r),.76f,c,a);
    }

    /// <summary>铜唇内外分开。外层厚，里层见焰，缺口处能望见被术围住的地面。</summary>
    private static void BrazierLip(InkLines l,Vector2 at,float r,float lift,float time,float vent,
        in Pigment metal,float a)
    {
        var center=at+Vector2.up*lift;
        var glow=Pigment.Flame;
        int cuts=l.Detail>.41f?24:12;
        l.Deck(lift*.69f);
        var before=Vector2.right*r;
        for(int i=1;i<=cuts;i++)
        {
            float angle=PI*2*i/cuts;
            var after=Oval(angle,.71f)*r;
            var s=before+center;var t=after+center;
            var v=before*.87f+center;var w=after*.87f+center;
            var foot=Vector2.down*lift*.69f;
            string side=Cos(angle+.61f)<0?metal.Mid:metal.Base;
            if((before.y+after.y)<0)
            {
                l.Face(s,t,s+foot,side,a);l.Face(t+foot,t,s+foot,side,a);
                l.Line(s+foot,t+foot,.136f,metal.Edge,a);
                if(i%2==0)l.Line(s,s+foot,.078f,metal.Edge,a);
            }
            l.Face(s,v,t,metal.Lit,a);l.Face(t,v,w,side,a);
            l.Line(s,t,.192f,metal.Edge,a);l.Line(v,w,.079f,metal.Core,a);
            float pulse=.5f+.5f*Sin(time*7+i*1.43f);
            var hot=center+after*(.64f+.13f*pulse);
            l.Face(v,w,hot,glow.Base,a*vent);
            var fleck=Vector2.Lerp(v,w,.71f);
            if(i%2!=0)l.Spot(fleck,.121f,metal.Fleck,a,false,.72f);
            if(pulse>.43f&&vent>.03f)l.Line(fleck,hot,.138f,glow.Lit,a*vent);
            before=after;
        }
    }

    /// <summary>一候扣一片。前面落下的铜盖保持闭合，余火从仍在张开的缝隙逸出。</summary>
    internal static void CapKiln(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        int count=Clamp(RoundToInt(p.Stroke.y),1,8);
        float done=p.Stroke.x>0?p.Stroke.x-1+Window(p.Phase,.03f,.72f):0;
        float close=Clamp01(done/count);
        float body=.7f*r;
        float lift=Min(1.09f,r*.39f);
        var mouth=p.At+Vector2.up*lift;
        Shade(l,p.At,r,a);
        l.Spot(p.At,r,c.Base,a*.19f,true,.96f);
        var glow=Pigment.Flame;
        float vent=1-.89f*close;
        l.Spot(mouth,body*.89f,glow.Edge,a*.36f,true,.66f);
        l.Spot(mouth,body*.69f,glow.Mid,a*.28f*vent,true,.58f);
        BrazierLip(l,p.At,body,lift,p.Time,vent,c,a);
        float arc=PI/count;
        for(int i=0;i<count;i++)
        {
            float angle=.31f+2*arc*i;
            float seat=Clamp01(done-i);
            float fire=1-seat;
            var rim=Oval(angle,.71f);
            var lip=mouth+rim*body;
            float jolt=Sin(PI*seat);
            float height=lift*(fire*.66f+.27f*jolt);
            float pitch=lift*fire*(.43f+.14f*Sin(p.Time*5.3f+i));
            // 扇片坐在同一圈盖槽上，按所在像素抬高。远侧也盖得住自己的铜沿。
            l.Deck(lift+.076f+height*.71f);
            if(fire>0)
            {
                var q=mouth+rim*body*.52f;
                Blaze(l,q,Turn(Vector2.up,.38f*Cos(angle)),Min(1.73f,.61f+body*.21f+.42f*jolt)*fire,p.Time+i,glow,a);
            }
            CastLeaf(l,mouth+Vector2.up*height,angle,arc*(.99f-.16f*fire),body,fire,pitch,c,a);
            if(seat>0&&seat<1&&l.Detail>.26f)
                l.Spot(lip,.13f+seat*.12f,glow.Core,jolt*a,false,.57f);
        }
        float seal=Window(close,.74f,1);
        var knob=mouth+Vector2.up*(Min(.52f,.23f*body)+lift*(1-seal));
        l.Deck(lift+.82f+(1-seal)*lift);
        if(seal<1)Blaze(l,mouth,Vector2.up,.72f*(1-seal),p.Time,glow,a);
        Gloss(l,knob,Min(.47f,.23f*body),.71f,c,a);
        Knot(l,knob+Vector2.up*.19f,Min(.36f,.18f*body),seal,c,a);
    }

    /// <summary>丹从指端到三转炉、封炉、天地洪炉。大炉抬盖后，内外焰各由本场时间推进。</summary>
    internal static void PillHeaven(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;var q=p.At+Vector2.up*r*.73f;
        l.Part(.84f);
        if(p.Seed==1){Blaze(l,q+Vector2.right*r,Vector2.up,.81f*r,p.Time,Pigment.Flame,a);return;}
        Cauldron(l,q,r*(.41f+.21f*p.Seed),p.Time,p.Seed==3?1-p.Phase:p.Phase,1,c,a);
        if(p.Seed==4)
            for(int j=-1;j<=1;j+=2)
            {
                var foot=q+Vector2.right*j*1.36f*r;
                Blaze(l,foot,Turn(Vector2.up,j*.21f),r,p.Time+j,Pigment.Flame,a);
                Strand(l,foot,q,Vector2.up*.24f,.041f,p.Time,.088f,c.Core,a);
            }
    }

    internal static void FireRind(InkLines l,in InkPose p,in Pigment c)
    {
        var q=p.At+Vector2.up*(p.Phase*p.Phase);
        Arc(l,q,Vector2.right*.47f,Vector2.up*.19f,p.Phase*3,4.61f,.139f,c,1-p.Phase,false,true);
    }

    /// <summary>火核随来风崩开。贴地的焦痕留在脚点，明炭先抛起，末段发暗落回地面。</summary>
    internal static void ScorchedKernel(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        float s=Clamp(Sqrt(p.Scale),.83f,1.3f);
        float a=(1-t)*p.Working;
        var lift=global::PixelFx.PixelMotion.Noise(p.Seed,7);
        l.Spot(p.At,(.15f+.21f*t)*s,c.Edge,a*.53f,true,.42f);
        int count=2+(int)(lift*2.57f);
        for(int i=0;i<count;i++)
        {
            float spin=global::PixelFx.PixelMotion.Noise(p.Seed,i+13);
            float u=Clamp01(t*(1.07f+.22f*spin)-.068f*i);
            if(u<=0||u>=1)continue;
            var dir=Ray(lift*6.28f+i*2.397f+spin*.76f);
            var flow=p.X*.35f+new Vector2(dir.x,dir.y*.49f)*(.46f+.75f*spin);
            var toe=p.At+flow*(s*u*(1.53f-.53f*u));
            float height=u*(1-u)*(1.92f+2.29f*lift+.97f*spin);
            var q=toe+Vector2.up*(height*s);
            var trail=flow+Vector2.up*((1-2*u)*(1.84f+lift));
            var tip=q-trail.normalized*((.12f+.23f*spin)*s*(1-.59f*u));
            l.Part(toe.y-p.Ground);
            l.Spot(toe,.086f*s,c.Edge,.31f*a,true,.52f);
            l.Line(tip,q,.125f*s,c.Base,.81f*a);
            l.Spot(q,(.072f+.047f*spin)*s,u<.42f?c.Core:c.Lit,Min(1,a*1.57f));
        }
    }
}
