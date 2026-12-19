"""使用玩家本机的原版游戏和加载器重建寻迹江湖。只生成当前项目内的构建文件。"""
import argparse
import hashlib
import json
from pathlib import Path
import re
import subprocess

ROOT = Path(__file__).resolve().parent
MARK = re.compile(r'@@LOM:([A-Za-z0-9_]+(?:~[0-9]{1,5}~[1-9][0-9]{0,4})?):([a-f0-9]{64})@@')


def digest(data):
    return hashlib.sha256(data).hexdigest()


def check(data, expected, name):
    if digest(data) != expected.lower():
        raise ValueError(f'{name} 内容与本次构建不符')


def local(parent, name):
    path = (parent / name).resolve()
    if not path.is_relative_to(parent.resolve()) or path == parent.resolve():
        raise ValueError(f'越界路径 {name}')
    return path


def text_pairs(buf):
    """从已核版本的 level0 包读取四字节对齐、带长度前缀的剧情键值。"""
    import struct
    for hit in re.finditer(b'Story/', buf):
        start = hit.start()
        if start < 4 or start % 4:
            continue
        n = struct.unpack_from('<I', buf, start - 4)[0]
        if not 7 <= n <= 255:
            continue
        pos = (start + n + 3) & ~3
        if pos + 4 > len(buf):
            continue
        size = struct.unpack_from('<I', buf, pos)[0]
        if not 0 < size <= 65536 or pos + 4 + size > len(buf):
            continue
        try:
            yield buf[start + 6:start + n].decode('ascii'), buf[pos + 4:pos + 4 + size].decode('utf8')
        except UnicodeDecodeError:
            continue


def lookup(buf, needed):
    result = {}
    keys = {}
    for ref, _ in needed:
        key, *part = ref.split('~')
        keys.setdefault(key, {})[ref] = tuple(map(int, part))
    for key, value in text_pairs(buf):
        for ref, part in keys.get(key, {}).items():
            if part:
                start, size = part
                if start + size > len(value):
                    continue
                variants = (value[start:start + size],)
            else:
                variants = (value, value.strip())
            for variant in variants:
                pair = ref, digest(variant.encode())
                if pair in needed:
                    result[pair] = variant
    missing = needed - result.keys()
    if missing:
        raise ValueError(f'缺少匹配的原文 {sorted(missing)[0][0]}，共 {len(missing)} 项')
    return result


def fill(name, template, values):
    def replace(m):
        value = values[m.groups()]
        if name.endswith('.cs'):
            if any(c in value for c in '"\\{}\n\r\0'):
                raise ValueError('不支持的源码字面量 ' + m[1])
            return value
        return json.dumps(value, ensure_ascii=False)[1:-1]

    result = MARK.sub(replace, template)
    if '@@LOM:' in result:
        raise ValueError('无法识别文本标记 ' + name)
    if name.endswith('.json'):
        json.loads(result)
    return result.encode()


def prepare(game, core, spec, development=False):
    data = game / 'Mortal_Data'
    for name, pin in spec['loader'].items():
        check(local(core, name).read_bytes(), pin, name)
    for dll in (data / 'Managed').glob('UnityEngine.*.dll'):
        if 'Managed/' + dll.name not in spec['game']:
            raise ValueError('未核定的 Unity 引用 ' + dll.name)
    level = None
    for name, pin in spec['game'].items():
        path = local(data, name)
        if name == 'level0':
            level = path.read_bytes()
            check(level, pin, name)
        else:
            with path.open('rb') as stream:
                if hashlib.file_digest(stream, 'sha256').hexdigest() != pin.lower():
                    raise ValueError('游戏文件与目标版本不符 ' + name)
    if level is None:
        raise ValueError('缺少 level0 版本校验')
    inputs = {name: local(ROOT / 'templates', name + '.in').read_text('utf-8')
              for name in spec['outputs']}
    values = lookup(level, {pair for text in inputs.values() for pair in MARK.findall(text)})
    outputs = {}
    for name, template in inputs.items():
        result = fill(name, template, values)
        if not development:
            check(result, spec['outputs'][name], name)
        outputs[local(ROOT, 'generated/' + name)] = result
    # 所有模板校验完毕才写文件。每次均重新生成，拒绝沿用旧文本。
    for path, content in outputs.items():
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(content)
    print(f'本机文本匹配 {len(values)} 项，生成 {len(outputs)} 份输入', flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--game', type=Path, required=True, help='含 Mortal_Data 的游戏目录')
    parser.add_argument('--core', type=Path, required=True, help='BepInEx/core 目录')
    parser.add_argument('--offline', action='store_true', help='只用本地 NuGet 缓存')
    parser.add_argument('--development', action='store_true', help='允许修改模板，不可作发布核验')
    args = parser.parse_args()
    spec = json.loads((ROOT / 'inputs.json').read_bytes())
    game, core = args.game.resolve(), args.core.resolve()
    for path in (game, core):
        if ROOT.is_relative_to(path) or path.is_relative_to(ROOT):
            raise ValueError('源码、游戏与加载器目录须分开')
    print(f"Build {spec['build']} / {spec['release']} / R{spec['revision']}", flush=True)
    if args.development:
        print('开发构建，已跳过模板输出比对', flush=True)
    prepare(game, core, spec, args.development)
    cmd = ['dotnet', 'build', 'Xunji.StoryMap.csproj', '-c', 'Release', '-nr:false',
           '-p:GameDir=' + game.as_posix(), '-p:LoaderCore=' + core.as_posix()]
    if args.offline:
        cache = ROOT / 'obj' / 'empty-feed'
        cache.mkdir(parents=True, exist_ok=True)
        cmd.extend(['-p:RestoreSources=' + cache.as_posix(), '-p:NuGetAudit=false'])
    subprocess.run(cmd, cwd=ROOT, check=True)
    dll = ROOT / 'bin/Release/net48/Xunji.StoryMap.dll'
    print('本机 DLL SHA256', digest(dll.read_bytes()))


if __name__ == '__main__':
    main()
