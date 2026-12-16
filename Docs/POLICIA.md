# A polícia por dentro

Quem trabalha como policial (profissão `policial`) pode seguir honesto ou ganhar por fora. Tudo aqui é regra abstrata de jogo: chances mostradas antes de agir, dinheiro que passa de uma conta para outra, um medidor de suspeita e consequências. Nada de técnica ou procedimento: só números, nomes de ações e resultados.

Código: `Assets/OpwnWorld/Simulation/Crime/CrimeBadge.cs` (`CrimeSystem`, parcial). Números: `Resources/Content/badge.json`. Eventos: `Resources/Content/events_badge.json`. Testes: `Tests/EditMode/BadgeTests.cs`.

## O que existe

**Estado** (`CrimeState.badge`, classe `BadgeState`): `suspicion` (0 a 100), `guns` (armas desviadas na mão), `depot` (armas no depósito de apreensões), `gangGuns` (estoque da facção), `protectedBiz` (comércios que pagam), contadores (`taken`, `sold`, `deals`, `complaints`, `collected`, `earned`), `inquiry` e `inquiryDay`, `barred` (nunca mais policial), `lowUntil` (prometeu ficar quieto), `cool` (esperas por ação), `armsRun` (a entrega do lado do criminoso). `CrimeSystem.OnTheForce` vale quando o emprego do jogador é `policial`.

**Depósito de apreensões** ("Desviar armas do depósito", na delegacia): tira uma arma para `guns`. Chance = base 0,42 + disciplina/300 + furtividade/250 + 0,05 por nível do posto, menos 0,2 sob inquérito e menos suspeita/400 (limites 10% a 90%). Acerto: suspeita +2. Falha: suspeita +14, e 20% das falhas viram "falha feia": a suspeita sobe a 50 e o inquérito abre. O depósito começa com 4 armas, guarda no máximo 8 e enche toda semana: 0,5 + 0,03 por ponto de pressão da polícia sobre a facção (`gangHeat`), com sorteio por hash para a fração. O jogador carrega no máximo 3 armas.

**Vender armas** (no esconderijo): a facção compra por 220 (preço no índice 1) cada, até 3 por visita, da conta da facção para o dinheiro guardado (`TransferUpTo`). Cada arma: nome na rua +1,5 e suspeita +2,5. A facção guarda o que comprou em `gangGuns`. Também dá para ficar com uma arma (item `arma`, suspeita +1).

**Lado do criminoso** (membro da facção, posto 2 ou mais, que não é policial; no esconderijo):
- Comprar uma arma desviada: 60% do preço da pistola no mercado anônimo (900 no índice 1), paga à conta da facção.
- Serviço "Buscar armas desviadas": paga 110 (mais 10% por posto), prazo de 3 dias. Pegar o pacote na delegacia tem risco = 0,12 + presença policial do bairro x 0,25 + atenção da polícia/320 - furtividade/300 (3% a 60%). Ser pego é o caso "Tráfico de armas desviadas", gravidade 4, evidência 85, e prisão. Entregar no esconderijo paga e põe 2 armas no estoque da facção. Atrasar custa nome na rua; sumir com o pacote deixa a facção hostil por 14 dias. É uma máquina própria (`ArmsRunState`), sem mexer na entrega comum.
- Sem policial jogador, o estoque da facção cresce sozinho (um contato corrupto abstrato): sorteio por hash semanal de 35%, no máximo 12.

**Influência** (página "Por fora", na delegacia). Chance = base + 0,05 por nível + (disciplina - 50)/400 - 0,2 sob inquérito - suspeita/500. Cada uma tem espera (dias) e some a suspeita de acerto e de falha (a falha também pode virar inquérito pela "falha feia").

| Ação | Quem paga | Preço (índ. 1) | Base | Suspeita (acerto / falha) | Espera |
|---|---|---|---|---|---|
| Avisar a facção de uma operação | conta da facção | 120 | 62% | +6 / +14 | 3 dias; pressão sobre a facção -18 |
| Sumir com um inquérito | um comércio escolhido por hash (ou o mundo, se nenhum puder) | 220 | 55% | +12 / +22 | 5 dias |
| Aliviar a própria ficha | o jogador paga 80 | 80 | 50% | +16 / +26 | 7 dias; evidência do pior caso -30 (falhar: +10) |
| Liberar um detido | a casa de um morador (hash), no máximo metade do saldo | 180 | 60% | +8 / +16 | 4 dias |

**Proteção** ("Cobrar proteção dos comércios"): o policial inclui comércios do bairro da delegacia numa lista (máximo 1 + 1 por nível do posto). Chance de o dono aceitar: 60% + 7% por nível; se recusar, suspeita +10. Toda semana cada comércio paga 20 (ou 15% do saldo, o que for menor) da conta do negócio para o dinheiro guardado (`weekCosts` do negócio sobe), soma suspeita +1,5 e, por sorteio de hash (5% + suspeita/500), gera uma reclamação (suspeita +10). Dá para largar um comércio. Fora da corporação a lista se esvazia.

**Suspeita**: cai nos dias quietos (sem nada por fora há 2 dias), 0,4 + desempenho/100 x 0,5 por dia. Em 50 abre o inquérito, com um evento que o jogador responde: ficar quieto 14 dias (a suspeita cai e a ação por fora para), pôr a culpa num colega (chance 45% + disciplina/400 + 5% por nível: acerto leva a suspeita a 25, erro soma 20), pagar um superior (150, leva a suspeita a 25) ou confessar (demissão, caso, prisão com pena pela metade). Sob inquérito toda ação por fora é mais arriscada (-20 pontos de chance) e a suspeita sobe 1,5 vez mais. O inquérito se encerra sozinho abaixo de 30 e não reabre por 14 dias. Em 100: o policial é preso na delegacia, demitido (`career.Fire`), abre-se o caso `corrupcao_policial` ("Corrupção policial", gravidade 4, evidência 95), as armas na mão são apreendidas (voltam ao depósito), a marca `pol_expulso` é dada e `Arrest`. Quem foi demitido por isso nunca mais é contratado como policial (`BarsProfession`).

**Lado honesto** ("Denunciar um esquema"): só com suspeita abaixo de 20, sem nunca ter vendido nada (armas, influência ou proteção) e sem armas na mão. Desempenho +12, reputação +4, marca `pol_integro`, a facção fica hostil por 28 dias, a pressão sobre ela sobe 15 e há uma operação contra o caixa dela. Só uma vez.

**Eventos** (13, em `events_badge.json`; condição `badge`, efeito `badge`): colega oferecendo parte, comerciante pedindo "ajuda", inquérito (perguntado direto com `sim.events.Ask`), jornalista, favor da facção, superior que reparou, colega íntegro em dúvida, contagem no depósito, denúncia anônima, novato, elogio, ex-colega expulso, oferta de pistola barata (para membro da facção). Chaves de condição: `officer`, `suspicionAbove`, `suspicionBelow`, `inquiry`, `dirty`, `honest`, `protected`, `guns`, `gangRank`, `canPay`, `levelAtLeast`, `barred`, `depotAbove`, `gangStock`. Chaves de efeito: `susp`, `lowprofile`, `blame`, `pay`, `confess`, `share`, `heat`, `street`, `returnGun`, `buy`, `close`.

**Marcas**: `pol_integro`, `pol_expulso` (lista `CrimeSystem.BadgeMarks`, declaradas em `events_badge.json`).

## Telas

- Na delegacia, só para policial: opção "Por fora" abre a página (situação, depósito, influência, proteção, denúncia).
- No esconderijo: policial vê "Vender armas desviadas"; membro de posto 2 ou mais (não policial) vê "Armas da polícia" (comprar e a entrega). Na delegacia, quem tem o serviço de buscar armas vê "Pegar o pacote combinado".
- Todo botão mostra preço, chance e suspeita.

## Determinismo e dinheiro

`BadgeDay` e `BadgeWeek` não usam `sim.Rng` nem `sim.NewId`: só `Rng.Hash01` com sal fixo (9101, 9102, 9301, 9401, 9402). Exceção consciente: a prisão do policial por suspeita 100 abre um caso (`OpenCase` usa `NewId`) e chama `Arrest`; isso só acontece a um policial que chegou lá. A conta de dinheiro guardado é criada na primeira ação do jogador, nunca pelo relógio. Nenhum dinheiro é criado ou destruído: tudo é `Transfer` ou `TransferUpTo` entre contas existentes (a conta do mundo e a do tesouro já eram fontes ilimitadas).

## Equilíbrio medido

Simulação de 20 semanas, 8 sementes por linha, policial de nível 0 (Agente) e de nível 3 (Tenente), preço índice 1. O jogador sempre responde ao inquérito com a primeira opção (ficar quieto). Salário médio de um Agente: cerca de 380 por semana (1 516 em 28 dias). "Ganho" é o total entrando por fora (armas, influência, proteção).

| Nível | Estilo | O que faz por semana | Ganho médio em 20 semanas | Presos | Semana média da prisão | Inquérito aberto |
|---|---|---|---|---|---|---|
| 0 | cuidadoso | 1 desvio e venda, 1 comércio | 2 205 | 0 de 8 | - | 8 de 8 |
| 0 | moderado | 2 desvios e venda, 2 comércios, 1 influência a cada 2 semanas | 2 274 | 3 de 8 | 12,7 | 8 de 8 |
| 0 | ganancioso | 3 desvios e venda, 2 influências, tudo que a lista permite | 999 | 8 de 8 | 4,5 | 8 de 8 |
| 3 | cuidadoso | igual | 3 213 | 0 de 8 | - | 8 de 8 |
| 3 | moderado | igual | 3 543 | 0 de 8 | - | 8 de 8 |
| 3 | ganancioso | igual | 3 076 | 6 de 8 | 12,7 | 8 de 8 |

Leitura: o ganancioso de nível baixo cai em cerca de um mês; o de nível alto dura mais de três meses porque as chances e o limite de comércios crescem com o posto. O cuidadoso passa por inquérito mas, ficando quieto, não é preso nas 20 semanas.

## Para a camada visual

Campos de estado que um animador pode ler (todos em `sim.state.crime.badge`, mais `sim.crime`):

- `suspicion` (0 a 100): medidor de olhares; `SuspicionLabel(suspicion)` dá o texto.
- `inquiry` (bool) e `inquiryDay`: inquérito aberto, para cena de sala de interrogatório e câmeras.
- `guns` (0 a 3): armas escondidas na mochila ou no armário; `kept` e o item `arma` do jogador.
- `depot` (0 a 8): quantas armas aparecem no depósito de apreensões; `gangGuns` (0 a 12): estoque na mesa do esconderijo.
- `protectedBiz`: lista de comércios que pagam (envelope na caixa registradora).
- `armsRun.carrying` e `armsRun.pickup`/`drop`: pacote na mão do criminoso.
- `barred` e a marca `pol_expulso`: policial expulso; `pol_integro`: honra.
- `sim.crime.OnTheForce`: uniforme; `sim.crime.Hostile`: clima no esconderijo.
- `lowUntil`: período de "quieto", câmera e luz mais discretas.
