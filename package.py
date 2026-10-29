"""Package a published Windows build and its dependency licenses (Python 3 stdlib)."""
import json
import shutil
import sys
import urllib.request
import xml.etree.ElementTree as ET
import zipfile
from pathlib import Path

root = Path(__file__).resolve().parent
version = ET.parse(root / 'src/HardwareLens/HardwareLens.csproj').findtext('.//Version')
portable = root / 'artifacts' / ('portable-' + version)
if not portable.exists():
    portable = root / 'artifacts' / 'portable'
assets = json.loads((root / 'src/HardwareLens/obj/project.assets.json').read_text(encoding='utf-8'))
package_roots = [Path(p) for p in assets['packageFolders']]
licenses = portable / 'licenses'
licenses.mkdir(exist_ok=True)
index = ['# Distributed dependency licenses\n']
for name, info in assets['libraries'].items():
    if info['type'] != 'package':
        continue
    directory = next((base / info['path'] for base in package_roots if (base / info['path']).exists()), None)
    if directory is None:
        raise RuntimeError('Missing package: ' + name)
    target = licenses / name.replace('/', '-')
    target.mkdir(exist_ok=True)
    nuspec = next(directory.glob('*.nuspec'))
    shutil.copy2(nuspec, target / nuspec.name)
    meta = ET.parse(nuspec).getroot()
    ns = {'n': meta.tag.split('}')[0].lstrip('{')}
    license_node = meta.find('n:metadata/n:license', ns)
    license_text = license_node.text if license_node is not None else 'See package notices'
    index.append(f'- {name}: {license_text}\n')
    repository = meta.find('n:metadata/n:repository', ns)
    if repository is not None:
        index.append(f"  Source: {repository.attrib.get('url', '')}; commit {repository.attrib.get('commit', 'see repository')}\n")
    found = False
    for file in directory.rglob('*'):
        if file.is_file() and any(word in file.name.lower() for word in ['license', 'copyright', 'third-party', 'thirdparty', 'notice']):
            relative = file.relative_to(directory)
            (target / relative).parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(file, target / relative)
            found = True
    if license_node is not None and license_node.attrib.get('type') == 'expression':
        url = 'https://licenses.nuget.org/' + license_text
        with urllib.request.urlopen(url, timeout=30) as response:
            (target / 'LICENSE.txt').write_bytes(response.read())
    elif license_node is not None and license_node.attrib.get('type') == 'file':
        source = directory / license_text
        if not source.is_file():
            raise RuntimeError('Missing declared license for ' + name)
        shutil.copy2(source, target / source.name)
    elif not found:
        legacy_url = meta.find('n:metadata/n:licenseUrl', ns)
        if legacy_url is None or not legacy_url.text:
            raise RuntimeError('No license found for ' + name)
        with urllib.request.urlopen(legacy_url.text, timeout=30) as response:
            (target / 'LICENSE-upstream.txt').write_bytes(response.read())
        index.append(f'  License URL: {legacy_url.text}\n')

commit = '3d331e3370efb858411f19511373eff65a218701'
for filename in ['LICENSE', 'THIRD-PARTY-NOTICES.txt']:
    url = f'https://raw.githubusercontent.com/LibreHardwareMonitor/LibreHardwareMonitor/{commit}/{filename}'
    with urllib.request.urlopen(url, timeout=30) as response:
        (licenses / ('LibreHardwareMonitor-' + filename)).write_bytes(response.read())
(licenses / 'README.md').write_text(''.join(index), encoding='utf-8')
for filename in ['README.md', 'LICENSE', 'THIRD-PARTY-NOTICES.md']:
    shutil.copy2(root / filename, portable / filename)
out = Path(sys.argv[1]).resolve()
out.mkdir(parents=True, exist_ok=True)
archive = out / f'HardwareLens-{version}-portable-win-x64.zip'
with zipfile.ZipFile(archive, 'w', zipfile.ZIP_DEFLATED, compresslevel=6) as z:
    for file in portable.rglob('*'):
        if file.is_file() and file.suffix != '.pdb' and file.name!='portable.flag' and file.relative_to(portable).parts[0]!='Data':
            z.write(file, Path('HardwareLens') / file.relative_to(portable))
    z.writestr('HardwareLens/portable.flag','Hardware Lens Portable Profile\n')
print(f'Packaged {archive.name}: {archive.stat().st_size:,} bytes')
