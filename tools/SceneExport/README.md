# SceneExport — o código 3D do jogo rodando fora do Unity

Compila `Assets/OpwnWorld/Game/World/**` e `Game/Character/**` (mais a simulação) contra uma imitação mínima do
`UnityEngine` (pasta `Shim/`), executa os construtores de verdade e grava a cena resultante para a prévia em
`tools/Preview3D`.

```bash
dotnet run --project tools/SceneExport
```

```bash
cd tools/Preview3D && npm install && node build.mjs && node shots.mjs
```

As capturas saem em `tools/Preview3D/out/*.png`. `node shots.mjs <pasta> <filtro>` tira só as que contêm o filtro
no nome; a página aceita `?scene=`, `hour`, `fx`, `fy`, `fz`, `zoom`, `yaw`, `pitch`, `view=wide`.

Cenas exportadas: `bairro` (bairro com pessoas), `dentro_<prédio>` (prédio em corte), `elenco` (personagens em
várias idades), e, quando as classes existem, `moveis` (todos os tipos do `FurnitureBuilder`) e `objetos` (todos
os tipos do `PropBuilder`).

O exportador imprime triângulos por categoria, número de renderers/materiais/texturas e problemas de malha
(triângulos virados contra as normais, NaN, normais faltando, índices fora do intervalo).

Limites: não é o render do Unity. Sombras, antialiasing, reflexos e pós-processamento do URP são diferentes; a
imitação cobre só a parte da API usada por essas pastas (o que faltar aparece como erro de compilação aqui, não no
Unity) e shaders próprios do projeto são mostrados como material simples.
