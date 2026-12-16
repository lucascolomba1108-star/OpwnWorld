# Controles e prévias da versão 0.5

## Projeto principal

Toque no chão para definir uma rota ou arraste a partir de um ponto livre para assumir o controle. O direcional segue os eixos da câmera. No teclado, use WASD. A barra de espaço interrompe a caminhada ou abre as ações do local atual. Toque em pessoas, objetos e edifícios para abrir as opções específicas. A câmera acompanha a altura do terreno. A pinça e a roda do mouse ajustam a distância, com ajustes separados dentro e fora das construções.

O painel superior mostra idade, nome, relógio e saldo. Toque nas barras para abrir as necessidades. O atalho acima da barra inferior troca entre o local atual e a opção de interromper uma caminhada. O mapa ocupa a posição central. A validação do HUD e do controle nativo em execução exige um build do Unity.

## Como conferir a arte em um navegador moderno

Execute na raiz do projeto com .NET 8, Node e as dependências instaladas em tools/Preview3D. Cada exportação deve usar uma pasta diferente porque as texturas são numeradas por execução.

```sh
CAST_ONLY=1 QUALITY=high dotnet run --project tools/SceneExport -- /tmp/ow-elenco
SPOTS='inicio:227,380,19;interior:227,380,19:home_player;torres:439,132,23' QUALITY=high dotnet run --project tools/SceneExport -- /tmp/ow-bairro
node tools/Preview3D/build.mjs /tmp/OpwnWorld-3D.html /tmp/ow-elenco/elenco.json /tmp/ow-bairro/inicio.json /tmp/ow-bairro/interior.json /tmp/ow-bairro/torres.json
```

Abra o HTML com WebGL 2 e suporte a DecompressionStream. Escolha uma cena, arraste e ajuste o zoom. A geometria, os materiais e as texturas vêm do código do jogo. A luz e as sombras são aproximadas. Os recortes são estáticos e terminam na borda da área exportada.

O [protótipo jogável](../tools/Mobile/README.md) usa seus próprios personagens, mapas e regras. O ícone de ações no centro e o retrato personalizável pertencem a ele. Para jogar com todos os sistemas e gráficos juntos sem instalar o Editor, é necessário um executável do projeto principal.

## Referências consultadas

- O [modo de jogo do FreeSO](https://github.com/riperiperi/FreeSO/blob/master/TSOClient/tso.client/UI/Panels/UILiveMode.cs) reúne personagem e necessidades. O [menu de interação](https://github.com/riperiperi/FreeSO/blob/master/TSOClient/tso.client/UI/Panels/UIPieMenu.cs) apresenta as escolhas do alvo. No OpwnWorld os detalhes ficam recolhidos e a ação do local aparece ao alcance do polegar.
- O [UI Info Suite 2 para Stardew Valley](https://github.com/Annosz/UIInfoSuite2/blob/HEAD/UIInfoSuite2/UIElements/ExperienceBar.cs) usa indicadores temporários. Apliquei a ideia à marcação de trajeto e ao comando de parada.
