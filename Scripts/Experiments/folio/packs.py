"""每门一包。视频已经压缩，沿用原数据，浏览时按文件位置截取单部，下载则得到这一整门。"""
from pathlib import Path
from zipfile import ZipFile, ZIP_STORED
def assemble(folder,assets,data):
    for key,entry in data.items():
        output=folder/(key+'.zip')
        with ZipFile(output,'w',compression=ZIP_STORED) as archive:
            for item in entry['shelf'].values():
                for field in ('video','proof'):
                    name=item[field]
                    local=Path(assets.pop(name))
                    archive.write(local,name)
                    info=archive.getinfo(name)
                    assert not info.extra and info.file_size==info.compress_size and name.isascii()
                    item[field+'At']=[info.header_offset+30+len(name),info.file_size]
        with ZipFile(output) as archive:
            assert archive.testzip() is None,key
        assets[output.name]=str(output)
        entry['package']=output.name
