# Venda na rua

Regra de jogo, abstrata: mercadoria de nome inventado, comprada da facção e vendida onde há movimento. Código em
`Simulation/Crime/CrimeTrade.cs`; números em `Resources/Content/trade.json`; testes em `Tests/EditMode/TradeTests.cs`.

## Os três produtos

| Produto | Custo (membro) | Preço médio na rua | Quem pode comprar | Gravidade | Procura |
|---|---|---|---|---|---|
| Bruma | 16 | 34 | qualquer um que a facção conheça | 2 | alta |
| Faísca | 55 | 125 | Mensageiro ou acima | 3 | média |
| Vértice | 150 | 360 | Tenente ou acima | 4 | baixa |

Valores no índice de preços 1; no jogo acompanham a inflação.

## Comprar

No esconderijo, **Comprar mercadoria para vender**. Quem é da facção paga o preço da casa; quem só é conhecido (nome
na rua suficiente para pedir entrada) paga 50% a mais e só leva o produto mais barato. O dinheiro guardado é usado
primeiro e vai para a conta da facção. A mochila leva 20 unidades, mais 10 por posto.

## Vender

Em bares, casas noturnas, praças, parques, terminais e shoppings aparece **Vender na rua** para quem tem mercadoria. A
tela mostra a procura do bairro, se ele paga bem, a polícia na região e, por produto, quantas unidades saem, o preço
de cada uma e o risco de polícia.

- **Quanto sai de uma vez:** carisma, negociação e nome na rua vendem mais; de madrugada, bar e casa noturna têm mais
  compradores; produto caro tem menos gente querendo.
- **Preço:** o bairro rico paga até 1,7 vez o preço médio; o mais pobre, 0,7.
- **Esquina gasta:** cada unidade vendida baixa a procura e o preço do bairro; a cada manhã o bairro esquece 30%.
- **Quem compra:** casas do próprio bairro, cada uma pagando a sua unidade. O dinheiro sai da conta delas e vai para o
  dinheiro guardado do jogador; nada é criado.
- **A parte da facção:** de quem é membro, 20% de cada venda.
- **Ruas da facção:** quem vende lá sem ser de lá perde nome e fica marcado por 7 dias.
- **Depois de cada venda:** atenção da polícia, um caso de venda de mercadoria proibida que vai juntando provas,
  nome na rua.

## Polícia

O risco de cada venda sobe com a polícia do bairro, com a atenção que o jogador já chama e com o tamanho da venda, e
cai com furtividade e de madrugada (entre 2% e 60%). Quando acontece, nada é vendido e começa uma **fuga** (a mesma
do assalto, ver `Docs/ASSALTOS.md`):

| Fim da fuga | Consequência |
|---|---|
| Sumiu | a mercadoria continua na mochila; o caso ganha um pouco de prova |
| Alcançado, batida ou rendição | preso; toda a mercadoria é apreendida; o caso vai a prova suficiente para condenar |

Andar com mercadoria na mochila também conta na abordagem de rotina que já existia para quem está visado.
