using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>羽毛从翮到梢分层运动，肩、肘、腕与真身高度共同决定遮挡。</summary>
internal static partial class Brushwork
{
    /// <summary>羽轴贯穿两片错色羽片。风逆时较薄的一翼先弯，羽尖最后才抬。</summary>
    private static void Feather(InkLines l,Vector2 root,Vector2 end,float width,float curl,
        in Pigment c,float a,bool rear=false)
    {
        var d=end-root;
        if(d.sqrMagnitude<.001f)return;
        var n=Vector2.Perpendicular(d.normalized);
        var mid=root+d*.51f+n*(width*curl);
        var wide=mid+n*(width*.89f);
        var narrow=mid-n*(width*.61f);
        l.Face(root,wide,mid,c.Base,a,rear);
        l.Face(mid,wide,end,c.Mid,a,rear);
        l.Face(root,mid,narrow,c.Mid,a,rear);
        l.Face(narrow,mid,end,c.Lit,a,rear);
        l.Line(wide,end,.061f,c.Edge,a,rear);
        l.Line(root,mid,.083f,c.Core,a,rear);
        l.Line(mid,end,.057f,c.Fleck,a,rear);
        if(l.Detail<.37f||width<.1f)return;
        for(int i=1;i<4;i++)
        {
            float q=i*.23f;
            var slit=Vector2.Lerp(wide,end,q);
            l.Line(slit,slit-n*(width*.31f),.047f,c.Edge,a,rear);
        }
    }

    /// <summary>由肩、肘、腕三处控制展翼。腕羽晚于覆羽，翼根收起时外侧长翎向身后合。</summary>
    private static void Wing(InkLines l,Vector2 shoulder,Vector2 outward,Vector2 aft,float r,
        float clock,float spread,float lift,in Pigment c,float a,bool rear=false)
    {
        if(r<.03f||a<.016f)return;
        float elbowBeat=Sin(clock),wristBeat=Sin(clock-.43f);
        var up=Vector2.up*r;
        var span=outward*r*(.27f+.73f*spread);
        var elbow=shoulder+span*.61f+up*(.23f+lift*.37f*elbowBeat)-aft*r*.29f;
        var wrist=elbow+span*.79f+up*lift*.43f*wristBeat+aft*r*(.31f-.31f*spread);
        int n=l.Detail>.41f?8:5;
        for(int i=n;i>=0;i--)
        {
            float q=i/(float)n;
            var start=q<.43f?Vector2.Lerp(shoulder,elbow,q/.43f):
                Vector2.Lerp(elbow,wrist,(q-.43f)/.57f);
            var droop=up*(.37f*lift*Sin(clock-.31f-.84f*q)-.23f*(1-spread));
            var trailing=aft*r*(.43f+.83f*(1-spread)+.43f*Sin(q*PI));
            var tip=start+span*(.093f+.63f*q*q)+trailing+droop;
            Feather(l,start,tip,(.13f+.081f*Sin(q*PI))*r,.49f*Sin(clock-q),c,a,rear);
        }
        Spine(l,shoulder,elbow,up*.11f,.19f*r,c,a,rear,.79f);
        Spine(l,elbow,wrist,up*.16f,.143f*r,c,a,rear,.29f);
        if(l.Detail>.39f)
            for(int i=0;i<5;i++)
            {
                var q=Vector2.Lerp(shoulder,wrist,i*.19f);
                Feather(l,q,q+span*.31f+aft*r*.37f+up*.19f,r*.17f,.39f,c,a,rear);
            }
    }

    /// <summary>羽刃单羽离体，羽根微颤，最外侧的薄翼压出一道刃光。</summary>
    internal static void RazorPlume(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Time;
        Trail(l,p,r*2.69f,.119f*r,c,a,.21f);
        var x=Turn(p.X,.29f*Sin(13*t));
        var tip=p.At+x*r*1.26f;
        Feather(l,p.At-x*r*1.37f,tip,r*.61f,Sin(13*t),c,a,p.Behind);
        Glint(l,tip,r*.31f,t,c,a,p.Behind);
    }

    /// <summary>振翅先高抬翼肘，再向前鼓风，推挤外缘与真实风阵同半径。</summary>
    internal static void FlapGust(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase;
        for(int j=-1;j<=1;j+=2)
        {
            var d=p.Y*j;
            l.Part(d.y*.71f);
            Wing(l,p.At+Vector2.up*1.21f,d,-p.X,1.16f,t*PI*2+.41f,1-.29f*t,.91f,c,a,d.y>.14f);
        }
        if(p.ActionAge<0)return;
        float r=p.Scale*BeatShape.Wave(t,(p.Contents&4)!=0);
        float half=Acos(Clamp(p.Section.x,-1,1));
        Arc(l,p.At,p.X*r,p.Y*r,-half,half*2,.129f,c,a,true,true);
        for(int i=-3;i<=3;i++)
        {
            var x=Turn(p.X,half*i*.29f);
            var q=p.At+x*r;
            l.Part(q.y-p.Ground);
            Strand(l,q-x*.71f,q+Vector2.up*.43f,Vector2.up*.21f,.057f,p.Time,.107f,c.Core,a);
        }
    }

    /// <summary>俯冲上升段展翅，临近落点时收窄，最后一拍张开减速。</summary>
    internal static void BankingDive(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        float spread=Clamp01(.91f-.88f*Window(t,.14f,.59f)+.91f*Window(t,.73f,.97f));
        Shade(l,new(p.At.x,p.Ground),1.14f,a,p.Extrusion.y);
        Trail(l,p,4.73f,.13f,c,a*.71f);
        for(int j=-1;j<=1;j+=2)
        {
            var side=p.Y*j;
            l.Part(side.y*.63f);
            Wing(l,p.At+side*.21f+Vector2.up*.71f,side,-p.X,1.21f,PI*(t*2+.51f)+j*.21f,spread,.63f,c,a,side.y>0);
        }
    }

    /// <summary>合羽时外侧翎片从肩后绕到胸前，羽尖在身前交错，眉目留白。</summary>
    internal static void FoldedWings(InkLines l,in InkPose p,in Pigment c)
    {
        float u=p.ActionAge<0?.31f*p.Phase:.31f+.69f*Window(p.Phase,0,.71f);
        for(int j=-1;j<=1;j+=2)
        {
            var d=new Vector2(j*(1-u*.67f),.11f);
            var root=p.At+new Vector2(.47f*j,1.34f);
            l.Part(.13f);
            Wing(l,root,d,new Vector2(-j*.43f,-.64f),.91f,.53f+u*2,.92f-u*.51f,.33f,c,p.Working);
            var edge=p.At+new Vector2(j*(.97f-1.27f*u),.43f);
            l.Part(-.31f);
            Feather(l,root,edge,.26f,1.13f*j,c,p.Working);
        }
    }

    /// <summary>剪风沿锁定线交错闭合，两个翼尖的先后取同一个截面。</summary>
    internal static void Crosswind(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        var at=p.At+Vector2.up*.83f;
        for(int i=-1;i<=1;i+=2)
        {
            var y=p.Y*i;
            var start=at+y*(1.11f-.61f*t);
            var tip=at+p.Section-y*.79f;
            Feather(l,start-y*.84f,start,.23f,.11f,c,a);
            if(p.Section.sqrMagnitude<.001f)continue;
            Spine(l,start,tip,y*(.73f-.64f*Window(t,.09f,.69f)),.14f,c,a);
            var q=Vector2.Lerp(start,tip,Window(t,.16f,.73f));
            l.Part(q.y-at.y);
            Glint(l,q,.31f,.71f*i,c,a);
        }
    }

    /// <summary>掠击以翼根托起的单爪斜压目标，爪尖先落，反冲时翼端抬起。</summary>
    internal static void SkySnatch(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        var toe=Joint(p);
        float height=.37f+1.48f*(1-Window(t,.14f,.47f))+.69f*Window(t,.57f,.91f);
        var root=p.At+Vector2.up*1.17f;
        var heel=toe+Vector2.up*height;
        var hip=Vector2.Lerp(root,heel,.61f)+Vector2.up*.81f;
        var wrist=Vector2.Lerp(root,hip,.43f)-p.Y*.17f;
        Wing(l,wrist,-p.X,p.Y,.97f,2.13f+t*6,.74f,.57f,c,a,true);
        Feather(l,hip,root,.29f,.43f,c,a,true);
        Feather(l,hip-Vector2.up*.11f,root-p.X*.17f,.19f,.38f,c,a,true);
        l.Part(toe.y-p.Ground);
        BirdFoot(l,hip,heel,.89f,Window(t,.29f,.61f),Sign(p.X.x),c,a);
    }

    /// <summary>护羽回列时羽根朝内，出列后沿速度翻到前端。每枚都有独立拦截位置。</summary>
    internal static void HomingDown(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Time;
        Trail(l,p,r*1.69f,.079f,c,a);
        var d=Turn(p.X,.53f*Sin(t*9));
        var y=Vector2.Perpendicular(d);
        Feather(l,p.At-d*r,p.At+d*r*1.14f,.51f*r,.37f,c,a,p.Behind);
        var knot=p.At-d*r*.74f;
        l.Line(knot-y*.26f*r,knot+y*.26f*r,.113f,Pigment.Bronze.Lit,a,p.Behind);
        l.Spot(knot,.126f,c.Fleck,a,p.Behind);
    }

    /// <summary>风暴的双翼从阵心错拍下压，卷起外圈的独立断羽。</summary>
    internal static void PinionsOfWind(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Phase,a=p.Working;
        for(int j=-1;j<=1;j+=2)
        {
            var d=Vector2.right*j;
            Wing(l,p.At+Vector2.up*1.19f,d,Vector2.down,r*.53f,PI*t*2+j*.29f,.84f,.81f,c,a);
            for(int i=0;i<4;i++)
            {
                var wind=Ray(i*1.57f+t*PI*2+j*.43f);
                var q=p.At+wind*r*(.47f+.29f*t)+Vector2.up*.39f;
                l.Part(q.y-p.Ground);
                Feather(l,q,q+Vector2.Perpendicular(wind)*.56f,.123f,.74f,c,a);
            }
        }
    }

    /// <summary>垂天之翼按成长依次长出翮、覆羽和两翼冠，羽尖错过半拍才散。</summary>
    internal static void SkyMantle(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var seat=p.At+Vector2.up*1.43f*r;
        if(p.Seed==1)
        {
            var tip=seat+Turn(Vector2.up,.81f*Sin(p.Time*4))*r*1.46f;
            Feather(l,seat,tip,.41f*r,Sin(p.Time*6),c,a);
            return;
        }
        if(p.Seed==2)
        {
            // 翎羽依在场数量列成一行。天风裂野才有能屈能张的两翼。
            var ranks=new RankLine(p,6);
            int n=ranks.Slots;
            for(int i=0;i<n;i++)
            {
                if(!ranks.Present(i))continue;
                float pitch=.29f*Sin(7*p.Time-i*.69f);
                var root=seat+Vector2.right*r*(i-(n-1)*.5f)*.43f;
                Feather(l,root,root+Turn(Vector2.up,pitch)*r*1.14f,.21f*r,pitch,c,a);
            }
            return;
        }
        for(int j=-1;j<=1;j+=2)
        {
            var x=Vector2.right*j;
            l.Part(.79f);
            Wing(l,seat,x,Vector2.down,r*(.47f+.31f*p.Seed),p.Time*5+.16f*j,.86f,.71f,c,a);
            if(p.Seed==4)
                for(int k=0;k<3;k++)
                    Feather(l,seat,seat+Turn(Vector2.up,j*(.19f+.17f*k))*r*(1.59f-.26f*k),.21f*r,.39f,c,a);
        }
    }

    internal static void ShedDown(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=-1;j<=1;j++)
        {
            var q=p.At+new Vector2(j*(.41f+p.Phase*.43f),.73f+Sin(4*p.Phase));
            Feather(l,q,q+Ray(j*2+p.Phase*4)*.46f,.113f,p.Time,c,1-p.Phase);
        }
    }
}
