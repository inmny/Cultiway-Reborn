"""核对旧法体和共用笔画是否在同一批提交。"""
import appendix as a,sys
def take(tag):
    s=a.testbed(tag)
    insert='            if (foldSail && cast.Facts.Count'
    assert insert in s
    s=s.replace("camera.Render();RenderTexture.active=buffer;", """camera.Render();
   var seen=camera.GetComponent<Cultiway.Core.Visuals.Forms.FormNativeScenePass>();
   if(seen!=null){
      var fx=Read(seen,"effects");var mesh=Read(fx,"batch");
      File.AppendAllText(Path.Combine(dir,"screen.txt"),path+" "+seen.enabled+" "+Read(fx,"Count")+" "+(mesh==null?"":Read(mesh,"Near")+".."+Read(mesh,"Far"))+" "+camera.transform.position+"\\n");
   }
   RenderTexture.active=buffer;""")
    return s.replace(insert,(a.here/'look.inc').read_text()+'\n'+insert)
a.p.record.script=take
a.p.run(sys.argv[1:]or['probe-tile-2-11-13-20'])
