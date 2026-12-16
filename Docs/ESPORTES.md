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
quatro ou cinco times diferentes foram campeões e todos tiveram bilheteria. O campeão ganha um título, um prêmio em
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
