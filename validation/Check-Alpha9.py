"""Host-only package invariants, NOT IL verification or gameplay validation."""
from pathlib import Path
import hashlib, sys
root = Path(__file__).resolve().parents[1]
def need(c, text):
    if not c: raise AssertionError(text)
    print("PASS:", text)
ps=(root/'Test-Sbox.ps1').read_text(encoding='utf-8-sig')
cs=(root/'tools/LocalHostPatch/Program.cs').read_text()
for f in ('START_SBOX_KEPLER_OFFLINE.cmd','START_SBOX_KEPLER_OFFLINE_CPU.cmd'):
    need('-LocalSandbox' in (root/f).read_text(), f+' explicitly opts in')
for f in ('START_SBOX_KEPLER.cmd','START_SBOX_KEPLER_CPU.cmd'):
    need('-LocalSandbox' not in (root/f).read_text(), f+' retains stock engine mode')
need('facepunch.sandbox' in cs and 'SBOX_KEPLER_LOCAL_SANDBOX' in cs, 'Sandbox identity and explicit process-local guard')
need('OpCodes.Brfalse, steam' in cs and 'OpCodes.Br, success' in cs, 'stock call retained, local success branch')
need('Engine hash mismatch' in cs and 'Try region mismatch' in cs and 'Unexpected success return IL' in cs, 'strict patch refusal checks present')
need(ps.index('LOCAL MODE:') < ps.index('Start-Process -FilePath'), 'patch before game launch')
need('Test copy engine restored.' in ps and '.alpha9-original' in (root/'Restore-TestCopy.ps1').read_text(encoding='utf-8-sig'), 'normal and manual restoration paths')
if len(sys.argv)>1:
    base=Path(sys.argv[1])
    for sub in ['source','game']:
        a={str(f.relative_to(base/sub)):hashlib.sha256(f.read_bytes()).digest() for f in (base/sub).rglob('*') if f.is_file()}
        b={str(f.relative_to(root/sub)):hashlib.sha256(f.read_bytes()).digest() for f in (root/sub).rglob('*') if f.is_file()}
        need(a==b, sub+' unchanged from Alpha 8 release')
print('NOT TESTED: .NET build, Cecil rewrite, Windows launch, offline player spawn, hardware Vulkan.')
