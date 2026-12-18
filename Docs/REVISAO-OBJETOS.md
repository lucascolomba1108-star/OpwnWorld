# Revisão visual dos objetos

Foram conferidos os 88 modelos externos de PropBuilder.Types e os 54 de FurnitureBuilder.Types em dois ângulos, em qualidade alta, na prévia 3D. A escala é ajustada por objeto. As imagens não cobrem todas as variantes, níveis de detalhe, personagens, edifícios, veículos dirigíveis ou animações. Vidros, sombras e texturas precisam de conferência no aparelho.

A lápide é uma peça separada em EmergencyView. Agora usa arco, moldura, inscrição, datas e laje com flores. As cenas de resgate e cemitério ganharam margens com relevo. As copas foram ajustadas, mas a silhueta arredondada continua evidente.

Para repetir a inspeção, rode `OBJECTS=1 dotnet run --project tools/SceneExport -- /tmp/frente` e depois `OBJECTS=1 OBJECTS_REVERSE=1 dotnet run --project tools/SceneExport -- /tmp/verso`. Cada pasta recebe um índice objects.csv e cinco cenas. Use câmera ortográfica com zoom 25, yaw 0, pitch 38, foco em y=2 e quadro de 1440 × 1200.

## P0 · Remodelar primeiro (19)

- Árvore de rua (`exterior/tree`) A copa esconde a ramificação e forma uma massa redonda. Abrir espaços entre os galhos e variar o contorno.
- Arbusto (`exterior/bush`) Volume-base muito visível sob poucas folhas. Construir ramos laterais e quebrar o contorno.
- Árvore de sombra (`exterior/tree_shade`) A copa esconde a ramificação e forma uma massa redonda. Abrir espaços entre os galhos e variar o contorno.
- Ipê (`exterior/tree_ipe`) Flores em blocos de cor sólida. Distribuir cachos menores entre folhas e galhos visíveis.
- Mangueira (`exterior/tree_mango`) A copa esconde a ramificação e forma uma massa redonda. Abrir espaços entre os galhos e variar o contorno.
- Pinheiro (`exterior/tree_pine`) Copas em discos separados. Criar ramos inclinados em níveis irregulares.
- Flamboyant (`exterior/tree_flamboyant`) Flores em blocos de cor sólida. Distribuir cachos menores entre folhas e galhos visíveis.
- Cobertura do posto (`exterior/fuel_canopy`) Placa fina sobre coluna única. Modelar testeira, forro, luminárias e apoios.
- Cerca viva (`exterior/hedge`) Volume-base muito visível sob poucas folhas. Construir ramos laterais e quebrar o contorno.
- Arbusto grande (`exterior/bush_big`) Volume-base muito visível sob poucas folhas. Construir ramos laterais e quebrar o contorno.
- Pedras (`exterior/rock`) Bolas facetadas ou tufos em forma de espinhos. Variar planos de rocha, curvar folhas e integrar a base ao solo.
- Lago (`exterior/pond`) Oval azul com aro regular. Escavar margens, variar profundidade e integrar vegetação à água.
- Mato (`exterior/weeds`) Bolas facetadas ou tufos em forma de espinhos. Variar planos de rocha, curvar folhas e integrar a base ao solo.
- Pinheiro nevado (`exterior/tree_fir_snow`) Neve em placas brancas com recortes duros. Acumular em galhos, criar volumes menores e sombras de contato.
- Arbusto nevado (`exterior/bush_snow`) Neve em placas brancas com recortes duros. Acumular em galhos, criar volumes menores e sombras de contato.
- Monte de neve (`exterior/snow_pile`) Neve em placas brancas com recortes duros. Acumular em galhos, criar volumes menores e sombras de contato.
- Fogueira (`exterior/fire_pit`) Chama em cone opaco e pedras idênticas. Usar brasas, lenha carbonizada e chamas animadas.
- Espantalho (`exterior/scarecrow`) Corpo rígido em T. Dar peso às mangas, criar retalhos e palha irregular.
- Planta de vaso (`interior/plant`) Esferas sobre haste reta. Trocar por folhagem de interior com folhas arqueadas e brotos.

## P1 · Refinar acabamento (33)

- Fonte (`exterior/fountain`) Água parece uma superfície sólida. Trabalhar bordas, transparência e reflexos.
- Árvore ornamental (`exterior/tree_ornamental`) Flores e copas muito regulares. Variar abertura, altura e espaçamento.
- Espreguiçadeira (`exterior/lounger`) Cobertura ou tecido muito liso. Incluir costuras, estrutura e variações de cor.
- Guarda-sol (`exterior/parasol`) Cobertura ou tecido muito liso. Incluir costuras, estrutura e variações de cor.
- Bomba de combustível (`exterior/fuel_pump`) Painel pouco legível. Detalhar bico, valores, etiquetas e mangueira.
- Fonte grande (`exterior/fountain_grand`) Água parece uma superfície sólida. Trabalhar bordas, transparência e reflexos.
- Roseiral (`exterior/rose_bed`) Flores e copas muito regulares. Variar abertura, altura e espaçamento.
- Juncos (`exterior/reeds`) Lâminas triangulares rígidas. Curvar pontas e variar a inclinação.
- Pneus (`exterior/tyre_stack`) Silhueta repetitiva e lisa. Incluir relevos, vincos e deformações de contato.
- Sacos de lixo (`exterior/trash_bags`) Silhueta repetitiva e lisa. Incluir relevos, vincos e deformações de contato.
- Empilhadeira (`exterior/forklift`) Carroceria em blocos. Refinar painel, faróis, juntas e proteções.
- Barco de pesca (`exterior/fishing_boat`) Superfícies grandes sem ferragens. Dar escala com amarras, rebites e marcas de uso.
- Quiosque (`exterior/beach_kiosk`) Cobertura ou tecido muito liso. Incluir costuras, estrutura e variações de cor.
- Boia (`exterior/buoy`) Superfícies grandes sem ferragens. Dar escala com amarras, rebites e marcas de uso.
- Lenha (`exterior/log_pile`) Cilindros uniformes. Acrescentar fibras ou casca e variar as extremidades.
- Estação de teleférico (`exterior/lift_station`) Painéis vazios e apoios finos. Detalhar identificação, travessas e mecanismos.
- Portão de esqui (`exterior/ski_gate`) Painéis vazios e apoios finos. Detalhar identificação, travessas e mecanismos.
- Trator (`exterior/tractor`) Carroceria em blocos. Refinar painel, faróis, juntas e proteções.
- Fardo de feno (`exterior/hay_bale`) Cilindros uniformes. Acrescentar fibras ou casca e variar as extremidades.
- Bebedouro (`exterior/water_trough`) Água parece uma superfície sólida. Trabalhar bordas, transparência e reflexos.
- Cama (`interior/bed`) Superfície têxtil plana e uniforme. Adicionar trama, bainha, dobras e compressão.
- Chuveiro (`interior/shower`) Vidro ou reflexo pouco evidente na prévia. Conferir material e iluminação no Unity antes de remodelar.
- Sofá (`interior/sofa`) Superfície têxtil plana e uniforme. Adicionar trama, bainha, dobras e compressão.
- Gôndola (`interior/shelf`) Produtos em blocos de cor ou painel escuro. Criar embalagens variadas e visores legíveis.
- Poltrona (`interior/armchair`) Superfície têxtil plana e uniforme. Adicionar trama, bainha, dobras e compressão.
- Tapete (`interior/rug`) Superfície têxtil plana e uniforme. Adicionar trama, bainha, dobras e compressão.
- Mesa de professor (`interior/teacher_desk`) Painéis de acabamento liso. Aplicar veios na direção das tábuas e detalhar junções e ferragens.
- Criado-mudo (`interior/nightstand`) Painéis de acabamento liso. Aplicar veios na direção das tábuas e detalhar junções e ferragens.
- Caixa (`interior/crate`) Painéis de acabamento liso. Aplicar veios na direção das tábuas e detalhar junções e ferragens.
- Guarda-roupa (`interior/wardrobe`) Painéis de acabamento liso. Aplicar veios na direção das tábuas e detalhar junções e ferragens.
- Espelho (`interior/mirror`) Vidro ou reflexo pouco evidente na prévia. Conferir material e iluminação no Unity antes de remodelar.
- Cama de pet (`interior/pet_bed`) Superfície têxtil plana e uniforme. Adicionar trama, bainha, dobras e compressão.
- Máquina de vendas (`interior/vending_machine`) Produtos em blocos de cor ou painel escuro. Criar embalagens variadas e visores legíveis.

## Manter por enquanto (90)

- Canteiro (`exterior/flower`)
- Poste (`exterior/lamp`)
- Banco (`exterior/bench`)
- Carro estacionado (`exterior/car`)
- Ponto de ônibus (`exterior/busstop`)
- Playground (`exterior/playground`)
- Palmeira (`exterior/tree_palm`)
- Mesa de piquenique (`exterior/picnic_table`)
- Lixeira (`exterior/litter_bin`)
- Cesta de basquete (`exterior/hoop`)
- Gol (`exterior/goal`)
- Jardineira (`exterior/planter`)
- Bicicletário (`exterior/bike_rack`)
- Escultura (`exterior/sculpture`)
- Mastro (`exterior/flagpole`)
- Avião comercial (`exterior/airliner`)
- Avião leve (`exterior/light_plane`)
- Torre de controle (`exterior/control_tower`)
- Ponte de embarque (`exterior/jet_bridge`)
- Hangar (`exterior/hangar`)
- Biruta (`exterior/windsock`)
- Refletor (`exterior/floodlight`)
- Radar (`exterior/radar`)
- Carrinhos de bagagem (`exterior/baggage_train`)
- Alambrado (`exterior/airfence`)
- Coreto (`exterior/gazebo`)
- Caçamba (`exterior/dumpster`)
- Palete de carga (`exterior/pallet_stack`)
- Tambores (`exterior/barrels`)
- Contêiner (`exterior/container`)
- Sucata (`exterior/scrap_pile`)
- Caixotes (`exterior/crate_stack`)
- Tubos (`exterior/pipe_stack`)
- Farol (`exterior/lighthouse`)
- Posto de salva-vidas (`exterior/lifeguard_tower`)
- Veleiro (`exterior/sailboat`)
- Pranchas (`exterior/surf_rack`)
- Vôlei de praia (`exterior/volley_net`)
- Ônibus rodoviário (`exterior/coach`)
- Boneco de neve (`exterior/snowman`)
- Trenó (`exterior/sled`)
- Esquis (`exterior/ski_rack`)
- Teleférico (`exterior/lift_tower`)
- Cerca de neve (`exterior/snow_fence`)
- Cabana (`exterior/skate_hut`)
- Silo (`exterior/silo`)
- Catavento (`exterior/windmill`)
- Cerca de madeira (`exterior/fence_wood`)
- Vaca (`exterior/cow`)
- Barraca de feira (`exterior/market_stall`)
- Geladeira (`interior/fridge`)
- Mesa (`interior/table`)
- Escrivaninha (`interior/desk`)
- Fogão (`interior/stove`)
- Caixa de mercado (`interior/checkout`)
- Balcão (`interior/counter`)
- Lousa (`interior/board`)
- Estante (`interior/bookshelf`)
- Cadeira (`interior/chair`)
- Luminária (`interior/lamp`)
- Berço (`interior/crib`)
- Computador (`interior/computer`)
- TV (`interior/tv`)
- Pia de cozinha (`interior/kitchen_sink`)
- Micro-ondas (`interior/microwave`)
- Vaso sanitário (`interior/toilet`)
- Pia (`interior/sink`)
- Banheira (`interior/bathtub`)
- Lavadora (`interior/washer`)
- Varal (`interior/clothesline`)
- Lixeiras (`interior/trash_bin`)
- Baú de brinquedos (`interior/toy_box`)
- Esteira (`interior/treadmill`)
- Pesos (`interior/weights`)
- Bicicleta ergométrica (`interior/exercise_bike`)
- Tapete de ioga (`interior/yoga_mat`)
- Bar (`interior/bar_counter`)
- Banco de bar (`interior/bar_stool`)
- Sinuca (`interior/pool_table`)
- Fliperama (`interior/arcade`)
- Palco (`interior/stage`)
- Cadeira de salão (`interior/salon_chair`)
- Cama hospitalar (`interior/hospital_bed`)
- Maca (`interior/exam_table`)
- Caixa eletrônico (`interior/atm`)
- Vitrine (`interior/display_case`)
- Arara (`interior/clothes_rack`)
- Poltrona de cinema (`interior/cinema_seat`)
- Tela de cinema (`interior/cinema_screen`)
- Armário (`interior/locker`)
