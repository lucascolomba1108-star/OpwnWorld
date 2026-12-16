# Partidas e profissões em 0.9

## Como assistir

Na partida oficial do dia, escolha **Jogar**, **Ir com o time** ou **Assistir** conforme as opções disponíveis no local e no horário da competição. O treino continua sendo uma ação curta. Nas partidas em que você entra em campo, a tela apresenta as decisões disponíveis antes de exibir a reconstrução. Um marcador amarelo identifica o atleta controlado pela simulação. Quando ele fica no banco ou na arquibancada, o modelo dele fica fora do campo.

Use **Pausar**, **1× / 4× / 12×**, **Câmera** e **Pular**. No final, **Rever** repete a apresentação e **Continuar** volta à vida na cidade. Uma decisão pendente em um salvamento pode reabrir a tela. O instante da reprodução depois do resultado não é salvo.

| Modalidade | Formato | Demonstração |
| --- | --- | --- |
| Futebol | 6 por time conforme o elenco do jogo, dois tempos de 45 minutos condensados | 36 lances, incluindo desempate por pênaltis |
| Basquete | 5 por time, quatro quartos e prorrogação em caso de empate | 99 lances, 84 a 81 |
| Vôlei | 6 por time, melhor de cinco sets, quinto até 15 | 192 pontos, 3 a 2 |

A simulação calcula o resultado oficial. A apresentação usa uma semente separada para reconstruir a ordem das jogadas, trajetórias, parciais e cobranças. O placar final, vencedor e ocorrência de desempate vêm da simulação. O histórico real de cada passe não existe no motor. O jogo mostra cortes entre ataques e usa trajetórias programadas. A participação ainda se dá pelas escolhas do atleta. Faltam controle livre com bola, colisões esportivas, arbitragem, substituições, faltas, público individual animado e variações suficientes para evitar repetição. O basquete pode atribuir menos cestas ao avatar quando os pontos individuais não combinam com as cestas disponíveis na reconstrução. A ficha oficial continua valendo.

## O que está animado

- Há 68 estados corporais, incluindo repouso e reações. As 107 profissões combinam 44 gestos em 107 sequências distintas de início, tarefa e encerramento. Moradores no expediente alternam trechos dessas rotinas.
- As 392 atividades possuem uma associação de movimento. A posição do corpo e os acessórios são aproximados. Ainda há tarefas que usam o mesmo gesto e cenários sem o equipamento específico da profissão.
- O jogo mostra o celular na mão, cuidados com bebê, animais em ações selecionadas, bicicleta, escova, água do chuveiro quando acessível e pedido de casamento. O animal segue o personagem durante a ação. A seleção usa o primeiro animal da casa ou um cachorro de demonstração quando necessário.
- As 357 definições de evento possuem uma associação por contexto. Decisões abertas no diálogo recebem uma cena animada. Isso não garante uma cena exclusiva por evento. Eventos automáticos, ações disparadas diretamente por páginas e saltos no tempo ainda podem ocorrer só no texto.

## Reproduzir fora do Unity

Na raiz do projeto, use .NET 8, Node e as dependências de tools/Preview3D. Use pastas vazias para as capturas.

```bash
MOTION=1 COVERAGE=/tmp/Cobertura.csv dotnet run --project tools/SceneExport -- /tmp/poses
STAGING=1 JOBS=1 dotnet run --project tools/SceneExport -- /tmp/jobs
MATCHES=1 FRAMES=1 dotnet run --project tools/SceneExport -- /tmp/arena
MOTION=1 node tools/Preview3D/build.mjs /tmp/Profissoes.html /tmp/jobs/{fotografo,caixa,barista,mecanico,medico,jardineiro}0.json
MATCHES=1 node tools/Preview3D/build.mjs /tmp/Partidas.html /tmp/arena/{futebol,basquete,volei,Azul0,Coral0}.json
```

Os HTMLs usam a geometria exportada e quadros das poses do jogo em um visualizador WebGL. A prévia esportiva usa um modelo por time e placares de teste. A prévia de trabalho isola seis sequências. A câmera, luz, controles e cadência do navegador diferem do aplicativo.

MatchCheck verifica 303 resultados gerados, posições na quadra, valores finitos, limites e desempates. Depois percorre uma apresentação de cada esporte com os modelos 3D no simulador de cenas. MotionCheck avalia variação corporal, catálogo e descarte dos animais. StageCheck percorre as atividades e profissões na casa de teste. Esses testes usam uma camada de compatibilidade e não executam a interface do Unity.

## Verificação pendente no Unity e no Android

- [ ] Comparar titular, reserva e torcedor. Conferir decisões, crédito de pontos, ingresso, relógio, lesão e premiação após repetir e pular.
- [ ] Salvar com decisão aberta e retomar sem duplicar o turno ou a partida.
- [ ] Verificar visibilidade à noite, em chuva, em aparelhos estreitos e após alternar a câmera. Medir desempenho, memória e temperatura durante cinco sets.
- [ ] Conferir as mãos e os acessórios com diferentes alturas, ambientes e móveis. Testar rolagem em decisões longas e retorno ao mapa.
- [ ] Revisar as lacunas do [inventário original](ANIMACOES.md), especialmente viagens, cerimônias, multidões, política, música, páginas de gestão e interações específicas entre personagens.
