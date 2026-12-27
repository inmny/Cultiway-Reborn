var person=Human(ground,4,"冉星");
person.GetOrAddComponent<ElementRoot>()=new ElementRoot(new[]{5f,1f,1f,1f,1f,0f,0f,0f});
var library=Cultiway.Content.Libraries.Manager.CultibookLibrary;
var engine=T("ManualTraining");
var family=T("ManualPattern");
CultibookAsset Make(string label,int element,params byte[] lines){
 var b=CultibookRuleComposer.CreateDraft(person);
 b.Name=label;b.Lines=lines;b.CultivateMethodId=CultivateMethods.Standard.id;
 b.ElementReq=new ElementRequirement{MinWater=element==2?1:0,MinFire=element==3?1:0,MinIron=element==0?1:0};
 library.AddDynamic(b);person.Master(b,100);return b;
}
