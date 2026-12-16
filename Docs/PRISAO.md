# OpwnWorld — Prisão

Código em `Assets/OpwnWorld/Simulation/Crime/CrimePrison.cs` (`sim.crime`, parte de `CrimeSystem`; estado em
`GameState.crime.prison`). Conteúdo em `events_prison.json` (acontecimentos e marcas) e no bloco `"jail"` de
`crime.json` (rotinas e números de equilíbrio). Tudo é regra de jogo abstrata: chances, números e consequências.
A tela é a página **Prisão** do aplicativo Sombra, enquanto o jogador está preso.

## A pena em semanas

- Pena de menos de 7 dias: passa de uma vez, como sempre passou (marca "Cumpriu pena" no fim).
- Pena de 7 dias ou mais: o julgamento termina com o jogador **dentro**, no dia da condenação. O tempo só anda quando o
  jogador passa a semana pela página, usa o avanço de tempo ou o jogo roda a rotina. A pena é um dia de soltura
  (`releaseDay`) que sobe e desce com os cortes e os acréscimos.
- Toda manhã da pena (`DayStart`) confere a soltura; a cada 7 dias contados da entrada fecha-se uma **semana**
  (`WeekEnd`): efeitos da rotina, comportamento, tensão, visitas e um acontecimento.
- **O jogo nunca espera.** Enquanto o relógio anda sozinho (avanço automático, rotina, `TestSupport.LiveDays`), a rotina
  é "ficar na sua" e os acontecimentos são respondidos pela primeira opção disponível. Só a semana pedida pela
  página (`RunWeek`) e as ações do jogador deixam decisões esperando resposta. Por isso a **primeira opção de todo
  acontecimento da prisão é a mais segura**.
- `RoutineSystem.RunBlock` entrega o tempo à prisão (`ServingBlock`) enquanto o jogador está preso: a agenda de fora
  não roda lá dentro. Quem sai do presídio sem querer volta na manhã seguinte.
- Comida, cama e higiene mínimas, como antes: a cada 6 horas, saciedade e energia não caem de 55, higiene de 40.

## Rotinas da semana (`crime.json` → `jail.routines`)

A rotina vale para a semana seguinte e volta a "ficar na sua" depois. Efeitos aplicados no fim da semana.

| Rotina | Efeito |
|---|---|
| Ficar na sua | comportamento +1, estresse −1 |
| Trabalho voluntário e oficina | cada 7 dias trabalhados tiram 1 dia da pena, até 25% da pena; paga 8 (índice de preços 1) do tesouro; Construção +1,2; comportamento +6; energia −6 |
| Estudar | Redação +1,5; inteligência +0,5; comportamento +4 |
| Exercício no pátio | condicionamento +0,8; Esporte +1; saúde +3; comportamento +1; estresse −3; tensão +1 |
| Andar com a gangue (só quem é da gangue) | comportamento −3, respeito +4, tensão +4, nome na rua (`S.rep`) +0,6, paga um favor devido |
| Planejar a fuga | plano +8 + furtividade/10 + 2 por ferramenta + 3 com cúmplice; Furtividade +1; comportamento −2; 15% de risco (menos pela furtividade) de um guarda desconfiar: plano pela metade, +3 dias |

## Comportamento (0–100)

Começa em 55. Sobe com trabalho, estudo e semana sem incidente (+1); cai com briga (−8, −12 se provocada), contrabando
(−2 por semana; −15 e +4 dias se for achado, 20% por semana), proteção da gangue (−3 por semana), plano de fuga,
denúncia de suborno (−20), fuga que falha (zera).

- **Liberdade antecipada**: uma vez por pena, com comportamento de 70 ou mais e 2 semanas cumpridas, corta 30% do que
  falta (mínimo 1 dia).
- **Solitária**: comportamento abaixo de 20 (ou briga flagrada, fuga que falha): a semana é perdida (a rotina não
  vale), saúde −8, bem-estar −10, estresse +8, e a pena sobe 3 dias.

## Gangue da prisão

- Quem é da facção de fora (`S.member`) entra já com o posto (`post`) e protegido, com respeito inicial 35 + 5 por posto.
- Quem não é pode **pedir proteção** (+1 favor devido, comportamento −3) ou **entrar para a gangue da ala** (exige
  respeito 25; também +1 favor).
- Protegido: os acontecimentos de agressão (provocação, pedágio) saem do sorteio e entram os da gangue (cobrança de
  favor). Cada semana protegido: +1 favor devido e comportamento −3. Quem já é da facção de fora não paga pela
  proteção (só perde o comportamento): a facção não cobra os seus; deve apenas os favores que pedir (ferramentas).
- Favores: pagos fazendo o favor (acontecimento ou rotina da gangue) ou em dinheiro (25 por favor, do guardado ou do
  banco, para a conta da gangue).
- **Fora**: ao sair, favor não pago vira cobrança (dinheiro para a conta da gangue), marca "Devendo à gangue da prisão",
  e `S.rep` cai (membro: −2 por favor e pressão da polícia na facção; não membro: −1 por favor e a facção fica hostil
  por 7 dias por favor, no máximo 56). Quem andou com a gangue e não deve ganha nome na rua (`respeito / 12`).

## Brigas

Provocada pelo jogador (página) ou vinda de um acontecimento (efeito `prison fight N`, N é a força do adversário).
Vence quem tem mais corpo: `condicionamento×0,55 + Esporte×0,2 + respeito×0,2 + 4 se protegido` contra o adversário
(chance 10–90%). Vencer: respeito +8, saúde −(3 + N×0,05). Perder: respeito −6, saúde −(10 + N×0,25). Sempre: comportamento
−8, tensão +6; 40% de ser flagrado (solitária e +3 dias). Se a saúde chega a zero, o jogo acaba com a causa "Morreu
depois de uma briga na prisão." (`Simulation.EndGame`).

## Suborno de guarda

Cinco regalias na página: visita fora do horário (30), cela melhor (60), contrabando (50), informação do plantão (45),
vista grossa na fuga (200; exige plano, dura 4 semanas). Preços em índice 1. Paga com o dinheiro guardado primeiro, depois
o do banco (`CrimeSystem.Pay`). O dinheiro vai para a conta de um morador da cidade com a profissão
`agente_penitenciario`, ou para o mundo se não houver. **Risco de denúncia**: 22% + 4% por suborno anterior, menos
carisma/500 e Negociação/600 (5–60%): a regalia não vem, +5 dias, comportamento −20.

## Fuga

1. **Plano** (0–100): rotina "Planejar a fuga", ferramentas (+15 cada, até 3; vêm do contrabando, da gangue ou de 40 em
   dinheiro; 20% de serem achadas), cúmplice (+12; exige respeito 40 ou a gangue), informação de guarda (+8). O plano esfria 2 por
   semana fora da rotina de fuga.
2. **Tentativa** (plano ≥ 50): 2 ou 3 lances, eventos de contexto "prison" (`pe_1` cela, `pe_2` pátio, `pe_3` portão).
   Cada lance pode ser recuado (perde 10 de plano, sem outra pena). Os lances somam pontos (`prison lance`).
3. **Resultado**: chance = `0,08 + plano×0,0035 + furtividade×0,003 + 0,04 por ferramenta + 0,08 (cúmplice) + 0,2 (guarda
   olhando para o outro lado) + pontos×0,07`, entre 3% e 90%. Pontos ≤ −3 depois do segundo lance: pego na hora.
4. **Sucesso**: foragido. A pena que falta fica pendente (`pendingDays`), `heat` 100, mandado em aberto (`warrant`, o
   que também barra novos crimes), emprego formal perdido na hora e proibido (`BarsProfession`, exceto autônomo), cargo político
   renunciado, marca "Foragido" (estresse por semana). A polícia não vem à porta: cada dia há
   `2% + heat×4% + presença policial×3% + 0,05% por dia foragido − furtividade/6000` de recaptura. Recapturado: pena
   que faltava + 21 dias, nova linha na ficha ("fuga da prisão"). **Entregar-se** pela página custa só metade do adicional.
5. **Fracasso**: +14 dias, solitária, comportamento zerado, plano, ferramentas e cúmplice perdidos.

## Rebelião

Rara: quando a tensão da ala está em 55 ou mais, 35% na semana (chance por hash do dia). A tensão sobe com a gangue
(+2 por semana), contrabando (+2) e incidentes (+3), e cai com trabalho. Dois lances (`pt_1`, `pt_2`): o primeiro escolhe o lado.

| Lado | Consequência |
|---|---|
| Participar | +10 dias, comportamento −30, respeito +20, saúde −12, plano +25 e guarda olhando para o outro lado por 2 semanas (chance de fuga) |
| Se esconder | saúde −4, comportamento +3 |
| Ajudar os guardas | −5 dias, comportamento +25, respeito −25, perde a gangue e a proteção, saúde −4 |

Depois, tensão volta a 15. Pode matar (causa "Morreu na rebelião da prisão.").

## Visitas

Toda semana, cada parente vivo (mãe, pai, filhos, irmãos de 12 anos ou mais) e o parceiro ou cônjuge têm chance
`afinidade/100 × 0,8` (família ×0,85) de visitar, sorteada por hash (não gasta o sorteio do jogo). A visita é o acontecimento
`pv_visita`. Sem visita, a relação esfria: parceiro −(1,5 + 0,25 × semanas) a partir da segunda semana, família −1 a partir
da terceira. Quem fica "esquecido" cai da afinidade até o fim do namoro ou casamento pelas regras de sempre
(`RelationshipSystem.WeekTick` e `KinSystem.Divorce`: nada duplicado).

## Saída

Resumo gravado em `prison.summary` e no diário ("Cumpriu X dias (pena de Y): A a menos, B a mais. Comportamento…"),
marcas dadas por código (`CrimeSystem.PrisonMarks`: `pris_cumpriu`, `pris_respeitado` com respeito 70 ou mais,
`pris_devedor`, `pris_foragido`), reputação ±2 conforme o comportamento (70 ou mais, abaixo de 30), nome na rua
(ver gangue), condicionamento +0,2 por semana (até 2) e a ficha (`record`) como antes. Quem vai para uma nova pena
(recaptura) começa um novo estado (`terms`).

## A página "Prisão"

Pena restante e semana, comportamento, respeito, tensão; rotinas (toque para escolher) e **Passar a semana**; gangue
(proteção, entrar, pagar o que deve, provocar briga); guarda (cinco regalias com preço e motivo de bloqueio);
fuga (plano, ferramentas, cúmplice, tentar); visitas. Foragido vê, na página Sombra, a pena pendente e **Entregar-se**.

## Formato do conteúdo

`events_prison.json`: eventos de `context: "prison"` e as marcas. Convenção do id:

- `pr_*`: acontecimentos da semana, sorteados por hash entre os que têm condição válida e fora de descanso (14 a 28 dias).
  `npcRole: "guard"` põe um agente da prisão como `{npc}`.
- `pv_visita`: a visita (o parente é o `{npc}`).
- `pe_1`, `pe_2`, `pe_3`: lances da fuga. `pt_1`, `pt_2`: lances da rebelião. Sempre perguntados pelo id.

Condição `{"type": "prison", "key": …, "value": …}`: `inside`, `fugitive`, `member`, `canPay` (valor em índice 1, dinheiro
guardado mais conta), `behaviorAbove/Below`, `respectAbove/Below`, `tensionAbove`, `inGang`, `protected`, `owes`,
`planAbove`, `tools` (mínimo), `accomplice`, `contraband`, `weeksAbove`, `bribed`, `fought`, `lookAway`, `riot`, `side`.
Efeito `{"type": "prison", "key": …, "value": …}`: `behavior`, `respect`, `tension`, `days` (+ soma, − corta), `solitary`,
`hurt` (saúde, pode matar), `plan`, `tools`, `accomplice`, `lookaway` (semanas), `contraband`, `protect`, `gang`, `favor`,
`fight` (força do adversário), `bribe` (valor pago ao guarda), `work` (dias trabalhados), `lance` (pontos da fuga ou
rebelião), `retreat`, `side` (1 participar, 2 se esconder, 3 ajudar), `rep` (nome na rua). A lista está em
`CrimeSystem.PrisonKeys`, conferida em `PrisonTests`.

`crime.json` → `"jail"`: `weekDays`, `workDaysPerCut`, `cutCap`, `behaviorStart/Good/Bad/Quiet`, `paroleShare`,
`paroleMinWeeks`, `solitary*`, `incidentChance`, `protectionBehavior`, `favorCost`, `joinRespect`, `contraband*`, `bribe*`,
`lookAwayWeeks`, `escape*`, `plan*`, `tool*`, `accomp*`, `riot*`, `visitBase`, `recaptureExtra`, `fugitiveBase` e a lista `routines`.

## Números medidos (mundo calmo, `incidentChance` 0, semana pedida pela página)

| Pena | Rotina todas as semanas | Dias cumpridos | Cortes |
|---|---|---|---|
| 28 dias | trabalho | 24 | 3 por trabalho (teto de 7) + 1 de liberdade antecipada |
| 28 dias | estudo | 26 | 2 de liberdade antecipada |
| 28 dias | ficar na sua | 28 | nenhum (comportamento 61, nunca chega a 70) |
| 56 dias | trabalho | 42 | 5 por trabalho + 9 de liberdade antecipada |
| 56 dias | estudo | 46 | 10 de liberdade antecipada |
| 56 dias | ficar na sua | 56 | nenhum |

No avanço automático com todos os acontecimentos (sempre a primeira opção, seis sementes), 56 dias terminam em 52 (4 de
liberdade antecipada).

## Determinismo e saves

Nenhum gancho de relógio usa `sim.Rng`: as chances da semana (incidente, visita, rebelião, contrabando achado, recaptura)
saem de `Rng.Hash01`. O sorteio do jogo só entra em ações do jogador (briga, suborno, tentativa de fuga, ferramenta) e nos
desfechos dos acontecimentos. Todo o estado é campo público com padrão seguro: um save de antes das semanas (com
`jailPending` e `jailDays`, ou `serving` sem `prison`) carrega e cumpre a pena.

## Fora do escopo

Candidatura a cargo político por foragido (só se renuncia ao cargo que já exerce); mais de uma unidade prisional; trabalho
fora da cela depois de solto (liberdade condicional); julgamento de fuga separado (a fuga entra na ficha como linha extra
só na recaptura).

## Ajustes da revisão

- **A vida de fora espera.** Enquanto o jogador está preso, os acontecimentos comuns do dia (convites, trabalho,
  vizinhos) não são sorteados; só os da prisão.
- **A facção não cobra os seus.** A proteção semanal só gera favor devido para quem não é membro da facção de fora.
- **Foragido age.** Quem fugiu continua podendo cometer crimes e planejar assaltos (antes ficava travado pelo mandado).
  Ser pego em flagrante nesse estado é recaptura: volta o que faltava da pena, mais o acréscimo da fuga, e o crime novo
  continua como caso aberto para depois.
