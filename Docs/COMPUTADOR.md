# OpwnWorld — O computador

Código em `Assets/OpwnWorld/Simulation/Computer/ComputerSystem.cs` (`sim.computer`, estado em `GameState.computer`)
e `Simulation/Crime/CrimeCyber.cs`. Conteúdo em `computer.json`.

O computador é um item comprado nas lojas de eletrônicos. Em casa (ou numa hora alugada num cyber café), a opção
**Usar o computador** abre uma tela própria, com três áreas.

## Trabalhos online

- Quatro trabalhos novos por semana, tirados de 14 modelos (programação, design, redação, mídias sociais, suporte,
  ensino, finanças, organização). Até dois por dia, só no computador de casa.
- O cliente dá de 1 a 5 estrelas: o que o jogador sabe contra o que o trabalho pede, e um pouco de humor do cliente.
- O pagamento vai de 55% a 115% do valor combinado conforme as estrelas, com imposto de renda.
- A avaliação (0 a 5) sobe e desce com as estrelas; os clientes melhores só aparecem para quem é bem avaliado.

## Invasões: a fechadura

Toda invasão (as quatro por conta própria e os serviços por encomenda) é um quebra-cabeça:

- O sistema tem uma **sequência secreta** de 4 ou 5 símbolos, entre 5 a 8 possíveis; um símbolo pode se repetir.
- O jogador monta uma sequência e confirma. A resposta diz **quantos estão no lugar certo** e **quantos estão
  certos mas fora do lugar**.
- Há um número de tentativas (7 ou 8, mais uma a cada 30 pontos de programação). Cada erro deixa um pouco de rastro.
- Quem sabe programar tem **atalhos** (um a cada 40 pontos): cada um revela uma posição.
- **Acertou**: o sistema abre e o crime rende como sempre rendeu (dinheiro sem origem, rastro, investigação possível).
- **As tentativas acabaram**: perder sempre custa. Ou o sistema revida e tira dinheiro da conta do jogador (até 12%
  do saldo, com teto pela dificuldade), ou a invasão é rastreada e abre uma investigação. Sem dinheiro na conta, é
  sempre investigação. Nos sistemas mais difíceis (dificuldade 4), as duas coisas.
- **Sair antes**: nada ganho, um pouco de rastro, nenhuma punição.
- A partida salva no meio de uma fechadura continua de onde parou.

Serviços por encomenda: dois por semana, de 5 modelos; pagam em dinheiro sem origem e contam como crime.

## Mercado anônimo

Para chegar lá: programação 10 ou uma rede anônima. Sem rede anônima, cada compra deixa rastro.

| Item | O que é |
|---|---|
| Rede anônima por 28 dias | compras e invasões deixam menos rastro |
| Kit de arrombamento | arrombar casa e levar carro ficam mais fáceis |
| Pistola | sem registro; ser pego retirando é prisão |
| Lote de mercadoria sem nota | vale 1,8 vez o preço para quem compra sem perguntar |

Objetos e mercadoria chegam em 2 ou 3 dias a um ponto de retirada da cidade (armazém, aeroporto ou rodoviária).
Retirar tem risco de vigilância, maior onde há mais polícia e para quem já é procurado. Paga-se primeiro com
dinheiro sem origem, depois com a conta do jogador.

## Para a camada visual

`InteractionOption.page` (novo) abre uma tela `UiPage` a partir de uma opção do mundo; hoje a tela do computador
aparece no mesmo painel das páginas do celular. Uma interface de computador própria pode reaproveitar
`sim.computer.Desktop(placeId)` e as páginas que ela abre.
