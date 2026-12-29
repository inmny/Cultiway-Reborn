using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>案前一枰，黑白分明。落子与提子复用本局合法着点。</summary>
    internal static void BoardStudy(InkLines ink,in InkPose p,in Pigment color) =>
        Diagram(ink,p.At+Vector2.up*.04f,.29f*p.Scale,LibertyProblem.Black,LibertyProblem.White,.84f);

    internal static InkPattern StonePlay(bool spare) => (InkLines ink,in InkPose p,in Pigment color) =>
    {
        int b=LibertyProblem.Black,w=LibertyProblem.White;
        if (p.Phase>.16f) LibertyProblem.Place(ref b,ref w,8);
        if (p.Phase>.4f) LibertyProblem.Place(ref w,ref b,spare?5:13);
        if (spare && p.Phase>.66f) LibertyProblem.Place(ref b,ref w,13);
        Diagram(ink,p.At+Vector2.up*(1.95f+.2f*Sin(PI*p.Phase)),.58f,b,w,Clamp01((1-p.Phase)*6));
    };

    private static void Diagram(InkLines ink,Vector2 center,float unit,int black,int white,float alpha)
    {
        Vector2 At(int i,int j) => center+new Vector2(i-2,(2-j)*.72f)*unit;
        ink.Line(At(0,2),At(4,2),unit*3.88f,"#38232a",alpha);
        ink.Line(At(0,2),At(4,2),unit*3.56f,"#dda862",alpha);
        for(int i=0;i<5;i++)
        {
            ink.Line(At(i,0),At(i,4),.075f,"#774222",alpha);
            ink.Line(At(0,i),At(4,i),.075f,"#774222",alpha);
        }
        for(int i=0;i<25;i++)
        {
            if (((black|white)&(1<<i))==0) continue;
            var at=At(i%5,i/5);
            ink.Spot(at,unit*.43f,(black&(1<<i))!=0?"#182134":"#fffbd4",alpha);
        }
    }

    /// <summary>一串足迹沿行走的尾迹散开，最后一缕山岚垂在脚边。</summary>
    internal static void Cairns(InkLines ink,in InkPose p,in Pigment color)
    {
        for (int i=0;i<5;i++)
        {
            float phase=Repeat(p.Time*.65f+i*.2f,1);
            Vector2 at=p.At+p.X*(phase*2.2f)+new Vector2((i%2==0?1:-1)*(.23f+phase*.68f),-.16f-.4f*phase);
            ink.Line(at,at+new Vector2(.055f,.16f),.14f,color.Fleck,1-phase);
            ink.Spot(at,.19f,color.Lit,(1-phase)*.45f,true);
        }
        Streamers(ink,p,color);
    }
}
