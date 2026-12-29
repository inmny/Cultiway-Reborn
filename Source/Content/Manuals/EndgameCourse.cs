using System;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

/// <summary>五路残局。只计算这道题的提子和连气，不维护全世界的棋桌。</summary>
internal static class LibertyProblem
{
    private const int All = (1<<25)-1, Left = 0x108421, Right = Left<<4;
    internal const int Black = 1 | 1<<3 | 1<<4 | 1<<9, White = 1<<1 | 1<<2 | 1<<7 | 1<<14;
    private static int Adjacent(int p) => (((p & ~Left)>>1)|((p & ~Right)<<1)|(p<<5)|(p>>5)) & All;
    private static int Chain(int group, int side)
    {
        int next;
        while ((next = group | (Adjacent(group) & side)) != group) group = next;
        return group;
    }
    private static int Count(int p)
    {
        int n=0;
        for (;p!=0;p&=p-1) n++;
        return n;
    }

    /// <summary>先提对方无气之串，再检查自己。题内每一步都落在空位，不存在循环劫。</summary>
    internal static int Place(ref int own, ref int other, int point)
    {
        if ((uint)point>=25 || ((own|other)&(1<<point))!=0) return -1;
        int bit=1<<point, drop=0, current=own|bit;
        for (int touching=Adjacent(bit)&other;touching!=0;)
        {
            int chain=Chain(touching & -touching,other);
            touching &= ~chain;
            if ((Adjacent(chain)&~(current|other))==0) drop|=chain;
        }
        if ((Adjacent(Chain(bit,current))&~(current|(other&~drop)))==0) return -1;
        own=current;
        other &= ~drop;
        return Count(drop);
    }

    /// <summary>左上孤子与右上三子同时被叫吃。黑接右边后，白可封死右边，亦可单提孤子。</summary>
    internal static (Decision dark,Decision light) Solve(bool spare)
    {
        int b=Black,w=White;
        Place(ref b,ref w,5);
        Place(ref w,ref b,8);
        int savedAlone=Count(b&Black);
        b=Black;w=White;
        Place(ref b,ref w,8);
        int bite=b,attack=w;
        int greatest=Place(ref attack,ref bite,13);
        int captured=Place(ref w,ref b,spare?5:13);
        if (spare) Place(ref b,ref w,13);
        int kept=Count(b&Black);
        bool open=(b&(1<<3))!=0 && Count(Adjacent(Chain(1<<3,b))&~(w|b))>=2 && w!=0;
        return (new Decision((b&1)==0?1:0,kept,savedAlone,true),
            new Decision(greatest-captured,kept,Count(bite&Black),true,open));
    }
}

/// <summary>一局六日，半局可以等到真人应手。独弈时用同一棋规复盘，强取会留下反例。</summary>
internal sealed class EndgameCourse() : PracticeCourse("Cultiway.Endgame", PracticeLine.Stones, PracticeEvent.Reflect,
    () => ActorTraits.Strategist)
{
    internal override bool Independent => true;
    protected override bool Interested(ActorExtend owner) => base.Interested(owner) || White(owner);
    private static bool White(ActorExtend owner) => owner.Base.hasTrait(ActorTraits.Mercy.id);
    internal override bool Proven(in CultivationPracticeState state) => state.inquiry?.Games > 0;

    internal override void Receive(ActorExtend owner, CultivateMethodAsset method, double days, float gain, int source)
    {
        var note=WayInsight.Write(owner);
        note.Study+=days;
        note.Pending+=days;
        note.Received+=gain;
        Systems.Render.RealmDisplayRenderSystem.Exert(owner.Base);
        if (note.Pending<3) return;
        bool white=White(owner);
        var other=WayInsight.Near(owner, member=>WayInsight.Read(member)?.Pending>=3 && White(member)!=white &&
            CultivateMethods.Active(member)==method && !member.Base.isFighting());
        if (other!=null)
        {
            var peer=WayInsight.Read(other);
            note.Pending-=3;
            peer.Pending-=3;
            note.Games++;peer.Games++;
            note.Shared++;peer.Shared++;
            var game=LibertyProblem.Solve(true);
            SchoolPractice.Confirm(owner,"Closure");
            SchoolPractice.Confirm(other,"Closure");
            WayInsight.Resolve(owner,ExperienceSite.Board,white?game.light:game.dark);
            WayInsight.Resolve(other,ExperienceSite.Board,white?game.dark:game.light);
            ResultArt.Show(PracticeArt.Match,owner.Base,other.Base);
        }
        // 大段离屏回执只累计自己的完整局数，不替旁人补棋。
        int total=(int)(note.Pending/6);
        if (total==0) return;
        note.Pending-=total*6;
        int losses=white?0:(note.Games+total)/4-note.Games/4;
        int corrected=SchoolPractice.Remedy(owner,"Closure",losses);
        losses-=corrected;
        note.Games+=total;
        if (total>losses)
        {
            var game=LibertyProblem.Solve(true);
            WayInsight.Resolve(owner,ExperienceSite.Board,white?game.light:game.dark);
            SchoolPractice.Confirm(owner,"Closure");
            if (white) note.Openings+=total-1;
        }
        if (losses>0)
        {
            WayInsight.Resolve(owner,ExperienceSite.Board,LibertyProblem.Solve(false).dark);
            note.Failures+=losses-1;
            SchoolPractice.Doubt(owner,"Closure");
        }
        ResultArt.Show(white||corrected>0?PracticeArt.Passage:losses==total?PracticeArt.Setback:PracticeArt.Gambit,owner.Base);
    }
}
