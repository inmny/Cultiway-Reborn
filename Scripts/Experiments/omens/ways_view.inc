var dir=System.IO.Path.Combine(Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT"),Guid.NewGuid().ToString());
System.IO.Directory.CreateDirectory(dir);

// 卷册截图统一实际窗口大小。先让原版重新排版，避免用后期缩放扭曲小字。
int previousWidth=UnityEngine.Screen.width,previousHeight=UnityEngine.Screen.height;
void FinishPage(){
 ScrollWindow.hideAllEvent(false);ControllableUnit.clear(false);
 UnityEngine.Screen.SetResolution(previousWidth,previousHeight,false);
}
var info=typeof(Cultiway.UI.WindowNewCreatureInfo);
Config.ui_main_hidden=false;
var shown=new List<string>();
var buttons=new List<string>();
var whoPage=T("UI.CreatureInfoPages.WayPage");
async Task<Component> OpenPage(Actor person,bool control){
 Config.paused=true;
 UnityEngine.Screen.SetResolution(1280,720,false);await Frames(9);
 ControllableUnit.clear(false);
 if(control)ControllableUnit.setControllableCreature(person);
 SelectedUnit.select(person);Cultiway.UI.WindowNewCreatureInfo.Show();
 await Frames(42);
 info.GetMethod("VisitChapter",F).Invoke(null,new object[]{"WayPage",null});
 await Frames(23);
 return UnityEngine.Object.FindObjectsOfType(whoPage).Cast<Component>().Single(p=>p.gameObject.activeInHierarchy);
}
async Task Shot(Component page,string name){
 await Frames(20);foreach(var popup in UnityEngine.Object.FindObjectsOfType<AchievementPopup>())popup.forceHide();
 Tooltip.hideTooltipNow();await Frames(3);
 string content=string.Join(" / ",page.GetComponentsInChildren<UnityEngine.UI.Text>().Select(r=>r.text));
 Check(!content.Contains("Cultiway."),"未翻译 "+name+" "+content);
 System.IO.File.AppendAllText(dir+"/pages.txt",name+"  "+content+"\n");
 shown.Add(name);Screen.Capture(dir+"/"+name+".png");await Frames(4);
}
void Click(Component root,string name){
 var button=root.GetComponentsInChildren<UnityEngine.UI.Button>().FirstOrDefault(x=>x.gameObject.name==name&&x.interactable);
 Check(button!=null,"找不到按钮 "+name+" "+string.Join("|",root.GetComponentsInChildren<UnityEngine.UI.Button>().Select(x=>x.gameObject.name)));
 buttons.Add(name);button.onClick.Invoke();
}
async Task Pick(string value){
 await Frames(10);
 var options=UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Button>().Where(x=>x.gameObject.activeInHierarchy&&x.name.StartsWith("Option")).ToArray();
 var option=options.FirstOrDefault(b=>b.GetComponentInChildren<UnityEngine.UI.Text>()?.text==value);
 Check(option!=null,"未列出 "+value+" "+string.Join("|",options.Select(b=>b.GetComponentInChildren<UnityEngine.UI.Text>()?.text)));
 option.onClick.Invoke();await Frames(9);
}
