using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>刀身和刀气各有来路。架刃、举刀和扫过的有效部分按腰、柄与真实接触点绘制。</summary>
internal static partial class Brushwork
{
    /// <summary>曲刀的刀根、刀腹和反挑的一截刀尖。铜吞口比刀身更厚。</summary>
    private static void Dao(InkLines l,Vector2 grip,Vector2 tip,float width,float curl,float a,in Pigment c,bool rear=false)
    {
        var x=(tip-grip).normalized;var n=Vector2.Perpendicular(x);
        var pommel=grip-x*width*3.24f;
        l.Line(pommel,grip,width*1.02f,c.Edge,a,rear);
        for(int j=0;j<3;j++)
        {
            var at=pommel+x*(j+.5f)*width;
            l.Line(at-n*width*.38f,at+(x+n)*(width*.32f),width*.37f,"#d35e36",a,rear);
        }
        Gloss(l,pommel,.57f*width,.81f,Pigment.Bronze,a,rear);
        var guard=grip+n*width*1.62f;
        l.Line(grip*2-guard,guard,width*.89f,"#633337",a,rear);
        l.Line(grip*2-guard,guard,width*.43f,"#f7bd4d",a,rear);
        var mouth=grip+x*width*.72f;
        var nick=Vector2.Lerp(mouth,tip,.73f)-n*(curl*width);
        Spine(l,mouth,nick,-n*(curl*width*.53f),width*.69f,c,a,rear,1.53f);
        l.Face(nick-n*width,tip,nick+n*width,c.Base,a,rear);
        l.Face(nick,tip,nick-n*width,c.Lit,a,rear);
        l.Line(nick-n*width,tip,width*.36f,c.Core,a,rear);
        if(l.Detail>.43f)l.Line(mouth,mouth+x*width*1.81f,width*.8f,"#f1c660",a,rear);
    }

    /// <summary>鞘口留在腰侧。拔刀手扫过的弧线与实触用同一个手尖，第二刀换手。</summary>
    internal static void Unsheathe(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        bool prep=p.ActionAge<0;
        int sign=((int)p.Extrusion.x&1)==0?1:-1;
        var belt=p.At+Vector2.up*.51f;var side=sign*p.Y;
        var sheath=belt+p.X*.26f+side*.34f;
        var end=belt-p.X*.89f+side*.44f;
        l.Part(side.y*.34f);
        l.Line(end,sheath,.23f,"#2a1728",a);
        l.Line(end+Vector2.up*.04f,sheath+Vector2.up*.04f,.12f,"#9d3531",a);
        l.Line(sheath,sheath-p.X*.2f,.26f,"#f5bc56",a);
        float outOf=prep?t*.12f:Window(t,0,.24f)*(1-Window(t,.71f,1));
        var delta=Joint(p)-p.At;
        var grip=Vector2.Lerp(sheath,belt+delta*.32f,outOf);
        var tip=Vector2.Lerp(sheath-p.X*.31f,belt+delta,outOf);
        l.Part(delta.y*.58f);
        if(outOf>.08f)Dao(l,grip,tip,.18f,.82f*sign,a,c);
        if(prep||t<.23f)Glint(l,sheath,.53f*(prep?t:1-t*4),.19f,c,a);
        if(!prep && t>.23f)
        {
            var last=tip;
            for(int j=1;j<6;j++)
            {
                var q=SweptBack(p,j);
                var next=belt+q;
                l.Part(q.y);
                l.Face(grip,last,next,c.Lit,a*outOf*(6-j)*.052f);
                l.Line(last,next,.105f,c.Core,a*outOf*(6-j)*.17f);
                last=next;
            }
        }
    }

    /// <summary>刀腹压出一面逐渐加宽的浪。波峰过人后留白，返程的白沫换到另一侧。</summary>
    internal static void TidalEdge(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase;
        if(p.ActionAge<0)
        {
            var grip=p.At+p.X*.38f+Vector2.up*.56f;
            Dao(l,grip,grip+Turn(p.X,1.43f+t*.58f)*1.91f,.21f,.74f,a,c);
            Shade(l,p.At+p.Y*.69f,.75f,a);
            return;
        }
        float q=BeatShape.Wave(t,(p.Contents&4)!=0);
        float span=Acos(Clamp(p.Section.x,-1,1));
        float radius=p.Scale*q;
        bool reverse=(p.Contents&4)!=0 && t>.5f;
        int n=Clamp(CeilToInt(span*Max(4,radius)*1.9f),6,l.Detail>.45f?30:16);
        var prior=p.At+Turn(p.X,-span)*radius;
        var crest=prior;
        float run=Clamp01((1-t)*7);
        for(int j=1;j<=n;j++)
        {
            float u=j/(float)n;
            var dir=Turn(p.X,(2*u-1)*span);
            var at=p.At+dir*radius;
            var behind=dir*(reverse?-1:1);
            float h=(.27f+.54f*Sin(PI*u))*(.89f+.27f*Sin(u*33-p.Time*14));
            var top=at+Vector2.up*h-behind*.22f;
            l.Part((at.y+prior.y)*.5f-p.Ground);
            l.Line(prior,at,.38f,c.Base,a*.57f*run,true);
            l.Face(prior,crest,at,c.Mid,a*.78f*run);
            l.Face(crest,at,top,j%4!=0?c.Lit:c.Mid,a*.63f*run);
            l.Line(crest,top,j%3==0?.16f:.084f,c.Core,a*run);
            if(j%3==1 && l.Detail>.32f)
                l.Line(top,top-behind*.38f+Vector2.up*.18f,.087f,c.Fleck,a*run);
            prior=at;crest=top;
        }
    }

    /// <summary>重斩先抬刃，劈落时沿已经确认的通路落下刀背，遇墙止于墙前。</summary>
    internal static void HalberdFall(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase;
        var x=p.X;
        if(p.ActionAge<0){
            var start=p.At+Vector2.up*(.71f+t*.87f)-x*(t*.43f);
            Dao(l,start,start+Vector2.up*(.75f+1.4f*t)-x*t,.26f,-.91f,a,c);
            Shade(l,p.At,1.12f,a,t);return;
        }
        float fall=Window(t,.06f,.31f),lift=1-Window(t,.51f,.95f);
        var grip=p.At+Vector2.up*(.68f+1.22f*(1-fall));
        var extent=p.Section.sqrMagnitude>.02f?p.Section:x*2.62f;
        var tip=p.At+extent*fall+Vector2.up*(3.61f*(1-fall)+.22f);
        var h=p.At+extent*fall;
        l.Line(p.At,h,.39f,c.Edge,a*.62f*lift,true);
        l.Part((h.y-p.At.y)*.64f);
        Dao(l,grip,tip,.37f*lift+.046f,-.5f,a*lift,c);
        if(t>.28f)
            for(int i=0;i<6;i++){
                float u=i/6f;
                var root=p.At+extent*u;
                var n=p.Y*(i%2==0?.4f:-.52f);
                float j=Sin(PI*InverseLerp(.28f,.83f,t));
                Facet(l,root+n*.39f,root+n*(.48f+j)+Vector2.up*j,p.X*.13f,Pigment.Rock,a*j);
            }
    }

    /// <summary>每一轮都是本次阵列的一片实刃；双缘由各自的飞行时钟控制。</summary>
    internal static void MoonWheel(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=Max(.39f,p.Scale)*1.42f;
        float t=p.Time*9+p.Seed*2.19f,flat=.31f+.4f*Abs(Cos(t*.31f));
        Trail(l,p,r*1.44f,.134f,c,.68f*a,.15f);
        Shade(l,new(p.At.x,p.Ground),r,a,p.At.y-p.Ground);
        var n=Oval(t,flat);
        Arc(l,p.At,Vector2.right*r,Vector2.up*(flat*r),t-.18f,4.42f,.21f*r,c,a,p.Behind,true,r*.75f);
        Spine(l,p.At-n*r*.89f,p.At+n*r,Oval(t+1.57f,flat)*r*.67f,r*.19f,c,a,p.Behind);
        Gloss(l,p.At+n*r*.81f,.16f*r,.72f,Pigment.Steel,a,p.Behind);
    }

    /// <summary>短金棱展开后在肩旁翻面。横扫本身沿用原生扇面。</summary>
    internal static void DiamondPivot(InkLines l,in InkPose p,in Pigment c)
    {
        var axis=Turn(p.X,1.62f-1.29f*p.Phase);
        var start=p.At+axis*.28f+Vector2.up*.59f;
        var tip=start+axis*(.37f+.86f*p.Phase);
        l.Part(axis.y*.56f);
        Facet(l,start,tip,Vector2.Perpendicular(axis)*(.23f*Sin(PI*p.Phase)+.03f),c,p.Working);
        if(p.Phase>.67f)Glint(l,tip,.25f,p.Time,c,p.Working);
    }

    /// <summary>沿同一面弧刃分出火腹、亮脊和上卷的焰梢。收势只退向镰根，遇阻不往前画。</summary>
    internal static void InnerFire(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path is not {Knots: >=6} path)return;
        int count=path.Knots/3;
        float retreat=p.Contents!=0 ? Clamp01(p.Phase) : 0;
        float grow=p.ActionAge<0?Wind(p.Phase,p.Tension):1;
        float time=p.Time;
        float potency=Clamp(Sqrt(p.Extrusion.y),.83f,2.14f);
        float heat=p.Working*(1-retreat*retreat);
        Vector3 baseEdge=default,blade=default,back=default,inner=default;
        int cuts=l.Detail>.42f?3:1;
        for(int i=0;i<count;i++)
        {
            int index=i*3;
            float w=i/(float)(count-1);
            float weight=Max(.06f,Sin(PI*w));
            float pull=retreat*(.8f+.2f*Sin(8*w));
            var gap=path[index+1]-path[index];
            var ash=(Vector3)(p.X*(-pull*potency*(.51f+.42f*weight)));
            var root=path[index]+ash;
            var rim=root+gap*(1-pull*.86f);
            var bottom=Vector3.Lerp(path[index+2]+ash,root,pull);
            var spine=Vector3.Lerp(root,rim,.72f)+Vector3.forward*(.09f*potency*weight*(1-pull));
            if(i>0)
            {
                // 迎风一面可见厚度，退火只改变轮廓，不再交付接触。
                l.Line(bottom,baseEdge,.32f*potency*weight,c.Edge,.37f*heat,true);
                BentPanel(l,baseEdge,bottom,blade,rim,c.Edge,c.Base,heat);
                BentPanel(l,inner,root,back,spine,c.Base,c.Mid,heat);
                BentPanel(l,back,spine,blade,rim,c.Lit,c.Fleck,heat);
                l.Line(InkPose.Project(back),InkPose.Project(spine),.092f*potency,c.Core,heat);
                l.Line(InkPose.Project(baseEdge),InkPose.Project(bottom),.081f,c.Edge,heat);
                l.Part((root.y+inner.y)*.5f-p.Ground);
                for(int j=0;j<cuts;j++)
                {
                    float f=(j+.64f)/cuts;
                    float u=(i-1+f)/(count-1);
                    float turn=u*23.4f-18*time;
                    float tongue=Sin(PI*u)*(.54f+.24f*Sin(turn)+.17f*Sin(11*u+13*time));
                    var toe=InkPose.Project(Vector3.Lerp(inner,root,f));
                    float length=(.14f+1.23f*tongue)*potency*(1-.81f*pull)*grow;
                    var tip=toe+(Vector2.up*.91f-p.X*(.39f+.29f*retreat)+p.Y*(.18f*Cos(turn)))*length;
                    var ridge=Vector2.Lerp(toe,tip,.46f)-p.X*(.17f*length);
                    var side=(InkPose.Project(root)-InkPose.Project(inner))*(.27f/cuts);
                    l.Face(toe-side,ridge,tip,c.Mid,heat);
                    l.Face(toe-side,toe+side,ridge,c.Lit,heat);
                    l.Line(toe,ridge,.092f*potency,c.Fleck,heat);
                    if(tongue>.32f&&l.Detail>.33f)
                        Embers(l,tip,-p.X*(.35f+pull),.43f,length*.49f,2,time*2.73f+u,c,heat);
                }
            }
            baseEdge=bottom;blade=rim;back=spine;inner=root;
        }
        l.Part(0);
    }

    /// <summary>反手压低，震出的尘在脚下掠过。空中不预演击退。</summary>
    internal static void SweptDust(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=0;j<6;j++)
        {
            float u=Clamp01((p.Phase-.07f*j)*1.54f);
            var d=Turn(p.X,j*.39f-.97f);
            var at=p.At+d*(.37f+u*1.48f);
            l.Line(at,at-d*(.24f+u*.52f),.13f,c.Lit,p.Working*Sin(PI*u),true);
        }
    }

    /// <summary>三段风折的脊线在加速时依次点亮。</summary>
    internal static void BentGale(InkLines l,in InkPose p,in Pigment c)
    {
        for(int i=-1;i<=1;i++)
        {
            var at=p.At+p.Y*(i*.52f)-p.X*(i==0?0:.19f);
            var axis=Turn(p.Y,i*.41f);
            Facet(l,at-axis*.31f,at+axis*.33f,p.X*.12f,c,p.Working*(.52f+.45f*Sin(p.Phase*8-i)));
        }
    }

    /// <summary>锥芯的两道螺棱反向啮合，同一实体不增加触点。</summary>
    internal static void Borer(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var at=p.At;var n=p.Y.normalized;
        float turn=Sin(p.Time*24);
        Trail(l,p,r*1.9f,.11f,c,a);
        for(int j=-1;j<=1;j+=2)
        {
            var s=n*(j*r*.49f*turn);
            var root=at-p.X*r+s;
            var tip=at+p.X*r*(1.54f+j*.37f*Cos(p.Time*18))+s*.39f;
            l.Part(s.y);
            Facet(l,root,tip,n*(.28f*r),j==1?c:Pigment.Steel,a,p.Behind,.27f);
            l.Line(root-p.X*r*.31f,root+n*(j*.29f),.117f,c.Core,a,p.Behind);
        }
    }
}
