# OpwnWorld — Esportes, times e campeonatos

Código em `Assets/OpwnWorld/Simulation/Sports` (`sim.sports`, estado em `GameState.sports`). Conteúdo em
`sports.json` (esportes e times) e `events_sports.json` (lances de partida, eventos de quem joga e marcas).
Nada foi mudado na camada visual: as opções aparecem no campo ou quadra de cada time e no aplicativo **Esportes**.

## Esportes e times

Três esportes coletivos, cada um com uma liga de seis times: três de Northvale, um de Coral Bay, um de Silverpine e
um de Willow Creek.

| Esporte | Placar | Dias | Times |
|---|---|---|---|
| Futebol | gols, com empate na liga | quarta e domingo, 16h | Riverside Rovers, Maple Grove United, Golden Hills Athletic, Coral Bay Gulls, Silverpine Lynx, Willow Creek Harvest |
| Basquete | pontos, prorrogação no empate | terça e sábado, 19h | Riverside Hoops, Maple Grove Owls, Lakeside Herons, Coral Bay Tides, Silverpine Peaks, Willow Creek Foxes |
| Vôlei | melhor de cinco sets | segunda e sexta, 19h | Golden Hills Aces, Old Town Guild, Hillcrest Hawks, Coral Bay Waves, Silverpine Frost, Willow Creek Larks |

Cada time tem um campo ou quadra da cidade como casa, uma conta própria, um treinador e um elenco de seis moradores
de verdade da cidade dele (17 a 32 anos na entrada, até 38 no elenco). Ninguém joga em dois times. Todo ano quem
morreu, passou da idade ou se mudou sai, e os melhores jovens da cidade entram.

## O campeonato

O ano de 28 dias tem oito datas por esporte (duas por semana):

1. Rodadas 1 a 5: todos contra todos, uma vez. Vitória vale 3 pontos e empate 1 (no vôlei, 3 a 2 vale 2 pontos para
   quem vence e 1 para quem perde).
2. Semifinais: 1º contra 4º e 2º contra 3º, na casa do mais bem colocado.
3. Final. No futebol, empate em mata-mata vai para o desempate.
4. A oitava data fica livre.

A força de um time soma histórico (60%), nível do elenco (40%), moral, treinador e 3 pontos por jogar em casa.
O nível de cada jogador do elenco junta o corpo dele e o treino que o clube dá (clubes melhores treinam melhor).
Vencer sobe a moral e a força; a cada ano novo, 40% da força volta para o ponto de partida do time, para que
ninguém ganhe para sempre. Medido em 30 anos de uma cidade: o favorito de cada esporte ficou com 11 a 14 títulos,
cinco ou seis times diferentes foram campeões e todos tiveram bilheteria. O campeão ganha um título, um prêmio em
dinheiro e uma notícia no celular.

Partidas que ninguém joga nem assiste são resolvidas na virada do dia, com sorte própria de cada partida: não
consomem o sorteio do jogo nem criam identificadores, então a mesma cidade joga sempre o mesmo campeonato e um jogo
carregado continua igual ao que não foi interrompido.

**Dinheiro.** A bilheteria (do resto da cidade para o clube da casa) e o prêmio são transferências; o ingresso do
jogador vai para o clube da casa; o salário do atleta sai do caixa do clube, com imposto de renda. O clube guarda uma
reserva e devolve o excedente. Nenhum dinheiro é criado.

## Jogar

- **Peneira** (16 a 38 anos, morando na cidade do time): 1h30 no campo do time. A chance compara o nível do jogador
  (corpo e cabeça que o esporte pede, 55%, e a habilidade "Esporte e condicionamento", 45%) com o nível do elenco.
  Quem está em forma e nunca treinou tem perto de metade da chance nos times fracos e pouca nos fortes; treinar abre
  a porta. Quem foi atleta ou campeão na escola chega na frente. Reprovado, volta em 14 dias. Um time de cada vez.
- **Treino** (uma vez por dia, das 7h às 21h): melhora físico e habilidade, sobe o conceito com o treinador e o
  ritmo de jogo, e aproxima de dois companheiros por sessão. Semana sem treino derruba o conceito, mais ainda com
  treinador exigente.
- **Titular ou reserva:** conceito de 45 para cima começa jogando e decide dois lances; abaixo disso entra em metade
  dos jogos, para um lance.
- **Dia de jogo:** apresentar-se no campo do time entre duas horas antes e meia hora depois do início (jogo fora de
  casa em outra cidade custa mais 1h30 de viagem). Os lances chegam como decisões (15 em `events_sports.json`:
  pênalti, último arremesso, saque no set point...), e o resultado de cada uma depende de habilidade e atributos.
  Um gol do jogador aparece no placar. No fim sai a nota (2 a 10), que mexe no conceito, no ritmo, na reputação e no
  humor.
- **Ir aos jogos sozinho** (ligado por padrão no aplicativo): quem não vai por conta própria é levado pelo
  personagem, sem decidir lances e com nota um pouco menor. Desligado, jogo perdido é falta: o conceito cai e a
  terceira falta do ano termina em dispensa.
- **Lesões:** podem vir de um lance ou de jogar cansado; tiram de treinos e jogos por alguns dias, sem culpa nas faltas.
- **Contrato profissional:** três jogos no ano com nota média de 6,8 e conceito de 60 trazem a proposta. O salário é
  pago por estação pelo clube. Ano ruim (média abaixo de 5) e o contrato não é renovado; ano bom (7 ou mais) e o
  salário sobe 10%. Com média de 7,3, um time mais forte da mesma cidade faz um convite.
- **Títulos e marcas:** `s_campeao`, `s_craque` (melhor do campeonato, média de 7,5) e `s_veterano` (despedida aos
  39 com 20 partidas ou mais).
- Quem continua a partida como um descendente que já estava num elenco segue jogando naquele time.

## Torcer

- Escolher um time por esporte: vitórias, derrotas e títulos dele mexem com o humor.
- Assistir a um jogo em casa do time, no dia: ingresso pago ao clube, cerca de duas horas, e o jogo acontece diante
  do jogador.

## Treinador

Código em `SportsCoaching.cs`; números em `sports_careers.json` (bloco `coach`). A mesma ideia das oportunidades da
política: o avanço nunca depende de uma alavanca só, começa-se pequeno e sobe-se uma escada.

**Currículo.** A nota de 0 a 100 que os clubes leem soma: partidas como atleta (0,5 por partida, até 25), carreira
completa (`s_veterano`, 8) e títulos como atleta (4 cada, até 12), o curso de Educação Física (15), habilidade em
esporte (25% do valor) e em gestão (12%), reputação (10%), semanas em comissões técnicas (0,5 cada, até 10) e títulos
como treinador (5 cada, até 15). O aplicativo mostra cada parcela em "Seu currículo".

**A escada.**

| Degrau | Como se chega |
|---|---|
| Auxiliar técnico | 18 anos. Pela oportunidade "Uma vaga de auxiliar técnico" (bater na porta, com a chance à vista: cerca de 22% para um desconhecido e 70% para um veterano com o curso) ou pelo convite "Convite para a comissão técnica" (só para quem se despediu como veterano). Entra no clube mais fraco da cidade; ganha 40% do que ganharia o treinador |
| Treinador de um time fraco | 21 anos. O cargo abre quando o treinador morador sai (passou dos 70 anos, morreu, mudou de cidade ou foi demitido pela diretoria depois de terminar 3 posições abaixo do esperado, com 60% de chance). O clube escolhe entre os candidatos: o jogador concorre com a nota dele contra a do melhor morador da cidade (`12 + 14 × nota do morador + 0,3 × (força do clube − 35)`). Exige uma nota mínima (`18 + 0,5 × (força − 35)`: de 18 num clube fraco a 43 no mais forte) |
| Times melhores | Depois de um bom ano (confiança 65 ou mais e posição igual ou melhor que a esperada) um clube mais forte da mesma cidade convida. Os títulos viram marcas e entram na nota |

A chance de ganhar a vaga é `0,5 + (nota + vantagem − nota do rival) / 30`, entre 2% e 97%; o jogador a vê antes de
se candidatar. Quem já é auxiliar do clube leva a vantagem de estar na casa (6 pontos mais metade da confiança do
treinador sobre 6) e entra na disputa sem mandar currículo. A vaga fica aberta uma semana (vaga que cai quando o
jogador não tem currículo para ela é preenchida na hora, como sempre foi). Quem foi demitido não volta ao clube por
56 dias. Quem joga num esporte não treina nele (e nunca no mesmo time); a escalação de um time é a de quem o comanda.

**O trabalho do treinador.**

- **Foco da semana:** físico (condição +2,0, moral −1,5, risco de lesão ×1,6), tática (entrosamento +2,0), descanso
  (moral +4, risco ×0,3, lesionados voltam 3 dias antes) ou base (força do clube +0,25 por semana, um pouco de tática,
  moral −0,5). Os efeitos valem 60% sem treino dirigido e sobem 20 pontos percentuais por sessão dirigida (até 3 por
  semana, 1h30 cada, nos campos e quadras). Condição e entrosamento esfriam 20% e 15% por semana e valem 0,3 e 0,35 de
  força por ponto (teto 10).
- **Escalação:** até 2 nomes ficam no banco; quem começa define a média do time que entra em `Strength`. Lesionado sai
  do time (1,2 de força por desfalque) e os melhores do banco cobrem. Os outros times jogam com o elenco inteiro.
- **Dia de jogo:** ir ao campo (mesma janela do atleta) e decidir 1 ou 2 lances (mata-mata sempre 2) de contexto
  `coach` (11 em `events_sports_careers.json`: intervalo, resultado a defender, tudo ou nada, titular machucado, árbitro,
  pedido de tempo, aposta da base, torcida, e um de cada esporte). Cada ponto de vantagem vale 1,5 de força na partida
  (teto ±7), do mesmo jeito que o `playerEdge` do atleta. Sem comparecer: com "ir aos jogos sozinho" ligado o jogo é
  acompanhado sem decisões e sem falta; desligado, o auxiliar comanda sem vantagem e a confiança cai 5 (8 no mata-mata).

**Diretoria.** A confiança vai de 0 a 100 e começa em 60 (65 para quem foi promovido). Cada jogo move
`(resultado − esperado) × 18` (26 no mata-mata), onde o esperado vem da diferença de força sem as decisões
(`1 / (1 + e^(−diferença / 25))`). Fim do ano: `3 × (posição esperada − posição final)`. Título: +25 (e salário +8%).
Sessões dirigidas dão +0,5. A confiança zerada é demissão: marca `s_demitido`, reputação −2.

**Salário.** `220 + 3 × força do clube` por estação com o índice de salários 1 (um time de força 50 paga 370; o
auxiliar, 148), pago pelo caixa do clube com o imposto de renda do dia a dia (o mesmo do atleta profissional). Os
patrocinadores da cidade cobrem 60% do que o clube deve em salários da carreira do jogador (dinheiro do mundo para o
clube, nunca criado do nada). Clube sem caixa atrasa e o jogo avisa. Título: prêmio de 10% da premiação do clube.

**Marcas:** `s_auxiliar`, `s_treinador`, `s_treinador_campeao`, `s_demitido`; as boas contam como feitos em
`politics.json`. **Lances de vida:** 9 em `events_sports_careers.json` (condição `coach`).

## Empresário de atletas

Código em `SportsAgency.cs`; números em `sports_careers.json` (bloco `agent`).

**Começar.** A partir dos 18 anos, qualquer pessoa pode observar um treino nos campos e quadras ("olheiro"): 1h30,
uma vez por dia, reputação no ramo +0,4 (menos quanto mais alta) e a carreira de empresário começa. A reputação vai de 0
a 100:

| Reputação | Nome | Clientes que cabem |
|---|---|---|
| 0 | Olheiro de bairro | 2 |
| 15 | Agente iniciante | 3 |
| 35 | Agente de confiança | 4 |
| 55 | Empresário respeitado | 6 |
| 75 | Empresário de nome (`s_empresario_nome`) | 8 (teto 10) |

O teto é `2 + reputação / 12`.

**Carteira.** Propor representação a quem joga num time da cidade do jogador (conversa de 1h, no time ou pelo
aplicativo). A chance, sempre à vista, é `0,12 + 0,30 × reputação + 0,25 × negociação + 0,20 × afinidade
− 0,45 × (nível − 45) / 100`, mais 0,08 se os clientes (dois ou mais) estão bem atendidos (confiança média 65) e mais
0,25 para o talento jovem de uma oportunidade (entre 3% e 92%). Um "não" fecha a porta por 14 dias. Medido: 16% para
quem começa e 38% para um agente de reputação 40 e negociação 40, no mesmo atleta. Quem treina um time não representa os
atletas dele.

**Negócios.** Cada um custa 1h; o resultado usa a sorte do jogo (ação do jogador) e a chance aparece antes.

- **Contrato profissional** (ou aumento): `0,28 + 0,25 × negociação + 0,20 × reputação + 0,10 × (confiança − 50)/100
  + 0,6 × (nível do atleta − nível do elenco)/100 − 0,2 × (força do clube − 50)/100`, menos 0,18 se o agente pede mais
  (+15% de salário), menos 0,15 com o caixa apertado e zero sem caixa. O clube passa a pagar o atleta a cada estação
  (`proPay × (0,7 + força/200 + ajuste de nível)`); o atleta recebe o salário menos a comissão e menos o imposto, e o
  agente fica com a comissão (8% a 14%, conforme a reputação) também com imposto. Medido, no índice de salários 3,2:
  contrato de 1360 por estação e comissão de 135.
- **Transferência** para outro time do mesmo esporte (de qualquer cidade; quem muda de cidade segue no novo elenco): a
  taxa (`proPay × 2,5 × (0,5 + nível/100)`) vai do clube comprador ao vendedor, e o comprador paga ao agente 10% da taxa
  (15% quando o clube procurava o reforço). O elenco comprador solta o atleta mais fraco que não seja cliente; o
  vendedor completa o elenco com a cidade. A chance é `0,2 + 0,25 × negociação + 0,25 × reputação + 0,1 × (confiança −
  50)/100 + 0,7 × (nível − elenco comprador)/100`, mais 0,2 se o clube procura reforço. Medido: 39% num exemplo de taxa
  3119 e comissão de 312.
- **Fracasso:** o cliente perde 8 de confiança (10 na transferência), a reputação cai 1, e o clube não ouve o agente
  sobre ele por 7 dias. Cliente com confiança abaixo de 15 vai embora (reputação −2). Quem passa 14 dias sem contato
  perde 1,5 de confiança por semana; uma visita dá +4. Salário atrasado também pesa.
- Só os clientes que o jogador leva a um contrato ou transferência passam a ser pagos pelo clube.

**Oportunidades** (domínio `esporte`): "Um talento jovem aparece" (um jovem de até 22 anos aceita mais fácil por 28
dias) e "Um clube procura reforço" (transferência para ele fica mais provável e mais bem paga por 28 dias).
**Marcas:** `s_empresario`, `s_empresario_nome`, `s_grande_negocio`. **Lances de vida:** 8 (condição `agent`).

## Para escrever conteúdo

`sports.json`:

```json
{ "id": "futebol", "name": "Futebol", "kind": "goals", "average": 1.35, "squad": 6, "weekdays": [2, 6], "hour": 16,
  "minutes": 110, "unit": "gol", "units": "gols", "attrs": { "fitness": 1.0, "discipline": 0.4 },
  "proPay": 420, "ticket": 9, "prize": 5000 }
{ "id": "fut_riverside", "sport": "futebol", "name": "Riverside Rovers", "tag": "RIV", "town": "cidade",
  "home": "campo_rv", "rating": 50 }
```

`kind` é `goals`, `points` ou `sets`. Cada esporte precisa de um número par de times, quatro no mínimo.

Um lance de partida é um evento de contexto `match`; `{npc}` é o treinador. Vocabulário novo:

| Tipo | Uso |
|---|---|
| condição `sport` | `key`: o esporte que o jogador pratica |
| condições `inTeam`, `proAthlete`, `fan` | valor 1 ou 0 |
| efeito `match`, `key` vazio | pontos na nota da partida em curso |
| efeito `match`, `key` `goal` | gols ou pontos do próprio jogador na partida |
| efeito `match`, `key` `injury` | dias de lesão |
| efeito `match`, `key` `standing` ou `form` | conceito com o treinador, ritmo de jogo |
| efeito `rel`, `key` `teammates` | afinidade com o elenco e o treinador |
| condições `coach` | `key` vazio (qualquer cargo), `head` (treinador) ou `assistant` (auxiliar); valor 1 ou 0 |
| condições `agent`, `agentRep`, `clients` | começou a carreira de empresário (1 ou 0); reputação no ramo e número de clientes mínimos |
| contexto de evento `coach` | decisão à beira do campo; `{npc}` é o melhor jogador do elenco |
| efeito `coach`, `key` `edge` | pontos de vantagem no jogo em curso (1,5 de força cada, teto ±7) |
| efeito `coach`, `key` `trust`, `morale`, `condition`, `tactics`, `merit`, `hurt` | confiança da diretoria, moral do time, condição, entrosamento, confiança do treinador no auxiliar, dias de lesão do melhor jogador |
| efeito `coach`, `key` `assistant` | entra numa comissão técnica (usado pelas oportunidades) |
| efeito `agent`, `key` `reputation`, `trust` | reputação no ramo, confiança de todos os clientes |
| efeito `agent`, `key` `prospect`, `request` | aparece um talento jovem; um clube procura reforço |

## Estádios

Quatro clubes jogam em estádio (lugar do tipo `stadium`), e os demais em quadras e campos de bairro:

| Estádio | Bairro | Quem joga lá |
|---|---|---|
| Estádio Golden Hills | Golden Hills | Golden Hills Athletic (futebol) |
| Arena Lakeside | Lakeside | Lakeside Herons (basquete) |
| Estádio de Coral Bay | Harbor Village | Coral Bay Gulls (futebol) |
| Estádio de Willow Creek | Main Street | os três times de Willow Creek |

- **Público:** um estádio recebe 1,8 vez o público que o mesmo clube teria numa quadra (`sim.sports.Crowd`), e a
  bilheteria do clube sobe junto. Final dobra.
- **Consumo:** o que o público gasta nos bares do estádio (1,5 por pessoa, no índice de salários) vai para o caixa do
  próprio estádio, que é um estabelecimento com funcionários: seguranças, atendentes, vendedor, limpeza, recepção e
  treinador.
- **Shows:** o show pago da carreira musical aceita estádio (capacidade 4.000) para quem tem fama de nome nacional.
- **No mapa:** são os mesmos terrenos e os mesmos ids das quadras que existiam; só o tipo e o nome mudaram. Os jogos de
  quadra continuam disponíveis neles fora de dia de jogo.

