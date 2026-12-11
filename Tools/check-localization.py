"""Check the C# localization table's structure and format placeholders."""
import collections
import json
import re
from pathlib import Path

source = Path(__file__).resolve().parents[1] / 'Core/Loc.cs'
rows = []
for line in source.read_text(encoding='utf-8-sig').splitlines():
    if 'new[] {' not in line:
        continue
    values = [json.loads(s) for s in re.findall(r'"(?:\\.|[^"\\])*"', line)]
    assert len(values) == 16, line
    key, *translations = values
    assert all(translations), key
    expected = sorted(re.findall(r'\{\d+\}', key))
    assert all(sorted(re.findall(r'\{\d+\}', t)) == expected for t in translations), key
    rows.append(key)
assert rows and len(rows) == len(set(rows)), 'Empty table or duplicate keys'
print(f'{len(rows)} keys, 15 values each: OK')
