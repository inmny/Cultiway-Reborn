var rows=new List<object>();
var name=Find("SkillReading").GetMethod("Spell",flags);
foreach(var entry in catalog.Cast<object>().ToArray()){
try {
var id=(string)Read(Read(entry,"Item1"),"Id");var recipe=(SpellRecipe)Read(entry,"Item2");
var title=(string)Read(name.Invoke(null,new object[]{id,null}),"Name");
rows.Add(new{id,title,scene=(bool)classify.Invoke(null,new object[]{recipe}),shape=Read(recipe,"Shape")?.GetType().Name});
}catch(Exception e){return new{error=e.ToString()};}}
var path=Path.Combine(Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT"),"manifest.json"); File.WriteAllText(path,Newtonsoft.Json.JsonConvert.SerializeObject(rows));return new{path,count=rows.Count};
