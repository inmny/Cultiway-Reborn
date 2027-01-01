// 先沿用正式创法的两格额度换起手。只试真能编成、且没有占用另一门定本之名的草稿。
IEnumerable<(object draft,string key,string trace)> Retune(object page){
 string parentKey=(string)Call(page,"Identity");
 var selected=new HashSet<string>{parentKey};
 string primary=(string)Read(page,"Basis");
 var present=new HashSet<string>((string[])Read(page,"Affixes"));
 var allowed=new HashSet<string>((string[])Static(V4+"SpellV4Catalog","AffixOptions",primary));
 // 留一份真实的改气。单式另换一次发力、二拍或去路，群阵尽量用同一阵势比较换阵快慢。
 var fast=new[]{"swift_hand","full_breath"};
 var stroke=new[]{"return_front","cross_strokes","answer_beats","sweep_arc","extend_front","hold_ground","return_sweep",
     "flank_flight","dive_flight","scale_divide","orbit_release","scale_growth","low_arc","arc","scale_store"};
 var rhythm=fast.Where(x=>!present.Contains(x));
 var routes=stroke.Where(allowed.Contains);
 bool line=Read(page,"Swarm")==null;
 bool turning=present.Contains("flank_flight")||present.Contains("dive_flight");
 if(turning)routes=new[]{"orbit_release","scale_divide","scale_growth"}.Where(allowed.Contains).Concat(routes);
 if(present.Contains("orbit_release")||present.Contains("orbit_release_deep"))routes=new[]{"dive_flight","flank_flight"}.Where(allowed.Contains).Concat(routes);
 var queue=line?rhythm.Take(1).Concat(routes).Concat(rhythm.Skip(1)):rhythm.Concat(routes);
 foreach(var word in queue.Concat(new[]{"gather_force","gather_force_deep"}).Distinct()){
    var draft=Call(page,"ChangeTerm",word);
    if(draft==null)continue;
    string key=(string)Call(draft,"Identity");
    if(!selected.Add(key)||Static(V4+"HeavenScrolls","Title",key)!=null)continue;
    var built=Static(V4+"SpellV4Creations","TryCompile",draft);
    if(built==null)continue;
    if(!line&&Array.IndexOf(stroke,word)>=0 &&
       ((string[])Read(draft,"Affixes")).Any(w=>(bool)Static(V4+"SpellV4Catalog","IsFlight",w)))continue;
    var trace=(string)Static(V4+"HeavenScrolls","FindFigure",built);
    if(trace!=null&&trace!=parentKey)continue;
    yield return (draft,key,trace);
 }
 Check(parentKey==(string)Call(page,"Identity"),"改作意外改动了原件");
}
object Describe(object plan,string key,string trace){
 var info=Static(V4+"SpellV4Creations","TryCompile",Call(plan,"CopyForEdit"));
 var score=Read(info,"Recipe");
 var motion=Read(score,"Swarm");
 return new{key,trace,traits=Read(plan,"Affixes"),parts=Read(score,"Count"),
       cost=Read(score,"UpfrontCost"),force=Read(score,"Potency"),preparation=Read(score,"Preparation"),
       shift=motion==null?null:Read(motion,"Shift"),strength=Read(score,"Tension"),
       stages=(Read(plan,"Stages") as Array)?.Length??0};
}
