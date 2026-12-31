"""Restore the unchanged source GLB; Python 3.9+, no dependencies."""
from pathlib import Path
import hashlib,json,os,tempfile,struct

def restore(folder:Path):
    m=json.loads((folder/'manifest.json').read_text(encoding='utf-8'))
    out=folder/m['output']
    if out.exists():
        with out.open('rb') as stream: digest=hashlib.sha256(stream.read()).hexdigest()
        if out.stat().st_size!=m['bytes'] or digest!=m['sha256']:
            raise FileExistsError(f'{out.name} 已存在且内容不同，请先另存。')
        return out
    sha=hashlib.sha256();total=0
    fd,tname=tempfile.mkstemp(prefix='.restore-',suffix='.tmp',dir=folder)
    try:
        with os.fdopen(fd,'wb') as target:
            for i,p in enumerate(m['parts'],1):
                expected=f'parts/RedPlumBloomHigh.glb.{i:03d}'
                if p['file']!=expected: raise ValueError('分卷顺序错误')
                b=(folder/expected).read_bytes()
                if len(b)!=p['bytes'] or hashlib.sha256(b).hexdigest()!=p['sha256']:
                    raise ValueError(f'分卷损坏：{expected}')
                target.write(b);sha.update(b);total+=len(b)
            target.flush();os.fsync(target.fileno())
        if total!=m['bytes'] or sha.hexdigest()!=m['sha256']:raise ValueError('合并文件校验失败')
        with open(tname,'rb') as f:
            magic,version,length=struct.unpack('<4sII',f.read(12))
        if magic!=b'glTF' or version!=2 or length!=total:raise ValueError('GLB 文件头错误')
        # Exclusive publication protects modified existing files.
        os.link(tname,out)
        return out
    finally:
        Path(tname).unlink(missing_ok=True)

if __name__=='__main__':
    path=restore(Path(__file__).resolve().parent)
    print('恢复成功：',path.name)
