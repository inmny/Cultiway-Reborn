await Load(initial);
var sects=UnityEngine.Resources.FindObjectsOfTypeAll<Cultiway.UI.Components.SectTraitsEditor>();
var nations=UnityEngine.Resources.Load<GameObject>("windows/kingdom").GetComponentsInChildren<KingdomTraitsEditor>(true);
var containers=UnityEngine.Resources.FindObjectsOfTypeAll<Cultiway.UI.Components.SectTraitsContainer>();
var origins=UnityEngine.Resources.Load<GameObject>("windows/kingdom").GetComponentsInChildren<KingdomTraitsContainer>(true);
Check(sects.Length>0 && nations.Length>0,$"模板数量 宗门 {sects.Length} 国家 {nations.Length} 宗门窗 {UnityEngine.Resources.FindObjectsOfTypeAll<Cultiway.UI.SectWindow>().Length}");
var nation=nations.First(e=>e.prefab_editor_augmentation!=null);
var source=origins.First(c=>c._prefab_trait!=null);
Check(containers.Length>0 && containers.All(c=>c._prefab_trait!=null &&
    c._prefab_trait.gameObject!=source._prefab_trait.gameObject),"普通特质按钮未隔离");
foreach(var sect in sects){
    var editor=sect.prefab_editor_augmentation;
    Check(editor!=null && editor.augmentation_button!=null && editor.augmentation_button.transform.IsChildOf(editor.transform) &&
        sect.prefab_augmentation_group!=null,"宗门模板未独立绑定");
    Check(sect.prefab_augmentation_group.gameObject!=nation.prefab_augmentation_group.gameObject &&
        editor.gameObject!=nation.prefab_editor_augmentation.gameObject &&
        nation.prefab_editor_augmentation.augmentation_button!=null,"原版按钮被改写");
}
var tooltip=typeof(Cultiway.UI.Prefab.SkillTooltip);
var model=Activator.CreateInstance(AccessTools.Inner(tooltip,"ViewModel"),true);
void Add(string key)=>AccessTools.Method(tooltip,"AddLocalizedLine").Invoke(null,new object[]{model,"Cultiway.Wanfa.UI.Overview.EntityType",key});
var lines=(IList)Read(model,"Lines");
Add(null);Add(" ");Add("Cultiway.Test.Nonexistent");
Check(lines.Count==0,"未翻译的键被写入提示");
foreach(var key in new[]{"Cultiway.Chronicle.Phenomenon","Cultiway.CoreFormation.Skill.EarthWard",
    "Cultiway.CoreFormation.Skill.EarthWardImpact","Cultiway.UI.Memorial Title","Cultiway.Practice.wakan.focus"})Add(key);
var values=lines.Cast<object>().Select(x=>(string)Read(x,"Item2")).ToArray();
Check(values.SequenceEqual(new[]{"天地异象","厚土结界","厚土结界·抵御","故人志","凝神吐纳诀"}),"提示对应文本不符 "+string.Join(",",values));
return new{sects=sects.Length,nations=nations.Length,values};
