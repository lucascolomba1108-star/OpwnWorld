from pathlib import Path
import json,sys,base64
root=Path(__file__).resolve().parent
assets=root.parents[1]/'Assets/OpwnWorld/Resources/Content'
def read(name): return json.loads((assets/(name+'.json')).read_text())
three=Path(sys.argv[1])
out=Path(sys.argv[2])
out.mkdir(exist_ok=True,parents=True)
# The Unity maps require WorldStreamer. WebView uses a compact map with stable district indexes.
data=json.loads((root/'compact.json').read_text())
jobs={}
for job in read('professions')['professions']:
    jobs[job['id']]={k:job.get(k) for k in ('apprenticeAge','minAge','name')}
    jobs[job['id']]['levels']=[dict(title=l['title'],salary=l['salary']) for l in job['levels']]
data['jobs']=jobs
script='/* '+(three/'LICENSE').read_text()+' */\n'+(three/'build/three.min.js').read_text()+'\nconst data='+json.dumps(data)+';\n'
for f in ['city','rooms','life','phone','game']: script+=(root/(f+'.js')).read_text()+'\n'
wallpaper='data:image/jpeg;base64,'+base64.b64encode((assets.parent/'Phone/Entardecer.jpg').read_bytes()).decode()
(out/'index.html').write_text((root/'index.html').read_text().replace('__WALLPAPER__',wallpaper).replace('<!--game-->','<script>'+script.replace('</script','<\\/script')+'</script>'))
