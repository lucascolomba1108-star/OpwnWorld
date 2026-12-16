# Controles e prévias da versão 0.7

## Projeto principal

Toque no chão para definir uma rota ou arraste a partir de um ponto livre para assumir o controle. O direcional segue os eixos da câmera. No teclado, use WASD. A barra de espaço interrompe a caminhada ou abre as ações do local atual. Toque em pessoas, objetos e edifícios para abrir as opções específicas. A câmera acompanha a altura do terreno. A pinça e a roda do mouse ajustam a distância, com ajustes separados dentro e fora das construções.

O painel superior mostra idade, nome, relógio e saldo. Toque nas barras para abrir as necessidades. O atalho acima da barra inferior troca entre o local atual e a opção de interromper uma caminhada. O mapa ocupa a posição central. A validação do HUD e do controle nativo em execução exige um build do Unity.

### Teste do P1 no Unity e no Android

- Abra **Perfil → Aparência**. Gire o personagem, altere a roupa e confira se os olhos e o formato do rosto permanecem iguais. Use **Cancelar** e confira a aparência anterior. Repita com **Aplicar**, feche o jogo e recarregue o save.
- Experimente as abas Rosto, Cabelo, Corpo, Roupa e Extras. A barba é uma opção para adultos. Uniformes, pijamas e roupas de inverno podem substituir temporariamente escolhas de roupa casual.
- Inicie uma conversa com alguém próximo. Confira se os dois se viram para conversar e se voltam a andar depois. Experimente comer, descansar, dormir, estudar e trabalhar em velocidade normal. Confira o alinhamento das poses com os móveis, sobretudo para crianças.
- Em **Perfil**, toque no controle de clima para alternar entre automático, sol, chuva e névoa. Feche o painel e aguarde alguns segundos. Entre numa casa durante a chuva. Confira a redução do som e o desaparecimento das gotas. Volte para fora e observe a secagem da rua depois de escolher sol. No modo gráfico baixo, a pista pode usar cor plana.
- Alterne o som no Perfil e reabra o jogo para verificar a preferência. Em uma rua movimentada, confira passos, aproximação de pedestres e frenagem dos carros. Compare o desempenho com e sem chuva no mesmo local.
- No aparelho, confira também o recorte de tela e o tamanho dos controles. Registre o modelo do celular, a qualidade gráfica e o local de qualquer queda de quadros.

A prévia 3D offline mostra cinco cenas estáticas do exportador C#. A iluminação é aproximada. O editor interativo, as ações, o áudio e o clima dinâmico exigem o projeto Unity. O protótipo móvel 0.6 continua separado.

### Controles da versão 0.6

- Gire dois dedos na tela ou segure Q e E. R e o botão Vista restauram o ângulo original. O zoom continua independente. Gire também na casa e confira o recorte das paredes.
- Mantenha o dedo parado e solte para abrir o menu contextual. Um toque curto mantém a rota automática.
- Use Pausa, 1x, 2x ou 4x. O relógio e o movimento param na pausa. A câmera e os menus continuam disponíveis. Iniciar uma atividade durante a pausa retoma a velocidade normal.
- Em um local ou móvel que ofereça atividades, escolha Montar sequência. Toque nas atividades para adicionar até seis. Toque numa entrada numerada para remover. Durante a execução, cancelar descarta as próximas atividades e preserva a atual. Uma decisão pendente, mudança de local ou falta de requisitos interrompe o plano. A fila é temporária.
- Abra Celular. Use as setas para trocar de página e o dock para acessar Mensagens, Banco e Agenda. Toque na barra inferior ou arraste a partir dela para cima para voltar ao início e novamente para guardar o aparelho. Os cadeados indicam requisitos ou apps ainda em desenvolvimento.

### Teste no aparelho

1. Use a cena Main em retrato. Confira o console ao abrir o celular, trocar de aplicativo e fechar durante uma transição.
2. Gire a câmera nas quatro direções, na rua, num declive e dentro de casa. Teste se dá para selecionar um pedestre atrás de um prédio translúcido e um móvel junto à parede.
3. Troque a velocidade durante uma caminhada, pause, gire a câmera e retome. Monte uma fila, cancele as ações restantes e verifique se o saldo e o tempo mudaram apenas pelas ações realizadas.
4. Use três dedos ou F3 para medir FPS, chamadas de desenho e memória no modo alto e no baixo. As duas paredes adicionais agora podem se mover de forma independente. Verifique o custo extra de desenho em áreas densas.
5. Salve, coloque o jogo em segundo plano e volte. Confira a posição, os móveis e o histórico das ações.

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
