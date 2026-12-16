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
| `marks.json` | Marcas da vida usadas por mais de uma parte |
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
  `arrest`, `followup` (só acontece quando um efeito `later` o agenda).
- `cooldownDays`: o ano tem 28 dias. 28 = no máximo uma vez por ano.
- `once`: acontece no máximo uma vez na vida.
- `weightKey`: `need.x`, `attr.x`, `skill.x` ou `trait.x`. Peso multiplicado por valor/50 (0 no mínimo da escala, 2 no
  máximo); `weightInvert` inverte.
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
menos `value` dias).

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
| `rel` | `npc`, `parents`, `friends`, `classmates`, `coworkers`, `boss` | afinidade |
| `personality` | `extroversion`, `ambition`, `kindness`, `diligence` | centésimos (5 = +0,05 na escala 0–1) |
| `flag` | id da marca | 1 ganha, -1 perde |
| `later` | id de um evento `followup` | dias até acontecer; a pessoa do evento é a mesma |
| `npcMood`, `npcMemory` (text), `npcMoney` | — | o que a pessoa do evento sente, lembra e paga ou recebe |
| `stat`, `food`, `item`, `job`, `fire`, `log`, `crime`, `quality`, `bizcash` | ver `Effects.cs` | |

## Marca da vida

```json
{"id": "fumante", "name": "Fumante", "desc": "O cigarro cobra a conta aos poucos.", "tone": "bad",
 "fadeDays": 0, "hidden": false, "seasonal": [{"type": "need", "key": "health", "value": -1.5}]}
```

Uma marca é o que uma escolha deixa no jogador por muito tempo. Ela aparece em Personagem → Marcas da vida, pode ter
efeito a cada estação (`seasonal`), pode passar sozinha (`fadeDays`) e, principalmente, é consultada por outros
eventos: a decisão dos dez anos volta aos trinta. Toda marca precisa ser ganha em algum lugar e precisa mudar algo
(condição de outro evento ou efeito sazonal); os testes de `LifeMarkTests` cobram as duas coisas.

## Atividade

Ver `ActivityDef` em `ContentDefs.cs`. Em resumo: `places` (tipos de lugar ou de objeto que a oferecem), `minutes`,
`cost`, `minAge`/`maxAge`, `needs` e `gains` por hora, `effects` uma vez ao terminar, `category`
(`ActivityCategories`), `frequency` (`several_daily`, `daily`, `weekly`, `yearly`, `occasional`), `openFrom`/`openTo`.
Uma atividade precisa mexer em necessidade, atributo, habilidade, casa ou relação: nada de opção sem consequência.

## Como conferir

```sh
dotnet test tools/SimTests -c Release --filter "FullyQualifiedName~LifeMarkTests|FullyQualifiedName~HouseholdTests|FullyQualifiedName~InternationalSettingTests|FullyQualifiedName~ProfessionCatalogTests"
```
