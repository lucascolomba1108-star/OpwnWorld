# Willow Creek — guia da cooperativa

## Como testar

1. Com personagem adulto, viaje a Willow Creek. Em Willow Farms, toque no celeiro de Oak Hollow, Three Willows ou Sunny Acre, entre 6h e 18h. Abra **Lote da cooperativa**.
2. Ative um lote. A taxa base é de $ 120, com isenção para quem já possui a empresa. O primeiro saco de milho está incluso. A associação é individual e independe da vaga de agricultor.
3. Semeie milho. A colheita chega em três dias do jogo. Irrigue até uma vez por dia antes da colheita. Cada trato custa $ 7 na base e aumenta o rendimento em 30 kg. Soja leva quatro dias. Os rendimentos iniciais são 140 kg e 110 kg, respectivamente.
4. Após colher, separe 20 kg para obter um saco de sementes, use milho na criação ou venda o estoque. Há um canteiro produtivo por fazenda. Um lote pode manter canteiro, pocilga e árvore simultaneamente.
5. Plante a mangueira. Ela dá 36 kg após seis dias e depois a cada cinco dias a partir da colheita. Cada colheita vence após três dias ou sete com câmara fria. A instalação prolonga a validade do estoque existente em quatro dias. Duas colheitas refrigeradas podem coexistir, cada uma com sua validade.
6. Compre dois leitões. Faça quatro tratos em dias distintos. Cada trato consome 20 kg de milho ou ração adquirida pela cotação do milho. Se pular um dia, a engorda espera. Venda a dupla quando terminar.
7. Compare as ofertas, escolha o destino e confira o extrato. O caixa do lote acumula vendas brutas menos insumos, adesão e fretes. O produto despachado sai do estoque. O saldo entra na conta pessoal quando a carga chega.
8. Salve, feche e retorne ao mesmo celeiro. Depois da adesão também é possível tocar no lote atrás do celeiro. A prévia com o cenário preenchido usa FARM_DEMO=1 no exportador. Os animais e as plantas representam estágios da produção.

## Leiteria

1. No lote ativo, abra **Leiteria** e compre a vaca. O preço base é $ 540 e inclui acesso ao pasto e à ordenhadeira. Cada lote aceita uma vaca. Os animais vistos do trator são parte da paisagem.
2. Sirva água e 5 kg de milho ou compre a ração do dia. O trato libera uma ordenha naquele dia.
3. Escolha **Ordenhar** e toque em **Iniciar**. Use **Medidor** para ver o nível e **Curral** para voltar. É possível pausar. Sair antes do fim cancela a coleta. A ordenha concluída leva 25 minutos de jogo e rende 20 L.
4. Venda o leite ou use **Produzir queijo**. Cada produção consome os 20 L mais antigos e rende 2 kg em 45 minutos, com custo base de $ 12. O queijo vence em dez dias.
5. Consulte no celular o primeiro vencimento. O leite vence na virada para o próximo dia. A câmara fria em **Armazém e produção** acrescenta dois dias aos lotes de leite atuais e futuros.
6. Abra **Mercado e fretes** para comparar o valor por litro ou quilo, já descontado o frete. Esse valor ainda precisa cobrir os gastos de produção. O pagamento chega na entrega.

## Manejo e acompanhamento

No celular, abra **Empresas → Cooperativa rural** para acompanhar os lotes, as entregas, a previsão de três dias e até 28 dias de preços. Ao continuar com um herdeiro, os lotes e as cargas pendentes passam para ele.

A previsão considera chuva entre 8h e 20h. Na virada do dia, a chuva conta como irrigação gratuita. Em dia seco o sistema automático ligado cobra a irrigação caso ainda falte água e haja saldo. Sem saldo, o jogador recebe um aviso. O benefício de cada trato é calculado antes do ajuste de fertilidade.

A colheita de milho reduz a fertilidade em 18 pontos e a de soja em 10, até o mínimo de 50%. Alternar culturas recupera 16 pontos. Aplicar composto antes do plantio restaura 100%.

## Como funciona a economia

Os preços usam o índice de preços da economia, crescimento, desemprego, fase econômica, estação e uma oscilação diária determinística. O período de safra reduz o preço. Vender aumenta a oferta do produto em todas as fazendas, reduzindo temporariamente a cotação em até 28%. O efeito desaparece em três dias sem novas vendas.

A cooperativa local fica a 12 km e a central de Northvale a 138 km para o cálculo. São distâncias de balanceamento. Northvale paga 34% a mais. Cada veículo comporta 500 kg e cada porco corresponde a 110 kg para o frete. O custo base é de 8 por veículo mais 0,32 por veículo por km e 0,0018 por kg por km, corrigido pelo índice de preços. Uma carga com retorno nulo ou negativo fica bloqueada.

O comprador externo paga o valor líquido ao jogador e o frete à Transportadora RoadLine. O despacho leva 30 minutos de jogo. O preço fica travado no despacho. A entrega local vence 60 minutos após o início da ação e a de Northvale vence em 210 minutos. É possível salvar em trânsito e conferir o recebimento no celular. A simulação de viagem com caminhão na estrada ainda está planejada.

## O que conferir no aparelho

Verifique se as duas ofertas cabem na tela, se o dedo alcança o canteiro sem selecionar o celeiro e se os pés ficam no chão. Saia do bairro, volte, troque de vida e carregue uma partida antiga. Compare o caixa do lote com o extrato. Verifique se o regador aponta para o canteiro e se os porcos caminham sem tocar na cerca nem no cocho. Poda, transporte e manuseio ainda compartilham movimentos.

Os próximos passos estão na [lista geral](PENDENCIAS.md).

## Preparo com trator

Com o canteiro vazio, abra **Lavoura → Dirigir trator**. O trabalho é opcional. Toque em Iniciar, use Esquerda e Direita para trocar de faixa e aproveite as inversões automáticas nas pontas. A câmera acompanha o veículo. Visão geral mostra as áreas ainda cobertas de palha. O botão Sair cancela sem cobrar. O preparo é uma atividade em um cenário próprio de quatro faixas, com 32 trechos únicos. Repetir um trecho não aumenta o contador.

O aluguel com diesel custa 24 na base. O pacote de oito preparos custa 96 mais 7 de diesel por uso. Concluir o preparo consome 40 minutos e acrescenta 45 kg à próxima safra antes dos ajustes de fertilidade e do clima. O estado do lote registra o preparo concluído. Uma partida salva durante a direção não guarda o trecho percorrido.

## Seguro, contrato e estoque

A previsão da cooperativa destaca geada e granizo. Cada ocorrência sem cobertura reduz o rendimento em 20 pontos percentuais, até 60%. O seguro de uma safra cobre danos posteriores à contratação. A venda antecipada fixa o preço em 96% da cotação local da contratação. O frete é calculado na colheita e o pagamento vence uma hora depois de colher. Se a oferta não cobrir o frete, o produto permanece para venda pelo jogador.

Milho e soja dividem 500 kg de armazenagem, ampliáveis a 2.400 kg com silo. A colheita sem espaço aguarda venda ou processamento. O moinho converte 50 kg de milho em 38 kg de fubá. A prensa usa a safra mais antiga de 36 kg de manga para produzir 24 litros de suco. Energia e embalagens entram no custo de cada processamento. Para transporte, cada litro conta como um quilo. O fubá e o suco ainda não têm validade simulada.
