# Ações visíveis no projeto Unity

Para o estado atual, veja [Partidas e profissões](PARTIDAS.md). Este registro de 0.8 integra a simulação de `f270ecf`. O inventário original em [ANIMACOES.md](ANIMACOES.md) descreve a versão anterior.

## O que aparece na cena

- Em casa, a partir dos 10 anos, toque no fogão e selecione **Praticar culinária** em velocidade 1x. Com o acesso livre, a personagem vai até a geladeira, abre uma porta sobreposta à frente do móvel, leva um volume ao fogão, mexe a panela e leva um prato à mesa. Os objetos temporários saem quando o resultado fecha. A comida continua seguindo as regras da simulação.
- Para dormir ou sentar, o jogo procura um móvel adequado no local e dá preferência ao que recebeu o toque. O corpo se desloca em relação à célula navegável. Se faltar cama ou sofá acessível, o personagem mostra cansaço. Sem cadeira ele pode comer em pé.
- Escolha uma atividade de esporte para ver os movimentos de chute, drible ou toque de vôlei. O time determina as cores do traje. As competições e as decisões continuam na interface.
- Em conversas, a câmera enquadra a dupla. Ao entregar um presente, ajudar com a lição ou brincar, cada participante recebe um gesto. Fora da conversa, o morador escolhe uma postura conforme a agenda, a profissão e o tipo de local.
- Use as ações no cenário ou monte uma sequência. Os atalhos de páginas, a passagem automática de tempo e os eventos de texto podem executar a simulação sem passar pela cena de ação.

## Alcance e limitações

O catálogo em `Game/Character/ActionCatalog.cs` distribui 392 atividades por 28 movimentos de base e 107 profissões por 16. Os grupos se sobrepõem. O total de 36 estados do personagem inclui repouso, reações e transições. Muitas atividades compartilham o mesmo gesto. Por exemplo, a leitura usa o livro e vários serviços usam o movimento de carregar uma caixa. Andar em trechos livres da mesma área usa a malha de navegação. Atores secundários podem representar uma tarefa no próprio lugar.

A posição das mãos e dos objetos é aproximada. Não há simulação de contato dos dedos, partidas completas em campo ou cenas exclusivas para todos os empregos e eventos. O acesso aos móveis muda conforme a planta. Na falta de um equipamento, a cozinha pode pular uma etapa. Os sons são sintetizados por família de ação.

## Verificação reproduzível fora do Unity

Execute na raiz com o SDK .NET 8 e as dependências de tools/Preview3D instaladas. Use diretórios de saída vazios para as capturas.

```bash
MOTION=1 FRAMES=1 dotnet run --project tools/SceneExport -- /tmp/pares
STAGING=1 FRAMES=1 dotnet run --project tools/SceneExport -- /tmp/casa
MOTION=1 node tools/Preview3D/build.mjs /tmp/Cozinha.html /tmp/casa/Kitchen0.json
MOTION=1 node tools/Preview3D/build.mjs /tmp/Movimentos.html /tmp/pares/{Kick,Dance,Sweep,Read,Cook,Guitar,Teach,Talk}0.json
for tier in low medium high; do
  QUALITY=$tier STAGING=1 dotnet run --project tools/SceneExport -- /tmp/teste
done
```

MotionCheck executa 60 quadros por estado e procura variação das articulações ou da respiração após a transição. StageCheck usa a casa inicial como cenário controlado e chama a rotina visual de cada ID, inclusive profissões. Confere movimento selecionado, objetos de cozinha, retorno ao estado inicial e descarte de objetos temporários. O teste usa o mapa, o seguidor de rotas e as malhas do jogo. Substitui câmera, áudio e controle dos NPCs por componentes de teste. Ele não executa os efeitos econômicos das ações, nem verifica se cada opção está disponível no lugar certo.

Os HTMLs reproduzem malhas exportadas com iluminação aproximada, sem áudio e sem controle do personagem. Para validar a integração, abra a cena Main no Unity e repita a sequência em Android.

## Checklist no aparelho

- [ ] Verificar as ações acima com adulto e criança, incluindo altura das mãos, ajuste do corpo na cama e interseções com os móveis.
- [ ] Mudar os móveis de lugar, bloquear o acesso a um eletrodoméstico e conferir o retorno do controle após a ação.
- [ ] Testar uma sequência a 1x e 4x e conferir que tempo, cobrança e recompensas são aplicados uma única vez.
- [ ] Conferir a câmera numa conversa, sair, tocar outra pessoa e verificar o retorno dos moradores às rotinas.
- [ ] Conferir aproximação, som e oclusão das paredes em tela vertical. Testar o botão de som no Perfil.
- [ ] Medir quadros por segundo, memória e aquecimento com muitos moradores e após várias sequências.
