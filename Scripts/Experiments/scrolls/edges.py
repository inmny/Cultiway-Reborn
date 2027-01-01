"""逐镜抽看相机上下边缘的动态像素，找疑似出框的时段。只统计原帧，不改图。"""
from pathlib import Path
from PIL import Image,ImageChops
from multiprocessing import get_context
import functools,sys,os
import reel,film

root=reel.p.out
def inspect(work):
    mode,d,r=work
    first=None;peak=[(0,-1)]*4
    n=r['frameNo']-r['start']
    for f,im in film.frames(d,r['start'],r['frameNo'],max(4,n//24)):
        w,h=im.size
        strips=[im.crop(region) for region in ((9,0,w-9,2),(9,h-2,w-9,h),(0,8,2,h-8),(w-2,8,w,h-8))]
        if first is None:first=strips;continue
        for i,(a,b) in enumerate(zip(strips,first)):
            diff=ImageChops.difference(a,b)
            rgb=diff.histogram()
            g=sum(rgb[45:256])+sum(rgb[256+45:512])+sum(rgb[512+45:])
            if g>peak[i][0]:peak[i]=(g,f)
    return [mode,d.name,r.get("sample"),r.get("title"),r.get("school"),r.get('slot'),r['tier'],r.get('scale'),peak]
def main():
    out=root/('crop-'+sys.argv[1]+'.json')
    import json
    keys=set(reel.audit.takes.archive(sys.argv[2])) if len(sys.argv)>2 else None
    clips=[(mode,d,row)for mode,shots in reel.collect().items() for d,row in shots.values() if not keys or row.get('school')in keys]
    if sys.argv[1]=='editions':
        import editions
        clips=[('lesson',d,row)for d,row in editions.issued().values()if not keys or row['school']in keys]
    print(len(clips))
    with get_context("fork").Pool(5)as pool:
        data=list(pool.imap_unordered(inspect,clips,chunksize=8))
    data.sort(key=lambda r:max(r[-1])[0],reverse=True)
    out.write_text(json.dumps(data,ensure_ascii=False))
    for row in data[:17]:print(*row[:5],max(row[-1]))
    print('>=15/45/120',*(sum(max(r[-1])[0]>=n for r in data) for n in (15,45,120)))
if __name__=='__main__':main()
