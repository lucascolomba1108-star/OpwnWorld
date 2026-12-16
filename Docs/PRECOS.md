# Preços, salário e aluguel: o dono decide, a inflação cobra

Até aqui a inflação (`priceIndex`), o índice de salários (`wageIndex`), o juro do banco central e o câmbio mexiam
sozinhos em tudo. Faltavam as decisões do jogador sobre valores **nominais**. Agora são três, todas só para o jogador
(NPCs, empresas de NPCs e casas de NPCs seguem exatamente como antes):

1. o dono escreve a **tabela de preços** das empresas que administra e decide quando reajustá-la;
2. o **salário** do jogador é nominal e é reajustado pelo patrão uma vez por ano;
3. o **aluguel** da casa do jogador é nominal e é reajustado uma vez por ano.

Um ano tem 28 dias e 4 estações de 7 dias. "Início do ano" é a primeira estação (`GameCalendar.SeasonOf(dia) == 1`).
Tudo roda uma vez por estação, em `TimeSystem.SeasonStarted`, logo depois do `MacroTick` e antes das vendas, da folha e
das contas da casa (`EconomySystem.Readjust`).

## 1. A tabela de preços da empresa

Arquivos: `Simulation/Business/Pricing.cs` (toda a lógica), `Resources/Content/pricing.json` (elasticidades),
`BusinessState` (campos novos).

### Estado

| Campo | Significado |
|---|---|
| `priceLevel` | o que o dono cobra contra o preço corrente da rua. 1 = igual; faixa 0,7 a 1,5 |
| `priceIndexAtSet` | `priceIndex` do dia em que a tabela foi escrita (0 = ainda não escrita) |
| `priceListDay` | dia dessa escrita |
| `autoReadjust` | reajuste automático ligado |
| `weekPricedRevenue` | parte da receita da semana já feita a preços do dono (contabilidade interna) |
| `pricePast`, `billPast` | índice de preços e folha no início das últimas 5 estações (para a linha "folha no último ano") |

Os valores padrão (`priceLevel = 1`, o resto 0/vazio/falso) significam "como antes": um save antigo carrega sem mudança.

### Preço real

```
preço real = priceLevel * priceIndexAtSet / priceIndex      (limitado a 0,4 .. 2,5)
```

* Empresas que o jogador não administra, e todas as de NPCs: preço real = 1 sempre. Qualquer valor perdido nos campos é
  zerado no início da estação (`PricingSeason`), por exemplo depois de vender a empresa.
* Em guerra de preços com `matching` ligado, o preço real é o do rival: 1 (o preço da rua).
* Serviços públicos (`publicFunded`) não têm tabela.
* Sem reajuste, a empresa fica mais barata em termos reais a cada estação: mais clientes, margem mais fina, porque
  salários e fornecedores acompanham os índices.

### Clientes, receita e fornecedores

```
clientes = clientes de sempre * min( preçoReal ^ -elasticidade , 1,08 )
receita  = clientes * preçoReal
```

* A elasticidade vem de `pricing.json`, por tipo de lugar (com um padrão). Tipo desconhecido, elasticidade <= 0 ou > 5
  lançam `FormatException` ao carregar.
* Cada reforma do negócio sobe esse teto em 0,10: vender barato para muita gente só compensa numa casa que comporta muita gente.
* O teto de 1,08 (`CapacityLimit`) é a lotação: uma casa mais barata enche e quem não cabe vai embora. Sem o teto,
  baixar o preço nunca custaria nada na prática.
* Receita: `CollectRevenue` multiplica as vendas de fora pelo fator de receita (`clientes * preçoReal`); o que os
  moradores compram no balcão durante a semana (que entra em `weekRevenue` pelos orçamentos das famílias, a preços da
  rua) é acertado com o resto da cidade no início de `Settle` (`PriceTownSales`): a diferença entra ou sai pela conta
  "mundo". É dinheiro que só muda de mão, nada é criado.
* Fornecedores seguem os **clientes**, não a receita: em `Settle`, a base dos fornecedores é a receita (sem os produtos
  da fábrica) dividida pelo preço real. Preço mais alto alarga a margem de cada venda; mais baixo estreita.
* Produtos de fábrica já têm preço próprio (`PriceSteps`, `ProductState.priceLevel`) e ficam como estavam: a tabela
  nova vale para o resto da receita e não é aplicada de novo a `weekProductRevenue`.

### Decisões do dono (página "Preços")

* **Reajustar pela inflação**: reescreve a tabela no índice de hoje, mantendo o `priceLevel`.
* **−10%, −5%, +5%, +10%**: mexe no nível (multiplicando) e reescreve a tabela no índice de hoje.
* **Reajuste automático**: a tabela é reescrita no começo de toda estação. Só pode ser ligado se alguém da equipe está
  em cargo de gerência (`CareerSystem.IsManager`). Se o gerente sai, o reajuste volta a ser manual e o dono é avisado.
* **Aumento grande de uma vez**: se o preço real sobe mais de 10% de uma vez (`JumpLimit`), a qualidade cai
  `0,04 + 0,5 * (salto − 0,10)` (no máximo 0,15, nunca abaixo de 0,6) e o jogador lê "os clientes reclamaram do
  aumento". A qualidade volta sozinha pelo trabalho da equipe (`TeamWeek`, 15% por estação). Subir um pouco a cada
  estação, ou +10% a partir de uma tabela em dia, não incomoda. Atenção: reajustar depois de muito tempo parado
  também é um salto.

A página (`ManagePage`) ganhou a seção "Preços": o preço real contra a rua ("12% abaixo da concorrência", "por falta
de reajuste"), a inflação desde a tabela, clientes e margem em relação à rua, uma linha com a **folha de pagamento no
último ano ao lado da inflação dos preços**, a elasticidade em palavras, e os botões com a consequência no texto de
detalhe (preço real, clientes, margem, e o aviso de salto).

### Elasticidades (pricing.json)

Valores de `p/(p − supplyRatio)` com `p` = preço em que o lucro bruto é máximo: 1,04 para o que é necessidade, 1,02
para o comum e 1,00 para o que se adia (luxo), com teto em 3,0. O efeito é que, dentro de cada faixa de custo de
fornecedor, necessidades têm elasticidade menor que luxos (barbeiro 1,3 < spa 1,45; farmácia 2,35 < joalheria 2,5;
conveniência 2,35 < loja de eletrônicos 2,5). Como o dono compete com a rua, até o supermercado é
elástico localmente: uma elasticidade baixa com margem de 40% faria de "subir o preço" um almoço grátis.

### Medição: lucro do dono em 3 anos (12 estações)

Soma de `lastProfit` (depois do imposto) em 12 estações, média de 3 sementes, mesma empresa e mesmo estado inicial em
todas as políticas; "relativo" é contra "reajustar todo ano". "+10%/−10%" escrevem o nível no início e reajustam pela
inflação todo ano. Valores em dinheiro do jogo, já com os índices da época.

| Política | Loja (e=2,15) | Supermercado (2,35) | Restaurante (1,8) | Joalheria (2,5) | Barbeiro (1,3) | Cinema (1,8) |
|---|---|---|---|---|---|---|
| nunca reajustar | 1.089.918 (0,93) | 529.791 (0,92) | 1.364.108 (0,95) | 46.949 (0,87) | 20.308 (0,95) | 51.327 (0,92) |
| reajustar todo ano | 1.174.970 (1,00) | 573.941 (1,00) | 1.443.193 (1,00) | 54.165 (1,00) | 21.331 (1,00) | 55.872 (1,00) |
| reajustar toda estação | 1.185.606 (1,01) | 579.401 (1,01) | 1.446.853 (1,00) | 54.996 (1,02) | 21.394 (1,00) | 56.188 (1,01) |
| preço 10% acima, reajuste anual | 1.188.048 (1,01) | 582.312 (1,02) | 1.444.580 (1,00) | 55.343 (1,02) | 21.633 (1,01) | 56.418 (1,01) |
| preço 10% abaixo, reajuste anual | 917.972 (0,78) | 427.280 (0,74) | 1.206.995 (0,84) | 34.226 (0,63) | 17.524 (0,82) | 43.389 (0,78) |
| preço 10% acima, nunca reajustar | 1.187.253 (1,01) | 581.481 (1,01) | 1.445.941 (1,00) | 55.251 (1,02) | 21.525 (1,01) | 56.330 (1,01) |
| preço 5% acima, reajuste anual | 1.188.693 (1,01) | 582.151 (1,01) | 1.447.355 (1,00) | 55.331 (1,02) | 21.506 (1,01) | 56.358 (1,01) |
| preço 5% abaixo, reajuste anual | 1.061.438 (0,90) | 508.842 (0,89) | 1.347.622 (0,93) | 45.045 (0,83) | 20.240 (0,95) | 50.776 (0,91) |

Leitura: nunca reajustar perde de 5% a 13% em 3 anos, e a perda cresce a cada ano (a última estação é a pior); reajustar
a cada estação rende no máximo 2% a mais que uma vez por ano (o ganho do automático é pequeno, é conforto e proteção
contra esquecimento); cobrar 10% acima não passa de +2%, com bem menos clientes (nada que justifique mexer em tudo, e
sem risco de reclamação só se a tabela estiver em dia); cobrar 10% abaixo perde de 16% a 37%.

## 2. O salário do jogador é reajustado uma vez por ano

Arquivos: `Simulation/Career/PayReadjustment.cs` (nova, `partial CareerSystem`), `JobState` (campos novos).

* `JobState.payIndex` é o índice de salários em que o salário foi escrito (0 = nunca escrito: comporta-se como antes,
  seguindo o `wageIndex` todo dia). `payBase` guarda o `salário do nível * raise` para o qual foi escrito (se outro código
  muda o nível ou o `raise`, o salário volta a seguir o índice até a próxima escrita), `payRef` e `payPrices` guardam
  os índices de salários e de preços do último reajuste, `payDay` o dia.
* `CareerSystem.WeeklyGross` usa `NominalWage`: para o jogador com `payIndex > 0` e `payBase` conferindo, o salário é
  `Round(salário * raise * payIndex)`; para todos os outros, `economy.Wage(...)` como sempre. Equipe de empresa do
  jogador e NPCs continuam seguindo o `wageIndex`.
* Escrevem o salário no índice de hoje (`StampPay`): contratação (`Hire`: emprego novo, proposta aceita, entrevista),
  promoção (`TryPromote` do jogador, e o fim do estágio), aumento negociado (`Negotiate`, `GrantRaise`).
  Freelancers e donos (renda não vem de empregador) não têm salário nominal.
* **Reajuste anual** (`ReadjustPay`, na primeira estação do ano, no mínimo 14 dias depois da última escrita):

  ```
  ajuste = (wageIndex / payRef − 1)                 o que os salários fizeram no período
         + clamp((desempenho − 60) / 40, −1, 1) * 3%   o trabalho
         + {expansão +1%, estável 0, recessão −2,5%}   o ciclo (economy.phase)
  ```

  Os dois últimos termos são proporcionais ao tempo desde a última escrita (no máximo um ano). O salário nominal nunca é
  cortado (`ajuste >= 0`). Um ano bom com bom desempenho paga mais que a inflação; recessão paga menos.
* Aviso no log e no celular (aviso "Reajuste anual do salário"), com os números: "Reajuste anual: seu salário subiu
  5,2%. A inflação do período foi de 4,8%. Agora são X por semana." (a inflação é a variação do `priceIndex` no período).
* Save antigo: `payIndex = 0` segue o índice como antes; no primeiro "início de ano" o salário é escrito no índice de
  hoje, sem aviso e sem ganho nem perda.

## 3. O aluguel da casa do jogador é reajustado uma vez por ano

Arquivos: `Simulation/Economy/Readjustment.cs` (nova, `partial EconomySystem`), `HouseholdState` (campos novos).

* `HouseholdState.rentIndex` é o `priceIndex` da última escrita do contrato (0 = como antes); `rentBase` é o aluguel base
  para o qual foi escrito e `rentDay` o dia. `EconomySystem.RentOf(h)` devolve `Round(rent * rentIndex)` para o contrato
  nominal do jogador e `Price(rent)` para todo o resto. Foi usado nas contas da casa, no aviso do celular, no resumo de
  moradia do celular e no custo semanal da casa (`FamilySystem`).
* Mudar de casa (`HousingSystem.Settle`) e virar inquilino do banco depois de uma retomada escrevem um contrato novo no
  índice de hoje.
* Na primeira estação do ano, o aluguel é reajustado pela inflação do período (`priceIndex / rentIndex − 1`), com log
  e aviso no celular ("Reajuste anual do aluguel: 4,8%, a inflação do período. O aluguel passou de A para B por semana").
* Só a casa do jogador com conta própria (não dependente). Casas de NPCs e a casa da família não mudam.

## O que foi deixado de fora / dúvidas

* O que os moradores compram no balcão não "sabe" da tabela do dono: a compensação é feita em bloco no `Settle` (ver
  acima). Uma solução mais fiel exigiria mexer em todos os pontos em que famílias pagam empresas.
* A contagem de "clientes" é o fator `min(p^-e, 1,08)`; não há fila nem capacidade por funcionário.
* O teto de lotação (1,08) e as elasticidades foram calibrados na tabela acima, não por dado externo.
* A negociação "mostrar a proposta" compara a proposta de fora (a preços de hoje) com o salário nominal do jogador, o
  que favorece quem ficou para trás no reajuste.

## Para a camada visual

* **Página da empresa → "Preços"** (já montada em `UiPage`): linhas "Seus preços hoje" (valor: "12% abaixo da concorrência";
  detalhe: o motivo), "Inflação desde a última tabela", barra "Clientes em relação à rua", "Margem por venda", "Folha de
  pagamento no último ano" ao lado da inflação, texto da elasticidade, botões "Reajustar pela inflação", "Aumentar 5% /
  10% os preços", "Reduzir 5% / 10% os preços" e "Reajuste automático" (desabilitado sem gerente, com a razão no texto).
  Sugestão: um medidor de preço real (de 0,7 a 1,5, marcando o 1 como "rua") e uma seta de tendência da tabela parada.
* **Reclamação dos clientes**: evento de log importante e notificação (`sim.Notify`) ao fazer um salto grande; a
  qualidade da empresa cai e volta devagar. Combina com um selo temporário na ficha da empresa.
* **Avisos do celular**: "Reajuste anual do salário" (tipo `pagamento`) e "Reajuste anual do aluguel" (tipo `aluguel`),
  uma vez por ano cada um, com os percentuais no texto.
* **Contracheque / extrato**: o salário semanal já sai de `WeeklyGross`; a tela de emprego pode mostrar "salário escrito
  em <índice>" comparando com o índice de hoje (`job.payIndex` contra `economy.wageIndex`) e "aluguel do contrato"
  contra "aluguel de mercado" (`RentOf` contra `Price(rent)`).
