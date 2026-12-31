"""Package only reviewed plugin payloads; never include user data or host binaries."""
from pathlib import Path
import hashlib
import json
import xml.etree.ElementTree as ET
import zipfile

root = Path(__file__).resolve().parents[1]
release = root / 'MarketLedger/bin/Release'
artifacts = root / 'artifacts'
artifacts.mkdir(exist_ok=True)
manifest = json.loads((release / 'MarketLedger.json').read_text(encoding='utf-8-sig'))
source = json.loads((root / 'MarketLedger/MarketLedger.json').read_text(encoding='utf-8-sig'))
version = ET.parse(root / 'MarketLedger/MarketLedger.csproj').findtext('./PropertyGroup/Version')
assert version and manifest['AssemblyVersion'] == version and manifest['Name'] == 'Gil Ledger'
assert manifest['InternalName'] == source['InternalName'] == 'MarketLedger'
for key in ('Punchline', 'Description'):
    assert manifest[key] == source[key], f'Rebuild the release to refresh {key}'
assert '\n' not in source['Punchline'] and ' / ' in source['Punchline']
ja, en = source['Description'].split('\n\n')
for section, headings in [(ja, ('できること', '主な操作', '主なコマンド')),
                          (en, ('Features', 'How to use', 'Commands'))]:
    lines = section.splitlines()
    assert len(lines) == 3 and all(line.startswith(h) for line, h in zip(lines, headings))
    assert all(command in lines[2] for command in ('/gilledger', '/marketledger'))
assert manifest['Author'] == 'Roxyz0501' and manifest['DalamudApiLevel'] == 15
assert manifest['RepoUrl'] == 'https://github.com/Roxyz0501/MarketLedger'
assert manifest['IconUrl'].endswith('/MarketLedger/main/MarketLedger/images/icon.png')
payload = {name: release / name for name in ['MarketLedger.dll', 'MarketLedger.json', 'MarketLedger.deps.json', 'LICENSE', 'NOTICE']}
payload.update({'images/icon.png': root / 'MarketLedger/images/icon.png', 'README.md': root / 'README.md', 'VALIDATION.md': root / 'VALIDATION.md'})
payload.update({name: root / name for name in ['PERSISTENCE_IMPLEMENTATION.md', 'PERSISTENCE_VALIDATION.md', 'tools/read_daily.py']})

target = artifacts / f'MarketLedger-{version}.zip'
with zipfile.ZipFile(target, 'w', zipfile.ZIP_DEFLATED, compresslevel=9) as z:
    for name, source in payload.items():
        assert source.is_file(), source
        z.write(source, name)
with zipfile.ZipFile(target) as z:
    assert set(z.namelist()) == set(payload)
    assert z.testzip() is None
    assert json.loads(z.read('MarketLedger.json')) == manifest
digest = hashlib.sha256(target.read_bytes()).hexdigest()
(artifacts / 'SHA256SUMS.txt').write_text(f'{digest}  {target.name}\n', encoding='utf-8')
entry = dict(manifest)
url = f'https://github.com/Roxyz0501/MarketLedger/releases/download/v{version}/{target.name}'
entry.update(DownloadLinkInstall=url, DownloadLinkUpdate=url, DownloadLinkTesting=url)
(artifacts / 'repo-entry.PREPARED-NOT-PUBLISHED.json').write_text(json.dumps(entry, ensure_ascii=False, indent=2)+'\n', encoding='utf-8')
print(f'Package verified: {len(payload)} files, {target.stat().st_size} bytes')
print(f'SHA256: {digest}')
