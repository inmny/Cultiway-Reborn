using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>龟甲、钱币、动爻与星灯表达立卦和付价，未到验证时不提前给出应验画面。</summary>
internal static partial class Brushwork
{
    /// <summary>六爻按自下而上的顺序显出。断续是当前批语，改卦时只翻动最后一笔。</summary>
    private static void LinesOfChange(InkLines l,Vector2 toe,Vector2 x,Vector2 height,int sign,float progress,
        float change,in Pigment c,float a,bool back=false)
    {
        for(int j=0;j<6;j++)
        {
            float u=Clamp01(progress*6-j);
            if(u<=0)break;
            float width=Max(.079f,height.magnitude*.076f);
            float turning=j==5?Abs(Cos(change*PI)):1;
            var mid=toe+height*((j+.49f)/6);
            var side=x*turning;
            bool split=(sign&(1<<j))==0;
            if(j==5 && change<.5f)split=!split;
            var gap=split?side*.18f:Vector2.zero;
            for(int k=-1;k<=1;k+=2)
            {
                var start=mid+gap*k;var end=Vector2.Lerp(start,mid+side*k,u);
                l.Line(start-Vector2.up*.071f,end-Vector2.up*.071f,width*1.31f,c.Edge,a,back);
                l.Line(start,end,width,(j==5?c.Core:c.Lit),a,back);
            }
        }
    }

    /// <summary>龟甲有隆起的脊和六块错合的腹甲，启裂处先露火星再留暗缝。</summary>
    private static void Carapace(InkLines l,Vector2 q,float r,float crack,in Pigment c,float a)
    {
        Shade(l,q,r,a);
        Gloss(l,q,r,.83f,c,a);
        for(int i=0;i<6;i++)
        {
            var d=Oval(i*PI/3,.83f);
            var x=Vector2.Perpendicular(d);
            var root=q+d*.29f*r;var tip=q+d*.97f*r;
            Facet(l,root,tip,x*.28f*r,c,a);
            if(crack<=0)continue;
            var end=Vector2.Lerp(root,tip,crack);
            l.Line(root,end,.104f,c.Edge,a);
            l.Line(end,end+x*.13f*r,.069f,crack<.84f?Pigment.Flame.Lit:c.Edge,a);
        }
        Gloss(l,q,r*.31f,.81f,Pigment.Rock,a);
    }

    /// <summary>问路三钱绕着同一枚凶钱，背面与正面的光泽各不相同。</summary>
    internal static void BadPenny(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        Trail(l,p,r*1.79f,.099f,c,a);
        for(int j=2;j>=0;j--)
        {
            float u=p.Time*9+j*2.094f;
            var offset=Oval(u,.57f)*r*.59f;
            l.Part(offset.y);
            Cash(l,p.At+offset,r*(j==0?.67f:.43f),u*1.39f,j==0?c:Pigment.Rock,a,p.Behind);
        }
    }

    /// <summary>问卦见三钱落面，再见当下批语。未到应验时不画真假。</summary>
    internal static void ShellCast(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var at=p.At+new Vector2(-1.31f,.23f);
        Carapace(l,at,.71f,0,c,a);
        float arc=Sin(Window(t,0,.63f)*PI);
        for(int j=-1;j<=1;j++)
        {
            var q=at+new Vector2(j*.47f,.29f+arc*(1.51f+.39f*j));
            Cash(l,q,.24f,.79f+arc*7,c,a);
        }
        if(t>.47f)
        {
            bool good=(p.Contents&(int)PracticeStep.Favorable)!=0;
            LinesOfChange(l,at+Vector2.up*.47f,Vector2.right*.51f,Vector2.up*1.37f,
                good?47:15,Window(t,.47f,.84f),1,good?Pigment.Jade:c,a);
        }
    }

    /// <summary>避祸在实走的转折点向两侧推开门板，过门后只留来路的卦符。</summary>
    internal static void FleeDoor(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        for(int j=-1;j<=1;j+=2)
        {
            var q=p.At+p.Y*j*(.31f+.79f*t);
            l.Part(q.y-p.Ground);
            var side=Turn(p.Y,j*.91f*t)*j*.31f;
            Plane(l,q,q+side,Vector2.up*1.21f,c.Mid,a*.84f);
            l.Line(q,q+Vector2.up*1.37f,.111f,c.Core,a);
        }
        if(p.Path==null)return;
        for(int j=0;j<3;j++)
        {
            var foot=p.Path.Behind(.41f+1.09f*j,out float rest);
            if(rest>0)break;
            Cash(l,foot,.23f,.97f,c,a*(1-j*.27f),true);
        }
    }

    /// <summary>寻物的针只指向真材持有人，末端没有原件沿途回飞。</summary>
    internal static void QuestNeedle(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var q=p.At+new Vector2(.43f,.79f);
        Cash(l,q,.53f,.89f,c,a);
        var axis=Turn(p.X,(1-Window(t,0,.54f))*Sin(15*t));
        Needle(l,q+axis*.97f,q-axis*.39f,.31f,c,a);
        if(t<=0)return;
        for(int j=0;j<5;j++)
        {
            float u=.21f+j*.16f;
            if(u>t*1.61f)break;
            l.Spot(p.At+p.Section*u,.091f,c.Lit,a,true);
        }
        Glint(l,p.At+p.Section+Vector2.up*.71f,.34f*t,t,c,a);
    }

    /// <summary>替劫先折自己的龟符，再给对方留半面护身签，不抢演尚未到来的灾。</summary>
    internal static void HalfShell(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var q=p.At+Vector2.up*.79f;
        Carapace(l,q,.59f,t,Pigment.Bronze,a);
        if(t==0)return;
        var d=p.Section*Window(t,.14f,.84f);
        var token=q+d+Vector2.up*Sin(t*PI);
        l.Part(d.y);
        Arc(l,token,Vector2.right*.58f,Vector2.up*.67f,-1.53f,3.11f,.27f,c,a);
        Charm(l,token,Vector2.down*.91f,.214f,p.Time,0,c,a);
    }

    /// <summary>改卦的爻在付价后翻动，只留下重卜所得的批语。</summary>
    internal static void FlipLine(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var q=p.At+new Vector2(-1.24f,.53f);
        bool positive=(p.Contents&(int)PracticeStep.Favorable)!=0;
        LinesOfChange(l,q,Vector2.right*.73f,Vector2.up*1.73f,positive?51:19,
            p.ActionAge<0?.79f:1,Window(t,.11f,.87f),positive?Pigment.Jade:c,a);
        if(t>0)Cash(l,q+new Vector2(.29f,1.53f+Sin(t*PI)*.41f),.31f,PI*t,c,a);
    }

    /// <summary>逆命灯先有空盏。只有成功立誓后，灯芯才亮起来。</summary>
    internal static void WardedLamp(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var q=p.At+new Vector2(-.91f,.84f);
        Saucer(l,q,.59f,t,c,a);
        var stem=q+Vector2.up*.34f;
        l.Line(stem,stem+Vector2.up*.28f,.083f,c.Edge,a);
        if(t==0)return;
        Blaze(l,stem+Vector2.up*.24f,Vector2.up,.71f*Window(t,0,.51f),p.Time,Pigment.Flame,a);
        for(int j=-1;j<=1;j+=2)
            Leaf(l,stem,stem+new Vector2(.64f*j,.39f)*t,.21f,t,c,a);
    }

    /// <summary>沿真实贯穿路径依次错开甲纹。裂缝终点不超出障碍与墙面。</summary>
    internal static void DivinationCrack(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        var q=p.At+p.X*.73f;
        Carapace(l,q,.79f,p.ActionAge<0?0:t,c,a);
        var prev=p.At;
        for(int i=1;i<=8&&p.Section.sqrMagnitude>.01f;i++)
        {
            var at=p.At+p.Section*(i*.125f)+p.Y*(Sin(i*PI*.71f)*.19f);
            l.Line(prev,at,.21f,c.Edge,a,true);
            l.Line(prev,at,.097f,c.Lit,a,true);
            if(i%2==1)l.Line(at,at+(at-prev)*.34f+p.Y*.37f,.093f,c.Base,a,true);
            prev=at;
        }
    }

    /// <summary>六爻沿目标脚下从内向外逐行排开，阵外无虚构的束缚。</summary>
    internal static void MovingLine(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working;
        if(p.Section.sqrMagnitude<.01f)
        {
            LinesOfChange(l,p.At,p.Y*.63f,Vector2.up,23,p.Phase,1,c,a);return;
        }
        var toe=p.At+p.Section;
        l.Part(p.Section.y);
        LinesOfChange(l,toe-Vector2.up*.63f,Vector2.right*1.26f,Vector2.up*1.89f,
            p.Seed&63,Window(p.Phase,.21f,.71f),1,c,a,true);
        for(int j=-1;j<=1;j+=2)
            Cash(l,toe+new Vector2(j*.73f,1.42f*Sin(p.Phase*PI)),.26f,p.Time*7,c,a);
    }

    /// <summary>断吉以破损卦位为缺口，龟甲只勾勒已经落下的相应一边。</summary>
    internal static void DividedTurtle(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        if(b.Landed==0)Carapace(l,p.At,.81f,p.Phase,c,p.Working);
        for(int i=0;i<b.Total;i++)
        {
            if(!b.Live(i))continue;
            var q=b.Foot(i);
            b.Edge(l,i,c.Fleck);
            l.Part(q.y-p.Ground);
            Carapace(l,q,.56f,b.Press(i),c,b.A);
            LinesOfChange(l,q+Vector2.up*.49f,b.Bar(i)*.54f,Vector2.up*.91f,
                (i+1)*11,b.T,1,c,b.A);
        }
    }

    /// <summary>河洛九宫压在地上，白黑玉子按数目成列，边缘两侧有弧形水纹。</summary>
    internal static void RiverNumbers(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var q=p.At+Vector2.up*1.91f*r;
        l.Part(.91f);
        if(p.Seed==1)
        {
            // 三钱逐次弹起，最后一枚到顶时第一枚已露出另一面。
            var ranks=new RankLine(p,3);
            for(int i=0;i<ranks.Slots;i++)
            {
                if(!ranks.Present(i))continue;
                float turn=p.Time*7.1f-i*1.13f;
                var money=q+new Vector2((i-1)*.71f,.57f*Abs(Sin(turn)))*r;
                Cash(l,money,.34f*r,turn,Pigment.Bronze,a);
            }
            return;
        }
        if(p.Seed==2)
        {
            LinesOfChange(l,q,Vector2.right*r,Vector2.up*1.11f*r,43,a,p.Phase,c,a);
            return;
        }
        for(int j=0;j<9;j++)
        {
            int count=j switch{0=>4,1=>9,2=>2,3=>3,4=>5,5=>7,6=>8,7=>1,_=>6};
            var cell=q+new Vector2(j%3-1,1-j/3)*r*1.01f;
            for(int k=0;k<count;k++)
            {
                var dot=count==1?cell:cell+Ray(k*2*PI/count+p.Time*.57f)*.31f*r;
                Jade(l,dot,.094f*r,count%2==1,.23f,a);
            }
        }
        if(p.Seed==4)
            for(int j=-1;j<=1;j+=2)
                Arc(l,q,Vector2.right*2.11f*r,Vector2.up*1.63f*r,j*.39f,j*2.27f,.127f,c,a,false,true);
    }

    internal static void FetterCoin(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=0;j<3;j++)
        {
            var d=Oval(2.09f*j+p.Phase*4,.64f)*.57f;
            Cash(l,p.At+d,.18f,p.Phase*7+j,c,1-p.Phase);
        }
    }
}
