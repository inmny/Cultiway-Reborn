"""把规划中的招式逐条和实机登记、逐招影片、真实接招及同境变招对应。"""
from pathlib import Path
import json, csv, argparse, subprocess
from concurrent.futures import ThreadPoolExecutor
from films import folder, out, read
from plan import compare
from arms import index, melee

def checkvideo(file):
    proof=read(file)
    movie=out/proof['video']
    probe=subprocess.check_output(['ffprobe','-v','error','-select_streams','v:0','-show_entries',
        'stream=nb_frames,r_frame_rate','-of','json',str(movie)])
    sample=json.loads(probe)['streams'][0]
    assert sample['r_frame_rate']=='20/1' and int(sample['nb_frames'])==proof['frames'],movie
    clips=proof['clips']
    assert proof['frames']==max(r['frameNo']-r['start']for r in clips)
    for trial in clips:
        assert trial['ended'] and trial['frameNo']>trial['start'],(movie,trial['slot'])
        assert trial.get('accepted') or any('Released' in e['action']for e in trial['marks']),(movie,trial['slot'])
    return len(clips)

def record(library,inventory):
    videos=[]
    summary=[]
    for leaf in inventory:
        k=leaf['school']
        review=library['volumes'][k]
        def film(mode):
            file=out/(k+'-'+mode+'.json')
            videos.append(file)
            listing=read(file)
            assert listing['key']==k and listing['great']==leaf['giant'],(k,listing['great'])
            return listing['clips']
        reel=film('basis')
        assert [item['id'] for item in reel]==list(leaf['skills'].values()),k
        for item in reel:
            assert item['basis']==item['slot']==item['id'],(k,item['slot'])
        tier=film('tier')
        if len(review['keys'])==10:tier+=film('upper')
        assert [shot['tier']for shot in tier]==list(range(len(review['keys']))),k
        assert tier[-1]['id']==leaf['signature'] and any('接续受理' in e['action']for e in tier[-1]['marks']),k
        mix=film('mix')
        assert len(mix)==len({item['id']for item in mix})==6 and len({(r['tier'],r['basis'])for r in mix})==1,k
        routes=film('forms')
        if k in melee:
            required=[v['key']for v in review['joins'][:2]]
            assert all(any('接续受理'in m['action']for m in take['marks'])for take in routes),k
        else:required=[v['id']for v in review['forms']if v['extra']]
        assert [entry['id'] for entry in routes]==required,(k,required)
        summary.append(dict(school=k,originals=len(reel),planned=len(leaf['requests']),signature=tier[-1]['title'],
                            tiers=len(tier),variants=len(mix),routes=len(routes)))
    return videos,summary

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('--videos',action='store_true')
    parser.add_argument('--former',type=Path,help='第五卷已登记的原术清单，用以核对旧术名称及身份')
    args=parser.parse_args()
    catalog=index(folder)
    assert not catalog['issues'],catalog['issues']
    inventory=list(compare(catalog))
    by_code={k for leaf in inventory for k in leaf['skills'].values()}
    for key in by_code:
        note=catalog['originals'][key]['note']
        assert note and not note.startswith('Cultiway.'),('缺少用途',key)
    totals=dict(schools=len(inventory),planned=sum(len(t['requests'])for t in inventory),originals=len(by_code),
        entries=sum(len(t['skills']) for t in inventory),major=len({t['signature']for t in inventory}))
    if args.former:
        old={r['key']:r['name']for r in read(args.former)}
        for code,title in old.items():assert catalog['originals'][code]['title']==title,(title,code)
        totals.update(earlierSpells=len(old),addedSpells=len({code for code in by_code if code.startswith('v4.')} - old.keys()))
    if args.videos:
        videos,schools=record(catalog,inventory)
        with ThreadPoolExecutor(6) as pool:
            totals.update(videos=len(videos),films=sum(pool.map(checkvideo,videos)))
        (folder/'takes.json').write_text(json.dumps(schools,ensure_ascii=False,indent=2))
    with (folder/'index.csv').open('w',encoding='utf-8-sig') as f:
        columns=csv.writer(f)
        columns.writerow(['阶段','道统','原规划用途','游戏招名','原术编号','代表巨相','对比录像'])
        for row in inventory:
            intended={code:purpose for purpose,_,code in row['requests']}
            for name,code in row['skills'].items():
                columns.writerow([row['phase'],row['who'],intended.get(code,'补充'),name,code,row['giant'],row['school']+'-basis.mp4'])
    print(totals)
if __name__=='__main__':main()
