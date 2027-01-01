using Cultiway.Content.Extensions;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

internal sealed partial class OracleArt
{
    /// <summary>只复核本人、原界、原时限之内的未决批语。看卦不会请求一次新的气运取样。</summary>
    internal static bool Awaiting(ActorExtend hand,CultivateMethodAsset method) =>
        Read(hand) is {Pending:true} sign && sign.Method==method.id && Here(hand,sign,sign.Until);

    /// <summary>改卦重读现场条件。原立卦日、应验日、境界和灯誓不动，更不预知结果。</summary>
    internal static bool Revise(ActorExtend owner,bool commit)
    {
        if (Read(owner) is not {Pending:true,Revised:false} sign || !IsAttempt(owner,sign) ||
            !OpportunityWorld.Station(owner.Base,out var space,out _))return false;
        var balance=Qiyun.Read(owner,out _);
        if(balance.Value<8 || balance.Burden>72)return false;
        if(!commit)return true;
        balance.Value-=8;
        balance.Burden+=4;
        owner.GetOrAddComponent<Qiyun>()=balance;
        Ask(owner,space,sign);
        sign.Revised=true;
        sign.Favorable=sign.Evidence>=0;
        var hand=PracticeArt.ByMethod(sign.Method);
        ResultArt.Show(sign.Favorable ? hand?.Proven : hand?.Lost,owner.Base);
        return true;
    }

    /// <summary>气运换来的余护与星衣占同一位置。受领者已有余护，或者带着别界的未决批语，就不接。</summary>
    internal static bool Shelter(ActorExtend owner,ActorExtend guest)
    {
        if(guest==null || owner==guest || !OpportunityWorld.Station(owner.Base,out var space,out _) ||
            !OpportunityWorld.Station(guest.Base,out var there,out _) || space.Id!=there.Id)return false;
        var old=Read(guest);
        if(old!=null && (old.Space!=space.Id || old.Shelter>0 && Here(guest,old,old.ShelterUntil)))return false;
        var balance=Qiyun.Read(owner,out _);
        if(balance.Value<6 || balance.Burden>72)return false;
        balance.Value-=6;
        balance.Burden+=3;
        owner.GetOrAddComponent<Qiyun>()=balance;
        var sign=old ?? (guest.GetOrAddComponent<CultivationPracticeState>().Omen=new Augury{Space=space.Id});
        sign.Shelter=9+owner.GetCultisys<Xian>().CurrLevel*3;
        sign.ShelterUntil=PracticeShares.Today(guest)+30;
        return true;
    }
}
