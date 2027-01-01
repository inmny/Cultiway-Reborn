using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>活动部件的顶面、立面和地影分别按本拍受力取样。</summary>
internal static partial class Brushwork
{
    /// <summary>从刀背吐出的罡锋。前刃与后弧间留一线空白，回扫时翻到内侧。</summary>
    internal static void BaredSteel(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working;
        if(p.ActionAge<0)
        {
            var root=p.At+Vector2.up*.51f+p.Y*.36f;
            Dao(l,root,root+p.X*1.59f-Vector2.up*p.Phase*.41f,.15f,.73f,a,c);
            return;
        }
        float r=BeatShape.Wave(p.Phase,(p.Contents&4)!=0)*p.Scale;
        float w=Acos(Clamp(p.Section.x,-1,1));
        for(int i=0;i<2;i++)
        {
            float radius=Max(.07f,r-i*.48f);
            Arc(l,p.At+Vector2.up*.47f,p.X*radius,p.Y*radius,-w,w*2,i==0?.22f:.092f,
                i==0?c:Pigment.Bronze,a,false,true);
        }
        for(int j=-2;j<=2;j++)
        {
            var x=Turn(p.X,j*w*.28f);
            var toe=p.At+x*r;
            l.Part(toe.y-p.Ground);
            l.Line(toe,toe-x*.62f,.19f,c.Edge,a*.49f,true);
            Facet(l,toe-x*.32f,toe+x*.18f+Vector2.up*(j==0?.99f:.62f),Vector2.Perpendicular(x)*.14f,c,a);
        }
    }

    /// <summary>脚下先有承重的刀脊，落地后的余火留给命中的回执。</summary>
    internal static void SurfKnife(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working;
        var tip=p.At+p.X*(.81f+.44f*p.Phase);
        var root=p.At-p.X*.61f;
        Dao(l,root,tip,.16f,.81f,a,Pigment.Steel);
        Trail(l,p,2.9f,.27f,c,a,.21f);
        Shade(l,new(p.At.x,p.Ground),.88f,a,p.Extrusion.y);
        for(int i=0;i<3;i++)
            Facet(l,root,root-p.X*(.77f+.17f*i)+Vector2.up*(.14f+.37f*Sin(i+p.Time*13)),p.Y*.102f,c,a*.82f);
    }

    /// <summary>上下两排刃片从侧边闸下。每排依实际收窄的阵宽错开一齿。</summary>
    internal static void Scissors(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale;
        float squeeze=p.ActionAge<0?0:Window(p.Phase,0,.27f)*(1-Window(p.Phase,.4f,1));
        var n=p.Y.normalized;
        for(int j=-1;j<=1;j+=2)
        for(int i=-2;i<=2;i++)
        {
            var f=p.At+p.X*((i*.34f+j*.07f)*r);
            float h=(1-.063f*i*i)*r;
            var anchor=f+n*(j*h*.89f);
            var tip=f+n*(j*h*(.71f-squeeze*.67f))+p.X*(.26f*j);
            l.Part(anchor.y-p.Ground);
            Shade(l,anchor,r*.17f,p.Working);
            Facet(l,anchor+Vector2.up*.73f,tip,p.X*.21f,c,p.Working);
            l.Line(anchor,anchor+Vector2.up*.68f,.087f,c.Lit,p.Working*.8f);
        }
    }

    /// <summary>护刀在各自待发阵位横持，离手才切换到纵刃。</summary>
    internal static void CrossGuard(InkLines l,in InkPose p,in Pigment c)
    {
        float j=p.Seed%2==0?1:-1;
        var axis=Turn(p.X,j*(p.ActionAge<0?1.61f:1.53f*(1-Window(p.Phase,0,.23f))));
        var half=axis*(p.Scale*1.41f);
        Dao(l,p.At-half*.79f,p.At+half,.17f,.92f*j,p.Working,c,p.Behind);
        var lash=p.At-half*1.12f;
        Strand(l,lash,lash-p.X*.68f+Vector2.up*(.23f*j),Vector2.up*.18f,.09f,
            p.Time*8,.093f,"#bc2d35",p.Working,p.Behind);
    }

    /// <summary>沿相邻截面的实际边缘拉出曲面。水浪、刃口和卷火都按各段的落脚和离地高度遮挡。</summary>
    private static void BentPanel(InkLines l,Vector3 lowerA,Vector3 lowerB,Vector3 upperA,Vector3 upperB,
        string shade,string light,float a)
    {
        var across=lowerB-lowerA;
        var up=upperA-lowerA;
        if(Vector3.Cross(across,up).sqrMagnitude<.0000003f)return;
        l.Sheet((lowerA+lowerB+upperA+upperB)*.25f,across*.5f,up*.5f);
        var left=InkPose.Project(lowerA);var right=InkPose.Project(lowerB);
        var lip=InkPose.Project(upperA);var crest=InkPose.Project(upperB);
        l.Face(left,right,lip,shade,a);
        l.Face(lip,right,crest,light,a);
    }

    /// <summary>分江。一刀从近及远划开水面。三重潮先后抬起，浪头反折，水沫比水腹迟一步跌落。</summary>
    internal static void TwoBanks(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        if(a<=.018f||r<.025f)return;
        var x=p.X.normalized;
        var n=p.Y.normalized;
        bool prep=p.ActionAge<0;
        float phase=prep?0:p.ActionAge/Max(.05f,p.Section.y);
        float through=prep?p.Phase:1;
        var start=p.At-x*r;
        var lead=p.At+x*r*(-1+2*through);
        l.Line(start,lead,.143f,c.Edge,a,true);
        if(prep)
        {
            l.Line(start,lead,.071f,c.Core,a);
            for(int k=0;k<4;k++)
            {
                float u=Repeat(p.Time*2.7f+k*.25f,1);
                var q=Vector2.Lerp(lead,start,u);
                l.Line(q,q+n*Sin(k*1.7f)*(.51f*u),.091f,c.Lit,a*(1-u));
            }
            return;
        }
        for(int j=-1;j<=1;j+=2)
            Breaker(l,p.At,x,n*j,r,phase,p.Time,j,c,a);
    }

    /// <summary>浪的一道截面，依次经过沙脚、背水、白浪、内卷和重新入水的浪舌。</summary>
    private readonly struct Swell(Vector3 root,Vector3 back,Vector3 crown,Vector3 roll,Vector3 tongue)
    {
        internal readonly Vector3 Root=root,Back=back,Crown=crown,Roll=roll,Tongue=tongue;
    }

    /// <summary>长浪沿岸展开。浪脚先退，水腹随之抬起，浪舌翻过背面才碎开。每段取自己的真实纵深。</summary>
    private static void Breaker(InkLines l,Vector2 origin,Vector2 x,Vector2 normal,float radius,
        float pulse,float age,int bank,in Pigment c,float a)
    {
        int steps=l.Detail>.36f?24:11;
        Swell last=default;
        Vector2 join=default;
        float closing=1-Window(pulse,2.28f,2.87f);
        for(int i=0;i<=steps;i++)
        {
            float u=i/(float)steps,v=u*2-1;
            float span=Sqrt(Max(0,1-v*v))*radius;
            float time=pulse-u*.51f;
            float turn=time*2*PI+.56f*Sin(6.14f*u+bank);
            float impulse=.5f-.5f*Cos(turn);
            float scallop=.5f+.29f*Sin(u*11.12f-age*6+bank)+.21f*Sin(u*19.78f+age*4);
            float gone=Window(time,0,.39f);
            float distance=span*gone*closing;
            float outflow=.13f+.21f*impulse+.12f*scallop;
            float lift=distance*(.25f+.24f*impulse+.15f*scallop);
            float folding=.5f+.5f*Sin(turn-1.97f);
            var centre=origin+x*(radius*v)+normal*(span*.018f*Sin(13*u+bank));
            Vector3 root=centre+normal*(outflow*distance);
            Vector3 width=normal*distance;
            Vector3 high=Vector3.forward*lift;
            Vector3 back=root+width*.29f+high*.35f;
            Vector3 crown=back+width*.021f+high*.55f;
            Vector3 roll=crown-width*(.086f+.063f*folding)+high*.12f;
            Vector3 tongue=roll-width*(.061f+.093f*folding)-high*(.052f+.44f*folding*scallop);
            if(i>0)
            {
                // 河床上的暗砾露一瞬，白线断在浪谷，避免整道水面像一串立起的齿。
                l.Part(0);
                l.Face(join,centre,(Vector2)root,"#263949",a*.65f,true);
                l.Face(join,(Vector2)root,(Vector2)last.Root,"#263949",a*.65f,true);
                l.Line(join,centre,.097f,"#142439",a*.73f,true);
                if(l.Detail>.36f&&i%4==1&&distance>.24f)
                {
                    var pebble=Vector2.Lerp(centre,(Vector2)root,.15f+.54f*Abs(Sin(i*6.8f)));
                    Gloss(l,pebble,.059f+.071f*Abs(Sin(7.2f*i)),.58f,Pigment.Rock,a,true);
                }
                var water=scallop>.68f?c.Mid:c.Base;
                BentPanel(l,last.Root,root,last.Back,back,c.Edge,c.Edge,.68f*a);
                BentPanel(l,last.Back,back,last.Crown,crown,water,water,.92f*a);
                if(scallop>.43f)
                {
                    var line=Vector3.Lerp(back,crown,.16f+.53f*scallop);
                    var from=Vector3.Lerp(last.Back,last.Crown,.15f+.54f*scallop);
                    l.Line(InkPose.Project(from),InkPose.Project(line),.083f,c.Lit,a*.73f);
                }
                BentPanel(l,last.Crown,crown,last.Roll,roll,c.Lit,c.Lit,a);
                var froth=folding+scallop>.62f?c.Core:c.Fleck;
                BentPanel(l,last.Roll,roll,last.Tongue,tongue,froth,froth,a);
                if(distance>.096f)
                {
                    l.Line(InkPose.Project(last.Roll),InkPose.Project(roll),.084f+.14f*scallop,froth,a);
                    var lip=InkPose.Project(tongue);
                    if(l.Detail>.36f&&scallop>.31f)
                    {
                        float drop=Repeat(time*.95f+Sin(i*4.06f)*.38f,1);
                        var toss=Vector2.up*(lift*(.44f*Sin(PI*drop)-drop*drop*.57f));
                        var drift=normal*(-drop*distance*.18f)+x*(drop*.39f);
                        l.Part(tongue.y+drift.y-origin.y);
                        l.Spot(lip+drift+toss,.081f+.049f*scallop,c.Core,a*(1-drop));
                        if(i%3==1)l.Spot(lip,.092f+.11f*folding,c.Fleck,.9f*a,false,.73f);
                    }
                }
            }
            last=new(root,back,crown,roll,tongue);
            join=centre;
        }
    }

    /// <summary>一刀开天先起甲胄与额冠，提刀握住长柄。落势时双腕随刀根而转，衣袂滞后。</summary>
    internal static void SkyCleaver(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=Min(1.44f,p.Scale);
        float t=p.ActionAge<0?0:p.Phase;
        float push=Window(t,0,.47f);
        var f=p.At;var x=p.X;
        float side=x.x<0?-1:1;
        var shoulder=f+Vector2.up*(1.47f*r);
        var hand=shoulder+x*(r*(.46f+.59f*push))+Vector2.up*(r*(.69f-push*.83f));
        var axis=Turn(Vector2.up,-side*(.23f+1.74f*push));
        if(p.Seed==2)
        {
            // 一刃有七重水纹。短刃停在肩上，水纹从刀根逐节翻至刃尖。
            var hilt=shoulder-Vector2.up*.34f;
            var blade=Turn(x,.56f*Sin(p.Time*6))*1.63f;
            var crest=Vector2.Perpendicular(blade);
            l.Part(.69f);
            for(int i=0;i<7;i++)
            {
                float q=(i+.53f)/7;
                float u=Sin(t*PI*3-i*.96f);
                var foot=hilt+blade*q;
                var wave=crest*(.17f+.13f*u);
                Facet(l,foot,foot+wave-blade*.09f,blade*.063f,Pigment.Glass,a);
            }
            Dao(l,hilt,hilt+blade,.159f,.93f,a,c);
            return;
        }
        if(p.Seed<=3)
        {
            l.Part(.92f);
            if(p.Seed==3)
            {
                // 回澜一刃划开两道水。它们是映在刃背的水面，地上的分江另等本次实伤。
                float split=Window(push,.09f,.96f)*(1-Window(t,.61f,.97f));
                var half=Vector2.Perpendicular(axis)*r;
                for(int j=-1;j<=1;j+=2)
                {
                    var n=half*j;
                    var foot=hand+axis*(r*.23f)+n*(.16f+.24f*split);
                    var spray=foot+axis*(r*(1.13f-.43f*split))+n*(.37f+.24f*split);
                    Spine(l,foot,spray,n*.19f,.11f*r,Pigment.Glass,a);
                    Gloss(l,spray,.093f*r,.91f,Pigment.Glass,a);
                }
            }
            Dao(l,hand,hand+axis*(r*1.74f),r*.19f,-1.03f,a,c);
            return;
        }
        var armor=new Pigment("#132334","#183750","#2b6672","#8eb9ac","#fff5c3","#ffc57b");
        l.Part(1.06f);
        var head=shoulder+Vector2.up*(.61f*r)-x*(.09f*r);
        var crown=head+Vector2.up*.38f*r;
        var belt=shoulder-Vector2.up*(.82f*r);
        // 半身甲胄的面与内侧留出小人的位置，披风随落刀方向后扬。
        Drape(l,shoulder,-x*(1.39f*r),Vector2.down*(.79f*r),.31f,p.Time,armor,a*.76f,3);
        Facet(l,belt,head,Vector2.right*(.78f*r),armor,a,false,.57f);
        for(int j=0;j<3;j++)
        {
            Vector2 waist=belt+Vector2.up*(.17f*r*j);
            l.Line(waist-Vector2.right*.39f*r,waist+Vector2.right*.39f*r,.074f*r,c.Lit,a);
        }
        Oni(l,head,r*.63f,push,armor,a);
        Plinth(l,crown,.41f*r,.17f*r,Pigment.Bronze,a);
        for(int i=-1;i<=1;i+=2)
        {
            var top=shoulder+Vector2.right*(i*.61f*r);
            var elbow=top+new Vector2((i*.26f+side*.13f)*r,(-.24f+.31f*push)*r);
            var wrist=hand-axis*((.29f+i*.17f)*r);
            Spine(l,top,elbow,Vector2.right*(i*.11f),.24f*r,armor,a,false,.84f);
            for(int j=0;j<3;j++)
            {
                var plate=top+new Vector2(i*.12f*j,.14f-j*.068f)*r;
                Facet(l,plate+Vector2.up*.19f*r,plate-Vector2.up*.22f*r,Vector2.right*.22f*r,
                    j==1?Pigment.Bronze:armor,a);
            }
            Gloss(l,elbow,.144f*r,.91f,Pigment.Bronze,a);
            Spine(l,elbow,wrist,Vector2.down*.09f,.192f*r,armor,a,false,.63f);
        }
        l.Part(-.18f);
        Dao(l,hand,hand+axis*(r*2.4f),r*.247f,-1.03f,a,c);
        var kn=Vector2.Perpendicular(axis);
        for(int i=-1;i<=1;i+=2)
        {
            var grip=hand-axis*((.29f+i*.17f)*r);
            Gloss(l,grip,.169f*r,.89f,armor,a);
            for(int j=-1;j<=1;j++)
            {
                var finger=grip+axis*(j*.086f*r);
                l.Line(finger-kn*.13f*r,finger+kn*.09f*r,.069f*r,Pigment.Bronze.Lit,a);
            }
        }
    }
}
