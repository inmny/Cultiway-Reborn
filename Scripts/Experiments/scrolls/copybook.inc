// 原谱来自所学。指定从这一式继续研究，定种子只固定先后，取真正推演出来且仍按原阵出手的一份。
object assignment=Static(V4+"SpellV4Creations","Capture",owner,owner.GetCultisys<Xian>().level,false);
string copy=null;
var options=(IEnumerable)Static(V4+"SpellV4Creations","Generate",assignment,36873,skill);
foreach(object option in options){
 var draft=Read(option,"Item1");
 if((string)Read(option,"Item2")!=skill || (string)Static(V4+"HeavenScrolls","FindFigure",draft)!=skill)continue;
 string newKey=(string)Read(draft,"Id");
 var revised=(Entity)Static(V4+"SpellV4Creations","LearnCreation",owner,draft,skill);
 Check(!revised.IsNull&&Learned(owner).Contains(newKey),"未能习得改作");
 copy=newKey;
 break;
}
Check(copy!=null&&copy!=skill,"创法未能从巨相继续");
Check(Static(V4+"HeavenScrolls","Title",copy)==null,"借用成品题名");
var young=Adept(1,2);
Check((string)Static(V4+"HeavenScrolls","FigureFor",copy,young.Base)==copy,"低境借得高境合相");
Ready(young.Base,center+Vector2.right*24);
Check((string)Static(V4+"HeavenScrolls","FigureFor",copy,person)==skill,"师父失去合相");
string pathName="Xian";
string[] selected={copy,skill};
