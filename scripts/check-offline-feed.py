#!/usr/bin/env python3
"""Static closure check of the offline NuGet feed (offline/packages) for net8.0.

Every package named in Directory.Packages.props or in a project file, and every dependency that NuGet picks for net8.0,
must be in the feed with a version at or above the requested minimum. Exit code 1 when something is missing.

Usage: python3 scripts/check-offline-feed.py [repository-root]
"""
import sys, re, zipfile, glob, os, xml.etree.ElementTree as ET
repo = sys.argv[1] if len(sys.argv) > 1 else os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
feed = os.path.join(repo, 'offline', 'packages')
def vkey(v):
    m = re.match(r'(\d+(?:\.\d+)*)(?:-(.*))?', v); n = tuple(int(x) for x in m.group(1).split('.')); n += (0,) * (4 - len(n))
    return (n, m.group(2) is None, m.group(2) or '')
pk = {}
for f in glob.glob(os.path.join(feed, '*.nupkg')):
    z = zipfile.ZipFile(f); n = [x for x in z.namelist() if x.endswith('.nuspec')][0]
    root = ET.fromstring(z.read(n)); ns = root.tag.split('}')[0] + '}' if '}' in root.tag else ''
    md = root.find(ns + 'metadata'); id_ = md.find(ns + 'id').text.lower(); ver = md.find(ns + 'version').text
    groups = []
    d = md.find(ns + 'dependencies')
    if d is not None:
        for g in d.findall(ns + 'group'):
            groups.append((g.get('targetFramework') or '', [(x.get('id').lower(), x.get('version') or '0', x.get('exclude') or '') for x in g.findall(ns + 'dependency')]))
        flat = [(x.get('id').lower(), x.get('version') or '0', x.get('exclude') or '') for x in d.findall(ns + 'dependency')]
        if flat: groups.append(('', flat))
    pk.setdefault(id_, {})[ver] = groups
order = ['net8.0', 'net7.0', 'net6.0', 'net5.0', 'netcoreapp3.1', 'netstandard2.1', 'netstandard2.0', 'netstandard1.6', 'netstandard1.5', 'netstandard1.4', 'netstandard1.3', 'netstandard1.2', 'netstandard1.1', 'netstandard1.0']
def pick(groups):
    names = {g[0].replace('.NETCoreApp,Version=v', 'net').replace('.NETStandard,Version=v', 'netstandard').lower(): g[1] for g in groups}
    for o in order:
        if o in names: return names[o]
    return names.get('', [])
def minver(spec):
    m = re.match(r'[\[\(]?\s*([0-9][^,\]\)\s]*)', spec); return m.group(1) if m else '0'
roots = []
props = os.path.join(repo, 'Directory.Packages.props')
if os.path.exists(props):
    for m in re.finditer(r'<PackageVersion Include="([^"]+)" Version="([^"]+)"', open(props, encoding='utf-8').read()): roots.append((m.group(1).lower(), m.group(2)))
for p in glob.glob(os.path.join(repo, '**', '*.csproj'), recursive=True):
    t = open(p, encoding='utf-8').read()
    for m in re.finditer(r'<PackageReference Include="([^"]+)"(?:\s+Version="([^"]+)")?', t):
        if m.group(2): roots.append((m.group(1).lower(), m.group(2)))
seen = set(); missing = []; stack = list(dict.fromkeys(roots))
while stack:
    id_, req = stack.pop()
    if (id_, req) in seen: continue
    seen.add((id_, req))
    cands = [v for v in pk.get(id_, {}) if vkey(v) >= vkey(minver(req))]
    if not cands: missing.append((id_, req)); continue
    ver = min(cands, key=vkey)
    for did, dver, excl in pick(pk[id_][ver]):
        if 'compile' in excl.lower() and 'runtime' in excl.lower(): pass
        stack.append((did, dver))
print(f"{repo}: {len(pk)} package ids in feed, {len(roots)} roots, {len(seen)} resolved nodes")
for m in sorted(set(missing)): print('MISSING', m)
print('OK: closure complete' if not missing else f'{len(set(missing))} missing')
sys.exit(1 if missing else 0)
