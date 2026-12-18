# OpwnWorld • 52 objetos revisitados

A lista anterior em REVISAO-OBJETOS.md registra o diagnóstico inicial. Aqui estão as mudanças nos 19 P0 e 33 P1. As comparações usam os mesmos ângulos, posição de amostragem e qualidade alta. A escala se ajusta ao tamanho de cada peça.

A água usa transparência e ondulações estilizadas. Não há reflexos em tempo real nem escavação da malha da cidade. O movimento da fogueira depende da configuração de animação ambiente. A qualidade baixa desliga as texturas de superfície.

## P0

| Objeto | Alteração e avaliação |
|---|---|
| Árvore de rua (`tree`) | A mangueira ganhou ramos laterais e frutos presos aos galhos. A árvore genérica escolheu a mesma espécie nesta amostra. |
| Arbusto (`bush`) | Folhagem em grupos com brotos laterais. Ainda se vê o núcleo em alguns ângulos. |
| Árvore de sombra (`tree_shade`) | A copa se divide em ramos com pontas de folhas em alturas diferentes. |
| Ipê (`tree_ipe`) | Cachos menores e mais espaço entre os galhos. O contorno ainda é arredondado. |
| Mangueira (`tree_mango`) | A mangueira ganhou ramos laterais e frutos presos aos galhos. A árvore genérica escolheu a mesma espécie nesta amostra. |
| Pinheiro (`tree_pine`) | Ramos com tufos intermediários e pontas radiais. A silhueta ainda é geométrica. |
| Flamboyant (`tree_flamboyant`) | As flores vermelhas e laranjas agora se distribuem em cachos sobre a copa. |
| Cobertura do posto (`fuel_canopy`) | Pilares laterais, contraventamento, vigas, nervuras e bordas no teto. |
| Cerca viva (`hedge`) | Folhagem em grupos com brotos laterais. Ainda se vê o núcleo em alguns ângulos. |
| Arbusto grande (`bush_big`) | Folhagem em grupos com brotos laterais. Ainda se vê o núcleo em alguns ângulos. |
| Pedras (`rock`) | Faces inclinadas, lascas menores e capim junto à base. |
| Lago (`pond`) | Margem de altura e raio variáveis, juncos, pedras e água translúcida. O relevo pertence ao objeto. |
| Mato (`weeds`) | Folhas mais estreitas com dobra e inclinações diferentes. |
| Pinheiro nevado (`tree_fir_snow`) | Acúmulos menores de neve e sobreposição irregular. A neve ainda perde contraste sob luz forte. |
| Arbusto nevado (`bush_snow`) | Acúmulos menores de neve e sobreposição irregular. A neve ainda perde contraste sob luz forte. |
| Monte de neve (`snow_pile`) | Acúmulos menores de neve e sobreposição irregular. A neve ainda perde contraste sob luz forte. |
| Fogueira (`fire_pit`) | Carvão, brasas e três grupos independentes de chamas. A imagem é estática. |
| Espantalho (`scarecrow`) | Mangas caídas, jardineira, remendos, botões e palha nas mãos. |
| Planta de vaso (`plant`) | Folhas curvas partindo do centro do vaso substituem as esferas. |

## P1

| Objeto | Alteração e avaliação |
|---|---|
| Fonte (`fountain`) | Água translúcida e anéis nas áreas de queda dos jatos. |
| Árvore ornamental (`tree_ornamental`) | A copa se divide em ramos com pontas de folhas em alturas diferentes. |
| Espreguiçadeira (`lounger`) | Almofada de cabeça, acabamento lateral e tecido. |
| Guarda-sol (`parasol`) | Costuras radiais e borda segmentada. |
| Bomba de combustível (`fuel_pump`) | Bicos coloridos, visor e grelha. O valor do visor é ilustrativo. |
| Fonte grande (`fountain_grand`) | Água translúcida e anéis nas áreas de queda dos jatos. |
| Roseiral (`rose_bed`) | Variação no tamanho das flores e na altura das hastes. |
| Juncos (`reeds`) | Folhas mais estreitas com dobra e inclinações diferentes. |
| Pneus (`tyre_stack`) | Banda de rodagem em relevo nos pneus empilhados. |
| Sacos de lixo (`trash_bags`) | Gomos na parte superior e fecho reforçado. |
| Empilhadeira (`forklift`) | Grade, luzes, mangueiras e cilindros hidráulicos. |
| Barco de pesca (`fishing_boat`) | Guarda-corpos, boias salva-vidas e cordas no convés. |
| Quiosque (`beach_kiosk`) | Camadas de palha de comprimento variável e ripas no balcão. |
| Boia (`buoy`) | Aros de proteção e rebites em torno do casco. |
| Lenha (`log_pile`) | Toros de comprimentos diferentes, anéis e sulcos de casca. |
| Estação de teleférico (`lift_station`) | Travessas sob a plataforma, acesso lateral e marcações. |
| Portão de esqui (`ski_gate`) | Bases reforçadas, faixas contrastantes e indicação de direção. |
| Trator (`tractor`) | Detalhes da cabine aplicados ao trator estacionado, entradas de ar e grade frontal. |
| Fardo de feno (`hay_bale`) | Fibras soltas acompanham a curvatura do fardo. |
| Bebedouro (`water_trough`) | Torneira com fluxo, ondulações e cintas metálicas. |
| Cama (`bed`) | Trama no tecido e bordado nas laterais da colcha. |
| Chuveiro (`shower`) | Dobradiças e faixas de brilho sobre o vidro. |
| Sofá (`sofa`) | Vivo na borda, botões no encosto e trama no tecido. |
| Gôndola (`shelf`) | Embalagens com variação de altura e rótulos separados. |
| Poltrona (`armchair`) | Vivo na borda, botões no encosto e trama no tecido. |
| Tapete (`rug`) | Trama e pequenas figuras geométricas nas bordas. |
| Mesa de professor (`teacher_desk`) | Veios de madeira orientados pelas peças e novos detalhes de montagem. |
| Criado-mudo (`nightstand`) | Veios de madeira orientados pelas peças e novos detalhes de montagem. |
| Caixa (`crate`) | Veios de madeira orientados pelas peças e novos detalhes de montagem. |
| Guarda-roupa (`wardrobe`) | Veios de madeira orientados pelas peças e novos detalhes de montagem. |
| Espelho (`mirror`) | Material de vidro e pivôs de latão. O reflexo é estilizado. |
| Cama de pet (`pet_bed`) | Cordão na borda e tecido texturizado. |
| Máquina de vendas (`vending_machine`) | Recuo do gabinete para expor os produtos e letreiro em português. |

## Custo e limites

O exportador gerou as cinco pranchas com 142 entradas em cada qualidade, na revisão 01efbc6 e depois das alterações. A soma dos campos `stats.triangles` e `stats.batches` dos cinco arquivos objects0 a objects4 dá a tabela abaixo. A amostra inclui a árvore genérica e sua espécie específica. Representa o catálogo, sem ponderar a frequência na cidade.

| Qualidade | Triângulos antes | Depois | Variação | Lotes antes → depois |
|---|---:|---:|---:|---:|
| Alta | 246.276 | 284.284 | +15,4% | 535 → 588 |
| Média | 238.262 | 259.998 | +9,1% | 535 → 588 |
| Baixa | 218.458 | 240.574 | +10,1% | 502 → 511 |

Para reproduzir, use as instruções de REVISAO-OBJETOS.md com QUALITY=high, medium ou low. A coluna de lotes corresponde ao exportador, não às chamadas medidas na GPU do aparelho.

**Melhor resultado** — A vitrine finalmente exibe os produtos. O lago, a planta de vaso, o quiosque e o trator ganharam elementos que melhoram a leitura mesmo de longe.

**Ainda visível** — As copas têm recortes angulosos, o arbusto grande ainda mostra o miolo, a neve estoura na luz forte e o teto do posto domina a vista superior. A fogueira continua estilizada. O próximo teste deve colocar a câmera à altura do personagem, ao meio-dia e ao anoitecer.

**Risco móvel** — A cerca viva adiciona 2.924 triângulos por exemplar em alta. O impacto da repetição pode superar o de um lago único. Testar um passeio de três minutos pela praça, posto e bairro arborizado no mesmo Android antes e depois. Medir tempos de quadro mediano e percentil 95, memória máxima e travamentos ao entrar no bairro. Avaliar vegetação distante simplificada antes de adicionar mais geometria. Conferir separadamente transparência da água ao anoitecer, colisão perto dos pilares, reflexos e movimento das chamas.

## Verificação repetível

O diagnóstico de geometria encontrou ainda 48 triângulos degenerados na etiqueta de identificação da vaca, fora da lista inicial. O raio de arredondamento passou de 7 para 5 mm para evitar o colapso da face de 14 mm. O catálogo passou nas três configurações depois da correção.

```bash
for tier in high medium low
do
  QUALITY="$tier" OBJECTS=1 dotnet run --project tools/SceneExport -- "/tmp/catalog-$tier"
done
python3 tools/check_object_catalog.py /tmp/catalog-high /tmp/catalog-medium /tmp/catalog-low
```

O teste compara o índice com o conteúdo das cenas, rejeita os problemas registrados pelo exportador e valida coordenadas, normais, UVs e índices dos buffers. O exportador aplica limites de tolerância para faces invertidas e degeneradas. Esse teste não substitui uma revisão visual no aparelho.

## Duas cenas no mapa

Teste com a mesma câmera do exportador, qualidade média e `SPOTS="parque:198.5,32,38;posto:346,248,38"`. A métrica viewTriangles9 estima os triângulos dos renderizadores cujos limites tocam o quadro vertical de tamanho ortográfico 9, antes da oclusão. Não mede FPS.

| Ponto | Antes | Primeira passagem | Final | Variação final |
|---|---:|---:|---:|---:|
| Parque | 42.207 | 62.360 | 47.558 | +12,7% |
| Posto | 32.083 | 34.679 | 33.483 | +4,4% |

A redução veio da simplificação de ramos, brotos, folhagem e cercas na qualidade média. O total carregado no parque caiu de 492.685 para 491.393 triângulos, embora a estimativa no quadro próximo tenha subido. O tamanho das malhas carregadas foi de 16,36 para 17,38 MB. No posto, o carro estacionado ocupava a posição da primeira bomba. A vaga agora fica ao lado da bomba e os pilares estão alinhados com as ilhas de abastecimento.
