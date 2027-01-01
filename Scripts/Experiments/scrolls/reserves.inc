// 在施放、换界和存读档的边界上询问本人的真实依托。询价一律不支用。
var offerings=new List<object>();
void InspectOffer(ActorExtend s,string when){
 var vessels=s.GetItems().Where(e=>e.HasComponent<SpellPledge>()).Select(e=>{
    var v=e.GetComponent<SpellPledge>();
    return new{v.Beneficiary,v.Holder,v.Spell,v.Uses,v.Recoiled,worn=s.IsArtifactEquipped(e),running=s.GetOperatingArtifacts().Contains(e)};
 }).ToArray();
 var voice=s.TryGetComponent(out CultivationPracticeState data)?data.rhythm:null;
 var performer=s.Base;
 offerings.Add(new{when,id=performer.id,voice=voice?.Reserve,pause=voice?.Recovery,x=performer.getHealth(),mana=performer.getMana(),vessels,
   chord=(int)Static(V4+"ArtRoot","Chord",s,false),echo=(int)Static(V4+"ArtRoot","Echo",s,false),steel=(int)Static(V4+"ArtRoot","Blades",s,false),
   equipped=s.TryGetComponent(out ArtifactLoadoutState load),busy=load.used_threads,
   unsteady=Balance(s).Unsettled});
}
