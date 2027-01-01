// 只在预演场中做。用同一个已学招式先问远处空地，再看禁言与解除，最后真正出手。
var attemptedOrders=new List<object>();
bool Challenge(ActorExtend who, ActiveAbilityHandle hand, ActiveAbilityTarget original, ActiveAbilityUseOrigin source,
    string expected, Func<float> balance)
{
    var unit=who.Base;
    var point=unit.current_position+new Vector2(unit.current_position.x>MapBox.width*.5f?-54:54,0);
    var beyond=new ActiveAbilityTarget(null,point,attackKingdom:original.AttackKingdom);
    float prior=balance();int bloodBefore=unit.getHealth();
    bool qualified=ActiveAbilityService.CanUse(who,hand,original);
    bool far=ActiveAbilityService.CanUse(who,hand,beyond);
    bool refused=false;
    if(!far)refused=!ActiveAbilityService.TryUse(who,hand,beyond,source);
    float distanceTax=prior-balance();
    var prohibition=Cultiway.Content.StatusEffects.Silence;
    Check(!Cultiway.Content.Combat.CombatStatusEffects.HasStatus(unit,prohibition),"本来已经被封术 "+expected);
    float power=who.GetPowerLevel();
    Cultiway.Content.Combat.CombatStatusEffects.ApplyConfirmedStatus(unit,prohibition,1.4f,unit,power);
    unit.setStatsDirty();unit.updateStats();
    bool taken=Cultiway.Content.Combat.CombatStatusEffects.HasStatus(unit,prohibition);
    bool unavailable=!ActiveAbilityService.CanUse(who,hand,original);
    bool stopped=unavailable&&!ActiveAbilityService.TryUse(who,hand,original,source);
    var reason=ActiveAbilityService.ResolveControlState(who,hand).BlockReason.ToString();
    int cleared=Cultiway.Content.Combat.CombatStatusEffects.RemoveStatus(unit,prohibition,unit);
    unit.setStatsDirty();unit.updateStats();
    bool restored=ActiveAbilityService.CanUse(who,hand,original);
    float unpaid=prior-balance();
    int injury=bloodBefore-unit.getHealth();
    bool accepted=ActiveAbilityService.TryUse(who,hand,original,source);
    float paid=prior-balance();
    attemptedOrders.Add(new{power,id=expected,entry=hand.EntryId,actor=unit.id,qualified,far,refused,distanceTax,taken,unavailable,stopped,
        reason,cleared,restored,injury,unpaid,accepted,paid});
    System.IO.File.WriteAllText(System.IO.Path.Combine(dir,"tests.json"),Newtonsoft.Json.JsonConvert.SerializeObject(attemptedOrders));
    return accepted;
}
