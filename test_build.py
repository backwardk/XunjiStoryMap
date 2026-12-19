"""使用合成小样，不读取真实存档，也不启动游戏。"""
import json
import struct
import unittest

from build import ROOT, check, digest, fill, local, lookup


def record(key, value):
    def field(text):
        buf = text.encode()
        return struct.pack('<I', len(buf)) + buf + bytes(-len(buf) % 4)
    return field('Story/' + key) + field(value)


class SourceTests(unittest.TestCase):
    def test_key_language_trim_and_escape(self):
        text = '一叶"舟"\r\n过江'
        pin = digest(text.encode())
        buf = record('sample', 'other') + record('sample', ' ' + text + ' ')
        values = lookup(buf, {('sample', pin)})
        template = '{"line":"@@LOM:sample:' + pin + '@@"}'
        self.assertEqual(json.loads(fill('data.json', template, values))['line'], text)
        with self.assertRaises(ValueError):
            fill('x.cs', template, values)

    def test_wrong_key_or_changed_text(self):
        buf = record('a', '小舟') + record('b', '渡口')
        with self.assertRaises(ValueError):
            lookup(buf, {('a', digest('渡口'.encode()))})
        with self.assertRaises(ValueError):
            lookup(buf[:-6], {('b', digest('渡口'.encode()))})

    def test_fragments(self):
        text = '甲：「山中一夜雨，城里半江灯。」'
        buf = record('line', text)
        part = text[3:-2]
        ref = f'line~3~{len(part)}'
        pin = digest(part.encode())
        values = lookup(buf, {(ref, pin)})
        self.assertEqual(fill('page.cs', f'@@LOM:{ref}:{pin}@@', values), part.encode())
        with self.assertRaises(ValueError):
            lookup(buf, {('line~2~' + str(len(part)), pin)})
        with self.assertRaises(ValueError):
            lookup(buf, {('line~3~900', digest(text[3:].encode()))})

    def test_integrity(self):
        with self.assertRaises(ValueError):
            check(b'bad', digest(b'expected'), 'test')
        with self.assertRaises(ValueError):
            fill('data.json', '"@@LOM:broken@@"', {})
        with self.assertRaises(ValueError):
            local(ROOT, '../other')

    def test_portable_release(self):
        import xml.etree.ElementTree as ET
        props = ET.parse(ROOT / 'Xunji.StoryMap.csproj').getroot().find('PropertyGroup')
        self.assertEqual(props.findtext('Deterministic'), 'true')
        self.assertEqual(props.findtext('DebugType'), 'none')
        self.assertEqual(props.findtext('DebugSymbols'), 'false')
        self.assertEqual(props.findtext('IncludeSourceRevisionInInformationalVersion'), 'false')

    def test_source_inventory(self):
        import xml.etree.ElementTree as ET
        project = ET.parse(ROOT / 'Xunji.StoryMap.csproj')
        for item in project.findall('.//Compile'):
            path = item.get('Include')
            if path.startswith('generated/'):
                path = 'templates/' + path.removeprefix('generated/') + '.in'
            self.assertTrue(local(ROOT, path).is_file(), path)
        spec = json.loads((ROOT / 'inputs.json').read_bytes())
        for name in spec['outputs']:
            self.assertTrue(local(ROOT / 'templates', name + '.in').is_file())
        self.assertEqual(len(project.findall('.//EmbeddedResource')), 8)


if __name__ == '__main__':
    unittest.main()
