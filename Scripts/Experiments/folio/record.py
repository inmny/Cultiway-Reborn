"""在独立实机里按卷录制，读取正式登记和回执。"""
from pathlib import Path
import json,os,shutil,sys,subprocess
here=Path(__file__).resolve().parent
root=here.parents[2]
out=root/'artifacts/folio'
out.mkdir(parents=True,exist_ok=True)
omens=here.parent/'omens'
sys.path.insert(0,str(omens))
import verify
from movies import knight,academy,screen,holy,workshop,living,trade,beast

def head(template='show'):
    key='dao_'+template
    text=verify.script(key)
    old=(omens/(key+'.script')).read_text().strip()
    return text[:text.index(old)],old

def script(tag):
    if tag=="ranges":
        setup,body=head("custody")
        return setup+body.replace('ordering["time"]','ordering["mind"]')
    if tag=="formations":
        return verify.script("dao_threads").replace('var compiled=((Array)Read(line,"designs")).GetValue(4);',
            'var forms=(Array)Read(line,"designs"); var compiled=forms.GetValue(forms.Length-1);')
    if tag=="brushes":
        origin=verify.script("arts_threads")
        return origin[:origin.index("var cues=T(")]+(here/"brushes.script").read_text()
    setup,old=head()
    if tag in ("returning","steel","knaves","riders","corps"):
        setup=knight(setup)+(here/"lab.inc").read_text().replace("EquipSchool(owner,path);","")
    if tag in ("runes","familiar","disperse","pupil","bells","citadel","enrol"):
        from books import books
        setup=setup[:setup.index('string[] elements=')]+'string[] elements='+json.dumps(books[11].split()).replace('[','{').replace(']','}')+';\n'+setup[setup.index('object LineAt('):]
        setup=academy(setup)+(here/"lab.inc").read_text().replace("EquipSchool(owner,path);","")
    if tag in ("wing","molt","raptor","pack","litter"):setup=beast(setup)+(here/"lab.inc").read_text().replace("EquipSchool(owner,path);","")
    if tag in ("bonds","clause","veins","forecast"):setup+=trade(omens)+(here/"lab.inc").read_text()
    if tag in ("table","grove","brood"):setup+=living(omens)+(here/"lab.inc").read_text()
    if tag in ("workbench","treatment","manuscripts","disarm"):setup+=workshop(omens)+(here/"lab.inc").read_text()
    if tag in ("board","inscription","ferry"):setup+=(here/"students.inc").read_text()+(here/"give.inc").read_text()
    if tag=='apprentice':setup+=(omens/'lineage.inc').read_text()
    if tag in ('incense','reborn'):setup=holy(setup,omens).replace('"metal","wood"','"vow","altar"')
    if tag.startswith(("scene-","ledger-","duel-","study-")):
        from trials import trial
        setup,body=trial(tag,setup,old,omens,out)
    elif tag.startswith('b') and '-' in tag:setup,body=screen(tag,setup,old,omens,out)
    else:body=(here/(tag+'.script')).read_text()
    src=setup+(here/'common.inc').read_text()+'\ntry{\n'+body+'\n}catch(Exception detail){return new{error=detail.ToString()};}'
    return (src.replace('1280,720','960,540').replace('EncodeToPNG(shot)','EncodeToJPG(shot,96)')
      .replace('bytes.Length>24000','bytes.Length>2500').replace('ToString("D5")+".png"','ToString("D5")+".jpg"'))

archive_media=None
def run(tag,timeout=600):
    target=out/tag
    file=out/(tag+'.script')
    file.write_text(script(tag))
    log=out/(tag+'.log')
    print(tag,flush=True)
    # 默认仍走本工作树的主试场。多路录像只按调用方明确指定的独立游戏名分流。
    instance=os.environ.get('CULTIWAY_FILM_INSTANCE')
    lane=['--name',instance] if instance else []
    with log.open('w') as f:
        result=subprocess.run([sys.executable,'.agents/skills/develop/scripts/dev.py',*lane,'run',str(file),'--timeout',str(timeout)],cwd=root,stdout=f,stderr=subprocess.STDOUT)
    x=json.loads(log.read_text())
    if result.returncode:
        try:
            detail=json.loads(x['error'])
            errors=[(e['Line'],e['Message'])for e in detail.get('Diagnostics',[])if e['Severity']=='error']
            if not errors:errors=detail.get('Error') or detail
        except Exception:errors=str(x)[:390]
        raise RuntimeError(str(errors)[:1400])
    data=x['result']['Result']
    if isinstance(data,dict) and data.get('dir'):
        src=Path(data.pop('dir'))
        # 同名补拍抛错时保留失败现场的诊断，不能把半段录像塞到已经验过的回执下。
        if 'error' in data and archive_media:
            problem=out/'interrupted'/tag/src.name
            problem.mkdir(exist_ok=True,parents=True)
            for entry in [file,log,*src.glob('*.txt'),*src.glob('*.json')]:
                if entry.is_file():shutil.copyfile(entry,problem/entry.name)
            raise RuntimeError(str(data)[:1400])
        target.mkdir(exist_ok=True)
        if archive_media:archive_media(src,target)
        # 完整写入视频或帧序列后才替换回执，另一条录制线不会读到半份记录。
        import tempfile
        with tempfile.TemporaryDirectory(dir=target)as interim:
            for f in sorted(src.iterdir(),key=lambda f:(f.suffix!='.jpg',f.name in ('proof.json','duel.json'))):
                if f.suffix not in ('.json','.jpg','.txt'):continue
                if f.suffix=='.jpg':
                    shutil.copyfile(f,target/f.name)
                    continue
                pending=Path(interim)/f.name
                shutil.copyfile(f,pending)
                pending.replace(target/f.name)
    print(str(data)[:760],flush=True)
    if isinstance(data,dict) and 'error' in data:raise RuntimeError(str(data)[:1400])
    return data

if __name__=='__main__':
    for tag in sys.argv[1:]:run(tag)
