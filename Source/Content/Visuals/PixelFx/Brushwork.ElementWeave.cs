using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>晶柱与风眼从在场阵边长出。飞行部分保留投送、返折和拦截，多段命中沿原路径。</summary>
internal static partial class Brushwork
{
    /// <summary>有顶、背棱、透边与阴面的斜晶。底盘随地面旋转，尖端可向任一方向倾。</summary>
    private static void Prism(InkLines l,Vector2 foot,Vector2 x,Vector2 depth,Vector2 tip,
        float shoulder,in Pigment c,float a,bool rear=false)
    {
        var body=Vector2.Lerp(foot,tip,shoulder);
        var left=body-x;var right=body+x;
        var front=body-depth;var back=body+depth;
        if(front.y>back.y)(front,back)=(back,front);
        l.Face(left,tip,back,c.Lit,a,rear);
        l.Face(back,tip,right,c.Mid,a,rear);
        l.Face(foot,left,front,c.Mid,a,rear);
        l.Face(foot,front,right,c.Base,a,rear);
        l.Face(left,tip,front,c.Lit,a,rear);
        l.Face(front,tip,right,c.Mid,a,rear);
        l.Line(right,foot,.093f,c.Edge,a,rear);
        l.Line(right,tip,.071f,c.Base,a,rear);
        l.Line(left,front,.069f,c.Fleck,a,rear);
        l.Line(front,tip,.083f,c.Core,a,rear);
    }

    /// <summary>箭杆中夾着一缕红炭，分叉焰尾受风折到轨迹背面。</summary>
    internal static void CoalArrow(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        var h=p.At+p.X*r*.91f;
        var tail=p.At-p.X*r;
        Trail(l,p,2.87f*r,.14f*r,c,a,.087f);
        l.Line(tail,h,.19f*r,c.Edge,a,p.Behind);
        l.Line(tail,h,.091f*r,c.Lit,a,p.Behind);
        for(int j=-1;j<=1;j+=2)
        {
            var toe=tail+p.X*.41f*r;
            Feather(l,toe,tail+p.Y*.29f*j,.13f*r,.34f*j,c,a,p.Behind);
        }
        Blaze(l,tail,-p.X,.53f*r,p.Time,c,a,p.Behind);
        Facet(l,p.At+.07f*p.X*r,h,p.Y*.231f,c,a,p.Behind,.32f);
    }

    /// <summary>冰枪由背棱向枪尖生长，前后掠过同一片霜。</summary>
    internal static void IceLance(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var heel=p.At-p.X*1.19f*r;
        var tip=p.At+p.X*1.13f*r;
        var rise=Vector2.up*(.21f*r);
        Trail(l,p,3.07f*r,.29f*r,c,a*.67f);
        Prism(l,heel,p.Y*.29f,rise,tip,.43f,c,a,p.Behind);
        for(int j=-1;j<=1;j+=2)
            Facet(l,heel-p.Y*.14f*j,heel+p.X*r*.33f+p.Y*.43f*j,p.X*.19f*r,c,a,p.Behind);
        l.Spot(tip,.117f*r,c.Core,a,p.Behind);
    }

    /// <summary>石核有重心和黑曜断面。只随抛起翻身，不让亮面转到脚底。</summary>
    private static void Crag(InkLines l,Vector2 at,float r,float t,in Pigment c,float a,bool back=false)
    {
        var x=Vector2.right*r;
        var up=Vector2.up*r;
        var rise=at+up*.14f;
        var top=rise+up*(.63f+.06f*Cos(t));
        var toe=at-up*.84f+x*.13f;
        var prev=rise+Oval(t,.51f)*r;
        for(int j=1;j<=6;j++)
        {
            var q=rise+Oval(j*(PI/3)+t,.51f)*(r*(j%2==0?1:.86f));
            if(q.y+prev.y<=2*rise.y)
            {
                l.Face(prev,q,toe,j%2==1?c.Base:c.Mid,a,back);
                l.Line(q,toe,.089f,c.Edge,a,back);
            }
            l.Face(prev,q,top,j%2==1?c.Lit:c.Mid,a,back);
            l.Line(prev,q,.103f,j%3==0?c.Core:c.Edge,a,back);
            prev=q;
        }
        l.Line(top-x*.21f,top+x*.17f-up*.13f,.137f,c.Fleck,a,back);
    }

    /// <summary>电叉先在施术者掌心咬合；下一段仍由在场的跳点生成。</summary>
    internal static void StormFork(InkLines l,in InkPose p,in Pigment c)
    {
        var h=p.At+Vector2.up*1.03f+p.X*.41f;
        for(int j=-1;j<=1;j+=2)
        {
            var tip=h+p.X*.79f+p.Y*(j*.39f)+Vector2.up*.31f;
            Spine(l,h,tip,-p.X*.39f,.167f,c,p.Working);
        }
        var mid=h+p.X*.79f+Vector2.up*.31f;
        Discharge(l,mid-p.Y*.39f,mid+p.Y*.39f,.091f,p.Time,.17f,c,p.Working);
    }

    /// <summary>电流每跳到一个确实受损的受术者身上才散开短枝。</summary>
    internal static void ShortCircuit(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        var q=p.At+Vector2.up*.81f;
        for(int j=0;j<3;j++)
            Discharge(l,q,q+Ray(j*2.094f+p.Seed*.43f)*(.41f+.51f*t),.069f,t,.23f,c,1-t);
    }

    /// <summary>切风先从手腕卷起反向的两片风唇。原本的方向与沿途接触不变。</summary>
    internal static void CurlingGust(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,r=p.Scale,a=p.Working;
        var pivot=p.At+Vector2.up*.81f;
        for(int j=-1;j<=1;j+=2)
        {
            var q=pivot+p.Y*.49f*j;
            Crescent(l,q,p.X*r,p.Y*r*.73f,j*(.61f+t*4),-j*3.91f,.17f,c,a,true);
        }
    }

    /// <summary>黑曜岩自高处坠落。碎棱沿既有来路脱离，影子落在真实足点。</summary>
    internal static void ObsidianFall(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Time;
        var obsidian=new Pigment("#171424","#262338","#4c4656","#907583","#ffbf81","#95a3cc");
        Trail(l,p,3.31f*r,.53f*r,obsidian,a*.61f,.087f);
        if(p.Path!=null)for(int j=1;j<=4;j++)
        {
            var old=p.Path.Behind(.59f*j*r,out float gap);
            if(gap>0)break;
            var q=InkPose.Project(old)+p.Y*(Sin(7*j)*.61f);
            Crag(l,q,r*(.31f-j*.041f),t*4+j,obsidian,a*(1-.17f*j),p.Behind);
        }
        Crag(l,p.At,.87f*r,.41f+t*3.3f,obsidian,a,p.Behind);
    }

    /// <summary>碎雹坠下，冻成不齐的厚垒。入射处的冰块向后磕动，白裂沿受力方向传到底部。</summary>
    internal static void PackedHail(InkLines l,in InkPose p,in Pigment c)
    {
        var f = new Facing(p);
        if (f.High.y < .034f) return;
        int count = Clamp(RoundToInt(f.Across.magnitude * 1.78f), 4, 10);
        var half = f.Across/count;
        float r = Min(half.magnitude, f.High.y * .26f);
        // 两排冰雹相互错开；脚下只留下每一块冰实际压住的阴面。
        for (int i=0;i<count;i++)
        {
            int j = f.Across.y > 0 ? count-i-1 : i;
            float u = (2*j+1f)/count-1;
            float hit = f.Dent(u, half.magnitude*2f);
            float knock = hit*Sin(hit*PI*1.5f);
            float step = Sin(p.Seed*.17f+j*7.93f);
            var d = f.Depth * (.82f - .18f*step);
            var toe = f.Pin(l, u, .019f, .09f*step);
            var body = f.High*(.49f + .1f*step - .07f*hit) + d*(.34f*step-knock);
            // 先封住背面，透过蓝色正切面能看见较暗的第二道断口。
            var crest = toe + body;
            var left = toe - half * (.89f+.11f*step);
            var right = toe + half * (.91f-.09f*step);
            var top = crest + d;
            var front = toe + d * .92f + half * (.57f*step);
            var seam = Vector2.Lerp(front,top,.41f + .19f*step) + half*(step*.57f);
            var rim = crest + half * (.54f*step) - d;
            l.Face(left, right, rim, c.Edge,.43f);
            l.Face(left, crest-half, rim, c.Mid,.71f);
            l.Face(right, crest+half, rim, c.Base,.72f);
            l.Part((toe-f.At+d).y);
            l.Face(front, left, seam, c.Base,.98f);
            l.Face(front, seam, right, c.Mid,.92f);
            l.Face(left, seam, crest-half, step>0 ? c.Mid:c.Lit,.85f);
            l.Face(right, seam, crest+half, step>0 ? c.Lit:c.Base,.89f);
            l.Face(crest-half, seam, top, c.Fleck,.64f);
            l.Face(seam, crest+half, top,c.Mid,.81f);
            l.Line(left,front,.073f,c.Edge,.88f);
            l.Line(seam,Vector2.Lerp(front,seam,.31f),.063f,c.Lit,.83f);
            l.Line(top,seam,.077f,c.Core,.92f);
            if (l.Detail>.35f)
            {
                var chip = Vector2.Lerp(front,seam,.21f);
                l.Line(chip,Vector2.Lerp(right,seam,.39f),.071f,c.Fleck,.66f);
                Crag(l,chip,r*(.21f+.12f*step),.71f*j,c,.93f);
            }
            float fall = Repeat(.99f*p.Time - .29f*j, 1);
            var pebble = crest + f.High*(.18f + .23f*(1-fall*fall)) + d*(.79f-1.4f*fall);
            var knot = crest + f.High*(.121f + .061f*step - .051f*knock) - d*.21f;
            Crag(l,knot,r*(.91f+.18f*step),.49f*j+.21f*knock,c,.96f);
            Crag(l,pebble,r*(.36f+.32f*fall),p.Time*3.1f+j,c,.94f);
            if (l.Detail>.34f)
            {
                var lead = crest + half*.39f + d*.65f;
                Crag(l,lead,r*.69f,.63f*j,c,.93f);
                l.Spot(pebble+f.High*.11f,r*.152f,c.Core,.81f);
            }
            if (hit>.003f)
                Discharge(l,knot,toe+d,.084f,p.Time,.173f,c,hit);
        }
    }

    /// <summary>烬珠外面套着一副会随离腕时机裂开的火钳。</summary>
    internal static void OrbitCoal(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Time;
        Trail(l,p,r*1.69f,r*.19f,c,a);
        Crag(l,p.At,r*.54f,t*4,c,a,p.Behind);
        for(int j=-1;j<=1;j+=2)
        {
            float tip=p.ActionAge<0?.19f:.81f;
            var h=p.At+p.Y*(j*.51f);
            Spine(l,h-p.X*r*.41f,h+p.X*r*.44f+p.Y*(tip*j),p.Y*(j*.24f),.127f*r,c,a,p.Behind);
        }
    }

    /// <summary>冰缚升到脚踝即停，不给迟滞画成全身封冻。</summary>
    internal static void IceLock(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int j=-1;j<=1;j++)
        {
            var toe=p.At+Vector2.right*(j*.23f);
            Prism(l,toe,Vector2.right*.16f,Vector2.up*.097f,toe+new Vector2(.11f*j,.47f+.23f*Sin(t*PI)),.28f,c,1-t);
        }
    }

    /// <summary>霜棱先受力，火柱晚一拍窜起。缺边两端彻底留空。</summary>
    internal static void PolarEye(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        for(int i=0;i<b.Total;i++)
        {
            if(!b.Live(i))continue;
            var q=b.Foot(i);var x=b.Bar(i);
            float lift=1-.23f*b.Press(i);
            var top=q+Vector2.up*(lift*(1.11f+.21f*Sin(7*p.Time+i)));
            l.Part(q.y-b.At.y);
            b.Edge(l,i,c.Lit);
            Prism(l,q,x*.59f,b.Normal(i)*.34f,top,.31f,c,b.A);
            if(i+1<b.Landed||p.Phase>.39f)Blaze(l,top,b.Normal(i)*.53f+Vector2.up,.71f,p.Time+.17f*i,Pigment.Flame,b.A);
            if(b.Live((i+1)%b.Total))
                Discharge(l,q+x,b.Foot((i+1)%b.Total)-b.Bar((i+1)%b.Total),.097f,p.Time,.149f,c,b.A,true);
        }
        if(b.Landed==0)
            for(int j=-1;j<=1;j+=2)
            {
                var q=p.At+Vector2.right*.47f*j;
                var tip=q+Vector2.up*(.49f+p.Phase);
                if(j<0)Prism(l,q,Vector2.right*.21f,Vector2.up*.11f,tip,.47f,c,b.A);
                else Blaze(l,q,Vector2.up,.81f,p.Time,Pigment.Flame,b.A);
            }
    }

    /// <summary>从炽羽到风暴，火、霜和电按学阶加入。外围只有尚在场的成员才挑起焰柱。</summary>
    internal static void ElementStorm(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Time,r=p.Scale,a=p.Working;
        var q=p.At+Vector2.up*1.26f*r;
        float spin=2.61f*t;
        var ranks=new RankLine(p,p.Seed+1);
        int n=ranks.Slots;
        if(p.Seed>=4)
            for(int k=0;k<(p.Seed==9?4:1);k++)
                Arc(l,q+Vector2.up*k*.43f*r,Vector2.right*r*(1+.29f*k),Vector2.up*r*.47f,k+spin,4.97f,.16f,
                    k%2==0?Pigment.Glass:c,a*.81f,false,true,.69f);
        for(int i=0;i<n;i++)
        {
            if(!ranks.Present(i))continue;
            var d=Oval(spin+i*2*PI/n,.51f);
            var toe=q+d*(r*(p.Seed>6?1.83f:.99f));
            l.Part(d.y*r);
            if(p.Seed>=5 && i%2==0)
                Prism(l,toe,Vector2.right*r*.27f,Vector2.up*r*.13f,toe+(Vector2.up+d*.31f)*r,.29f,Pigment.Glass,a);
            else Feather(l,toe,toe+(Vector2.up-d*.53f)*r*1.39f,r*.27f,.43f,c,a);
            if(p.Seed>=7 && i%3==0)Discharge(l,toe,q+Vector2.up*1.67f*r,.087f*r,t,.41f*r,Pigment.Arc,a);
        }
        if(p.Seed>=8)SunDisc(l,q+Vector2.up*r,.51f*r,t,7,c,a);
    }
}
