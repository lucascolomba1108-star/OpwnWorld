# Auditoria das quatro cidades

O [inventário](EDIFICIOS.md) lista os 241 térreos com laje entre 411 edifícios não residenciais. Outros 43 têm laje e vários pisos, incluindo as prefeituras de Northvale e Coral Bay. Os 127 restantes têm outro tipo de telhado. Cinco arenas abertas são contadas à parte. Para atualizar o mapa e o CSV, execute `python3 tools/WorldGen/atlas.py /tmp/atlas` e abra Atlas.html.

O filtro considera a planta e a cobertura do cadastro. Há detalhes gerados em 3D fora dele, como o átrio do shopping e os pórticos das prefeituras. A distância ao ônibus é uma estimativa em linha reta do centro do lote. A consulta externa aos guias de urbanismo foi bloqueada pela rede. As propostas abaixo são decisões de projeto.

## O que mudou

- Northvale concentra 206 dos térreos selecionados. Em Blackwater, 65 residências estavam sem farmácia nem padaria no bairro. Blackwater e Foundry Row receberam uma unidade de cada, vindas de bairros com oferta repetida.
- O estádio de futebol passou para Riverside, bairro popular. Golden Hills mantém uma quadra local e o único shopping, com seis unidades. Lakeside recebe a arena de basquete. Coral Bay tem estádio em Harbor Village, Silverpine em Chalet Village e Willow Creek em Main Street. São espaços compactos na escala do mapa.
- Foram preservadas as chaves dos locais existentes e realocadas 12 moradias dentro dos respectivos bairros. Verificar partidas salvas com moradores nos lotes alterados.
- Sete novas paradas atendem arenas, shopping e prefeitura central. Cada cidade tem uma malha de asfalto conectada. Ao liberar corredores de carros estacionados, os trajetos disponíveis para o simulador passaram de 105 para 113 em Northvale e de 19 para 20 em Silverpine. Coral Bay manteve 38 e Willow Creek, 10. Não houve carro preso ao fim das amostras de dez minutos. Ainda é preciso medir filas após eventos, caminhos reais a pé e desempenho no aparelho.

## Próxima revisão

1. Priorizar Riverside, Centro e Maple Grove. Juntos têm 113 térreos com laje. Variar recuos, esquinas e altura da fachada. Usar mesas e toldos em cafés, vitrines profundas no comércio e pátios de carga nos galpões. Separar acessos de serviço e de clientes no shopping.
2. Aproximar comércio cotidiano, escolas e clínicas das moradias. Conferir a oferta de educação fora da capital e o tempo até os serviços pelas calçadas. Reservar os corredores de ônibus para comércio de maior alcance e escritórios.
3. Dar espaço público às prefeituras e acesso de pedestres às arenas. Avaliar ruído de bares, shows e estádios nas casas vizinhas. Concentrar logística nas vias de saída e evitar tráfego pesado em ruas residenciais.
