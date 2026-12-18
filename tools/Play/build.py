"""Bundle the C# simulation, Mono browser runtime and UI in one offline file."""
import base64, gzip, json, sys
from pathlib import Path
here = Path(__file__).resolve().parent
runtime = Path(sys.argv[1]) / 'runtimes/browser-wasm'
native = runtime/'native'
bins = here/'bin/Debug/net8.0'
files = [*native.glob('*.dll'), *native.glob('*.js'), native/'dotnet.native.wasm',
         *(runtime/'lib/net8.0').glob('*.dll'), *bins.glob('*.dll')]
def pack(path):
    return base64.b64encode(gzip.compress(path.read_bytes(), compresslevel=2, mtime=0)).decode()
source = (here/'play.html').read_text()
import html
third = here.parent/"Preview3D/node_modules/three/build/three.module.min.js"
license = (Path(sys.argv[1])/"LICENSE.TXT").read_text()
notices = license+"\n"+(Path(sys.argv[1])/"THIRD-PARTY-NOTICES.TXT").read_text()+"\n"+license.replace("Copyright (c) .NET Foundation and Contributors","Copyright 2010-2024 Three.js Authors")
source=source.replace("/*THREE*/",pack(third)).replace("/*SCENE*/",(here/"scene.js").read_text()).replace("</html>","<pre hidden>"+html.escape(notices)+"</pre></html>")
Path(sys.argv[2]).write_text(source.replace('/*ASSETS*/', json.dumps({p.name:pack(p) for p in files})))
