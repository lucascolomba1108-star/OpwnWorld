# OpwnWorld — Carreira musical

Código em `Assets/OpwnWorld/Simulation/Music` (`sim.music`, estado em `GameState.music`). Conteúdo em `music.json`
(instrumentos, tipos de apresentação, gravadoras, listas de palavras e números de equilíbrio), `events_music.json`
(lances de show, eventos de vida de quem toca e marcas) e `activities_music.json` (o tempo que cada coisa leva).
Nada foi mudado na camada visual: as opções aparecem nos lugares (praça, bar, casa de shows, boate, teatro, casa) e na
conversa com músicos, e o resto está no aplicativo **Carreira musical** do celular (a partir dos 10 anos).

O que já existia foi aproveitado: a habilidade `musica`, o Curso de Música, a profissão `musico`, as atividades
`practice_music`, `musica_compor`, `bar_karaoke`, os seis estilos de `PhoneMedia`, os gostos musicais dos moradores
(`BondSystem`) e os seguidores do Pixy.

## A ideia

Ninguém chega ao topo por uma alavanca só. Para cima pesam, juntos: o **nível** no instrumento ou na voz, a **qualidade
do repertório**, os **fãs** e a **reputação**. O esforço ativo (tocar, compor, bater na porta) só rende na medida
disso; começa-se pequeno (praça) e sobe-se uma escada; as portas (oportunidades) abrem para quem se preparou e sempre
dá para bater na porta vendo a chance.

## Instrumentos e voz

Quatro "instrumentos", cada um com **nível próprio de 0 a 100** no save: violão, teclado, bateria e canto. Os três
primeiros são itens (categoria `instrumentos`, vendidos em lojas, shopping, lojas de eletrônicos e casa de penhores:
violão 85, teclado 160, bateria 260, microfone 55, a preço do índice 1). A voz não precisa de nada.

- **Praticar sozinho** (1 h): ganha 1,0 de nível (vezes um fator que cai com o nível e sobe com a disciplina), até o
  nível 75; dali em diante só com professor.
- **Aula particular** (1 h) com um morador músico da cidade (profissão `musico` ou habilidade de música 30+): paga ao
  professor (transferência entre contas; 22 a 26 por hora, mais com um professor melhor). Ganha 3,2 (mais de três horas
  de prática) e leva o aluno até a habilidade do professor + 8.
- Compor pede nível 3 e o instrumento; tocar em público pede o nível do tipo de show. A "nota" de quem sobe ao palco é
  o melhor nível entre o que ele toca, mais um décimo do segundo melhor.

## Canções

Compor (1 h 30, com o instrumento e o estilo à escolha) cria uma canção salva: título tirado de listas de palavras
(`words` em `music.json`), um dos seis estilos de `PhoneMedia`, e qualidade de 1 a 100:

`4 + 0,28·habilidade + 0,30·nível·(0,6 + 0,4·encaixe do estilo) + 0,18·criatividade + 0,10·humor + inspiração (até 10) + sorte (±4)`

O encaixe de cada instrumento com cada estilo está em `instruments[].styles`. Tocar uma canção ao vivo a deixa melhor
(+0,8 por apresentação, até +8). Há no máximo 40 canções no caderno (`songLimit`); canções que saíram em disco ficam.

## Tocar em público

Cada tipo de apresentação é uma `tier` de `music.json`:

| Tipo | Onde | Quando | Plateia | Dinheiro |
|---|---|---|---|---|
| Praça (`rua`) | praça | 9h–20h, duas por dia | 30 | gorjetas |
| Microfone aberto (`microfone`) | bar | 19h–22h, uma por dia | 45 | gorjetas e consumo no bar |
| Show pago (`palco`) | boate (160), casa de shows (420), teatro (320) | data marcada | conforme a casa | cachê da casa |
| Abertura (`abertura`) | casa de shows, teatro, boate | convite | 420 | cachê fixo menor |
| Festival (`festival`) | praça | convite, sábado | 700 | cachê |

- **Pedir uma data** (30 min, no balcão da casa): a casa só marca quem tem nome (fama 15 na boate, 28 na casa de
  shows, 34 no teatro) e nível 20. A chance (5% a 95%) soma fama, repertório (as quatro melhores canções) e nível.
  A data cai a partir de dois dias depois, de preferência de quinta a sábado, com o cachê fixado na hora. No máximo
  cinco datas na agenda. Data não cumprida some, tira reputação e fãs e fecha a casa por 28 dias.
- **A noite** acontece como as partidas dos esportes: o tempo passa e chegam 1 ou 2 decisões (eventos de contexto
  `show`; 14 em `events_music.json`, os da rua, do microfone e do palco com pelo menos três cada). Cada efeito
  `music` ajusta os pontos da noite, a plateia ou os fãs.
- **Nota da noite** (0 a 100): 40% nível, 35% repertório (vagas sem canção são covers, no máximo 45), 15% carisma,
  10% humor, mais as decisões (3 pontos cada) e a banda. **Plateia** = capacidade × (0,10 + 0,55·fãs/(1,5·capacidade)
  + 0,20·nota + 0,08·gosto da cidade pelo estilo) × (1 + efeito das decisões) × (1 + 10% por membro da banda). O gosto vem de quantos
  moradores amam ou desgostam o gosto do estilo.
- **Dinheiro**: gorjetas = plateia × gorjeta × (0,4 + 1,2·nota) saem do mundo (a cidade) para o artista e não pagam
  imposto; o consumo vai do mundo para o estabelecimento; o cachê sai da conta da casa (`TransferUpTo`) e paga imposto
  de renda retido na fonte. O imposto é a parte da faixa semanal que o valor acrescenta (cachês, direitos e vendas da mesma
  semana somam como um pagamento só).
- **Cachê** = base da casa × (0,8 + 5·(fama/80)^1,5) × tipo da casa (casa de shows 1,6, teatro 1,4) × índice de
  salários, e ainda de 85% a 125% conforme a nota.

## Fãs e fama

Fãs crescem com apresentações (`convert` de cada tipo × desconhecidos na plateia × qualidade), com vendas de discos e
com publicações no Pixy (20% do que a publicação ganha em seguidores). Cada fã novo soma 0,25 seguidor no Pixy. Sem
tocar por 14 dias, 3% dos fãs vão embora a cada semana.

`fama = 0,6·fãs(escala) + 0,2·reputação + 0,2·qualidade das três melhores canções`, onde a escala dos fãs é
`25·log10(1 + fãs/10)` (100 fãs = 26, 1.000 = 50, 10.000 = 75).

| Degrau | Fama |
|---|---|
| Desconhecido | 0 |
| Artista local | 15 |
| Nome da cidade | 36 |
| Nome nacional | 60 |
| Ídolo | 80 |

## Gravadora, discos e vendas

Duas gravadoras fictícias, em `labels`:

| Gravadora | Pede | Adiantamento (índice 1) | Parte do artista | Alcance | Prazo |
|---|---|---|---|---|---|
| Lantern Row Records | fama 20, 4 canções de qualidade 42, 120 fãs | 1.000 | 20% | 140 | 12 semanas |
| Harbor Moon Music | fama 42, 8 canções de qualidade 58, 700 fãs | 5.500 | 28% | 700 | 20 semanas |

- **Como chega**: pela oportunidade `op_olheiro_gravadora` (um olheiro num show) ou batendo na porta com
  `op_enviar_demo`. Quem não cumpre o que a gravadora pede não recebe proposta (a resposta diz o que falta). A
  proposta vale 21 dias; o adiantamento sai da gravadora (que o recebe do mundo), com imposto retido.
- **Contrato**: o adiantamento (0,6 a 1,4 vezes a base, conforme a fama) é recuperado com a parte do artista nas
  vendas; só depois dele o artista recebe royalties. Rescindir exige devolver o que falta recuperar. No fim do prazo o
  que faltava é perdoado, salvo se nenhum disco foi lançado: aí a gravadora cobra de volta (até o que o artista tem)
  e a reputação cai.
- **Lançar** (single, uma canção; álbum, de 5 a 12): por conta própria custa 140 (single) ou 850 (álbum) a preço do
  índice 1, pagos ao estúdio (o mundo); com contrato a gravadora paga. Cada canção sai uma vez.
- **Vendas por estação** (a cada semana): `unidades = (fãs·taxa + alcance·(0,5 + fama/100)) × (0,2 + (qualidade/100)^1,6)
  × (1 + divulgação/100) × queda^semanas × sorte(0,8–1,2)`, com taxa 0,35 no single e 0,14 no álbum, queda 0,5 e 0,72
  por semana. O dinheiro vai do mundo à gravadora; dela ao artista só a parte dele, com imposto. Sem gravadora o
  alcance próprio é 18, o artista fica com 90% (10% de taxa de distribuição) e paga o estúdio. A divulgação de cada
  disco começa com a da gravadora (25 ou 45) e cai 25% por semana; dá para comprar mais (cada ponto vale 9 do índice 1).
- **Parada de sucessos**: 14 artistas fictícios gerados por hash (nomes de duas listas, títulos das mesmas palavras)
  contra os discos do jogador. Entre os três primeiros é um **sucesso**: fãs de bônus e a marca `m_primeiro_sucesso`.
  O excedente de cada gravadora acima de 6.000 volta ao mundo a cada semana.

## Cantor e compositor

Uma canção que ainda não saiu em disco pode ser **vendida a outro artista** (nome fictício por hash): dinheiro na
hora, de 95 × (0,3 + 2,2·(qualidade/100)^1,5) × (0,6 + 1,4·fama/100), e direitos por semana durante 12 semanas
(22 × (qualidade/100)² × (0,5 + fama/100), caindo 12% a cada semana), ambos do mundo e com imposto. A canção sai do
repertório; qualidade abaixo de 25 não se vende.

## Banda

- Convidar (30 min) moradores da cidade com música 15+ ou amigos: a chance (10% a 90%) soma afinidade e habilidade; no
  máximo três além do jogador; quem recusa só aceita de novo em 14 dias. A banda recebe um nome.
- **Entrosamento** = 70% da afinidade média + 1,5 por ensaio (até 30). Ensaiar (1 h 30, uma vez por dia) sobe a afinidade.
- Em show, a nota passa a ser 60% do jogador e 40% da habilidade da banda (mais o entrosamento), a plateia sobe 10% por
  membro, o cachê sobe 20% por membro e **tudo é dividido em partes iguais** (gorjetas e cachê), a cada membro uma conta.
- A cada semana alguém pode sair: 3% de chance, +10% com entrosamento baixo, +12% com afinidade menor que 25. Quem morre ou
  se muda sai. Sem ninguém, a banda acaba.

## Aulas

Uma oportunidade (`op_dar_aulas`) libera dar aulas: 1 h, de 9h às 20h, até seis por semana, a 26 × (0,6 + 0,4·nível)
do índice de salários, do mundo para o artista, com imposto.

## Oportunidades e marcas

Em `opportunities.json`, domínio `musica`: `op_olheiro_gravadora`, `op_enviar_demo` (só bater na porta), `op_abrir_show`,
`op_festival`, `op_dar_aulas` e `op_banda_chama`. Boosts novos: `music.fame`, `music.fans`, `music.repertoire`,
`music.level`, `music.shows`, `music.band`. Efeito `music` com chave `offer:scout`, `offer:demo`, `offer:opening`,
`offer:festival`, `offer:teaching` ou `offer:band`.

Marcas dadas por código (`MusicSystem.CodeMarks`): `m_primeiro_show`, `m_primeiro_sucesso`, `m_disco_lancado`, `m_idolo`
(20.000 fãs ou o degrau Ídolo). As quatro contam como feitos em `politics.json` (2, 3, 4 e 6 pontos).

## Para escrever conteúdo

Um lance de show é um evento de contexto `show` (precisa de ao menos duas escolhas, cada uma com consequência):

```json
{ "id": "mu_afinacao", "title": "Corda fora do tom", "text": "...", "context": "show", "weight": 1,
  "conditions": [{ "type": "show", "key": "rua|microfone|palco", "value": 1 }],
  "choices": [ { "label": "...", "result": "", "effects": [{ "type": "music", "key": "", "value": 0.5 }] } ] }
```

| Tipo | Uso |
|---|---|
| condições `musician`, `signed`, `inBand` | valor 1 ou 0 |
| condições `fansAbove`, `fameAbove`, `songsAbove`, `songQualityAbove`, `released` | número mínimo |
| condição `instrumentAbove` | `key`: instrumento (ou `any`), `value`: nível |
| condição `show` | `key`: tipo de show (vários com `\|`); vale só durante o show |
| efeito `music`, `key` vazio | pontos da noite (-5 a 5) |
| efeito `music`, `key` `crowd` | por cento a mais ou a menos de plateia |
| efeito `music`, `key` `fans` | fãs (na noite ou fora dela) |
| efeito `music`, `key` `muse` | inspiração para a próxima canção |
| efeito `music`, `key` `level:violao` | nível de um instrumento que o jogador tem |
| efeito `music`, `key` `offer:...` | uma porta que se abre (ver acima) |

Tudo é validado ao carregar (`MusicFile.Validate`): instrumento sem item, estilo sem encaixe, tipo de show que falta,
gravadora sem as três letras, listas de palavras curtas.

## Determinismo

Tudo que o relógio faz sozinho (data perdida, vendas, direitos, banda, parada) usa sorte por hash e contas de ids
fixos (`acc_label_<id>`): não toca `state.rng` nem `state.nextId`. A sorte das ações do jogador vem de um contador
guardado no save (`rolls`). Os testes estão em `MusicTests.cs`.
