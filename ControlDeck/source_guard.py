"""Audit added repository files, never runtime folders or ignored build products."""
import pathlib
import re
import subprocess
import sys

root = pathlib.Path(__file__).resolve().parent.parent
def git(*args):
    return subprocess.check_output(['git', '-C', str(root), *args], text=True).splitlines()

paths = set(git('ls-files', 'ControlDeck', '.github'))
paths.update(git('diff', '--cached', '--name-only', '--diff-filter=A'))
paths.update(git('ls-files', '--others', '--exclude-standard', 'ControlDeck', '.github'))
forbidden = re.compile(r'(^|/)(User|ROMS|NAND|StateSaves|Backups|Requests|CheatCatalog|covers|node_modules)(/|$)|\.(iso|rvz|wbfs|wad|gcz|gcm|wia|ciso|sav|raw|zip|7z|exe|dll|pdb|pem|key)$|(^|/)(settings\.json|library\.json|endpoint\.json|\.env[^/]*)$', re.I)
secrets = re.compile(rb'(?:ghp_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{30,}|-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----)')
errors = []
for name in sorted(paths):
    file = root / name
    if not file.is_file():
        continue
    if forbidden.search(name) or pathlib.Path(name).name.startswith('library-metadata.json'):
        errors.append(f'Forbidden runtime or binary file: {name}')
        continue
    data = file.read_bytes()
    if len(data) > 2 * 1024 * 1024:
        errors.append(f'Unexpected large added file: {name}')
    if data[:4] in (b'RVZ\x01', b'WIA\x01', b'WBFS') or secrets.search(data):
        errors.append(f'Game data or credential signature: {name}')
if errors:
    print('\n'.join(errors), file=sys.stderr)
    sys.exit(1)
print(f'Source-only audit passed: {len(paths)} added/companion files; no games, personal runtime data, or credentials.')
