from pathlib import Path
import json,sys
root=Path(__file__).resolve().parent
assets=root.parents[1]/'Assets/OpwnWorld/Resources/Content'
def read(name): return json.loads((assets/(name+'.json')).read_text())
three=Path(sys.argv[1])
out=Path(sys.argv[2])
out.mkdir(exist_ok=True,parents=True)
world=read('world')['districts']
for d in world:
    d.pop('props')
    for b in d['buildings']: b.pop('objects')
data=dict(world=world,names={p['id']:p['name'] for p in read('places')['places']},jobs={p['id']:p for p in read('professions')['professions']})
script='/* '+(three/'LICENSE').read_text()+' */\n'+(three/'build/three.min.js').read_text()+'\nconst data='+json.dumps(data)+';\n'
for f in ['city','rooms','life','game']: script+=(root/(f+'.js')).read_text()+'\n'
(out/'index.html').write_text((root/'index.html').read_text().replace('<!--game-->','<script>'+script.replace('</script','<\\/script')+'</script>'))
