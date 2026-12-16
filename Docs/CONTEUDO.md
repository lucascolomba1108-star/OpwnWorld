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

## Atividade

Ver `ActivityDef` em `ContentDefs.cs`. Em resumo: `places` (tipos de lugar ou de objeto que a oferecem), `minutes`,
`cost`, `minAge`/`maxAge`, `needs` e `gains` por hora, `effects` uma vez ao terminar, `category`
(`ActivityCategories`), `frequency` (`several_daily`, `daily`, `weekly`, `yearly`, `occasional`), `openFrom`/`openTo`.
Uma atividade precisa mexer em necessidade, atributo, habilidade, casa ou relação: nada de opção sem consequência.

## Como conferir

```sh
dotnet test tools/SimTests -c Release --filter "FullyQualifiedName~LifeMarkTests|FullyQualifiedName~InterviewTests|FullyQualifiedName~BondTests|FullyQualifiedName~BankTests|FullyQualifiedName~HouseholdTests|FullyQualifiedName~InternationalSettingTests|FullyQualifiedName~ProfessionCatalogTests"
```
