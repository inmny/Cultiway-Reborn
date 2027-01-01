"""向一个新目录导出与在线页相同的实录。本机打开时直接读影片，不需要本地服务。"""
from pathlib import Path
import argparse,json,shutil,subprocess
from gallery import collect
from films import folder,overview,read

def export(where):
    catalogue,files=collect({stage for stage,_ in overview().values()})
    fights=read(folder/'fights/upload.json')
    reels=read(folder/'library/upload.json')
    for film in ('tiers.mp4','affixes.mp4'):
        if film in reels['files']:files[film]=reels['files'][film]
    report=folder/'validation.json'
    if not report.exists():
        raise FileNotFoundError('先运行 validation.py')
    where.mkdir(parents=True)
    for name,assets,source in [('同机位',files,folder/'library/index.html'),
                               ('自主斗法',fights['files'],Path(fights['file_path']))]:
        room=where/name
        room.mkdir()
        page=source.read_text()
        if name=='同机位':
            i=page.index('const data=')+len('const data=')
            j=page.index(', ids=',i)
            data=json.dumps(catalogue,ensure_ascii=False,separators=(',',':')).replace('</','<\\/')
            page=page[:i]+data+page[j:]
            assets['index.csv']=str(folder/'index.csv')
        for leaf,origin in assets.items():
            assert Path(leaf).name==leaf and not (room/leaf).exists()
            shutil.copy2(origin,room/leaf)
            assert (room/leaf).stat().st_size==Path(origin).stat().st_size>0
        subprocess.run(['node','--check','-'],input=page.split('<script>')[1].split('</script>')[0].encode(),check=True)
        (room/'index.html').write_text(page)
        print(str(room),len(list(room.glob('*.mp4'))),'部')
    shutil.copy2(report,where/'实机验证.json')
    shutil.copy2(folder/'index.csv',where/'招名对照.csv')
    shutil.copy2(folder/'growth.csv',where/'各境修习.csv')

if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('destination',type=Path)
    export(p.parse_args().destination)
