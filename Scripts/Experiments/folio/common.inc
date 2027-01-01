const string V4="Combat.SkillV4.";
void FileOf(string name,object value)=>System.IO.File.WriteAllText(dir+"/"+name+".json",Newtonsoft.Json.JsonConvert.SerializeObject(value));
object Recipe(string id)=>Static(V4+"SpellV4Catalog","RecipeFor",id);
string Heading(string id)=>(string)Read(Static(V4+"SkillReading","Spell",id,null),"Name");
HashSet<string> Learned(ActorExtend x)=>(HashSet<string>)Static(V4+"LearnedSpellV4Abilities","KnownRecipes",x,null);
