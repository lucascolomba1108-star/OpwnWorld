# Guia de conteúdo

Atividades, eventos e marcas da vida são dados. Quem escreve conteúdo edita JSON em
`Assets/OpwnWorld/Resources/Content/` e não toca em código. O conteúdo é validado ao carregar: um tipo de efeito
desconhecido, uma marca inexistente ou um evento de continuação que ninguém agenda fazem o jogo (e os testes) falhar
na hora, com o nome do item errado.

## Arquivos

| Arquivo | O que guarda |
|---|---|
| `activities.json`, `activities_city.json`, `activities_life.json` | Atividades. As três partes têm o mesmo formato (`{"activities": [...]}`) |
| `events.json`, `events_youth.json`, `events_adult.json`, `events_family.json`, `events_work.json` | Eventos. Mesmo formato (`{"events": [...], "marks": [...]}`); `marks` é opcional |
| `clubs.json` | Clubes da escola (ver "Clube" abaixo) |
| `politics.json`, `events_politics.json`, `opportunities.json` | Partidos, cargos, feitos, promessas, projetos de lei, debates e portas que se abrem (ver `Docs/POLITICA.md`) |
| `sports.json`, `events_sports.json` | Esportes, times, lances de partida e eventos de quem joga (ver `Docs/ESPORTES.md`) |
| `music.json`, `events_music.json`, `activities_music.json` | Instrumentos, tipos de show, gravadoras, lances de show, eventos de quem toca e marcas (ver `Docs/MUSICA.md`) |
| `marks.json` | Marcas da vida usadas por mais de uma parte |
| `tastes.json` | Gostos que as pessoas podem ter (e os lugares que cada gosto abrange) |
| `items.json` | Itens à venda; os que têm `gift` são presentes e falam a um ou mais gostos |
| `street.json` | Encontros de rua (têm marcador e horário; ver `StreetEventDef`) |

Um id repetido em duas partes é erro. Para acrescentar uma parte nova, inclua o nome em `ContentDatabase.EventParts`
ou `ActivityParts`.

Regras de texto: português, sem termos exclusivos de um país (a lista proibida está em
`InternationalSettingTests`), valores de dinheiro no texto como `{money:40}`, nome da pessoa do evento como `{npc}` e
o do jogador como `{player}`.

## Evento

```json
{
  "id": "aposta_colegas", "title": "Aposta entre colegas", "text": "{npc} desafiou você...",
  "context": "life", "weight": 1, "cooldownDays": 40, "once": false,
  "weightKey": "attr.charisma", "weightInvert": false, "npcRole": "classmate",
  "conditions": [{"type": "ageMin", "value": 10}, {"type": "student", "value": 1}],
  "choices": [
    {"label": "Aceitar", "result": "Você aceitou.",
     "conditions": [{"type": "moneyAbove", "value": 10}],
     "effects": [{"type": "need", "key": "stress", "value": 4}],
     "outcomes": [
       {"weight": 1, "weightKey": "attr.fitness", "result": "E ganhou.", "effects": [{"type": "money", "value": 10}, {"type": "flag", "key": "campeao_do_recreio"}]},
       {"weight": 1, "weightKey": "attr.fitness", "weightInvert": true, "result": "E perdeu.", "effects": [{"type": "money", "value": -10}]}
     ]}
  ]
}
```

- `context`: `life` (sorteio diário), `work` (turno de trabalho feito à mão), `manager` (decisão de quem gerencia),
  `arrest`, `followup` (só acontece quando um efeito `later` o agenda), `interview` (pergunta de entrevista de
  emprego; ver abaixo), `youth` (decisão da juventude levantada pelo código, nunca sorteada; ver `YouthSystem`:
  convite durante o castigo e a final do clube).
- `cooldownDays`: o ano tem 28 dias. 28 = no máximo uma vez por ano.
- `once`: acontece no máximo uma vez na vida.
- `weightKey`: `need.x`, `attr.x`, `skill.x`, `trait.x` (jeito de ser do jogador) ou `npc.x` (jeito de ser da pessoa
  do evento: `npc.kindness`, `npc.diligence`...). Peso multiplicado por valor/50 (0 no mínimo da escala, 2 no
  máximo); `weightInvert` inverte. Também vale `youth.popularity` (a popularidade de 0 a 100 do jogador entre 6 e 17
  anos; fora dessa idade pesa 1): é o que faz um colega popular sofrer menos com `bullying`.
- `npcRole`: `classmate`, `friend`, `parent`, `coworker`, `boss`, `neighbor`, `partner`, `rival`, `inviter`,
  `birthday`, `needy`, `sad_friend`. Sem alguém nesse papel o evento não acontece.
- `outcomes`: quando existem, um é sorteado (entre os que cumprem as próprias condições) e seus efeitos somam-se aos
  da escolha. É assim que se escreve um risco: a qualidade do jogador pesa no resultado.
- Toda escolha precisa mudar alguma coisa (o teste `NoChoiceIsWithoutConsequence` cobra).

### Condições

`ageMin`, `ageMax`, `employed` (emprego com turno), `hasJob`, `student` (escola básica), `inCourse`, `inTerm`,
`hasItem` (key), `needBelow`/`needAbove` (key), `attrBelow`/`attrAbove` (key), `skillAbove`/`skillBelow` (key),
`traitAbove`/`traitBelow` (key, 0–100), `moneyAbove`/`moneyBelow`, `savingsAbove`, `statAbove`/`statBelow` (key),
`profession` (key), `area` (key), `shift` (key), `managerial`, `dependent`, `familyArrears`, `hasFriend`, `hasPartner`,
`married`, `hasChild`, `hasRival`, `hasVehicle` (key `any` ou `motor`), `ownsBusiness`, `retired`, `educationMin`
(key `Fundamental`, `Medio` ou `Superior`), `weekend`, `season` (1–4), `city` (key: `cidade`, `praia`, `neve`,
`campo`), `recession`, `crime` (key), `flag` (key: marca; value 1 tem, 0 não tem), `flagDays` (tem a marca há pelo
menos `value` dias), `interviewArea` (key: família profissional da vaga da entrevista em curso), `creditAbove`/
`creditBelow` (score de crédito, 0–1000), `ownsHome` (tem imóvel próprio), `inDebt` (tem empréstimo ou financiamento
em aberto), `defaulted` (está na lista de maus pagadores), `grounded` (de castigo;
value 1 exige, 0 exige o contrário), `popularityAbove`/`popularityBelow` (0–100), `crowd` (key: turma do jogador:
`atletas`, `estudiosos`, `artistas`, `populares`, `rebeldes`; value 1 pertence, 0 não pertence).

Não existe "ou" entre condições: um evento que duas marcas diferentes destravam se escreve como dois eventos, ou com
a ramificação nas escolhas (cada escolha tem as próprias condições).

Nas condições de sim/não, `value` 1 exige e 0 exige o contrário.

### Efeitos

| Tipo | key | value |
|---|---|---|
| `need` | `health`, `energy`, `satiety`, `hygiene`, `happiness`, `stress` | pontos (0–100) |
| `attr` | `intelligence`, `communication`, `charisma`, `discipline`, `creativity`, `fitness`, `reputation` | pontos; eventos usam de 0,2 a 2 |
| `skill` | id de habilidade (`professions.json`) | pontos |
| `jobskill` | — | pontos na habilidade principal da profissão |
| `perf` | — | desempenho no emprego |
| `knowledge` | — | nota na escola básica |
| `money` | `""` mundo, `family`, `employer` | positivo recebe, negativo paga (preço no índice 1) |
| `rel` | `npc`, `parents`, `family`, `friends`, `classmates`, `coworkers`, `boss` | afinidade |
| `personality` | `extroversion`, `ambition`, `kindness`, `diligence` | centésimos (5 = +0,05 na escala 0–1) |
| `flag` | id da marca | 1 ganha, -1 perde |
| `later` | id de um evento `followup` | dias até acontecer; a pessoa do evento é a mesma |
| `npcMood`, `npcMemory` (text), `npcMoney` | — | o que a pessoa do evento sente, lembra e paga ou recebe |
| `raise` | — | por cento sobre o salário atual (o total negociado tem teto: `CareerSystem.RaiseCap`) |
| `interview` | `""` ou `raise` | pontos na entrevista em curso (soma limitada a ±24), ou por cento a mais na proposta (até 15) |
| `credit` | — | pontos no score de crédito (0–1000; começa em 500 aos 18) |
| `ground` | — | dias de castigo a somar (máximo 21 de uma vez); negativo encurta; sem efeito se o jogador não é dependente |
| `popularity` | — | pontos de popularidade (0–100) de quem tem de 6 a 17 anos |
| `stat`, `food`, `item`, `job`, `fire`, `log`, `crime`, `quality`, `bizcash` | ver `Effects.cs` | |

### Pergunta de entrevista

Candidatar-se a uma vaga com patrão abre uma entrevista de três perguntas, sorteadas entre os eventos de contexto
`interview` cujas condições valem (as de `interviewArea` pesam mais para a família da vaga). `{npc}` é quem
entrevista (o funcionário de cargo mais alto do lugar), `{job}` o cargo e `{place}` o lugar. Cada resposta precisa
ter um efeito `interview`, direto ou nos `outcomes`, e nenhuma resposta pode ter condição: sempre dá para responder.
Usar `npc.kindness` e `npc.diligence` nos pesos faz a mesma resposta cair de um jeito com um gerente gentil e de
outro com um exigente. Os testes de `InterviewTests` cobram essas regras e que cada família profissional com patrão
tenha a sua pergunta.

## Clube

`clubs.json`, formato `{"clubs": [...]}`. O jogador (6 a 17 anos) entra e sai no menu do lugar da escola; no máximo 2
ao mesmo tempo.

```json
{"id": "futebol", "name": "Time de futebol", "desc": "Treino depois da aula.", "minAge": 8, "maxAge": 17,
 "trains": {"fitness": 0.5, "charisma": 0.2}, "sessions": 2, "energy": 8, "stress": -1, "crowd": "atletas",
 "finale": "match", "finaleName": "Campeonato escolar", "finaleKey": "fitness",
 "joinMark": "y_atleta", "winMark": "y_campeao", "service": false}
```

- `trains`: atributo ou habilidade e pontos por sessão. As sessões da semana (`sessions`, de 1 a 5) valem na
  proporção dos dias de aula frequentados; de castigo, com pais exigentes, não acontecem.
- `crowd`: turma que o clube alimenta (vazio ou uma das cinco).
- `finale`: `match`, `recital`, `olympiad` ou `none`, no fim do ano. `finaleKey` é o atributo ou habilidade que
  pesa no resultado. Vencer ou ir ao pódio dá popularidade, reação da família e a marca `winMark`; nos clubes
  acadêmicos (`olympiad`) fica um bônus duradouro na nota do exame de admissão. Dias antes, um evento `youth` deixa
  o jogador escolher como se preparar.
- `joinMark`/`winMark`: ids de marca da vida existentes. `service` marca o clube de voluntariado.

O `ContentDatabase` valida idades, sessões, chaves de `trains`, turma, tipo de final e marcas.

## Marca da vida

```json
{"id": "fumante", "name": "Fumante", "desc": "O cigarro cobra a conta aos poucos.", "tone": "bad",
 "fadeDays": 0, "hidden": false, "seasonal": [{"type": "need", "key": "health", "value": -1.5}]}
```

Uma marca é o que uma escolha deixa no jogador por muito tempo. Ela aparece em Personagem → Marcas da vida, pode ter
efeito a cada estação (`seasonal`), pode passar sozinha (`fadeDays`) e, principalmente, é consultada por outros
eventos: a decisão dos dez anos volta aos trinta. Toda marca precisa ser ganha em algum lugar e precisa mudar algo
(condição de outro evento ou efeito sazonal); os testes de `LifeMarkTests` cobram as duas coisas.

## Gosto e presente

```json
{"id": "livros", "name": "livros", "places": ["library", "bookstore"], "trait": "diligence", "minAge": 6, "maxAge": 120}
```

Cada pessoa ama dois gostos e não gosta de um, sorteados uma vez por fase da vida (criança, adolescente, adulto) e
guardados no save; `trait` puxa o sorteio para quem tem aquele jeito de ser. O jogador descobre os gostos
conversando, presenteando e saindo junto. `places` são os tipos de lugar que o gosto abrange: um passeio num lugar
amado rende mais, e num lugar de que a pessoa não gosta rende menos. Um item com `"gift": "livros"` é um presente
que vale mais para quem ama esse gosto e menos para quem não gosta dele (`"gift": ""` agrada um pouco a qualquer um).

## Banco, crédito e imóveis

Regras em `Simulation/Economy/BankSystem.cs` (`sim.bank`); o estado fica em `GameState.credit` e vai para o save.

- **Score** (0–1000, começa em 500): sobe com parcela paga em dia, emprego estável, reserva guardada e contas da
  casa em ordem; cai 35 por parcela em atraso, 12 por estação com a casa em atraso e 150 quando a dívida vence de vez.
- **Empréstimo pessoal**: a partir de 300 de score, com renda. O limite vai de meio pagamento a um ano de pagamentos
  (salário líquido por estação), os juros caem com o score e as parcelas não passam de 35% da renda. Três parcelas
  seguidas sem pagar põem o nome na lista de maus pagadores: nenhum crédito até regularizar.
- **Imóveis**: toda moradia que se aluga também se compra. Valor = aluguel × 60 × fator do bairro. Cada bairro tem
  o seu fator (0,55–1,9), que sobe na expansão, cai na recessão e com juros altos, e volta devagar à média. À vista,
  ou financiado a partir de 400 de score (entrada mínima de 20%, ou 10% com score 700+; parcelas até 40% da renda).
  Compra paga 3% de imposto; venda paga 5% de corretagem e 10% de imposto sobre o ganho.
- **Dono**: quem mora no que é seu não paga aluguel, mas paga condomínio e imposto do imóvel a cada estação. Um
  imóvel em que não se mora pode ser posto para alugar (o inquilino aparece conforme a procura no bairro; a
  administradora fica com 10%). Financiamento com três parcelas sem pagar: o banco toma o imóvel, vende às pressas e
  o antigo dono continua morando lá, de aluguel.
- **Testamento**: no app do banco o jogador reparte o patrimônio entre família, amigos e caridade. Sem testamento
  vale a lei (cônjuge e filhos; na falta, pais e irmãos). Ao morrer, os imóveis são vendidos, as dívidas pagas e o
  resto entregue; quem foi lembrado e quem ficou de fora guardam isso na memória.

Todo o dinheiro continua em circuito fechado: empréstimo sai do banco, juros voltam para ele, impostos vão para o
tesouro e compra e venda passam pela conta do mundo.

## Trabalho: chefe, colegas, salário, casa e estágio

Código em `Simulation/Career/WorkLife.cs` (`sim.work`, estado em `GameState.work`). Aparece na conversa com o
gerente, no local de trabalho, e nas linhas "O dia a dia" do aplicativo de carreira.

**O chefe** é quem está acima do jogador no mesmo estabelecimento (ou o dono). O jeito de chefiar vem da
personalidade dessa pessoa:

| Estilo | Quando | O que muda |
|---|---|---|
| Exigente | dedicado e pouco gentil | adverte mais cedo (desempenho < 28), dias mais estressantes, aumento mais raro e maior (8%), promove quem passa de 75 |
| Parceiro | muito gentil | adverte tarde (< 17), dias mais leves, aumento e trabalho de casa mais fáceis |
| Político | muito ambicioso | a afinidade com ele pesa nos aumentos e multiplica a chance de promoção (0,5 a 1,5) |
| Ausente | pouco dedicado | quase não adverte (< 15), aceita trabalho de casa, mas repara menos em quem merece |
| Equilibrado | os demais | decide pelo desempenho |

**Colegas.** O clima é a média da afinidade com quem trabalha no mesmo lugar; entra na avaliação da estação
(de -3 a +5 pontos) e no estresse dos dias trabalhados. Um colega com mágoa do jogador tira 3 pontos da avaliação e,
uma estação em cada quatro, espalha uma versão ruim do seu trabalho (-4 de desempenho).

**Salário.** Três conversas possíveis, com o mesmo intervalo entre pedidos:

- *Pelo que você entrega*: depende do desempenho, da comunicação, do estilo do chefe e da afinidade com ele. +6% (+8% com chefe exigente).
- *Com uma proposta de fora*: quem tem desempenho de 68 para cima recebe, de tempos em tempos, uma proposta de outra empresa
  do mesmo ramo (8% a 20% a mais, válida por 14 dias). O chefe cobre (a proposta e um pouco mais) ou não; a proposta pode ser aceita:
  mesmo nível, o salário prometido, e metade do caminho até a próxima promoção recomeça.
- *Blefe*: +10% se colar. Se o chefe pedir para ver a proposta: -10 de afinidade, -5 de desempenho, a próxima
  conversa fica mais difícil e, com chefe exigente ou político, uma advertência (duas demitem).

**Trabalho de casa.** Profissões com `"remote": true` em `professions.json` (escritório e tecnologia) permitem combinar
de 1 a 3 dias por semana em casa, sempre os últimos da semana. A chance depende do chefe, do desempenho e do tempo de casa.
Num dia em casa: menos estresse, um pouco menos de alegria, e o desempenho anda conforme a disciplina (foco de 55% a 145%).
Cada dia combinado tira 7% da chance de promoção. Com o desempenho abaixo de 40, o chefe chama de volta.
O turno é cumprido pelo aplicativo de carreira, estando em casa.

**Estágio.** Quem cursa a formação que uma profissão exige (a partir de um terço do curso, 16 anos) pode ser contratado
antes do diploma: meio período, metade do salário de entrada. Com o diploma, a vaga vira emprego em período integral;
quem larga o curso perde o estágio.

## Concorrência entre empresas

Código em `Simulation/Business/Competition.cs`. Vale para as empresas do jogador que têm concorrentes do mesmo tipo
na mesma cidade.

- Uma casa cheia provoca os vizinhos: a cada estação há de 5% a 35% de chance (conforme o movimento) de um concorrente
  baixar os preços. A guerra dura 4 estações e tira 15% das vendas; metade do que o jogador perde vai para o caixa do concorrente.
- **Esperar**: ao fim, parte da clientela não volta (qualidade -0,02).
- **Igualar os preços**: margem 7% menor, 70% dos clientes ficam, a guerra dura a metade e o concorrente sai pior (qualidade -0,03).
- **Investir num diferencial**: dinheiro do caixa (250 x nível de reforma, pelo índice de preços); a pressão cai para 5% e a qualidade sobe 0,05 de vez.
- Depois de uma guerra há pelo menos um ano de paz.

## Família: casamento, divórcio, animais e gerações

Código em `Simulation/Relationships/KinSystem.cs` e `Succession.cs` (`sim.kin`, estado em `GameState.kin`).
Tudo aparece no aplicativo **Família** do celular e nas conversas com o par.

**Noivado e casamento.** O pedido de casamento cria um noivado, não o casamento. Os noivos escolhem:

| Estilo | Custo-base | Por convidado | O que muda |
|---|---|---|---|
| `civil` — só o registro | 40 | — | sem convidados, sem presentes |
| `casa` — festa em casa | 60 | 12 | convidados saem mais próximos, presentes menores |
| `salao` — festa num salão | 350 | 30 | presentes cheios, reputação |
| `grande` — grande celebração | 1200 | 60 | presentes maiores, mais reputação |

- Convidados: `familia`, `proximos` (família e amigos) ou `todos` (quem tem afinidade de 20 para cima), até 60 pessoas.
- Datas: 7, 14 ou 28 dias. Lua de mel opcional (450). Os valores seguem o índice de preços.
- O par paga até 35% da conta, conforme o que tem. Cancelar devolve metade e deixa mágoa.
- No dia: cada convidado ganha afinidade e uma lembrança, e dá um presente em dinheiro tirado da própria conta
  (nada é criado). Quem é próximo e ficou de fora guarda ressentimento.
- Acordo pré-nupcial: marcado antes do casamento, cada um sai com o que é seu. Um par ambicioso leva a mal.

**Divórcio.** O que cada um ganhou durante o casamento é somado e repartido.

- Amigável (afinidade de 35 para cima): metade para cada um, sem custo.
- Na justiça: honorários (180 + 4% do que está em disputa, pagos a um escritório de advocacia da cidade),
  a parte do jogador fica entre 35% e 65% conforme a habilidade de negociação, e o juiz decide a guarda.
- O que não puder ser pago no dia fica devendo e é cobrado a cada estação; atrasar derruba o score de crédito.
- Filhos menores ficam com um dos pais; o outro paga pensão por estação (45 por filho) até os 18 anos.
  Pensão atrasada pesa no score e na memória do filho.
- Um cônjuge deixado de lado por muito tempo vai embora e pede a partilha na justiça.
- Marca da vida: `k_divorcio`.

**Animais** (`pets.json`). Até 3 por casa. Comprar na loja ou adotar no abrigo (mais barato).

```json
{ "id": "cachorro", "name": "Cachorro", "price": 120, "shelterFee": 25, "upkeep": 35,
  "lifeYears": 13, "walks": true, "joy": 1.5, "calm": 1.2, "names": ["Biscoito", "Luna"] }
```

- `upkeep` é pago por estação à loja de animais; sem dinheiro o animal passa fome e adoece.
- `walks`: precisa passear; sem passeio a alegria cai mais depressa.
- `joy` e `calm`: felicidade e alívio de estresse que um animal contente dá por dia, multiplicados pelo vínculo.
- Um animal ignorado foge; um animal sem comida ou doente morre e deixa a marca `k_luto_pet`. A velhice chega em `lifeYears`.
- Criança ou adolescente pede aos pais: a chance depende do dinheiro da casa, das contas em dia e do jeito dos pais.
- Uma atividade com `"requiresPet": "cachorro"` (ou `"any"`) só aparece para quem tem o animal, e conta como cuidado.

**Árvore da família.** Avós, pais, irmãos, cônjuge, filhos, netos e os antepassados das gerações já jogadas, vivos ou não.

**Encontros.** A cada 21 dias, no mínimo, um parente pode chamar para uma reunião (`k_reuniao_familia`); a cada 10,
um amigo que você não vê há tempo pode aparecer na rua (`k_encontro_rua`). Os dois são eventos comuns de `events_family.json`.

**Continuar como descendente.** Quando a vida termina, a tela final lista filhos, netos e bisnetos.

- Só quem tem 6 anos ou mais pode ser jogado. Um menor precisa de um adulto: o outro pai, ou um avô, tio ou irmão adulto.
- A herança segue o testamento. A casa onde a família mora não é vendida; as empresas passam para o herdeiro adulto
  que mais herda (sem herdeiro adulto, são vendidas e entram no espólio).
- Onde o antepassado era melhor, o herdeiro sobe um quarto da diferença. Começa com nome limpo no banco e a própria história:
  memórias que os outros tinham do antepassado não passam para ele.
- A cidade continua a mesma: pessoas, empresas, preços, notícias e gangues seguem de onde estavam.

## Atividade

Ver `ActivityDef` em `ContentDefs.cs`. Em resumo: `places` (tipos de lugar ou de objeto que a oferecem), `minutes`,
`cost`, `minAge`/`maxAge`, `needs` e `gains` por hora, `effects` uma vez ao terminar, `category`
(`ActivityCategories`), `frequency` (`several_daily`, `daily`, `weekly`, `yearly`, `occasional`), `openFrom`/`openTo`.
Uma atividade precisa mexer em necessidade, atributo, habilidade, casa ou relação: nada de opção sem consequência.

## Como conferir

```sh
dotnet test tools/SimTests -c Release --filter "FullyQualifiedName~LifeMarkTests|FullyQualifiedName~InterviewTests|FullyQualifiedName~BondTests|FullyQualifiedName~BankTests|FullyQualifiedName~HouseholdTests|FullyQualifiedName~InternationalSettingTests|FullyQualifiedName~ProfessionCatalogTests"
```
