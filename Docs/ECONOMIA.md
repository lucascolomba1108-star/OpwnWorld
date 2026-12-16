# Economia: outros países, câmbio, Banco Central, preços, notícias e bolsa

O país do jogador deixou de ser uma ilha. Código em `Simulation/Macro/` (`MacroSystem.cs`, `MacroEvents.cs`,
`StockMarket.cs`, `MacroPages.cs`, `MacroDefs.cs`); números em `Resources/Content/macro.json`; notícias em
`world_events.json`; eventos do dia a dia em `events_macro.json`; testes em `Tests/EditMode/MacroTests.cs`.

## A ideia

Tudo se liga a tudo, e tudo vira manchete:

```
notícia lá fora ──► petróleo, grãos, metais ──► combustível, comida, energia, importados ──► inflação
       │                                                                                        │
       ├──► juros dos outros países ──► câmbio ──► importados e exportações                      ▼
       │            │                                                              Banco Central se reúne
       │            └──► bolsa daqui e pressão sobre os juros daqui ◄───────────────────────────┤
       └──► setores (vendas das empresas e ações)                                               ▼
                                                              juros ──► empréstimos, poupança, crescimento, bolsa
```

O relógio deste sistema nunca usa a sequência de sorte do jogo: cada sorteio é um hash do dia. O mesmo mundo vive a
mesma história, faça o jogador o que fizer (há teste para isso).

## Os outros países

Ainda não dá para viajar para eles. Cada um tem crescimento, inflação, juros e moeda próprios, que andam a cada
temporada e reagem às notícias.

| País | Moeda | Parte do comércio | Papel |
|---|---|---|---|
| Valdória | valdor (VLD) | 34% | potência industrial e de tecnologia; eletrônicos e carros vêm de lá |
| Meridia | merim (MRM) | 24% | grãos e petróleo |
| Aurélia | aurel (ARL) | 16% | vizinha; maior compradora das fábricas daqui |
| Ilhas Kestrel | kestra (KST) | 14% | finanças e turismo; para onde o dinheiro foge quando há medo |
| Zantara | zanto (ZNT) | 12% | economia jovem e instável; fabrica barato |

Os bancos centrais deles também se reúnem a cada temporada e mexem nos juros de 0,25 em 0,25 ponto. Uma mudança lá
é manchete aqui e chega de três formas: o dinheiro vai para onde rende mais (câmbio), todas as ações valem menos
quando o dinheiro do mundo fica caro, e o Banco Central daqui fica pressionado a acompanhar.

## Câmbio

Cada moeda tem um preço em `$`, que muda todo dia. O que o move:

- **Preços:** quem tem mais inflação vê a moeda perder valor com o tempo.
- **Juros:** dinheiro corre para onde rende mais.
- **Medo e notícias:** crise num país derruba a moeda dele; fuga de capitais derruba a daqui.
- **Ruído do dia.**

O que o câmbio faz: moeda fraca encarece combustível e importados (e, por eles, a inflação), ajuda quem exporta
(fábricas, fazendas, hotéis) e aperta quem compra de fora (eletrônicos, carros, postos). O carro novo na loja tem o
câmbio no preço; a bicicleta, feita aqui, não.

## Banco Central

O comitê se reúne a cada temporada (7 dias) e sobe, corta ou mantém os juros, no máximo 1 ponto por vez, sempre em
múltiplos de 0,25. Olha para: inflação contra a meta de 4,5%, fase da economia, queda rápida da moeda e juros lá
fora. Cada decisão sai no noticiário com o motivo.

O que os juros fazem: empréstimos e financiamentos mais caros ou baratos (na hora), rendimento da poupança,
crescimento (juro real alto esfria), inflação (juro real alto segura), câmbio e bolsa.

## Preços que andam por conta própria

Quatro famílias de preços se afastam do índice geral e voltam quando a notícia envelhece:

| Família | O que a move | Onde o jogador sente |
|---|---|---|
| Alimentos | grãos, câmbio | compras da semana |
| Combustível | petróleo, câmbio | cada abastecimento |
| Energia | petróleo, chuvas | conta de água e luz |
| Importados | câmbio, tarifas | preço dos veículos novos |

## Notícias em cadeia

`world_events.json` tem 83 notícias. Umas aparecem sozinhas (algumas por mês); outras só como consequência. Cada
uma muda números por um tempo e pode disparar outras dias depois. Toda manchete termina dizendo o que muda
("O que muda: grãos em alta; Meridia cresce menos").

Exemplos de cadeias:

- Seca em Meridia → comida mais cara → mercado aposta em juros mais altos / protestos.
- Petróleo dispara → combustível sobe → paralisação nos transportes; aéreas cortam voos.
- Banco quebra num país → dinheiro foge para as Ilhas Kestrel → crise se espalha → bancos centrais cortam juros juntos.
- Valdória promete juros altos → investidores tiram dinheiro do país → Zantara sob pressão.
- Boom de tecnologia → fala-se em bolha → ações de tecnologia desabam.
- Tarifas de um país → retaliação → trégua.
- Bolsa bate recorde → correção. Pânico na bolsa → caçadores de pechinchas.

Algumas só acontecem em certo momento (moeda que já caiu 6% na temporada, inflação acima de 9%, economia em
expansão). Formato e vocabulário estão no topo de `MacroEvents.cs` e são conferidos ao carregar o jogo.

## Bolsa

Doze empresas em onze setores, o Índice Northvale, preços todo dia.

| Código | Empresa | Setor | Dividendos | Sensível a |
|---|---|---|---|---|
| NVBK | Banco Northvale | bancos | 5,5% | ganha com juros altos |
| HRVT | Harvest Alimentos | agro | 4% | ganha com moeda fraca |
| MPLR | Maple Varejo | varejo | 3% | consumo, juros, importados |
| FDRY | Foundry Row Indústrias | indústria | 3,5% | exportações |
| BWEN | Blackwater Energia | energia | 6% | petróleo |
| LKTC | Lakeside Tecnologia | tecnologia | 0,5% | cresce e cai forte; sofre com juros |
| GHCN | Golden Hills Construtora | construção | 3% | crédito barato |
| CRLA | Coral Linhas Aéreas | transporte | não paga | petróleo e moeda fraca doem |
| SLVH | Silverpine Hotéis | turismo | 2,5% | moeda fraca enche os quartos |
| WLCS | Willow Saúde | saúde | 3,5% | oscila pouco |
| PXYM | Pixy Mídia | lazer e mídia | 1% | economia e juros |
| RVTR | Riverside Transportes | transporte | 4,5% | acompanha a economia |

O preço de cada ação caminha todo dia um pouco em direção ao que a empresa vale (preços, tamanho da economia,
ciclo, juros daqui e do mundo, câmbio, notícias do setor, humor do mercado), com ruído próprio. Um dia com o índice
mexendo 3% ou mais é manchete.

Aplicativo **Investimentos** (18 anos): comprar e vender ações e moedas de fora. Corretagem de 0,5%; no câmbio, a
diferença entre compra e venda é de 2%. Ganho paga 15% de imposto; perda não paga. Dividendos a cada temporada, com
15% retidos. O dinheiro sai e volta pela conta do resto do mundo e os impostos vão para o tesouro: nada é criado.
O que está investido conta no patrimônio e, na morte, é vendido e entra na herança.

## O governo também mexe

- **Contas públicas:** governo que gasta mais do que arrecada aquece os preços, pesa no câmbio e pressiona o Banco
  Central; o contrário esfria. Vale para as leis que o jogador (ou qualquer governante) aprova.
- **Leis nacionais viram manchete e mexem na bolsa no mesmo dia:** imposto sobre empresas (todas as ações), imposto
  de renda (varejo e lazer), gasto público (construção e crescimento).
- **Ano de eleição nacional:** incerteza segura investimentos e enfraquece a moeda até o resultado; decidido o
  presidente, o mercado respira.

## O que foi medido (60 anos, duas sementes)

| | Faixa observada |
|---|---|
| Inflação | 1,8% a 8,2% ao ano |
| Juros | 5,5% a 12,3% |
| Bolsa contra o valor justo | 0,66 a 1,34 |
| Índice da bolsa | de 1.000 para cerca de 38 mil a 55 mil pontos (uns 6,5% ao ano, mais dividendos) |
| Dinheiro total do mundo | sem variação |

Medição feita antes de ligar os juros de fora à bolsa e ao Banco Central daqui; a faixa de 30 anos é conferida por
teste em toda execução.

## No dia a dia

Dez eventos de vida só aparecem em certo estado da economia: gasolina cara, mercado caro, conta de luz alta,
importados caros, parcelas pesadas com juros altos, crédito barato, amigo que perdeu na bolsa, febre das ações,
turistas com a moeda fraca, salário que encolheu com a inflação.

## Onde aparece

- **Notícias:** as manchetes vêm separadas em três blocos (o país e a cidade, economia, mundo); cada notícia tem um
  assunto (`NewsItem.topic`), útil para um telejornal ou letreiro.
- **Notícias → Economia e mundo:** inflação de 12 meses, juros com a última decisão e a próxima reunião, juro real,
  câmbio, índice da bolsa, as quatro famílias de preços e os cinco países (com página própria).
- **Investimentos:** carteira, bolsa, cada empresa (preço, mínima e máxima de 28 dias, dividendos, o que mexe com
  ela), cada moeda.

## Para a camada visual

Nada disto tem visual próprio: são páginas de texto e barras.

| O que | Dados |
|---|---|
| Gráfico de linha de cada ação e do índice | `sim.state.macro.stocks[i].history`, `indexHistory` (28 dias) |
| Faixa de cotações correndo | `stocks[i].price`, `prevClose` |
| Painel de câmbio com bandeiras inventadas | `sim.macro.Fx(id)`, `macro.json` (países e moedas) |
| Mapa do mundo com os cinco países | `macro.json`; `CountryState` (crescimento, inflação, juros) |
| Telejornal ou jornal com a manchete do dia | `sim.state.phone.news` |
| Placas de preço do posto e do mercado mudando | `sim.macro.Group("fuel")`, `Group("food")` |
| Comunicado do Banco Central | `sim.state.macro.lastDecision`, `nextMeetingDay` |
| Ícone próprio para Investimentos e Economia | hoje ícone genérico |
