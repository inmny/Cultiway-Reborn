// 同一村、同样的木材，按全村在册人口核定主动建巢上限。
async Task<int> Limit(string folder,int expected){
    await Load(folder);
    var city=map.cities.list.OrderByDescending(t=>t.units.Count).First();
    int people=(int)Run("Residents",city);
    Check(city.getResourcesAmount("wood")>=2,"木材不足，无法核对人口门槛");
    bool CanAdd(int n)=>(bool)Use("VillageDuties.VillageApiary","CanExpand",city,n);
    Check(CanAdd(expected-1)&&!CanAdd(expected),"建巢上限不符 "+people);
    return people;
}
int small=await Limit(initial,1);
int large=await Limit(saved,4);
int restored=await Limit(initial,1);
Check(large==small+100000000 && small==restored,"在册人口跨世界残留");
return new{small,large,restored};
