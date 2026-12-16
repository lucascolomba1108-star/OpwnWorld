# OpwnWorld — Política, eleições e oportunidades

Código em `Assets/OpwnWorld/Simulation/Politics` (`sim.politics`, estado em `GameState.politics`) e
`Simulation/Opportunity` (`sim.opportunities`). Conteúdo em `politics.json` (partidos, cargos, feitos, promessas,
projetos de lei), `events_politics.json` (debates, eventos e marcas) e `opportunities.json`.
Nada foi mudado na camada visual: tudo aparece nos aplicativos **Política** e **Oportunidades** e nas opções de
praças, centros comunitários e da prefeitura.

## A ideia

Ninguém se elege só com campanha, nem só com nome. Três coisas pesam, nesta ordem:

1. **Quem você é**: reputação e feitos (o que o eleitor pode apontar).
2. **Onde você chegou no partido**: sem prestígio lá dentro não há indicação.
3. **A campanha**: que só convence na medida da credibilidade dos dois primeiros.

E não há trilha fixa. As portas que existem dependem do que foi preparado; a sorte decide quando uma abre; o passado
pesa a favor e contra; e sempre dá para bater na porta, vendo a chance.

## Partidos

Três partidos fictícios num eixo só:

| Partido | Posição |
|---|---|
| Aliança Solidária | mais serviços públicos, pagos com mais imposto |
| União Cívica | centro: contas em ordem |
| Frente Liberal | menos imposto, menos Estado |

A escada dentro do partido vem do prestígio (0 a 100):

| Posto | Como se chega |
|---|---|
| Frequentador | ir a uma reunião (a partir dos 16 anos). Sem filiação o prestígio não passa de 20; quem some por 28 dias é esquecido |
| Filiado | prestígio 12 e a taxa de filiação |
| Militante | prestígio 35: pode organizar eventos |
| Dirigente | prestígio 55 |
| Liderança | prestígio 80 |

Sobe-se com reuniões (+3), panfletagem (+2), contribuição em dinheiro (até +6 por estação), eventos organizados (+6
quando enchem a casa) e resultados (eleição vencida +10). Cai com ausência, voto contra a orientação do partido (-3),
indicação perdida, desistência e escândalo.

## Seu nome: reputação e feitos

Os **feitos** são somados de 0 a 100 e aparecem um a um no aplicativo, a favor e contra:

- cargos exercidos, eleições vencidas, projetos de sua autoria aprovados, moradores atendidos;
- posto no partido, eventos que encheram a casa;
- negócio próprio e gente empregada, cargo de chefia, anos de trabalho, formação superior, curso de Gestão Pública;
- seguidores na rede social;
- marcas da vida listadas em `politics.json` (`deeds`): voluntariado, liderança no trabalho, títulos no esporte,
  palavra cumprida, entre outras;
- contra: escândalo, mandato perdido, promessa quebrada, condenações na ficha.

**Credibilidade** = metade reputação, metade feitos. É ela que diz quanto da campanha é ouvido: um desconhecido
aproveita 35% de cada ponto de campanha; um nome consagrado, 100%.

## Cargos

| Cargo | Onde | Idade | Reputação | Feitos | Prestígio no partido | Antes é preciso |
|---|---|---|---|---|---|---|
| Conselheiro municipal (9 cadeiras) | cidade | 18 | 15 | 0 | 15 | — |
| Prefeito | cidade | 21 | 35 | 12 | 35 | ter sido conselheiro, ou reputação 55 |
| Deputado (15 cadeiras) | país | 21 | 40 | 15 | 40 | conselheiro ou prefeito, ou reputação 60 |
| Senador (7 cadeiras) | país | 30 | 50 | 25 | 50 | deputado, prefeito ou ministro, ou reputação 70 |
| Presidente | país | 35 | 60 | 40 | 65 | deputado, senador, prefeito ou ministro, ou reputação 80 |
| Ministro | país | 25 | 40 | 15 | — | nomeação: só vem por oportunidade |

O "país" são as quatro cidades juntas. Prefeito e presidente têm no máximo dois mandatos seguidos.

## Eleições

- As cidades votam num ano, o país dois anos depois, e assim por diante; cada mandato dura quatro anos.
- No ano da eleição: indicação e registro até o dia 14, debates nos dias 16 e 19, votação no dia 21 e, para prefeito
  e presidente sem maioria, segundo turno no dia 28.
- **Cada morador adulto vota** no candidato que mais lhe agrada. Pesam: a distância entre o que ele pensa e o partido
  do candidato, o nome do candidato, o alcance da campanha no bairro (ou na cidade, em eleição do país), a relação
  pessoal com o jogador, a aprovação de quem já está no cargo, as promessas, o vento daquela eleição e um pouco de
  acaso próprio de cada eleitor.
- Para uma cadeira só (prefeito, presidente) a pessoa pesa mais que o partido; para cadeiras de uma câmara, o
  partido pesa mais.
- Os adversários são moradores de verdade, cada um no partido mais próximo do que pensa, e também têm histórico:
  idade, chefia, negócio, estar no cargo. Quem disputa cargo alto é gente de mais peso.
- O jogador também vota, no dia, pelo aplicativo.
- As eleições acontecem com ou sem o jogador, e saem nas notícias.

Medido numa eleição para conselheiro (12 candidatos, 9 cadeiras) e para prefeito (3 candidatos):

| Quem | Sem campanha | Com campanha completa |
|---|---|---|
| Desconhecido (reputação 15) | último | último, com 1,3% |
| Cidadão comum (reputação 40) | último | 9º: a última cadeira |
| Nome conhecido, com feitos (reputação 65) | 7º: entra | 1º |
| Prefeito: ex-conselheiro comum | 3º de 3 (14%) | 1º com 38%, vai a segundo turno |
| Prefeito: nome conhecido | 3º de 3 (31%) | vence com 72% |

## Campanha

- **Indicação**: pedida ao partido; a chance vem do prestígio, da reputação, dos feitos e da habilidade. Recusada,
  aquele cargo fica para outro nome nesta eleição.
- **Registro**: taxa paga ao tesouro; o jogador entra na cédula no lugar do nome mais fraco do próprio partido, e o
  partido põe algum dinheiro no caixa da campanha.
- **Caixa da campanha**: conta separada. Entra dinheiro de apoiadores (uma arrecadação por dia), do partido e do
  próprio bolso. Comícios e propaganda só saem dele.
- **Porta em porta** (grátis, 2 h, um bairro), **comício** (3 h, pago, um bairro, rende mais com comunicação e
  oratória), **propaganda** (paga, um pouco em todo lugar). Quanto mais gente já ouviu, menos cada ação rende.
  Comício e porta em porta também deixam um pouco de reputação: perder uma eleição ainda constrói o nome.
- **Promessas**: até duas, do nível do cargo. Agradam quem pensa parecido e afastam quem pensa o contrário.
- **Debates**: três momentos decididos pelo jogador (8 em `events_politics.json`). Faltar custa votos.
- **Pesquisa**: o aplicativo mostra a intenção de voto do dia.

## Mandato

- **Subsídio** por estação, pago pelo tesouro, com imposto de renda.
- **Toda semana há um projeto** (30 em `politics.json`). Conselheiros, deputados e senadores votam a favor, contra ou
  se abstêm; prefeito e presidente sancionam ou vetam o que a câmara mandou e podem propor um projeto; o ministro só
  propõe. Cada bancada vota conforme o lado do projeto; um bom negociador pode virar uma bancada a favor de um
  projeto seu.
- **O voto tem preço**: a rua aprova ou desaprova (aprovação do mandato), e o partido cobra quem vota contra a
  orientação. Sem votar, vale o voto do partido com metade do efeito, ou falta, conforme a opção no aplicativo.
- **O que passa muda o jogo**:

| Alavanca | Quem decide | Efeito |
|---|---|---|
| Imposto de renda | país | o imposto de todos os salários (até ±30%) |
| Imposto das empresas | país | o imposto sobre o lucro de todas as empresas (até ±30%) |
| Gasto público | país | aposentadorias e orçamento dos serviços públicos (até ±20%) |
| Policiamento | cada cidade | presença da polícia nos bairros da cidade |
| Verba das escolas | cada cidade | quanto se aprende nas escolas da cidade |

- **Promessas** são cobradas: cada uma só conta como cumprida quando a alavanca anda. No fim do mandato ficam as
  marcas "Palavra cumprida" ou "Promessa quebrada".
- **Aprovação** (0 a 100): votos, atendimento aos moradores, promessas, recessão (para quem governa), contas no
  vermelho (para presidente e ministro).
- **Escândalos**: aceitar o que não devia acumula risco; a cada estação pode vir à tona. Leve custa aprovação e
  nome; grave custa o mandato e oito anos sem poder se candidatar.
- Governos de outros (sem o jogador) não mexem nas alavancas nesta versão: elas só mudam em câmaras e governos de
  que o jogador participa.

## Oportunidades

`opportunities.json` descreve portas, não trilhas:

```json
{ "id": "op_vaga_na_chapa", "domain": "politica", "title": "Uma vaga na chapa", "text": "...",
  "needs": "Ser filiado, com prestígio no partido (20) e sem cargo",
  "conditions": [ { "type": "inParty", "value": 1 } ],
  "boosts": [ { "key": "politics.standing", "weight": 3 }, { "key": "attr.reputation", "weight": 1 } ],
  "chance": 0.3, "days": 21, "cooldownDays": 112, "knock": "Pedir a vaga à direção",
  "effects": [ { "type": "politics", "key": "ticket:council", "value": 1 } ] }
```

- `conditions`: quem pode sequer ser cogitado. `boosts`: o que aumenta o preparo (0 a 1): `attr.x`, `skill.x`,
  `mark.x`, `stat.followers`, `friends`, `politics.standing`, `politics.approval`, `politics.recognition`.
- A cada estação, uma porta possível abre com chance `chance` multiplicada pelo preparo (de 0,25 a 1,45 vezes).
  Fica na mesa por `days` dias e não volta antes de `cooldownDays`.
- `knock`: se preenchido, o jogador pode ir atrás por conta própria, com a chance à vista (10% a 95%, pelo preparo).
- O aplicativo mostra o que está na mesa, o que está ao alcance e o que falta para o resto.

As cinco de hoje são de política: convite para um partido, vaga na chapa, apoio de uma liderança, convite para o
ministério (só quando o governo é do seu partido) e convite para falar em público.

## Vocabulário para conteúdo

| Tipo | Uso |
|---|---|
| condições `inParty`, `campaigning`, `inOffice`, `executive`, `govParty` | valor 1 ou 0 |
| condições `party`, `office` | `key`: o partido ou o cargo |
| condições `approvalAbove`, `approvalBelow`, `exposureAbove` | valor de 0 a 100 |
| efeito `politics`, `key` `approval`, `standing`, `reach`, `exposure` | aprovação, prestígio no partido, alcance da campanha, risco de escândalo |
| efeito `politics`, `key` `debate` | pontos no debate em curso |
| efeito `politics`, `key` `fund` | dinheiro para o caixa da campanha |
| efeito `politics`, `key` `scandal` | estoura um escândalo de gravidade 1 a 3 |
| efeito `politics`, `key` `invite`, `ticket:cargo`, `minister`, `endorse` | usados pelas oportunidades |
| contexto de evento `debate` | momento de um debate; `{npc}` é o principal adversário |
