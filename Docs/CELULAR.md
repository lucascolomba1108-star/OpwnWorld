# OpwnWorld — O celular

Os aplicativos do celular vivem na camada de simulação (`Assets/OpwnWorld/Simulation/Smartphone`). Cada
app é uma função que devolve um `UiPage` (cabeçalhos, textos, linhas, barras e botões); a camada de jogo
só desenha. Tudo o que um app muda passa pelos sistemas de sempre: dinheiro por `economy.Transfer`,
sorteio só por `sim.Rng`, tempo só por `time.Advance`. O estado fica em `GameState.phone.extras`
(`PhoneExtras`), com campos públicos e valores padrão seguros: um save antigo simplesmente não tem nada
disso e carrega normalmente.

| Arquivo | O que tem |
|---|---|
| `PhoneSystem.cs` | registro dos apps, selos (badges), ganchos de tempo (`DayStart`, `Tick`, `SeasonTick`) |
| `PhoneExtras.cs` | todo o estado salvo dos apps abaixo |
| `PhoneChat.cs` | Mensagens: conversas e grupos |
| `PhonePixy.cs` | Pixy: feed, publicações, curtidas e comentários |
| `PhoneOrders.cs` | Entregas, Marketplace (compras online) e Corridas |
| `PhoneNotices.cs` | Avisos e o calendário da Agenda |
| `PhoneMedia.cs` | Música e Galeria |
| `PhoneKit.cs` | pequenas funções comuns (listas limitadas, escolha de falas sem sortear) |

Ganchos: `TimeSystem.DayEnded` chama `phone.DayStart(novoDia)` (depois de `bonds.DayStart`);
`TimeSystem.Advance` chama `phone.Tick()` ao fim de cada avanço do relógio (entregas que chegaram e música
que tocou); a troca de estação chama `phone.SeasonTick` (assinatura de música). `InventorySystem.Receive`
é o trecho de "o objeto chegou às suas mãos" que `Buy` e as encomendas compartilham.

## Apps novos em `apps.json`

`entregas` (14 anos), `corridas` (14), `avisos` (8), `musica` (8), `galeria` (8) e `marketplace`
(16, que estava "em breve"). Todos exigem o item `smartphone`. Os apps antigos `mensagens`, `social`
(Pixy) e `agenda` foram estendidos, não duplicados.

## Mensagens (`mensagens`)

**Conversas individuais.** Cada contato tem uma conversa com as últimas 12 falas (`PhoneChat.MaxLines`);
no máximo 40 conversas (`MaxThreads`). Mensagens que o jogo já mandava (convites, aniversários, novidades)
entram na conversa da pessoa e contam como não lidas (no máximo 12 por conversa).

O jogador escolhe entre 3 e 4 coisas a dizer, as primeiras que valem, nesta ordem:

1. pedir desculpas (há mágoa, `bonds.Holds`; usa `bonds.Apologize`);
2. comentar a novidade (a pessoa tem um fato novo no histórico dos últimos 4 dias);
3. perguntar se está tudo bem (o humor da pessoa está abaixo de `NpcSystem.SadMood`);
4. agradecer (a pessoa guardou uma memória boa, impacto 3 ou mais, nos últimos 10 dias);
5. falar de um gosto que a pessoa adora e que o jogador já descobriu;
6. chamar para sair (só quando `initiative.InviteBlock` libera; cria um convite de verdade na Agenda);
7. desabafar (estresse do jogador 50 ou mais e afinidade 25 ou mais);
8. perguntar como foi o dia; contar uma piada (some enquanto há mágoa); mandar um oi.

A resposta depende da pessoa. Chance de dar certo = base da opção + (afinidade − 35)/180 + bondade × 0,2
+ humor da pessoa, limitada entre 10% e 95% (a piada depende também de carisma e criatividade do jogador).
Deu certo: afinidade sobe (oi 1,0; perguntar 1,4; piada 1,8; gosto 2,4; novidade 2,2; agradecer 2,0;
cuidar 2,8; desabafar 1,6, multiplicados por 1 + extroversão × 0,2), com chance de revelar um gosto da
pessoa; não deu certo: resposta seca e −0,6 de afinidade. As falas mudam com a afinidade (fria, neutra,
calorosa). Cada troca custa 3 minutos. Conversar várias vezes no dia rende menos (1, 0,6, 0,3) e a quarta
é bloqueada. Se o jogador está ouvindo um estilo de música de que a pessoa gosta, a chance sobe 6% e a
afinidade ganha mais 0,8.

**Grupos** (`g:familia`, `g:turma`, `g:trabalho`, `g:amigos`), criados e desfeitos todo dia por
`SyncGroups`:

| Grupo | Existe enquanto | Mínimo de pessoas |
|---|---|---|
| Família | o jogador tem pai, mãe, irmãos, filhos ou cônjuge vivos | 2 |
| Turma da escola | o jogador está na escola básica | 3 colegas |
| Trabalho | o jogador está empregado | 2 colegas ou chefes do mesmo estabelecimento |
| Amigos próximos | amigos com afinidade 55 ou mais | 3 |

Até 8 pessoas por grupo. Todo dia, cada grupo sem pendência tem 35% de chance de receber uma postagem de
alguém, vinda de fatos reais: aniversário de um membro (hoje ou amanhã), novidade no histórico de um membro
(boa ou ruim), fofoca sobre alguém que o jogador conhece (de algo que de fato aconteceu com a pessoa) ou
um convite do membro mais extrovertido para sair. O jogador responde com 3 opções; as consequências afetam
várias relações:

- aniversário: dar parabéns (+1,8 ao aniversariante, +0,3 aos outros do grupo, +0,5 de popularidade na
  turma), reagir (+0,8) ou ficar em silêncio (−0,6 se a afinidade é 40 ou mais);
- novidade e apoio: parabéns/apoio (+1,8 e +0,3 aos outros), perguntar/oferecer ajuda (+1,2), ou silêncio;
- convite: "eu vou" (+1,0, +0,3 aos outros, +1 de popularidade na turma e `initiative.Propose` manda um
  convite real), "talvez" (+0,3) ou "não vai dar" (−0,5 se a afinidade é 55 ou mais);
- fofoca: entrar (−2 ao assunto, com 35% de chance de magoá-lo; +0,8 a quem falou; reputação −0,3; +1
  de popularidade na turma), defender (+1,5 ao assunto, −0,8 a quem falou; reputação +0,3; −0,5 de
  popularidade na turma) ou mudar de assunto (estresse −0,5).

Uma postagem sem resposta vale por dois dias; passado o prazo ela some do grupo sem efeito nenhum: só o silêncio escolhido de propósito pesa. (O fechamento acontece dentro da virada do dia e por isso não mexe em relações nem no relógio.)

**Selo.** Fala não lida de qualquer conversa + convites pendentes + avisos do sistema não lidos.

## Pixy (`social`)

- **Seguidores** continuam sendo `meta.stats["followers"]` (e `postedThisWeek`); o botão "Gravar vídeo" é
  o antigo "Publicar conteúdo" e agora também cria uma publicação de vídeo no perfil. Perfis parados
  continuam perdendo seguidores a cada estação.
- **Feed.** Todo dia, até 4 publicações novas, de pessoas com afinidade 20 ou mais (ou da família): fatos
  novos do histórico da pessoa (emprego, mudança, bebê...), o aniversário dela e, para amigos extrovertidos,
  o passeio que fizeram ontem segundo a rotina real deles (com o gosto do lugar). Máximo de 30 no feed.
- **Publicar** (10 min; no máximo 3 por dia, um de cada tipo por dia): foto do dia (usa o que aconteceu hoje no
  log da vida e o lugar onde o jogador está), opinião (sobre uma notícia recente), conquista (só se houver um
  fato importante de Carreira, Educação ou Vida dos últimos 7 dias que ainda não foi contado) e piada.
  Qualidade = 0,15 + habilidade/100 × 0,4 + o quanto o dia teve o que contar × (0,3 foto, 0,15 outras, 0,1
  conquista) + 0,2 (conquista) + sorte (±0,2). A habilidade é criatividade e carisma (foto), criatividade
  (piada), comunicação, carisma e inteligência (opinião). Qualidade 0,7 ou mais é sucesso: ganha
  2 + qualidade × 8 + √seguidores × 0,4 seguidores; de 0,4 a 0,7 ganha pouco; abaixo disso, nada (uma opinião
  fraca perde seguidores). Bem-estar +2 / +0,5 / −2.
- **Reações.** Até 24 conhecidos avaliam a publicação: chance de curtir = 0,12 + afinidade/160 ± 0,15 se a
  pessoa gosta (ou não) do assunto + extroversão × 0,15 + (qualidade − 0,5) × 0,5; quem curte ganha +0,4 de
  afinidade e pode comentar (+0,6). Rivais, gente magoada ou de afinidade menor que 12 podem deixar um
  comentário maldoso (reputação −0,3, estresse +2). Além disso há curtidas anônimas: seguidores × (0,02 +
  0,06 × qualidade). Na adolescência, sucesso (10 curtidas e qualidade 0,65) dá +1,5 de popularidade e fracasso
  (qualidade abaixo de 0,3) tira 1.
- **Reagir ao que os outros postam.** Curtir (+0,4); comentar com gentileza (+1,0, +0,6 se for do gosto da
  pessoa), com humor (chance 0,3 + (carisma + criatividade)/300 + extroversão × 0,2: +1,6 se acerta, −0,8 se
  erra) ou com ironia maldosa (−3 de afinidade, mágoa pelo `bonds.Hurt`, reputação −0,3). Um comentário por
  publicação.
- Selo: publicações do feed ainda não vistas (até 9).

## Entregas (`entregas`)

Restaurantes, pizzarias, cafés, bares e sorveterias da cidade onde o jogador está (negócios reais).
Preço = preço de balcão × 1,35 + taxa de entrega (3 + distância/100, ajustada pelo índice de preços). O
dinheiro do prato vai para a conta do estabelecimento (conta como receita da semana) e a taxa vai para o
mundo de fora. Chega em 15 min + distância/10 (no máximo 50 min); é recusado se o lugar está fechado ou se
fecha antes da entrega, se faltam recursos, se já há 3 pedidos a caminho ou com menos de 14 anos. Na chegada
o item faz o efeito normal (fome, bem-estar) onde o jogador estiver, com aviso e entrada no log.

## Marketplace (`marketplace`)

Todos os itens de `items.json`, menos refeições e comida pronta (que são do app de entregas). Preço = preço
de loja × 0,92 + frete (2,50, grátis a partir de 60, ambos no índice de preços atual). O dinheiro vai ao
primeiro estabelecimento da cidade que vende a categoria (ou ao mundo de fora, se não há). O pedido sai
às 8h do dia seguinte e chega de 2 a 4 dias depois (entre 9h e 17h). Até o envio dá para cancelar com
reembolso integral; depois não. No dia previsto há 12% de chance de atraso de 1 ou 2 dias (com aviso). Na
chegada o objeto entra no inventário, na dispensa ou na casa (mesmo caminho da compra na loja). Máximo de 6
pedidos em andamento; menos de 16 anos não compra. Objetos duráveis que já estão no inventário ou a caminho
não podem ser pedidos de novo.

## Corridas (`corridas`)

Atalhos (casa, trabalho, escola, outras cidades) e todos os lugares por bairro. Preço = tarifa do ônibus ×
(1,4 + distância/45) no índice atual, +50% das 22h às 5h (tarifa noturna), +25% nos dias úteis das 7h às 9h
e das 17h às 19h (pico). Tempo = 40% do tempo de ônibus para a distância + 3 a 7 min de espera do carro;
para outra cidade, 45% da viagem de ônibus intermunicipal e tarifa 2,5 vezes a da passagem. O dinheiro vai
para a empresa de transporte da cidade (ou o mundo de fora). O jogador chega à porta do destino pelo mesmo
código de deslocamento do resto do jogo (`travel.CellsTo`, `BusTime`, `Relocate`) e o tempo passa de
verdade. Recusa: lugar próximo (a pé), menos de 14 anos, de castigo, sem dinheiro. Não existe clima no
jogo, então a tarifa não depende de chuva.

## Avisos (`avisos`)

Central de notificações, no máximo 40, com selo de não lidos (abrir o app marca como lidos). Todas vêm de
fatos: mudança da fase da economia; o que acontece nas ruas do bairro hoje (`StreetEventSystem`); negócio
que abriu ou fechou (diferença entre a lista de negócios conhecida e a atual); segundas-feiras com vagas
para o perfil de quem está sem emprego; aluguel, pagamento e parcelas do banco no dia anterior à troca de
estação; prova hoje e amanhã; final do clube amanhã; aniversário de pessoa próxima amanhã e hoje (afinidade
50 ou mais ou família); entrega prevista para hoje, entrega que chegou, encomenda que atrasou; lembretes do
jogador; assinatura de música cancelada.

## Agenda e calendário (`agenda`)

A rotina de hoje continua. "Próximos compromissos" agora lista, nos próximos 14 dias e em ordem de data:
convites aceitos, o aniversário do jogador, pagamento, aluguel e contas, parcelas do banco, provas, finais
de clube, aniversários de gente próxima, entregas a caminho e lembretes. O jogador cria lembretes (5 textos
prontos, de amanhã a 7 dias), no máximo 12; no dia, o aviso chega e o lembrete é consumido. Toque num
lembrete para apagá-lo.

## Música (`musica`)

Seis estilos ligados aos gostos de `tastes.json`: Agito (festas), Calma (sossego), Clássica (arte), Violão e
folk (natureza), Eletrônica (tecnologia) e Pop (música). Toca por 1 ou 4 horas "em segundo plano": por hora
de música, com assinatura, o estilo dá bem-estar e tira estresse conforme a tabela (Agito +1,6/−0,8; Calma
+0,8/−2,0; Clássica +0,9/−1,5; Folk +1,0/−1,4; Eletrônica +1,3/−0,6; Pop +1,4/−1,0). Sem assinatura (anúncios) vale a
metade. A assinatura custa 12 por estação (índice de preços atual), é cobrada na hora e a cada troca de estação
(pelo mundo de fora) e se cancela sozinha, com aviso, se faltar saldo. O efeito é aplicado a cada avanço do
relógio pelas horas em que a música realmente tocou (`startedAt` até `playingUntil`). Conversas ganham bônus
quando a pessoa gosta do que está tocando (veja Mensagens).

## Galeria (`galeria`)

Fotos são registros de texto: dia, lugar, quem estava, legenda. No máximo 60. O jogo guarda uma foto quando:
é o aniversário do jogador (com até 4 pessoas próximas), termina um nível de escolaridade ou curso
(formatura), o jogador começa o primeiro emprego, se casa, muda de cidade (viagem) ou cumpre um convite
(passeio ou noite fora). O botão "Tirar uma foto agora" registra o lugar e as pessoas que estão ali (no
máximo 4 conhecidos), até 3 por dia. As fotos ficam agrupadas por ano. Rever uma foto dá +0,8 a +1,6 de
bem-estar (mais se as pessoas nela são próximas) e −0,8 de estresse, uma vez a cada 7 dias por foto. Cada
foto pode ser publicada no Pixy (quem aparece curte primeiro, mais chance) ou mandada a cada pessoa dela
(+2,0 de afinidade, uma vez por pessoa, e aparece na conversa).

## O que é salvo (`PhoneExtras`)

`threads` (conversas e grupos, com falas, não lidas e a postagem pendente), `chatDone`, `feed`, `mine`,
`feedScanDay`, `feedDone`, contadores de publicações do dia, `postedLog`, `orders`, `rides`, `notices`,
`reminders`, `lastEcoPhase`, `knownBusinesses`, `music`, `photos`, `photoDone`, `lastDistrict`,
`lastEduLevel`, `lastCourses`, contadores de fotos do dia e `lastTick`. Nada fica fora do `GameState`:
um jogo carregado continua exatamente como o que seguiu.

## Limites conhecidos

- Os ícones dos apps novos usam o ícone genérico até a camada de jogo mapear `entregas`, `corridas`,
  `avisos`, `musica` e `galeria` em `PhoneScreen.Symbol`.
- Não há texto livre: lembretes e conversas usam opções.
- Não há clima, então não há tarifa dinâmica por chuva.
- Negócios não fecham no jogo hoje; o aviso de fechamento só dispara se algum dia a lista diminuir.
