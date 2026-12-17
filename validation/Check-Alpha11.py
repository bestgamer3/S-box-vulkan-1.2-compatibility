"""Cross-platform static package checks; actual transaction fixture runs in Windows PowerShell."""
from pathlib import Path
import sys
root=Path(__file__).resolve().parents[1]
base=Path(sys.argv[1]) if len(sys.argv)>1 else None
def check(ok,msg):
    if not ok: raise AssertionError(msg)
    print("PASS:",msg)
p=(root/'Test-Sbox.ps1').read_text(encoding='utf-8-sig')
n=(root/'Native-Session.ps1').read_text()
m=(root/'Native-Manage.ps1').read_text()
check('-Native -Preset Performance' in (root/'START_SBOX_KEPLER.cmd').read_text(),'main launcher selects native mode')
check('-Native' not in (root/'START_SBOX_KEPLER_TEST_COPY.cmd').read_text(),'separate copy fallback maintained')
check('appmanifest_590830.acf' in n and "'steamapps'" in n,'Steam root/manifest guard')
check('Native-Preflight $GameRoot' in p and '$TestRoot=$GameRoot' in p,'native preflight and direct game path')
check('} # end separate test-copy setup' in p and p.index('robocopy.exe') < p.index('} # end separate test-copy setup'),'robocopy restricted to test-copy setup')
check('FileShare]::None' in n and '$nativeLock.Dispose()' in p,'exclusive lock and release')
check(n.index("File]::Move($temp,(Join-Path $journal 'ready.json'))") < n.index('Native-AtomicReplace $e.Source'), 'journal written before game writes')
check('Stock backup changed while preparing' in n and 'Native backup missing or corrupt' in n,'stock backup hashes checked')
check('UPDATE/CONFLICT' in n and n.index('Validate all guards before restoring ANY file') < n.index('Native-AtomicReplace (Join-Path $journal'), 'update guards before restoration')
check('Concurrent target replacement detected' in n and 'Native-Archive' in n,'race handling and archive flow')
check('Test-NativeSession.ps1' in p and p.index('Test-NativeSession.ps1') < p.index('Native-Begin $GameRoot'),'Windows fixture required before actual game writes')
check('Native-Restore $GameRoot' in p and 'RESTORE_NATIVE.cmd' in p,'automatic and manual restoration')
check('CHECK_GAME_VERSION.cmd' in (root/'README.md').read_text() and "Action -eq 'Check'" in m,'version report documented')
check((root/'.github/ISSUE_TEMPLATE/bug_report.md').is_file() and (root/'.gitignore').is_file() and (root/'LICENSE.md').is_file(),'GitHub docs, ignore rules and license')
check(not any(f.suffix.lower() in ('.dll','.exe','.pdb','.log','.zip') for f in root.rglob('*') if f.is_file()),'source-only package; no stock binaries/raw logs')
if base:
    for folder in ('source','game','tools'):
        def files(r): return {f.relative_to(r/folder):f.read_bytes() for f in (r/folder).rglob('*') if f.is_file()}
        check(files(base)==files(root),folder+' identical to Alpha 10')
    check((root/'expected-game-sha256.json').read_bytes()==(base/'expected-game-sha256.json').read_bytes(),'exact game hash guard retained')
print('NOT TESTED HERE: Windows PowerShell fixture, native game install/restore, hardware performance or Steam update race.')
