            if(age<1.46&&!cast.Finished){
                var visual=Read(cast,"Visuals");
                var runner=Read(cast,"runner");
                var bat=Read(cast,"Batch");
                var ink=Read(bat,"Ink");
                string describe(object piece){
                    var recipe=Read(piece,"Recipe");var f=Read(piece,"Frame");
                    var draw=Read(recipe,"Illustration")as Delegate;var reply=Read(recipe,"Reaction")as Delegate;
                    var plate=draw?.Target;var painter=plate!=null?Read(plate,"<draw>P")as Delegate:null;
                    return "part "+Read(f,"Seed")+" "+Read(f,"Age")+" "+Read(f,"Progress")+" at "+Read(f,"Position")+" dir "+Read(f,"Forward")+
                     " via "+draw?.Method.Name+" "+reply?.Method.Name+" "+painter?.Method.Name;
                }
                var pieces=((System.Collections.IEnumerable)Read(runner,"Parts")).Cast<object>().Select(describe).ToArray();
                var echoes=(Read(visual,"echoes")as System.Collections.IEnumerable)?.Cast<object>().Select(e=>{
                  var pose=Read(e,"Pose");return ((Delegate)Read(e,"Pattern")).Method.Name+" at "+Read(pose,"At")+" working "+Read(pose,"Working")+" scale "+Read(pose,"Scale");}).ToArray();
                var canvas=Read(visual,"canvas");var rect=(Rect)Read(visual,"worldArea");
                var pts=(List<Vector2>)Read(canvas,"points");
                var stroked=(System.Collections.IList)Read(canvas,"strokes");
                var planeList=(System.Collections.IList)Read(canvas,"planes");
                Vector2 MapOf(Vector2 v)=>new Vector2(v.x/12f+rect.xMin,rect.yMax-v.y/12f);
                var extent=pts.Count==0?"":MapOf(new Vector2(pts.Min(pt=>pt.x),pts.Min(pt=>pt.y)))+"~"+MapOf(new Vector2(pts.Max(pt=>pt.x),pts.Max(pt=>pt.y)));
                var scene=Read(canvas,"scene");
                var viewPass=World.world.camera.GetComponent<Cultiway.Core.Visuals.Forms.FormNativeScenePass>();
                var brushInfo=scene==null?"no scene":"scene "+Read(scene,"published")+" space "+Read(scene,"space")+" at "+(Read(scene,"root")as Transform)?.position;
                string viewInfo=viewPass==null?"no pass":"pass "+viewPass.enabled+" vis "+Read(Read(viewPass,"effects"),"Count");
                if(scene!=null && Read(scene,"root") is Transform parent){
                    var c=World.world.camera;
                    var src=(System.Collections.IList)scene.GetType().GetField("sources",F).GetValue(null);
                    var view=Read(viewPass,"effects");
                    var smesh=Read(view,"batch");
                    var clip=smesh==null?"no mesh":"clip "+Read(smesh,"clipMin")+".."+Read(smesh,"clipMax");
                    viewInfo+=" seen "+src.Contains(scene)+"/"+src.Count+" layer "+parent.gameObject.layer+" mask "+c.cullingMask+" active "+parent.gameObject.activeInHierarchy+
                    " focus "+Read(Read(Cultiway.ModClass.I,"SubWorldManager"),"FocusedInstanceId")+" centre "+Read(canvas,"centre")+" world "+rect+
                    " visible "+Read(canvas,"visible")+" "+clip;
                }
                var msg=age.ToString("0.000")+" "+Read(ink,"LastSamples")+"/"+Read(ink,"LastMarks")+" skip "+Read(ink,"LastSkipped")+
                   brushInfo+" "+viewInfo+" canvas "+stroked.Count+" "+planeList.Count+" "+extent+" foot "+Read(cast,"Foot")+" "+string.Join(" ",pieces)+" echoes "+string.Join(",",echoes??Array.Empty<string>());
                File.AppendAllText(Path.Combine(dir,sample.id+".txt"),msg+"\n");
            }
