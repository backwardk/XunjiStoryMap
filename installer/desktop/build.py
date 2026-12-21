"""从已核对的加载器底包和固定摘要的玩家 DLL 同时生成两种安装包。"""
from pathlib import Path
import struct
from hashlib import sha256
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED
import re, os, subprocess, io, argparse, json

src = Path(__file__).resolve().parent
SETUP = '393f53b24780d19790ec1404986182c2d28143c5423ceb263fc9f32c28551f9c'
BASE_DLL = '2805026edde44d5927e6b466049d685d7b22c2f43d1aeb48572a6d40c674a5f8'
DLL = re.search(r'const string Current = "([0-9A-F]{64})"', (src/'Files.cs').read_text(encoding='utf-8')).group(1).lower()
PLUGIN = 'BepInEx/plugins/XunjiStoryMap/Xunji.StoryMap.dll'
VERSION, GAME = re.search(r'ReleaseVersion = "(\d+\.\d+\.\d+)", Build = "(\d+)"',
                          (src/'Files.cs').read_text(encoding='utf-8')).groups()
PREFIX = f'XunjiStoryMap-v{VERSION}-Build{GAME}-'

def put(z, key, data):
    info = ZipInfo(key, (2026,12,21,0,0,0))
    info.compress_type = ZIP_DEFLATED
    info.create_system = 0
    z.writestr(info, data)

def digest(b):
    return sha256(b).hexdigest()

def book_icon():
    # 朱底展开的书页，多尺寸 Windows 图标。
    sizes = (16, 24, 32, 48, 64)
    index = struct.pack('<HHH', 0, 1, len(sizes))
    data = bytearray()
    for n in sizes:
        bmp = bytearray(struct.pack('<IiiHHIIiiII', 40, n, n*2, 1, 32, 0, n*n*4, 0, 0, 0, 0))
        for j in reversed(range(n)):
            for i in range(n):
                x,y=abs((i+.5)/n-.5),(j+.5)/n
                px=(36,51,150,255)
                if x>.46 or y<.04 or y>.96 or x+abs(y-.5)>.84:
                    px=(0,0,0,0)
                elif .024<x<.345 and .23+.6*(x-.27)**2<y<.707+.68*(x-.27)**2:
                    px=(211,240,255,255)
                elif .75+.5*(x-.27)**2<y<.79+.5*(x-.27)**2 and x<.35:
                    px=(167,202,235,255)
                bmp.extend(px)
        bmp.extend(bytes(((n+31)//32)*4*n))
        index+=struct.pack('<BBBBHHII', n,n,0,0,1,32,len(bmp),6+16*len(sizes)+len(data))
        data.extend(bmp)
    return index+data

def story_index(candidate):
    # 开发仓库从同一玩家件导出，公开源码重建时读仓库随附的已核定清单。
    generator = src.parent/'Get-StoryIndex.ps1'
    if generator.is_file():
        meta = json.loads(candidate.with_name('current.json').read_text(encoding='utf-8-sig'))
        if not meta.get('playerOnly') or meta['sha256'].lower() != DLL or str(meta['productBuild']) != GAME:
            raise ValueError('剧情清单缺少同版玩家件的构建记录')
        content = subprocess.check_output([
            'pwsh', '-NoLogo', '-NoProfile', '-NonInteractive', '-File', str(generator),
            '-Revision', str(int(meta['revision'])), '-ExpectedSha256', DLL.upper(),
            '-Build', GAME, '-Release', meta['release']
        ])
    else:
        content = (src.parents[1]/'剧情与人物覆盖清单.md').read_bytes()
    normalized = content.decode('utf-8-sig').replace('\r\n','\n').rstrip('\n')+'\n'
    index = normalized.encode('utf-8')
    if digest(index) != 'ed6c72bbd02d8190735eb94a59d7f3913f3ace8614c79bf69cbfeafdd6936f5c':
        raise ValueError('剧情清单与本版核定的题名和来路不符')
    return index

def build(base, out, candidate, fixture=False):
    if digest(base.read_bytes()) != SETUP:
        raise ValueError('需要原版 R496 Setup.zip')
    plugin = candidate.read_bytes()
    if digest(plugin) != DLL:
        raise ValueError('玩家 DLL 摘要与此版安装器不符')
    index = story_index(candidate)
    out.mkdir(parents=True, exist_ok=True)
    mem = io.BytesIO()
    with ZipFile(base) as original, ZipFile(mem,'w') as blob:
        put(blob,'docs/安装与卸载说明.md',(src/'使用说明.md').read_bytes())
        put(blob,'profiles.json',original.read('LoaderProfiles.json'))
        for k in original.namelist():
            if k.startswith(('loader/','payload/')):
                put(blob, 'files/'+k.split('/',1)[1],plugin if k=='payload/'+PLUGIN else original.read(k))
            if k.startswith('licenses/') or k=='LICENSE':
                put(blob, 'docs/'+k,original.read(k))
        if digest(original.read('payload/'+PLUGIN))!=BASE_DLL:
            raise ValueError('底包原插件摘要不符')
        license=original.read('LICENSE')
    resource = out/'embedded.zip'
    resource.write_bytes(mem.getvalue())
    sdk=next(x for x in reversed(subprocess.check_output(['dotnet','--list-sdks'],text=True).splitlines()) if x.startswith('8.'))
    version,loc=sdk.split(' [')
    csc=Path(loc.rstrip(']'))/version/'Roslyn/bincore/csc.dll'
    fx=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319'
    libs=['mscorlib','System','System.Core','System.Web.Extensions','System.Drawing','System.Windows.Forms','System.IO.Compression','System.IO.Compression.FileSystem','System.Xml']
    exe=out/(PREFIX+'Setup.exe')
    args=['dotnet',str(csc),'/nologo','/noconfig','/nostdlib+','/deterministic+','/platform:x64','/optimize+','/codepage:65001',
          '/warnaserror+','/nowarn:0649','/resource:'+str(resource)+',payload']+['/r:'+str(fx/(x+'.dll')) for x in libs]
    files=[str(src/n) for n in ['Files.cs','Inspect.cs','Operations.cs','Window.cs','Landscape.cs']]
    icon=out/'book.ico'
    icon.write_bytes(book_icon())
    subprocess.run(args+['/target:winexe','/win32icon:'+str(icon),'/out:'+str(exe)]+files,check=True)
    icon.unlink()
    if fixture:
        subprocess.run([a for a in args if not a.startswith('/resource:')]+['/r:'+str(exe),'/out:'+str(out/'TestPublished.exe'),str(src/'Checks.cs')],check=True)
        subprocess.run(args+['/define:FIXTURE','/main:Checks','/out:'+str(out/'Checks.exe')]+files+[str(src/'Checks.cs')],check=True)
    with ZipFile(out/(PREFIX+'Setup.zip'),'w') as z:
        put(z,exe.name,exe.read_bytes())
        put(z,'寻迹江湖.cmd',('@echo off\r\nsetlocal\r\n"%~dp0'+exe.name+'"\r\n').encode('ascii'))
        put(z,'安装与卸载说明.md',(src/'使用说明.md').read_bytes())
        with ZipFile(base) as orig:
            put(z,'剧情与人物覆盖清单.md',index)
            for k in ['LICENSE','参考与致谢.md']:
                put(z,k,orig.read(k))
    with ZipFile(out/(PREFIX+'Plugin.zip'),'w') as z:
        put(z,'README.md',(src/'管理器.md').read_bytes())
        put(z,'LICENSE',license)
        put(z,PLUGIN,plugin)
    assets=[exe, out/(PREFIX+'Setup.zip'), out/(PREFIX+'Plugin.zip')]
    (out/'SHA256SUMS.txt').write_text(''.join(digest(p.read_bytes())+'  '+p.name+'\n' for p in assets),encoding='ascii',newline='\n')
    print((out/'SHA256SUMS.txt').read_text())
    resource.unlink()

if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('base',type=Path)
    p.add_argument('out',type=Path)
    p.add_argument('--plugin',type=Path,required=True)
    p.add_argument('--test',action='store_true')
    a=p.parse_args()
    build(a.base.resolve(),a.out.resolve(),a.plugin.resolve(),a.test)
