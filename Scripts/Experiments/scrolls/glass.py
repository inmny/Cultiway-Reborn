"""先立镜后反照。两个实人按自己的招式付费，同一份洞天原档分为连续、接触后、回锋中三次。"""
import sideclock,sys
from pathlib import Path
p=sideclock.p
def script(tag):
    if tag=='glass-start':
        src=sideclock.script('sideclock-origin').replace('scroll-room-start','scroll-looking-start')
        return src.replace('var owner=Adept(3,4);','var owner=Adept(3,2);').replace('var standby=parked.getHealth();','''
var contest=enemy.GetExtend();
if(!contest.HasCultisys<Xian>())contest.NewCultisys(Cultisyses.Xian);
contest.GetCultisys<Xian>().level=2;
contest.MarkCultiwayStatsDirty();
Grant(contest,-1,-1);
Focus(contest);
contest.SetPowerLevel(Cultisyses.Xian.PowerLevels[2]);
contest.GetCultisys<Xian>().wakan=5000;
foreach(var present in new[]{enemy,rider}){
 present.addTrait("super_health");present.setStatsDirty();present.updateStats();
 present.setHealth(present.getMaxHealth());
}
var standby=parked.getHealth();''')
    _,face,spell,kind,*options=tag.split('-')
    src=sideclock.script('sideclock-direct')
    src=src[:src.index('var battle=Read(space,"Battle")')]
    if spell=='swarm':
        src+='''
var manifests=(IDictionary)T("Combat.SkillV4.HeavenScrolls").GetField("All",F).GetValue(null);
var wing=manifests["metal"];
var student=enemy.GetExtend();
Learn(student,"v4.spirit_blade");
var next=(string)Call(wing,"Teach",student,2);
Check(next!=null,"未能授阵");
'''
    return (src.replace('scroll-room-start','scroll-looking-start')+
        (p.here/'glass.inc').read_text().replace('__FACE__',face).replace('__SPELL__',spell)
         .replace('__MODE__',kind).replace('__DELAY__',options[0] if options else '0')).replace('assault="v4.swarm"','assault=next')
def suite():
    for face,spell,modes in [
        ('return_mirror','fireball',('direct','caught','air','twice','direct-.55')),
        ('cold_mirror','spirit_blade',('direct','caught','air','twice','laid')),
        ('return_mirror','swarm',('direct','caught','twice')),
        ('cold_mirror','swarm',('direct','twice'))]:
        for mode in modes:yield '-'.join(('glass',face,spell,mode))

def report():
    import findings,json
    sheets=[];holds=[];direct={}
    words=dict(direct='连续',caught='接触',air='回锋中',twice='两次',laid='铺开后')
    for tag in suite():
        state=json.loads((p.out/(tag+'.log')).read_text())['result']['Result']
        assert 'error'not in state and state['age']>=5.37,tag
        key=(state['mirror'],state['assault'])
        name=p.catalog()['originals'][key[0]]['title']
        technique=p.catalog()['originals'].get(key[1],{}).get('title','双翼衔锋')
        mode=state['mode']
        if state['delay']>0:
            assert state['stopped']==0 and state['through']>0 and state['loss']==0,tag
        else:
            assert state['stopped']>0 and state['through']==0 and state['loss']>0,tag
            if mode=='direct':direct[key]=state
            base=direct[key]
            for attr in ('releases','stopped','paid','shotCost','loss','through','net','due'):
                assert base[attr]==state[attr],(tag,attr,base[attr],state[attr])
        if mode=='laid':assert state['snapshots'][0]['crossings']>0
        if 'swarm'in tag and mode!='direct':
            assert state['snapshots'][0]['returned']==4
        assert state['paid']==state['net'] and state['shotCost']==state['due'],tag
        assert state['mainLoss']==0 and state['frozen'] and not state['retained'],tag
        assert len(state['snapshots'])=={'direct':0,'twice':2}.get(mode,1)
        for save in state['snapshots']:
            assert save['frozen'] and save['found'] and min(save['pending'],save['flights'])>0,(tag,save)
            holds.append([name,technique,words[mode],round(save['age'],4),save['pending'],save['flights'],save['crossings'],
                          save.get('receipts',''),save.get('retired',''),save.get('returned',''),save.get('receivedAtLoad',''),save.get('interceptedAtLoad',''),
                          save['life'],save['guardLife'],save['ours'],save['theirs'],tag])
        injury=next((round(q['age'],4)for q in state['steps']if q['loss']or q['through']),'')
        if state['delay']==0:
            original=next(q['age']for q in base['steps']if q['loss'])
            assert abs(injury-original)<.042,(tag,injury,original)
        sheets.append([name,technique,words[mode]if not state['delay'] else'错时穿过',state['delay'],state['paid'],state['shotCost'],
            state['releases'],state['stopped'],state['loss'],state['through'],injury,state['retained'],state['mainLoss'],'停钟',tag])
    findings.export('洞天反照与落霜','镜术 来招 存点 延迟秒 立镜所耗 来招所耗 释放 拦下 来敌损血 立镜者损血 首次伤害秒 收场残留 主图损血 旁界 试场',sheets)
    findings.export('镜中回锋读回','镜术 来招 类型 时刻秒 该镜法体 读回的施放 地面人物记录 待收触点 退场阵位 折回法体 接回首拍释放 接回首拍拦截 来敌气血 立镜者气血 立镜者余力 来敌余力 试场',holds)
    print('回锋',len(sheets),'场，存读',len(holds),'次')
if __name__=='__main__':
    if sys.argv[1:]==['report']:report();sys.exit()
    p.record.script=script
    p.run(suite() if sys.argv[1:]==['suite']else sys.argv[1:]or ['glass-start','glass-return_mirror-fireball-direct'])
