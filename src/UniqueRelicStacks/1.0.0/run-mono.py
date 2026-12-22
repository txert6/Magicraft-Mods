"""Run the isolated smoke test in the game's bundled Mono runtime."""
import ctypes as ct
import os
import mmap
import json
import struct
from pathlib import Path
import sys

game=Path(sys.argv[1])
project=Path(__file__).resolve().parent
test=project/"test-bin"
managed=game/"Magicraft_Data"/"Managed"
core=game/"BepInEx"/"core"
runtime=game/"MonoBleedingEdge"
os.chdir(test)
# Cross-check the smoke fixtures against this install. Keep all game data in memory.
with (managed.parent/"resources.assets").open("rb") as source:
    with mmap.mmap(source.fileno(),0,access=mmap.ACCESS_READ) as resources:
        key=b"RelicConfig"
        start=resources.find(key)
        if start<0: raise ValueError("Missing relic configuration")
        pos=(start+len(key)+3)&~3
        length=struct.unpack_from("<I",resources,pos)[0]
        entries=json.loads(resources[pos+4:pos+4+length])
special={r["id"]:r for r in entries if r["dropType"]==4}
assert special[934]["maxCount"]==special[934]["EndlessMaxCount"]==2
assert special[934]["float1"]=={"value":2,"valueUpgrade":1}
assert special[939]["maxCount"]==special[939]["EndlessMaxCount"]==1
print("OK on-disk Reaper and Rune Mage values. Special relics:",len(special),flush=True)
mono=ct.CDLL(str(runtime/"EmbedRuntime"/"mono-2.0-bdwgc.dll"))
def api(name,result,*args):
    fn=getattr(mono,name)
    fn.restype=result
    fn.argtypes=args
    return fn
p=ct.c_void_p
s=ct.c_char_p
i=ct.c_int
api("mono_set_dirs",None,s,s)(str(managed).encode(),str(runtime/"etc").encode())
api("mono_set_assemblies_path",None,s)(";".join(map(str,[managed,core,project,test])).encode())
api("mono_config_parse",None,s)(None)
domain=api("mono_jit_init_version",p,s,s)(b"StackSmoke",b"v4.0.30319")
if not domain: raise SystemExit("Mono init failed")
# Supply Unity metadata for null comparisons and the trace clock in this process.
# No Unity scene or native Unity objects are present in this stand-alone process.
offset=ct.CFUNCTYPE(i)(lambda:0)
api("mono_add_internal_call",None,s,p)(b"UnityEngine.Object::GetOffsetOfInstanceIDInCPlusPlusObject",offset)
api("mono_add_internal_call",None,s,p)(b"UnityEngine.Time::get_frameCount",offset)
exe=str(test/"StackSmoke.exe").encode()
assembly=api("mono_domain_assembly_open",p,p,s)(domain,exe)
if not assembly: raise SystemExit("Test executable load failed")
argv=(s*4)(exe,str(project).encode(),str(core).encode(),str(managed).encode())
code=api("mono_jit_exec",i,p,p,i,ct.POINTER(s))(domain,assembly,len(argv),argv)
api("mono_jit_cleanup",None,p)(domain)
sys.exit(code)
