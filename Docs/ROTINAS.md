# Rotinas de uma vida: catálogo e como o jogo as inclui

Este documento lista as tarefas rotineiras de um ser humano, do bebê ao idoso, e diz **como cada uma entra no jogo**. O teste `HouseholdTests` lê as tabelas abaixo e confere que cada linha aponta para algo que existe (atividade, pacote, medidor, aplicativo ou evento). Nenhuma tarefa fica sem destino.

## Como o tempo e a rotina funcionam

- **O ano é curto: 28 dias.** São quatro estações de sete dias (Primavera, Verão, Outono, Inverno); cada estação é exatamente uma semana, de segunda a domingo. O aniversário volta a cada 28 dias, e uma vida dos 6 aos 80 anos tem cerca de 2.000 dias.
- **Todo dia é para ser jogado.** O relógio só anda quando o jogador age. Cada atividade custa minutos simulados; dormir encerra o dia e leva só até a manhã seguinte (uma noite, nunca mais).
- **Avançar o tempo continua existindo** para pular trechos: até o fim do dia, amanhã, próxima semana (estação), próximo ano, até o aniversário ou até algo importante. O piloto automático segue a agenda semanal, cuida da casa e para quando há uma decisão.
- **O que não mudou:** fome, energia, higiene, humor e estresse por hora; a duração das atividades em minutos; o horário de funcionamento dos lugares; e o desgaste diário dos medidores da casa.
- **O que ficou mais rápido por dia:** aprender (atributos e habilidades), a escola, a carreira, o envelhecimento e a vida dos vizinhos. Cada dia vale 12 dias do calendário antigo, para que cada idade chegue com o mesmo nível de antes.
- **Dinheiro recorrente cai uma vez por semana**, na segunda-feira que abre a estação: salário, aluguel, contas, mesada, cursos, juros e lucro das empresas. Os preços do dia a dia (lanche, mercado, academia, ônibus) são os mesmos de antes.
- As tarefas pequenas funcionam **nos dois modos**: à mão (o jogador toca e faz) e no automático (o piloto cuida, conforme a disciplina e o tempo livre do personagem).
- Escola e expediente de trabalho continuam sendo obrigações da rotina semanal (`attend_class`, `work_shift`), não botões.

## Os quatro tipos de destino

| Código | Significado | O que acontece no jogo |
|---|---|---|
| a | Atividade manual | Existe em `activities.json`; aparece ao tocar no objeto ou no lugar indicado (ou na própria casa quando o objeto ainda não existe). Pode entrar na agenda semanal se tiver `routine`. |
| b | Parte de um pacote | A tarefa é um passo de um pacote (por exemplo "Rotina da manhã"). O pacote roda os passos em sequência com um toque; passos impossíveis no momento (sem comida, sem dinheiro, fechado) são pulados. |
| c | Medidor da casa ou necessidade | Absorvida por um dos oito medidores de manutenção do lar (ou por uma das necessidades do HUD). Não há botão: o piloto automático, os outros moradores e os pacotes mantêm o medidor. |
| d | Evento ou aplicativo | Vira um evento da vida (`events.json`) ou uma tela do celular (`apps.json`). |

## Medidores da casa (o motor de manutenção)

Cada lar guarda oito medidores de 0 (abandonado) a 100 (perfeito), salvos no jogo e compartilhados por quem mora ali. Eles caem sozinhos todos os dias (mais com mais gente em casa) e sobem com tarefas feitas à mão, pelo piloto automático ou pelos outros moradores.

| Medidor | Representa | Piloto automático usa | Se for negligenciado |
|---|---|---|---|
| `cleanliness` | Chão, superfícies e banheiro | `limpar_casa` | Abaixo de 30: bem-estar cai, estresse sobe e a higiene piora; abaixo de 12: a saúde sofre. Visitas e família reparam. |
| `laundry` | Roupa limpa à mão | `roupa_completa` | Abaixo de 25: sem roupa limpa, higiene e humor caem. |
| `dishes` | Louça e cozinha | `lavar_louca` | Louça e lixo acumulados por dias atraem pragas: saúde e humor caem e a sujeira aumenta. |
| `trash` | Lixo | `levar_lixo` | Mesmo efeito das pragas. |
| `supplies` | Sabão, papel, produtos de limpeza | `compras_casa` (gasta dinheiro) | Abaixo de 15: higiene cai e o estresse sobe. |
| `paperwork` | Contas, correio e documentos em ordem | `pagar_contas` | Abaixo de 20: multa semanal por atraso (cobrada com as contas da semana) e estresse. |
| `maintenance` | Pequenos reparos em dia | `checar_casa` | Abaixo de 25: um defeito adiado estraga de vez e o conserto de emergência custa caro. |
| `plants` | Plantas e bichos de estimação | `cuidar_plantas` | Abaixo de 20: o bem-estar cai um pouco. |

Uma casa em ordem (índice de arrumação acima de 70) dá um pequeno ganho diário de bem-estar, menos estresse e sono melhor; uma casa bagunçada (abaixo de 30) cobra o contrário. Aos sábados as visitas notam: amigos e família reagem à arrumação.

**Quem faz a parte do quê.** Os outros adultos da casa dividem as tarefas diárias (até 70% do desgaste quando o jogador é o responsável). Uma criança que mora com adultos tem a casa mantida por eles, a menos que a família esteja afundando em dívidas. Quando o responsável é outra pessoa, ele também abastece a casa, organiza os papéis e paga pequenos reparos toda semana, junto com as outras contas, se o dinheiro da família permitir.

**Piloto automático.** Em cada bloco livre da rotina (nunca nos blocos de escola ou trabalho, nem à noite), o personagem cuida do medidor mais atrasado: quanto maior a disciplina, mais cedo ele age e mais tempo livre dedica (até 120 minutos por bloco). Abaixo de 18 o medidor é urgente e a tarefa é feita mesmo sem folga no orçamento de tempo. Menores de 12 anos não fazem tarefas pelo piloto automático.

**Vantagem de fazer à mão.** Tarefas feitas pelo jogador valem 25% mais para o medidor, ganham o foco manual nas habilidades (como `organizacao`) e o resultado mostra quanto a casa melhorou.

## Pacotes

| Pacote | Onde | Passos | Duração total | Frequência típica |
|---|---|---|---|---|
| **Rotina da manhã** (`rotina_manha`) | bed, home | `acordar_cama` → `banheiro_manha` → `higiene_bucal` → `shower` → `arrumar_se` → `cafe_da_manha` → `bolsa_saida` | 1 h 31 min | diária |
| **Rotina da noite** (`rotina_noite`) | bed, home | `lavar_louca` → `arrumar_sala` → `preparar_amanha` → `trancar_casa` → `higiene_bucal` → `ler_na_cama` | 1 h 8 min | diária |
| **Faxina da casa** (`faxina_casa`) | home | `tirar_po` → `varrer_aspirar` → `limpar_banheiro` → `limpar_cozinha` → `lavar_louca` → `levar_lixo` → `trocar_roupa_cama` → `guardar_objetos` | 2 h 32 min | semanal |
| **Dia de mercado** (`dia_mercado`) | home, supermarket | `planejar_compras` → `compras_casa` → `guardar_compras` | 1 h 45 min | semanal |
| **Dia de lavar roupa** (`dia_roupa`) | home, washer | `separar_roupa` → `lavar_roupa` → `estender_secar` → `passar_roupa` → `dobrar_guardar` | 1 h 40 min | semanal |
| **Refeição completa** (`refeicao_completa`) | home, stove, table | `cozinhar_refeicao` → `eat_home` → `lavar_louca` | 1 h 30 min | diária |
| **Dia das contas e papéis** (`dia_contas`) | home, desk | `separar_correspondencia` → `pagar_contas` → `conferir_orcamento` → `arquivar_documentos` | 1 h 30 min | semanal |
| **Manutenção da casa** (`manutencao_casa`) | home | `checar_casa` → `home_repairs` → `cuidar_plantas` | 1 h 45 min | semanal |
| **Dia de academia** (`dia_academia`) | gym | `aquecer_alongar` → `treino_academia` → `shower` | 1 h 25 min | semanal |
| **Check-up anual** (`checkup_anual`) | clinic, hospital | `consulta` → `exames` → `dentista` | 2 h 25 min | anual |

## Resumo da contagem

| Área | Linhas | a | b | c | d |
|---|---:|---:|---:|---:|---:|
| Sono e descanso | 23 | 8 | 8 | 7 | 0 |
| Higiene pessoal e aparência | 29 | 7 | 16 | 6 | 0 |
| Roupas e vestuário | 20 | 6 | 7 | 7 | 0 |
| Alimentação: planejar, comprar, cozinhar, comer e lavar a louça | 40 | 17 | 19 | 4 | 0 |
| Limpeza e arrumação da casa | 34 | 10 | 17 | 7 | 0 |
| Lavanderia | 21 | 3 | 14 | 4 | 0 |
| Manutenção da casa, reparos, jardim e pragas | 29 | 16 | 6 | 5 | 2 |
| Dinheiro, contas e papéis | 36 | 8 | 5 | 3 | 20 |
| Saúde, exercício e bem-estar mental | 38 | 22 | 4 | 7 | 5 |
| Escola e estudo | 28 | 17 | 1 | 0 | 10 |
| Trabalho, carreira e deslocamento | 26 | 9 | 1 | 1 | 15 |
| Crianças e bebês | 29 | 7 | 5 | 10 | 7 |
| Família, idosos e quem precisa de cuidado | 18 | 7 | 0 | 3 | 8 |
| Animais e plantas | 16 | 8 | 0 | 7 | 1 |
| Relacionamentos e vida social | 27 | 14 | 0 | 3 | 10 |
| Parceria, romance e intimidade (sem conteúdo explícito) | 21 | 10 | 0 | 2 | 9 |
| Lazer, hobbies, mídia e celular | 32 | 29 | 0 | 0 | 3 |
| Espiritualidade, reflexão e comunidade (neutro) | 13 | 10 | 1 | 0 | 2 |
| Transporte e vida do veículo | 19 | 9 | 0 | 0 | 10 |
| Compras e recados | 24 | 16 | 2 | 2 | 4 |
| Tarefas digitais | 20 | 3 | 2 | 4 | 11 |
| Datas, tarefas sazonais e anuais | 24 | 19 | 1 | 1 | 3 |
| Tarefas típicas de cada fase da vida | 34 | 23 | 2 | 4 | 5 |
| **Total** | **601** | **278** | **111** | **87** | **125** |

Atividades e pacotes em `activities.json`: **152** entradas, sendo **142** atividades e **10** pacotes (27 atividades eram anteriores a este trabalho).

## Legenda das colunas

Frequência: várias vezes ao dia, diária, semanal, anual ou ocasional. Com o ano curto não existe mês: o que antes era mensal passou a ser semanal. Duração típica da tarefa. Idades em anos. Onde: tipos de objeto ou de lugar usados em `world.json` e `places.json`; as atividades de casa também ficam disponíveis tocando na própria casa quando o objeto ainda não existe. Destino: id da atividade, pacote › passo, medidor, necessidade, aplicativo ou evento.

## Sono e descanso

Dormir, cochilar, acordar e preparar o corpo para o descanso. A noite de sono termina o dia; as rotinas curtas entram nos pacotes da manhã e da noite.

| # | Tarefa | Frequência | Duração | Idades | Onde | Tipo | Destino |
|---:|---|---|---|---|---|---|---|
| son1 | Dormir à noite | diária | 8 h | qualquer idade | bed | a | `sleep` |
| son2 | Cochilar durante o dia | diária | 1 h | qualquer idade | bed, sofa | a | `nap` |
| son3 | Sesta das crianças pequenas | diária | 1 h 30 min | 0–5 anos | crib, bed | a | `sesta_crianca` |
| son4 | Compensar o sono atrasado no fim de semana | semanal | 9 h | 12+ anos | bed | a | `sleep` |
| son5 | Descansar de olhos fechados no sofá | diária | 20 min | 6+ anos | sofa, armchair | a | `rest` |
| son6 | Pausa para descansar durante o trabalho | diária | 15 min | 14+ anos | chair, sofa | a | `rest` |
| son7 | Meditar ou respirar fundo antes de dormir | diária | 10 min | 8+ anos | bed, yoga_mat | a | `meditar` |
| son8 | Despertar e levantar da cama | diária | 5 min | qualquer idade | bed | b | `rotina_manha` › `acordar_cama` |
| son9 | Arrumar a cama | diária | 3 min | 6+ anos | bed | b | `rotina_manha` › `acordar_cama` |
| son10 | Abrir as janelas e arejar o quarto | diária | 3 min | 6+ anos | bed, home | b | `rotina_manha` › `acordar_cama` |
| son11 | Programar o despertador | diária | 1 min | 8+ anos | nightstand, bed | b | `rotina_noite` › `preparar_amanha` |
| son12 | Deixar o quarto escuro e silencioso | diária | 2 min | 6+ anos | bed, lamp | b | `rotina_noite` › `trancar_casa` |
| son13 | Ler na cama até dar sono | diária | 20 min | 6+ anos | bed, nightstand | b | `rotina_noite` › `ler_na_cama` |
| son14 | Tomar um copo de água ou chá antes de dormir | diária | 5 min | 3+ anos | kitchen_sink, table | b | `rotina_noite` › `trancar_casa` |
| son15 | Trocar os lençóis e as fronhas | semanal | 15 min | 10+ anos | bed | b | `faxina_casa` › `trocar_roupa_cama` |
| son16 | Arejar colchão e travesseiros | semanal | 10 min | 12+ anos | bed | c | medidor `cleanliness` |
| son17 | Lavar cobertores e edredons | anual | 40 min | 14+ anos | washer | c | medidor `laundry` |
| son18 | Dormir mal por barulho, calor ou frio | ocasional | 1 h | qualquer idade | bed | c | necessidade `energy` |
| son19 | Insônia e noites em claro | ocasional | 4 h | 12+ anos | bed | c | necessidade `energy` |
| son20 | Acordar de madrugada para ir ao banheiro | diária | 5 min | 10+ anos | toilet | c | necessidade `energy` |
| son21 | Acordar de madrugada para cuidar de criança ou doente | ocasional | 30 min | 16+ anos | crib, bed | c | necessidade `energy` |
| son22 | Fixar horário regular para dormir e acordar | diária | 1 min | 10+ anos | bed | c | necessidade `energy` |
| son23 | Fazer uma pausa de fim de semana sem compromissos | semanal | 4 h | 10+ anos | sofa | a | `rest` |

## Higiene pessoal e aparência

Banheiro, banho, dentes, cabelo, pele, unhas e tudo o que mantém o corpo limpo e apresentável.

| # | Tarefa | Frequência | Duração | Idades | Onde | Tipo | Destino |
|---:|---|---|---|---|---|---|---|
| hig1 | Usar o banheiro | várias vezes ao dia | 5 min | 3+ anos | toilet | b | `rotina_manha` › `banheiro_manha` |
| hig2 | Dar descarga e deixar o banheiro limpo | várias vezes ao dia | 1 min | 4+ anos | toilet | b | `rotina_manha` › `banheiro_manha` |
| hig3 | Lavar as mãos | várias vezes ao dia | 1 min | 2+ anos | sink | b | `rotina_manha` › `banheiro_manha` |
| hig4 | Lavar o rosto | diária | 2 min | 4+ anos | sink, mirror | b | `rotina_manha` › `banheiro_manha` |
| hig5 | Escovar os dentes | várias vezes ao dia | 3 min | 3+ anos | sink | b | `rotina_manha` › `higiene_bucal` |
| hig6 | Usar fio dental e enxaguante bucal | diária | 3 min | 8+ anos | sink | b | `rotina_manha` › `higiene_bucal` |
| hig7 | Escovar os dentes antes de dormir | diária | 3 min | 3+ anos | sink | b | `rotina_noite` › `higiene_bucal` |
| hig8 | Tomar banho | diária | 15 min | qualquer idade | shower, bathtub | a | `shower` |
| hig9 | Banho de banheira para relaxar | semanal | 40 min | 6+ anos | bathtub | a | `banho_relaxante` |
| hig10 | Lavar e secar o cabelo | diária | 10 min | 4+ anos | shower, sink, mirror | b | `rotina_manha` › `arrumar_se` |
| hig11 | Pentear ou escovar o cabelo | diária | 3 min | 3+ anos | mirror | b | `rotina_manha` › `arrumar_se` |
| hig12 | Passar desodorante e perfume | diária | 1 min | 11+ anos | mirror | b | `rotina_manha` › `arrumar_se` |
| hig13 | Hidratar a pele e passar protetor solar | diária | 3 min | 12+ anos | mirror, sink | b | `rotina_manha` › `arrumar_se` |
| hig14 | Barbear-se ou depilar-se | semanal | 10 min | 13+ anos | mirror, sink | b | `rotina_manha` › `arrumar_se` |
| hig15 | Cuidar da barba e do bigode | semanal | 8 min | 16+ anos | mirror | b | `rotina_manha` › `arrumar_se` |
| hig16 | Maquiar-se e retirar a maquiagem | diária | 10 min | 13+ anos | mirror | b | `rotina_manha` › `arrumar_se` |
| hig17 | Cortar e limpar as unhas das mãos e dos pés | semanal | 15 min | 4+ anos | sink, sofa | a | `cuidar_unhas` |
| hig18 | Limpar os ouvidos e o nariz | diária | 2 min | 6+ anos | sink | b | `rotina_manha` › `banheiro_manha` |
| hig19 | Usar óculos, lentes ou aparelho auditivo e limpá-los | diária | 2 min | 6+ anos | sink, nightstand | b | `rotina_manha` › `arrumar_se` |
| hig20 | Cortar o cabelo | semanal | 40 min | qualquer idade | salon, barber, salon_chair | a | `cortar_cabelo` |
| hig21 | Pintar ou tratar o cabelo | anual | 1 h 30 min | 14+ anos | salon, salon_chair | a | `tratamento_cabelo` |
| hig22 | Fazer as unhas no salão | semanal | 1 h | 12+ anos | salon, spa | a | `manicure` |
| hig23 | Limpeza de pele e massagem relaxante | anual | 1 h | 16+ anos | spa, salon | a | `dia_de_spa` |
| hig24 | Trocar absorvente, fralda ou roupa íntima | várias vezes ao dia | 5 min | qualquer idade | toilet | c | necessidade `hygiene` |
| hig25 | Lavar o bebê ou a criança pequena | diária | 20 min | 0–6 anos | bathtub, sink | c | necessidade `hygiene` |
| hig26 | Cuidar de feridas, assaduras e machucados pequenos | ocasional | 10 min | qualquer idade | sink | c | necessidade `health` |
| hig27 | Limpar a escova de dentes e a pia depois do uso | diária | 2 min | 6+ anos | sink | c | medidor `cleanliness` |
| hig28 | Repor papel higiênico, sabonete e xampu | semanal | 5 min | 10+ anos | sink, shelf | c | medidor `supplies` |
| hig29 | Ficar de repouso e higiene redobrada quando doente | ocasional | 2 h | qualquer idade | bed | c | necessidade `health` |

## Roupas e vestuário

Escolher, vestir, guardar, consertar e renovar o guarda-roupa.

| # | Tarefa | Frequência | Duração | Idades | Onde | Tipo | Destino |
|---:|---|---|---|---|---|---|---|
| rou1 | Escolher a roupa do dia | diária | 5 min | 5+ anos | wardrobe, mirror | b | `rotina_manha` › `arrumar_se` |
| rou2 | Vestir-se | diária | 5 min | 3+ anos | wardrobe | b | `rotina_manha` › `arrumar_se` |
| rou3 | Trocar de roupa depois de suar ou sujar | diária | 5 min | 3+ anos | wardrobe | c | medidor `laundry` |
| rou4 | Calçar e amarrar os sapatos | várias vezes ao dia | 2 min | 3+ anos | wardrobe | b | `rotina_manha` › `arrumar_se` |
| rou5 | Separar o uniforme ou a roupa de trabalho | diária | 5 min | 6+ anos | wardrobe | b | `rotina_noite` › `preparar_amanha` |
| rou6 | Guardar a roupa limpa no armário | semanal | 20 min | 8+ anos | wardrobe | b | `dia_roupa` › `dobrar_guardar` |
| rou7 | Pendurar o casaco e guardar a bolsa ao chegar | diária | 2 min | 6+ anos | wardrobe, locker | c | medidor `cleanliness` |
| rou8 | Passar a ferro | semanal | 30 min | 13+ anos | table, home | b | `dia_roupa` › `passar_roupa` |
| rou9 | Remendar, costurar botões e barras | semanal | 30 min | 10+ anos | table | a | `sew` |
| rou10 | Engraxar e limpar os sapatos | semanal | 10 min | 8+ anos | wardrobe | c | medidor `laundry` |
| rou11 | Organizar o armário por estação | anual | 1 h | 12+ anos | wardrobe | a | `trocar_armario` |
| rou12 | Separar roupas para doação | anual | 40 min | 10+ anos | wardrobe | a | `trocar_armario` |
| rou13 | Comprar roupas e calçados | semanal | 1 h 30 min | 8+ anos | clothing_store, clothes_rack, mall | a | `comprar_roupas` |
| rou14 | Experimentar e ajustar roupas na loja | ocasional | 30 min | 8+ anos | clothing_store, clothes_rack | a | `comprar_roupas` |
| rou15 | Comprar o enxoval e as roupinhas do bebê | ocasional | 1 h 30 min | 18+ anos | clothing_store | a | `comprar_roupas` |
| rou16 | Trocar roupas que ficaram pequenas (crianças) | anual | 40 min | 16+ anos | wardrobe | c | medidor `laundry` |
| rou17 | Preparar mala de viagem | anual | 40 min | 10+ anos | wardrobe | b | `faxina_casa` › `guardar_objetos` |
| rou18 | Escolher roupa para evento especial | ocasional | 30 min | 10+ anos | wardrobe, mirror | c | medidor `laundry` |
| rou19 | Cuidar de roupas delicadas e lavagem a seco | ocasional | 20 min | 16+ anos | washer | c | medidor `laundry` |
| rou20 | Colocar naftalina e proteger contra traças | anual | 10 min | 16+ anos | wardrobe | c | medidor `maintenance` |

## Alimentação: planejar, comprar, cozinhar, comer e lavar a louça

Do cardápio ao último prato lavado. O estoque de comida da casa já existe; a louça e o lixo entram como medidores.

| # | Tarefa | Frequência | Duração | Idades | Onde | Tipo | Destino |
|---:|---|---|---|---|---|---|---|
| com1 | Planejar o cardápio da semana | semanal | 15 min | 14+ anos | table, desk | b | `dia_mercado` › `planejar_compras` |
| com2 | Fazer a lista de compras e olhar a despensa | semanal | 10 min | 12+ anos | fridge, table | b | `dia_mercado` › `planejar_compras` |
| com3 | Comprar mantimentos no supermercado | semanal | 1 h | 10+ anos | supermarket, shelf, checkout | b | `dia_mercado` › `compras_casa` |
| com4 | Comprar frutas e verduras no mercado de frutas e verduras | semanal | 30 min | 10+ anos | greengrocer | a | `comprar_hortifruti` |
| com5 | Comprar carne e peixe no açougue | semanal | 20 min | 14+ anos | butcher | a | `comprar_acougue` |
| com6 | Comprar pão fresco na padaria | diária | 10 min | 8+ anos | bakery | a | `comprar_pao` |
| com7 | Comprar o que faltou na loja de conveniência | ocasional | 10 min | 10+ anos | convenience | a | `comprar_pao` |
| com8 | Guardar as compras na geladeira e nos armários | semanal | 15 min | 8+ anos | fridge, shelf | b | `dia_mercado` › `guardar_compras` |
| com9 | Conferir validade e organizar a geladeira | semanal | 15 min | 12+ anos | fridge | b | `dia_mercado` › `guardar_compras` |
| com10 | Lavar e picar legumes, frutas e carnes | diária | 15 min | 10+ anos | kitchen_sink, counter | b | `refeicao_completa` › `cozinhar_refeicao` |
| com11 | Cozinhar o café da manhã | diária | 15 min | 8+ anos | stove, microwave | b | `rotina_manha` › `cafe_da_manha` |
| com12 | Tomar o café da manhã | diária | 20 min | 2+ anos | table, fridge | b | `rotina_manha` › `cafe_da_manha` |
| com13 | Preparar o almoço | diária | 40 min | 10+ anos | stove, counter | b | `refeicao_completa` › `cozinhar_refeicao` |
| com14 | Almoçar | diária | 30 min | 2+ anos | table, fridge | b | `refeicao_completa` › `eat_home` |
| com15 | Preparar o jantar | diária | 40 min | 10+ anos | stove, counter | b | `refeicao_completa` › `cozinhar_refeicao` |
| com16 | Jantar em casa | diária | 30 min | 2+ anos | table, fridge | a | `eat_home` |
| com17 | Esquentar uma refeição pronta no micro-ondas | diária | 5 min | 8+ anos | microwave | a | `eat_home` |
| com18 | Fazer lanches e petiscos | várias vezes ao dia | 10 min | 3+ anos | fridge, table | a | `eat_home` |
| com19 | Beber água ao longo do dia | várias vezes ao dia | 1 min | qualquer idade | kitchen_sink | c | necessidade `satiety` |
| com20 | Preparar mamadeira, papinha ou refeição de criança | várias vezes ao dia | 20 min | 16+ anos | stove, counter | b | `refeicao_completa` › `cozinhar_refeicao` |
| com21 | Preparar lanche ou refeição para levar | diária | 15 min | 10+ anos | counter, fridge | b | `rotina_noite` › `preparar_amanha` |
| com22 | Cozinhar em grande quantidade e congelar | semanal | 2 h | 14+ anos | stove | a | `cook` |
| com23 | Aprender e testar receitas novas | semanal | 1 h | 10+ anos | stove | a | `cook` |
| com24 | Assar pão, bolos e doces | semanal | 1 h 30 min | 10+ anos | stove | a | `assar_doces` |
| com25 | Fazer uma refeição fora: restaurante | semanal | 1 h | 6+ anos | restaurant | a | `refeicao_fora` |
| com26 | Pedir comida por entrega | semanal | 40 min | 10+ anos | home, table | a | `pedir_comida` |
| com27 | Tomar café, lanche ou sorvete na rua | semanal | 30 min | 6+ anos | cafe, ice_cream, bakery | a | `lanche_na_rua` |
| com28 | Pizza com a família ou os amigos | semanal | 1 h 10 min | 6+ anos | pizzeria | a | `refeicao_fora` |
| com29 | Colocar a mesa e tirar a mesa | várias vezes ao dia | 5 min | 5+ anos | table | b | `refeicao_completa` › `lavar_louca` |
| com30 | Lavar a louça | diária | 20 min | 6+ anos | kitchen_sink | a | `lavar_louca` |
| com31 | Secar e guardar a louça | diária | 8 min | 6+ anos | kitchen_sink, counter | b | `refeicao_completa` › `lavar_louca` |
| com32 | Limpar fogão, bancada e mesa | diária | 10 min | 8+ anos | stove, counter, table | b | `refeicao_completa` › `lavar_louca` |
| com33 | Limpar o micro-ondas e o forno | semanal | 20 min | 12+ anos | microwave, stove | b | `faxina_casa` › `limpar_cozinha` |
| com34 | Descongelar e limpar a geladeira | semanal | 30 min | 12+ anos | fridge | b | `faxina_casa` › `limpar_cozinha` |
| com35 | Separar o lixo orgânico e reciclável | diária | 5 min | 8+ anos | trash_bin | b | `faxina_casa` › `levar_lixo` |
| com36 | Controlar o estoque de arroz, farinha e temperos | semanal | 10 min | 14+ anos | shelf, fridge | c | medidor `supplies` |
| com37 | Cuidar de dietas e restrições alimentares | diária | 5 min | 10+ anos | fridge | c | necessidade `health` |
| com38 | Fazer jejum ou refeição leve por motivos de saúde | ocasional | 30 min | 14+ anos | table | c | necessidade `satiety` |
| com39 | Levar comida para parentes ou vizinhos | ocasional | 40 min | 14+ anos | home | a | `levar_comida` |
| com40 | Fazer compras em mercados de rua | semanal | 40 min | 12+ anos | plaza, greengrocer | a | `comprar_hortifruti` |

## Limpeza e arrumação da casa

Poeira, chão, banheiro, cozinha, lixo e bagunça: o que mantém a casa agradável de viver.

| # | Tarefa | Frequência | Duração | Idades | Onde | Tipo | Destino |
|---:|---|---|---|---|---|---|---|
| cas1 | Varrer o chão | diária | 15 min | 8+ anos | home, rug | b | `faxina_casa` › `varrer_aspirar` |
| cas2 | Passar o aspirador de pó | semanal | 20 min | 10+ anos | rug, sofa, home | b | `faxina_casa` › `varrer_aspirar` |
| cas3 | Passar pano úmido no chão | semanal | 25 min | 10+ anos | home | b | `faxina_casa` › `varrer_aspirar` |
| cas4 | Tirar o pó dos móveis e das prateleiras | semanal | 20 min | 8+ anos | shelf, bookshelf, table, tv | b | `faxina_casa` › `tirar_po` |
| cas5 | Limpar o espelho e as janelas | semanal | 15 min | 10+ anos | mirror, home | b | `faxina_casa` › `tirar_po` |
| cas6 | Limpar o banheiro: vaso, pia e box | semanal | 25 min | 10+ anos | toilet, sink, shower, bathtub | b | `faxina_casa` › `limpar_banheiro` |
| cas7 | Limpar a cozinha: pia, fogão e armários | semanal | 25 min | 10+ anos | kitchen_sink, stove, counter | b | `faxina_casa` › `limpar_cozinha` |
| cas8 | Limpar a geladeira por dentro | semanal | 25 min | 12+ anos | fridge | b | `faxina_casa` › `limpar_cozinha` |
| cas9 | Tirar o lixo de dentro e levar para fora | diária | 8 min | 8+ anos | trash_bin | b | `faxina_casa` › `levar_lixo` |
| cas10 | Trocar o saco do lixo e lavar a lixeira | semanal | 8 min | 10+ anos | trash_bin | b | `faxina_casa` › `levar_lixo` |
| cas11 | Levar o recicláveis ao ponto de coleta | semanal | 15 min | 10+ anos | trash_bin | b | `faxina_casa` › `levar_lixo` |
| cas12 | Recolher objetos fora do lugar e guardar | diária | 10 min | 5+ anos | home, shelf | b | `faxina_casa` › `guardar_objetos` |
| cas13 | Arrumar a sala depois do uso | diária | 8 min | 6+ anos | sofa, table, rug | b | `rotina_noite` › `arrumar_sala` |
| cas14 | Arrumar o quarto das crianças e os brinquedos | diária | 10 min | 5+ anos | toy_box, bed | b | `faxina_casa` › `guardar_objetos` |
| cas15 | Fazer uma limpeza geral da casa | semanal | 1 h | 12+ anos | home | a | `limpar_casa` |
| cas16 | Limpeza pesada: rodapés, cantos e atrás dos móveis | semanal | 1 h 30 min | 14+ anos | home | a | `faxina_pesada` |
| cas17 | Lavar cortinas, tapetes e capas de sofá | anual | 1 h | 14+ anos | rug, sofa | a | `faxina_pesada` |
| cas18 | Limpar o box, os ralos e desentupir a pia | semanal | 20 min | 14+ anos | sink, shower | b | `faxina_casa` › `limpar_banheiro` |
| cas19 | Passar produto contra mofo e umidade | semanal | 15 min | 14+ anos | bathtub, home | c | medidor `maintenance` |
| cas20 | Limpar o fogão a fundo e tirar a gordura do exaustor | semanal | 30 min | 14+ anos | stove | b | `faxina_casa` › `limpar_cozinha` |
| cas21 | Organizar gavetas e armários | anual | 1 h | 10+ anos | wardrobe, shelf | a | `organizar_casa` |
| cas22 | Doar ou descartar o que não se usa mais | anual | 1 h | 12+ anos | wardrobe, shelf | a | `organizar_casa` |
| cas23 | Limpar a casa antes de receber visitas | ocasional | 30 min | 10+ anos | home | a | `arrumacao_rapida` |
| cas24 | Organizar a bagunça da mesa de trabalho | semanal | 10 min | 12+ anos | desk | c | medidor `cleanliness` |
| cas25 | Espantar o cheiro e perfumar o ambiente | semanal | 3 min | 10+ anos | home | c | medidor `cleanliness` |
| cas26 | Desligar luzes e aparelhos que não estão em uso | várias vezes ao dia | 1 min | 6+ anos | lamp, tv | c | medidor `maintenance` |
| cas27 | Conferir se a porta e o fogão estão fechados | diária | 2 min | 8+ anos | stove, home | b | `rotina_noite` › `trancar_casa` |
| cas28 | Limpar a caixa de areia do gato ou o canil | diária | 8 min | 10+ anos | pet_bed | c | medidor `plants` |
| cas29 | Passar produto em móveis de madeira e polir | anual | 30 min | 14+ anos | table, shelf | c | medidor `cleanliness` |
| cas30 | Limpar a porta, os puxadores e os interruptores | semanal | 10 min | 10+ anos | home | c | medidor `cleanliness` |
| cas31 | Aspirar e limpar o carro por dentro | semanal | 30 min | 16+ anos | garage | a | `cuidar_do_carro` |
| cas32 | Ajudar a família com a faxina | semanal | 1 h | 8+ anos | home | a | `help_home` |
| cas33 | Cuidar da própria bagunça no quarto | diária | 10 min | 6+ anos | bed, wardrobe | a | `help_home` |
| cas34 | Limpeza de fim de ano e mudança | anual | 3 h | 14+ anos | home | a | `faxina_pesada` |

## Lavanderia

Separar, lavar, secar, passar e guardar. Sem máquina em casa, a lavanderia da rua resolve.

| # | Tarefa | Frequência | Duração | Idades | Onde | Tipo | Destino |
|---:|---|---|---|---|---|---|---|
| lav1 | Separar roupa clara, escura e delicada | semanal | 10 min | 8+ anos | washer, wardrobe | b | `dia_roupa` › `separar_roupa` |
| lav2 | Levar a cesta de roupa suja até a máquina | semanal | 3 min | 8+ anos | washer | b | `dia_roupa` › `separar_roupa` |
| lav3 | Colocar sabão e amaciante | semanal | 2 min | 10+ anos | washer | b | `dia_roupa` › `lavar_roupa` |
| lav4 | Lavar roupa na máquina ou no tanque | semanal | 25 min | 10+ anos | washer | b | `dia_roupa` › `lavar_roupa` |
| lav5 | Lavar roupa à mão peças delicadas | semanal | 20 min | 12+ anos | sink, bathtub | b | `dia_roupa` › `lavar_roupa` |
| lav6 | Estender a roupa no varal ou na secadora | semanal | 15 min | 10+ anos | clothesline, washer | b | `dia_roupa` › `estender_secar` |
| lav7 | Recolher a roupa seca | semanal | 10 min | 8+ anos | clothesline | b | `dia_roupa` › `estender_secar` |
| lav8 | Dobrar a roupa | semanal | 20 min | 8+ anos | wardrobe, table | b | `dia_roupa` › `dobrar_guardar` |
| lav9 | Guardar a roupa por pessoa | semanal | 10 min | 8+ anos | wardrobe | b | `dia_roupa` › `dobrar_guardar` |
| lav10 | Passar roupa a ferro | semanal | 30 min | 13+ anos | table, home | b | `dia_roupa` › `passar_roupa` |
| lav11 | Lavar roupa completo em um só tempo | semanal | 1 h 15 min | 10+ anos | washer, clothesline, home | a | `roupa_completa` |
| lav12 | Lavar roupa na lavanderia pública | semanal | 1 h 30 min | 10+ anos | laundromat | a | `lavanderia_publica` |
| lav13 | Lavar toalhas e panos de cozinha | semanal | 10 min | 10+ anos | washer | b | `dia_roupa` › `lavar_roupa` |
| lav14 | Lavar roupa de cama e cortinas | semanal | 20 min | 12+ anos | washer | b | `faxina_casa` › `trocar_roupa_cama` |
| lav15 | Tirar manchas e pré-lavar | semanal | 5 min | 12+ anos | sink | b | `dia_roupa` › `separar_roupa` |
| lav16 | Limpar o filtro da máquina e o varal | semanal | 10 min | 14+ anos | washer, clothesline | c | medidor `maintenance` |
| lav17 | Comprar sabão em pó, amaciante e alvejante | semanal | 10 min | 12+ anos | supermarket, shelf | b | `dia_mercado` › `compras_casa` |
| lav18 | Lavar roupa de bebê separada | semanal | 15 min | 16+ anos | washer | c | medidor `laundry` |
| lav19 | Lavar uniformes e roupa de esporte | semanal | 10 min | 8+ anos | washer | c | medidor `laundry` |
| lav20 | Lavar tênis e mochila | semanal | 15 min | 10+ anos | sink, washer | c | medidor `laundry` |
| lav21 | Levar roupas especiais à lavanderia a seco | anual | 30 min | 16+ anos | laundromat | a | `lavanderia_publica` |

## Manutenção da casa, reparos, jardim e pragas

O que quebra, vaza, enferruja ou cresce e precisa de atenção.

| # | Tarefa | Frequência | Duração | Idades | Onde | Tipo | Destino |
|---:|---|---|---|---|---|---|---|
| man1 | Trocar lâmpadas e pilhas | ocasional | 10 min | 12+ anos | lamp, home | b | `manutencao_casa` › `checar_casa` |
| man2 | Testar o alarme de fumaça e o extintor | anual | 10 min | 14+ anos | home | b | `manutencao_casa` › `checar_casa` |
| man3 | Procurar vazamentos e infiltrações | semanal | 15 min | 14+ anos | sink, toilet, home | b | `manutencao_casa` › `checar_casa` |
| man4 | Apertar parafusos, dobradiças e puxadores | ocasional | 15 min | 12+ anos | home | a | `home_repairs` |
| man5 | Consertar torneira, descarga ou chuveiro | ocasional | 1 h | 14+ anos | sink, toilet, shower | a | `home_repairs` |
| man6 | Trocar a resistência ou o chuveiro | anual | 40 min | 16+ anos | shower | a | `home_repairs` |
| man7 | Consertar tomada, fio e interruptor com segurança | ocasional | 1 h | 16+ anos | home | a | `home_repairs` |
| man8 | Pintar uma parede e fazer retoques | anual | 3 h | 16+ anos | home | a | `pintar_parede` |
| man9 | Montar ou consertar um móvel | ocasional | 1 h 30 min | 14+ anos | table, shelf | a | `montar_movel` |
| man10 | Chamar o técnico para um reparo | ocasional | 20 min | 18+ anos | home | a | `chamar_tecnico` |
| man11 | Limpar calhas, ralos e caixa d'água | anual | 1 h 30 min | 18+ anos | home | a | `faxina_pesada` |
| man12 | Trocar filtros de água, de ar e do exaustor | anual | 15 min | 14+ anos | kitchen_sink | b | `manutencao_casa` › `checar_casa` |
| man13 | Revisar a instalação de gás e de energia | anual | 30 min | 18+ anos | stove | c | medidor `maintenance` |
| man14 | Desentupir ralo e vaso sanitário | ocasional | 20 min | 14+ anos | toilet, sink | a | `home_repairs` |
| man15 | Calafetar janelas e portas contra frio e chuva | anual | 1 h | 16+ anos | home | a | `home_repairs` |
| man16 | Lubrificar fechaduras e portas que rangem | anual | 10 min | 14+ anos | home | c | medidor `maintenance` |
| man17 | Dedetizar e combater formigas, baratas e ratos | anual | 40 min | 16+ anos | kitchen_sink, home | a | `controle_pragas` |
| man18 | Vedar frestas e guardar o lixo fechado | semanal | 15 min | 12+ anos | trash_bin | c | medidor `trash` |
| man19 | Regar plantas, horta e jardim | diária | 15 min | 6+ anos | plant | a | `cuidar_plantas` |
| man20 | Podar, adubar e trocar vasos | semanal | 40 min | 10+ anos | plant | a | `jardinagem` |
| man21 | Cortar a grama e varrer folhas | semanal | 1 h | 14+ anos | home | a | `jardinagem` |
| man22 | Plantar e colher horta caseira | semanal | 1 h | 8+ anos | plant | a | `jardinagem` |
| man23 | Recolher o lixo do quintal e da calçada | semanal | 15 min | 10+ anos | home | c | medidor `trash` |
| man24 | Proteger a casa para chuva forte e temporal | ocasional | 30 min | 14+ anos | home | d | evento `chuva_forte` |
| man25 | Consertos urgentes: cano estourado, queda de energia | ocasional | 2 h | 16+ anos | home | d | evento `conserto_urgente` |
| man26 | Fazer reparos em casa por conta própria | semanal | 1 h | 12+ anos | home | a | `home_repairs` |
| man27 | Preparar a casa para viagem: fechar água e gás | ocasional | 20 min | 14+ anos | home | b | `rotina_noite` › `trancar_casa` |
| man28 | Recolher a correspondência e as entregas | diária | 3 min | 8+ anos | home | b | `dia_contas` › `separar_correspondencia` |
| man29 | Verificar o hidrômetro e o medidor de energia | semanal | 5 min | 18+ anos | home | c | medidor `paperwork` |

## Dinheiro, contas e papéis

Orçamento, contas, banco, impostos, documentos e seguros. As contas mensais já são pagas automaticamente; aqui entra a organização.

| # | Tarefa | Frequência | Duração | Idades | Onde | Tipo | Destino |
|---:|---|---|---|---|---|---|---|
| din1 | Abrir e separar a correspondência | semanal | 10 min | 14+ anos | desk, table | b | `dia_contas` › `separar_correspondencia` |
| din2 | Conferir contas de luz, água, gás e internet | semanal | 15 min | 16+ anos | desk, table, computer | b | `dia_contas` › `pagar_contas` |
| din3 | Pagar o aluguel ou a prestação da casa | semanal | 10 min | 18+ anos | computer, desk | d | app `banco` |
| din4 | Pagar as contas pelo aplicativo do banco | semanal | 10 min | 16+ anos | computer | d | app `banco` |
| din5 | Conferir o extrato e o saldo | semanal | 5 min | 12+ anos | computer | d | app `banco` |
| din6 | Fazer o orçamento da semana e o controle de gastos | semanal | 30 min | 16+ anos | desk, computer | b | `dia_contas` › `conferir_orcamento` |
| din7 | Anotar gastos pequenos do dia | diária | 3 min | 14+ anos | desk | c | medidor `paperwork` |
| din8 | Guardar parte do salário na poupança | semanal | 5 min | 14+ anos | atm, computer | d | app `banco` |
| din9 | Sacar dinheiro no caixa eletrônico | semanal | 5 min | 12+ anos | atm | d | app `banco` |
| din10 | Depositar e transferir dinheiro | semanal | 5 min | 14+ anos | atm, computer | d | app `banco` |
| din11 | Ir ao banco resolver pendências | ocasional | 40 min | 18+ anos | bank, counter | a | `resolver_no_banco` |
| din12 | Pedir ou renegociar um empréstimo ou dívida | ocasional | 1 h | 18+ anos | bank, counter | a | `resolver_no_banco` |
| din13 | Acompanhar investimentos e metas de longo prazo | semanal | 20 min | 18+ anos | computer | d | app `investimentos` |
| din14 | Pedir mesada ou combinar valores com os pais | semanal | 10 min | 8–17 anos | home | d | evento `mae_pede_ajuda` |
| din15 | Ajudar nas contas de casa | semanal | 10 min | 14+ anos | home | d | app `banco` |
| din16 | Contas atrasadas e cobranças | ocasional | 30 min | 18+ anos | desk | d | evento `contas_atrasadas` |
| din17 | Emprestar ou pedir emprestado entre amigos | ocasional | 15 min | 14+ anos | home | d | evento `amigo_pede_emprestado` |
| din18 | Declarar os impostos do ano | anual | 2 h | 18+ anos | desk, computer | a | `imposto_anual` |
| din19 | Guardar comprovantes, notas fiscais e garantias | semanal | 10 min | 16+ anos | desk, shelf | b | `dia_contas` › `arquivar_documentos` |
| din20 | Organizar a pasta de documentos pessoais | anual | 45 min | 16+ anos | desk, shelf | b | `dia_contas` › `arquivar_documentos` |
| din21 | Renovar documento de identidade, passaporte ou habilitação | anual | 2 h | 16+ anos | city_hall, counter | a | `resolver_documentos` |
| din22 | Registrar nascimento, casamento ou mudança de endereço | ocasional | 2 h | 18+ anos | city_hall, counter | a | `resolver_documentos` |
| din23 | Renovar contrato de aluguel ou seguro da casa | anual | 40 min | 18+ anos | realestate, counter, computer | a | `resolver_documentos` |
| din24 | Contratar ou renovar seguro de saúde, vida e carro | anual | 40 min | 18+ anos | agency, counter, computer | a | `resolver_documentos` |
| din25 | Pagar impostos da casa e do carro | anual | 15 min | 18+ anos | computer, bank | d | app `banco` |
| din26 | Comparar preços e pesquisar antes de comprar | semanal | 15 min | 14+ anos | computer | d | app `marketplace` |
| din27 | Vender coisas usadas que não servem mais | ocasional | 40 min | 16+ anos | computer | d | app `marketplace` |
| din28 | Planejar uma compra grande ou uma reforma | anual | 1 h | 18+ anos | computer, desk | d | app `imoveis` |
| din29 | Procurar uma casa ou um quarto para alugar | ocasional | 1 h 30 min | 18+ anos | computer | d | app `imoveis` |
| din30 | Cuidar do próprio negócio ou renda extra | semanal | 1 h | 16+ anos | computer | d | app `empresas` |
| din31 | Proteger documentos e senhas | anual | 15 min | 16+ anos | desk | c | medidor `paperwork` |
| din32 | Cancelar assinaturas e serviços que não usa | anual | 20 min | 16+ anos | computer | d | app `banco` |
| din33 | Pedir ajuda com documentos e prazos | ocasional | 20 min | 14+ anos | counter | d | app `agenda` |
| din34 | Testamento, procuração e planejamento da velhice | ocasional | 1 h 30 min | 40+ anos | desk, counter | a | `resolver_documentos` |
| din35 | Recibos de mesada e gastos escolares | semanal | 10 min | 8–17 anos | desk | c | medidor `paperwork` |
| din36 | Pesquisar preços e promoções de supermercado | semanal | 10 min | 14+ anos | computer | d | app `marketplace` |

## Saúde, exercício e bem-estar mental

Consultas, remédios, dentista, vacinas, exercício e cuidado com a mente.

| # | Tarefa | Frequência | Duração | Idades | Onde | Tipo | Destino |
|---:|---|---|---|---|---|---|---|
| sau1 | Fazer exercícios na praça ou em casa | semanal | 1 h | 8+ anos | plaza, yoga_mat | a | `exercise` |
| sau2 | Correr ou caminhar | semanal | 45 min | 8+ anos | plaza, park | a | `caminhada_parque` |
| sau3 | Treinar na academia | semanal | 1 h | 14+ anos | gym, treadmill, weights, exercise_bike | b | `dia_academia` › `treino_academia` |
| sau4 | Aquecer e alongar | diária | 10 min | 8+ anos | yoga_mat, gym | b | `dia_academia` › `aquecer_alongar` |
| sau5 | Fazer ioga ou pilates | semanal | 45 min | 10+ anos | yoga_mat, community_center | a | `ioga` |
| sau6 | Praticar esporte coletivo | semanal | 1 h 30 min | 8+ anos | sports_court | a | `esporte_quadra` |
| sau7 | Nadar na piscina do clube | semanal | 1 h | 6+ anos | pool_club | a | `nadar` |
| sau8 | Pedalar ou andar de bicicleta | semanal | 45 min | 8+ anos | exercise_bike, park | a | `exercise` |
| sau9 | Tomar remédios nos horários | diária | 2 min | 8+ anos | nightstand, kitchen_sink | d | app `saude` |
| sau10 | Comprar remédios na farmácia | semanal | 20 min | 12+ anos | pharmacy, counter | a | `comprar_remedios` |
| sau11 | Consulta médica de rotina | anual | 1 h | qualquer idade | hospital, clinic, exam_table | a | `consulta` |
| sau12 | Atendimento no posto de saúde | ocasional | 3 h | qualquer idade | health_post, hospital | a | `consulta_publica` |
| sau13 | Fazer exames de sangue e de imagem | anual | 40 min | 18+ anos | clinic, hospital | a | `exames` |
| sau14 | Ir ao dentista para limpeza e revisão | anual | 45 min | 3+ anos | clinic, exam_table | a | `dentista` |
| sau15 | Tratar dor de dente, cárie ou aparelho | ocasional | 1 h | 6+ anos | clinic | d | evento `dor_de_dente` |
| sau16 | Consulta com o oftalmologista e o oculista | anual | 45 min | 18+ anos | clinic | a | `exames` |
| sau17 | Tomar vacinas e reforços | anual | 20 min | qualquer idade | health_post, clinic | a | `vacina` |
| sau18 | Consulta pré-natal e de pediatria | semanal | 50 min | qualquer idade | clinic, hospital | a | `consulta` |
| sau19 | Medir pressão, peso e glicose | semanal | 10 min | 30+ anos | exam_table, home | a | `autocuidado_saude` |
| sau20 | Tratar gripe, febre e resfriado em casa | ocasional | 4 h | qualquer idade | bed, sofa | d | evento `gripe` |
| sau21 | Fisioterapia e reabilitação | ocasional | 1 h | 12+ anos | clinic, exam_table | a | `consulta` |
| sau22 | Cuidar de doença crônica: rotina de remédios e exames | diária | 5 min | 30+ anos | nightstand | d | app `saude` |
| sau23 | Fazer terapia ou conversar com um profissional | semanal | 50 min | 12+ anos | clinic, counter | a | `terapia` |
| sau24 | Escrever em um diário e organizar pensamentos | diária | 15 min | 10+ anos | desk, bed | a | `write` |
| sau25 | Conversar com alguém de confiança sobre problemas | semanal | 40 min | 13+ anos | sofa, bench | a | `hangout` |
| sau26 | Praticar respiração e relaxamento | diária | 10 min | 8+ anos | yoga_mat, bed | a | `meditar` |
| sau27 | Tomar sol e ar fresco | diária | 20 min | qualquer idade | park, plaza, bench | a | `passeio_ar_livre` |
| sau28 | Alongar-se depois de muito tempo sentado | várias vezes ao dia | 3 min | 12+ anos | chair, desk | c | necessidade `health` |
| sau29 | Manter o peso e a alimentação saudável | diária | 5 min | 12+ anos | fridge | c | necessidade `health` |
| sau30 | Evitar excesso de álcool, cigarro e telas | diária | 1 min | 14+ anos | home | c | necessidade `health` |
| sau31 | Check-up anual completo | anual | 2 h 15 min | 18+ anos | clinic, hospital | b | `checkup_anual` › `consulta` |
| sau32 | Protegerse do sol, do frio e da poluição | diária | 2 min | 8+ anos | wardrobe | c | necessidade `health` |
| sau33 | Primeiros socorros e farmacinha de casa | anual | 15 min | 16+ anos | shelf | c | medidor `supplies` |
| sau34 | Cuidar de uma lesão com gelo, repouso e compressas | ocasional | 30 min | 8+ anos | sofa, bed | c | necessidade `health` |
| sau35 | Fazer exame preventivo e rastreamento por idade | anual | 40 min | 30+ anos | clinic | b | `checkup_anual` › `exames` |
| sau36 | Pedir atestado e receitas | ocasional | 15 min | 12+ anos | clinic | d | app `saude` |
| sau37 | Ir ao hospital em emergência | ocasional | 4 h | qualquer idade | hospital, hospital_bed | a | `consulta_publica` |
| sau38 | Tomar vitaminas e suplementos | diária | 1 min | 12+ anos | kitchen_sink | c | necessidade `health` |

## Escola e estudo

Aula, lição de casa, leitura, cursos e aprendizado ao longo da vida.

| # | Tarefa | Frequência | Duração | Idades | Onde | Tipo | Destino |
|---:|---|---|---|---|---|---|---|
| est1 | Ir à aula | diária | 5 h | 6–17 anos | school | a | `attend_class` |
| est2 | Fazer a lição de casa | diária | 1 h | 6+ anos | desk, table | a | `study_home` |
| est3 | Estudar para provas e exames de admissão | semanal | 2 h | 10+ anos | desk, bookshelf, library | a | `study_library` |
| est4 | Ler livros e textos | diária | 1 h | 4+ anos | sofa, bookshelf | a | `read` |
| est5 | Emprestar e devolver livros na biblioteca | semanal | 30 min | 6+ anos | library, bookshelf | a | `study_library` |
| est6 | Comprar material escolar | anual | 40 min | 6+ anos | stationery, bookstore | a | `comprar_material` |
| est7 | Arrumar a mochila para a escola | diária | 5 min | 6+ anos | desk, wardrobe | b | `rotina_noite` › `preparar_amanha` |
| est8 | Verificar recados, notas e calendário escolar | semanal | 5 min | 6+ anos | computer | d | app `educacao` |
| est9 | Praticar um instrumento musical | semanal | 1 h | 8+ anos | stage, sofa | a | `practice_music` |
| est10 | Estudar um idioma | semanal | 40 min | 8+ anos | desk, computer | a | `estudar_idioma` |
| est11 | Praticar programação ou design | semanal | 1 h | 10+ anos | computer, desk | a | `practice_code` |
| est12 | Escrever redações, textos e relatórios | semanal | 45 min | 10+ anos | desk | a | `write` |
| est13 | Fazer curso, oficina ou aula extra | semanal | 2 h | 8+ anos | community_center, school | a | `curso_livre` |
| est14 | Fazer curso online | semanal | 1 h | 12+ anos | computer | d | app `educacao` |
| est15 | Preparar-se para entrevista de emprego | ocasional | 1 h | 14+ anos | desk, mirror | d | app `empregos` |
| est16 | Fazer trabalho em grupo | ocasional | 2 h | 8+ anos | table, library | a | `study_library` |
| est17 | Ajudar uma criança com a lição de casa | diária | 40 min | 18+ anos | desk, table | a | `ajudar_licao` |
| est18 | Reunião de pais e professores | anual | 1 h | 18+ anos | school, teacher_desk | a | `reuniao_escola` |
| est19 | Passeios e atividades da escola | anual | 4 h | 6–17 anos | school | d | app `educacao` |
| est20 | Estudar sozinho em casa para um concurso ou certificação | semanal | 1 h 30 min | 16+ anos | desk | a | `study_home` |
| est21 | Matrícula, rematrícula e transferência | anual | 1 h 30 min | 14+ anos | school, college, counter | d | app `educacao` |
| est22 | Pagar o curso e as taxas escolares | semanal | 10 min | 16+ anos | computer | d | app `banco` |
| est23 | Lidar com provocações e conflitos na escola | ocasional | 20 min | 6–17 anos | school | d | evento `bullying` |
| est24 | Prova-surpresa e provas finais | ocasional | 1 h 30 min | 6+ anos | school | d | evento `prova_surpresa` |
| est25 | Feira de ciências e apresentações | anual | 2 h | 6–17 anos | school, stage | d | evento `show_talentos` |
| est26 | Estudar por hobby: documentários, podcasts e cursos curtos | semanal | 45 min | 10+ anos | sofa, tv | a | `read` |
| est27 | Aprender com tutoriais para consertos e receitas | ocasional | 30 min | 12+ anos | computer | a | `practice_code` |
| est28 | Concursos de redação e olimpíadas | anual | 1 h 30 min | 8+ anos | school | d | evento `concurso_redacao` |

## Trabalho, carreira e deslocamento

O expediente e tudo em volta dele. O turno em si roda sozinho na rotina semanal; aqui entram os preparativos e o resto.

| # | Tarefa | Frequência | Duração | Idades | Onde | Tipo | Destino |
|---:|---|---|---|---|---|---|---|
| tra1 | Cumprir o expediente | diária | 8 h | 14+ anos | counter, desk, checkout | a | `work_shift` |
| tra2 | Preparar a bolsa e conferir chaves, carteira e celular | diária | 5 min | 10+ anos | table, nightstand | b | `rotina_manha` › `bolsa_saida` |
| tra3 | Conferir o clima e o trânsito antes de sair | diária | 2 min | 14+ anos | computer | d | app `transporte` |
| tra4 | Ir ao trabalho de ônibus, a pé ou de carro | diária | 40 min | 14+ anos | busstop, bus_stop | d | app `transporte` |
| tra5 | Voltar do trabalho para casa | diária | 40 min | 14+ anos | busstop, bus_stop | d | app `transporte` |
| tra6 | Almoçar no horário de trabalho | diária | 45 min | 14+ anos | restaurant, table | a | `refeicao_fora` |
| tra7 | Tomar café com colegas na pausa | diária | 15 min | 14+ anos | cafe, vending_machine | a | `lanche_na_rua` |
| tra8 | Responder e-mails e mensagens do trabalho | diária | 30 min | 14+ anos | computer, desk | d | app `mensagens` |
| tra9 | Reunião de equipe | semanal | 1 h | 14+ anos | table | a | `work_shift` |
| tra10 | Registrar horas, folha de ponto e relatórios | diária | 10 min | 14+ anos | computer | a | `work_shift` |
| tra11 | Fazer hora extra ou levar trabalho para casa | ocasional | 2 h | 16+ anos | desk, computer | a | `hora_extra_casa` |
| tra12 | Procurar emprego e enviar currículo | ocasional | 1 h | 14+ anos | computer | d | app `empregos` |
| tra13 | Ir a entrevistas de emprego | ocasional | 1 h 30 min | 14+ anos | counter | d | app `empregos` |
| tra14 | Fazer trabalhos informais | semanal | 2 h | 10+ anos | plaza, bus_stop | a | `odd_job` |
| tra15 | Pedir aumento, promoção ou férias | anual | 30 min | 18+ anos | counter, desk | d | app `empregos` |
| tra16 | Fazer curso de aperfeiçoamento da profissão | anual | 2 h | 16+ anos | community_center, computer | a | `curso_livre` |
| tra17 | Tirar férias e organizar o descanso | anual | 8 h | 16+ anos | home | d | app `agenda` |
| tra18 | Lidar com colega ou cliente difícil | ocasional | 20 min | 14+ anos | counter | d | evento `w_cliente_grosso` |
| tra19 | Cobrir o turno de um colega | ocasional | 4 h | 16+ anos | counter | d | evento `w_cobrir_colega` |
| tra20 | Treinamentos e capacitações da empresa | anual | 4 h | 16+ anos | board, table | d | evento `w_treinamento` |
| tra21 | Cuidar da própria empresa: caixa, fornecedores, equipe | semanal | 2 h | 18+ anos | counter, desk | d | app `empresas` |
| tra22 | Trabalho voluntário na comunidade | semanal | 2 h | 14+ anos | community_center | a | `voluntariado` |
| tra23 | Montar currículo e perfil profissional | anual | 1 h | 16+ anos | computer | d | app `empregos` |
| tra24 | Cuidar do próprio trabalho remoto: espaço e rotina | diária | 10 min | 18+ anos | desk, computer | c | medidor `cleanliness` |
| tra25 | Pedir demissão e se despedir | ocasional | 1 h | 16+ anos | counter | d | app `empregos` |
| tra26 | Cuidar da aposentadoria e da transição | ocasional | 1 h 30 min | 55+ anos | counter | d | app `banco` |

## Crianças e bebês

Cuidados com quem depende de nós. O jogo ainda não tem filhos do jogador: as tarefas valem para quando houver, e para o que a criança jogadora vive.

| # | Tarefa | Frequência | Duração | Idades | Onde | Tipo | Destino |
|---:|---|---|---|---|---|---|---|
| fil1 | Trocar fraldas e roupas | várias vezes ao dia | 5 min | 16+ anos | crib, toilet | c | necessidade `hygiene` |
| fil2 | Dar mamadeira, peito ou papinha | várias vezes ao dia | 20 min | 16+ anos | crib, table | c | necessidade `satiety` |
| fil3 | Fazer o bebê arrotar e dormir | várias vezes ao dia | 20 min | 16+ anos | crib, armchair | c | necessidade `energy` |
| fil4 | Dar banho e cuidar do umbigo e da pele | diária | 25 min | 16+ anos | bathtub | c | necessidade `hygiene` |
| fil5 | Levar o bebê ao pediatra e às vacinas | semanal | 1 h | 16+ anos | clinic, health_post | a | `vacina` |
| fil6 | Brincar com a criança | diária | 45 min | 14+ anos | toy_box, rug, playground | a | `brincar_com_crianca` |
| fil7 | Ler uma história antes de dormir | diária | 15 min | 12+ anos | bed, bookshelf | b | `rotina_noite` › `ler_na_cama` |
| fil8 | Levar e buscar na creche ou na escola | diária | 40 min | 16+ anos | daycare, school | a | `levar_escola` |
| fil9 | Preparar o lanche e a mochila da criança | diária | 15 min | 16+ anos | counter | b | `rotina_noite` › `preparar_amanha` |
| fil10 | Ensinar a escovar os dentes, tomar banho e se vestir | diária | 15 min | 16+ anos | sink, bathtub | c | necessidade `hygiene` |
| fil11 | Ensinar regras, limites e responsabilidades | diária | 15 min | 16+ anos | home | c | necessidade `stress` |
| fil12 | Acalmar birra, choro ou medo | diária | 15 min | 16+ anos | home, crib | c | necessidade `stress` |
| fil13 | Cuidar de criança doente: febre, tosse e remédios | ocasional | 4 h | 16+ anos | bed, crib | d | evento `gripe` |
| fil14 | Ir a festas de aniversário e eventos de crianças | anual | 2 h | 6+ anos | home, community_center | d | evento `festa_aniversario` |
| fil15 | Preparar festa de aniversário da criança | anual | 3 h | 18+ anos | home, table | d | evento `festa_aniversario` |
| fil16 | Controlar telas, jogos e horários | diária | 5 min | 16+ anos | tv, computer | c | necessidade `stress` |
| fil17 | Garantir segurança da casa: tomadas, escadas, produtos | anual | 40 min | 18+ anos | home | c | medidor `maintenance` |
| fil18 | Acompanhar o desenvolvimento e as fases da criança | semanal | 15 min | 18+ anos | home | c | necessidade `happiness` |
| fil19 | Levar a criança ao parquinho | semanal | 1 h | 16+ anos | playground, park | a | `brincar_com_crianca` |
| fil20 | Passeios de fim de semana com crianças | semanal | 3 h | 16+ anos | park, museum | a | `passeio_ar_livre` |
| fil21 | Ensinar a criança a andar de bicicleta ou nadar | anual | 1 h | 18+ anos | park, pool_club | a | `nadar` |
| fil22 | Escolher escola, creche ou babá | ocasional | 1 h 30 min | 18+ anos | daycare, school | d | app `educacao` |
| fil23 | Mesada e combinados de dinheiro com os filhos | semanal | 10 min | 18+ anos | home | d | app `banco` |
| fil24 | Conversar sobre sentimentos, amizades e provocações | semanal | 20 min | 16+ anos | home | d | evento `bullying` |
| fil25 | Lidar com adolescente: horários, festas e privacidade | semanal | 20 min | 30+ anos | home | d | evento `pai_irritado` |
| fil26 | Brinquedos: guardar, doar e consertar | semanal | 15 min | 14+ anos | toy_box | b | `faxina_casa` › `guardar_objetos` |
| fil27 | Fazer a criança dormir no horário | diária | 30 min | 16+ anos | bed, crib | b | `rotina_noite` › `ler_na_cama` |
| fil28 | Arrumar a mochila e a lição como criança | diária | 10 min | 6–17 anos | desk | b | `rotina_noite` › `preparar_amanha` |
| fil29 | Ajudar os pais em casa quando criança | diária | 20 min | 6–17 anos | home | a | `help_home` |

## Família, idosos e quem precisa de cuidado

Visitar, acompanhar, ajudar. Vale também para parentes de qualquer idade.

| # | Tarefa | Frequência | Duração | Idades | Onde | Tipo | Destino |
|---:|---|---|---|---|---|---|---|
| ido1 | Visitar pais, avós e parentes | semanal | 2 h | 10+ anos | home, sofa | a | `visitar_familia` |
| ido2 | Telefonar e mandar mensagens para a família | semanal | 15 min | 10+ anos | sofa | d | app `mensagens` |
| ido3 | Ajudar um idoso a se vestir, comer e tomar banho | diária | 40 min | 16+ anos | bed, bathtub | c | necessidade `stress` |
| ido4 | Organizar os remédios do idoso na semana | semanal | 15 min | 18+ anos | nightstand, table | d | app `saude` |
| ido5 | Levar parentes a consultas e exames | semanal | 2 h | 18+ anos | clinic, hospital | a | `acompanhar_consulta` |
| ido6 | Fazer compras e tarefas para quem não pode sair | semanal | 1 h | 14+ anos | supermarket, home | a | `levar_comida` |
| ido7 | Fazer companhia e conversar | semanal | 1 h | 10+ anos | sofa, armchair | a | `visitar_familia` |
| ido8 | Adaptar a casa: corrimões, tapetes e iluminação | ocasional | 1 h 30 min | 30+ anos | home | c | medidor `maintenance` |
| ido9 | Cuidar de quem está doente em casa | ocasional | 4 h | 14+ anos | bed | d | evento `gripe` |
| ido10 | Acompanhar funcionamento da casa de parentes | semanal | 1 h | 14+ anos | home | a | `help_home` |
| ido11 | Tomar decisões em família sobre dinheiro e moradia | ocasional | 1 h | 18+ anos | table | d | evento `mae_pede_ajuda` |
| ido12 | Pedir e receber ajuda dos pais | ocasional | 20 min | 14+ anos | home | d | evento `mae_pede_ajuda` |
| ido13 | Participar de almoço de família no fim de semana | semanal | 2 h 30 min | 6+ anos | table, home | a | `refeicao_fora` |
| ido14 | Cuidar do cônjuge ou parceiro doente | ocasional | 2 h | 18+ anos | bed | d | evento `gripe` |
| ido15 | Preparar a casa e a rotina para a velhice | ocasional | 2 h | 55+ anos | home | c | medidor `maintenance` |
| ido16 | Despedir-se, velar e organizar assuntos de quem partiu | ocasional | 4 h | 18+ anos | home | d | app `agenda` |
| ido17 | Cuidar dos irmãos mais novos | diária | 1 h | 12+ anos | toy_box, sofa | a | `help_home` |
| ido18 | Reunir a família em datas importantes | anual | 4 h | 6+ anos | table | d | evento `festa_aniversario` |

## Animais e plantas

Bichos de estimação e plantas. O jogo trata ambos como um medidor da casa quando existirem em casa.

| # | Tarefa | Frequência | Duração | Idades | Onde | Tipo | Destino |
|---:|---|---|---|---|---|---|---|
| pet1 | Dar comida e água ao animal de estimação | várias vezes ao dia | 5 min | 8+ anos | pet_bed, kitchen_sink | c | medidor `plants` |
| pet2 | Passear com o cachorro | diária | 30 min | 8+ anos | park, plaza | a | `passear_cachorro` |
| pet3 | Limpar cocô, caixa de areia e a cama do bicho | diária | 8 min | 10+ anos | pet_bed | c | medidor `plants` |
| pet4 | Escovar e dar banho no animal | semanal | 30 min | 10+ anos | pet_bed, bathtub | c | medidor `plants` |
| pet5 | Levar ao veterinário, vacinas e vermífugo | anual | 1 h | 14+ anos | vet | a | `veterinario` |
| pet6 | Comprar ração, areia e brinquedos | semanal | 25 min | 12+ anos | pet_shop | a | `comprar_racao` |
| pet7 | Brincar e adestrar o animal | diária | 20 min | 6+ anos | pet_bed, park | a | `passear_cachorro` |
| pet8 | Cuidar de animal que apareceu na rua | ocasional | 30 min | 8+ anos | plaza | d | evento `cachorro_rua` |
| pet9 | Regar as plantas de casa | diária | 10 min | 6+ anos | plant | a | `cuidar_plantas` |
| pet10 | Podar, trocar vasos e adubar | semanal | 40 min | 10+ anos | plant | a | `jardinagem` |
| pet11 | Cuidar da horta e do jardim | semanal | 45 min | 8+ anos | plant | a | `jardinagem` |
| pet12 | Comprar mudas, terra e adubo | anual | 30 min | 12+ anos | hardware, greengrocer | a | `comprar_racao` |
| pet13 | Arranjar quem cuide dos bichos e plantas na viagem | ocasional | 15 min | 16+ anos | home | c | medidor `plants` |
| pet14 | Combater pragas e doenças de plantas | anual | 20 min | 14+ anos | plant | c | medidor `plants` |
| pet15 | Limpar aquário, gaiola ou viveiro | semanal | 20 min | 10+ anos | pet_bed | c | medidor `plants` |
| pet16 | Ajudar a cuidar dos bichos da família | diária | 15 min | 6+ anos | pet_bed | c | medidor `plants` |

## Relacionamentos e vida social

Amigos, vizinhos, família estendida, colegas e comunidade.

| # | Tarefa | Frequência | Duração | Idades | Onde | Tipo | Destino |
|---:|---|---|---|---|---|---|---|
| soc1 | Conversar com amigos | semanal | 2 h | 13+ anos | bench, fountain | a | `hangout` |
| soc2 | Brincar com amigos e colegas | diária | 1 h | 3–12 anos | playground, plaza | a | `play_plaza` |
| soc3 | Mandar mensagens e responder amigos | várias vezes ao dia | 5 min | 10+ anos | sofa | d | app `mensagens` |
| soc4 | Ligar para um amigo ou parente | semanal | 20 min | 10+ anos | sofa | d | app `mensagens` |
| soc5 | Cumprimentar vizinhos e conversar na rua | diária | 5 min | 13+ anos | plaza, bench | a | `hangout` |
| soc6 | Receber amigos em casa | semanal | 2 h 30 min | 10+ anos | sofa, table | a | `receber_amigos` |
| soc7 | Ir à casa de amigos e parentes | semanal | 2 h 30 min | 6+ anos | home | a | `visitar_familia` |
| soc8 | Sair para tomar algo no bar | semanal | 2 h | 18+ anos | bar, bar_counter, bar_stool | a | `bar_com_amigos` |
| soc9 | Dançar e sair à noite | semanal | 3 h | 18+ anos | nightclub | a | `sair_a_noite` |
| soc10 | Jogar sinuca, fliperama ou jogos de mesa | semanal | 1 h 30 min | 12+ anos | pool_table, arcade, bar | a | `jogos_amigos` |
| soc11 | Ir a festas de aniversário e comemorações | semanal | 3 h | 6+ anos | home, community_center | d | evento `festa_aniversario` |
| soc12 | Aceitar ou recusar convites | semanal | 5 min | 12+ anos | sofa | d | evento `convite_festa` |
| soc13 | Fazer novos amigos e conhecer gente | ocasional | 1 h | 13+ anos | plaza, community_center, library | a | `hangout` |
| soc14 | Resolver brigas e pedir desculpas | ocasional | 30 min | 8+ anos | bench | d | evento `briga_amigo` |
| soc15 | Fazer favores e ajudar vizinhos | ocasional | 1 h | 12+ anos | plaza | d | evento `vizinho_bico` |
| soc16 | Comprar presentes e cartões | semanal | 40 min | 8+ anos | shop, mall, stationery | a | `comprar_presente` |
| soc17 | Organizar encontros e almoços em grupo | semanal | 30 min | 14+ anos | sofa | d | app `agenda` |
| soc18 | Manter contato com colegas de escola e trabalho | semanal | 15 min | 14+ anos | sofa | d | app `social` |
| soc19 | Compartilhar fotos e novidades nas redes | diária | 10 min | 13+ anos | sofa | a | `create_content` |
| soc20 | Primeira paixão e paquera | ocasional | 1 h | 12+ anos | plaza | d | evento `primeira_paixao` |
| soc21 | Participar de grupos, clubes e times | semanal | 1 h 30 min | 8+ anos | community_center, sports_court | a | `esporte_quadra` |
| soc22 | Frequentar cafés e conversar longamente | semanal | 1 h | 14+ anos | cafe | a | `lanche_na_rua` |
| soc23 | Viajar de fim de semana com amigos | anual | 16 h | 18+ anos | hotel | a | `viagem_curta` |
| soc24 | Acolher alguém em dificuldade | ocasional | 1 h | 14+ anos | sofa | d | evento `amigo_pede_emprestado` |
| soc25 | Boas maneiras: agradecer, pedir licença, ser pontual | várias vezes ao dia | 1 min | 3+ anos | plaza | c | necessidade `happiness` |
| soc26 | Conversar com desconhecidos em filas e transportes | diária | 3 min | 8+ anos | bus_stop | c | necessidade `happiness` |
| soc27 | Cuidar da reputação e das conversas de bairro | semanal | 10 min | 14+ anos | plaza | c | necessidade `happiness` |

## Parceria, romance e intimidade (sem conteúdo explícito)

Carinho, companhia, conversa e planos a dois. O jogo mostra apenas o clima da relação, nunca cenas.

| # | Tarefa | Frequência | Duração | Idades | Onde | Tipo | Destino |
|---:|---|---|---|---|---|---|---|
| par1 | Conversar sobre o dia com o parceiro | diária | 20 min | 18+ anos | sofa, table | a | `tempo_a_dois` |
| par2 | Dar carinho, abraços e demonstrar afeto | várias vezes ao dia | 3 min | 14+ anos | sofa, bed | c | necessidade `happiness` |
| par3 | Sair para um jantar a dois | semanal | 2 h | 18+ anos | restaurant | a | `refeicao_fora` |
| par4 | Assistir a um filme ou série juntos | semanal | 2 h | 12+ anos | tv, sofa, cinema_seat | a | `assistir_tv` |
| par5 | Ir ao cinema | semanal | 2 h 30 min | 6+ anos | cinema, cinema_seat, cinema_screen | a | `ir_ao_cinema` |
| par6 | Passeio romântico no parque ou na praça | semanal | 1 h 30 min | 14+ anos | park, plaza | a | `passeio_ar_livre` |
| par7 | Combinar a divisão das tarefas da casa | semanal | 20 min | 18+ anos | table | c | medidor `cleanliness` |
| par8 | Resolver desentendimentos com calma | ocasional | 40 min | 16+ anos | sofa | d | evento `briga_amigo` |
| par9 | Planejar o futuro: casa, filhos e dinheiro | semanal | 45 min | 18+ anos | table, desk | d | app `banco` |
| par10 | Comemorar aniversário de namoro e casamento | anual | 3 h | 16+ anos | restaurant | a | `refeicao_fora` |
| par11 | Comprar flores ou um presente para o parceiro | semanal | 30 min | 14+ anos | shop, mall | a | `comprar_presente` |
| par12 | Conhecer os pais e a família do parceiro | ocasional | 3 h | 16+ anos | home | a | `visitar_familia` |
| par13 | Dividir as contas do casal | semanal | 15 min | 18+ anos | desk, computer | d | app `banco` |
| par14 | Dormir junto e acordar com carinho | diária | 8 h | 16+ anos | bed | a | `sleep` |
| par15 | Conhecer pessoas pelo aplicativo de encontros | semanal | 20 min | 18+ anos | sofa | d | app `relacionamentos` |
| par16 | Pedir em namoro, casamento e dividir a casa | ocasional | 1 h | 18+ anos | home | d | app `relacionamentos` |
| par17 | Cerimônia de casamento e festa | ocasional | 6 h | 18+ anos | venue, home | d | app `agenda` |
| par18 | Cuidar um do outro quando um está doente ou cansado | ocasional | 1 h | 18+ anos | bed, sofa | d | evento `gripe` |
| par19 | Viagem a dois | anual | 16 h | 18+ anos | hotel | a | `viagem_curta` |
| par20 | Conversas difíceis: mudança de cidade, trabalho e filhos | ocasional | 1 h | 18+ anos | sofa | d | evento `mae_pede_ajuda` |
| par21 | Terminar um relacionamento com respeito | ocasional | 1 h | 14+ anos | sofa | d | app `relacionamentos` |

## Lazer, hobbies, mídia e celular

Tempo livre: o que se faz por prazer.

| # | Tarefa | Frequência | Duração | Idades | Onde | Tipo | Destino |
|---:|---|---|---|---|---|---|---|
| laz1 | Assistir televisão | diária | 1 h 30 min | 3+ anos | tv, sofa | a | `assistir_tv` |
| laz2 | Ver séries, filmes e vídeos | diária | 2 h | 6+ anos | tv, computer, sofa | a | `assistir_tv` |
| laz3 | Ouvir música e podcasts | diária | 45 min | 3+ anos | sofa, armchair | a | `ouvir_musica` |
| laz4 | Tocar um instrumento ou cantar | semanal | 1 h | 8+ anos | stage, sofa | a | `practice_music` |
| laz5 | Desenhar, pintar e criar artesanato | semanal | 1 h | 4+ anos | desk, table | a | `draw` |
| laz6 | Escrever histórias, poesia ou um blog | semanal | 1 h | 10+ anos | desk | a | `write` |
| laz7 | Costurar, bordar ou tricotar | semanal | 1 h | 10+ anos | table | a | `sew` |
| laz8 | Jogar videogame ou jogos de celular | diária | 1 h | 6+ anos | computer, arcade, tv | a | `jogar_video` |
| laz9 | Jogar cartas e jogos de tabuleiro | semanal | 1 h | 12+ anos | table | a | `jogos_amigos` |
| laz10 | Ler quadrinhos, revistas e livros | diária | 45 min | 6+ anos | sofa, bookshelf | a | `read` |
| laz11 | Navegar nas redes sociais | várias vezes ao dia | 20 min | 13+ anos | sofa | d | app `social` |
| laz12 | Gravar e editar vídeos ou fotos | semanal | 1 h | 13+ anos | computer | a | `create_content` |
| laz13 | Fotografar paisagens e momentos | semanal | 45 min | 8+ anos | park, plaza | a | `passeio_ar_livre` |
| laz14 | Ir ao cinema ou ao teatro | semanal | 2 h 30 min | 6+ anos | cinema, theater | a | `ir_ao_cinema` |
| laz15 | Visitar museus, exposições e bibliotecas | semanal | 2 h | 6+ anos | museum, library | a | `visitar_museu` |
| laz16 | Ir a um show ou espetáculo | semanal | 3 h | 12+ anos | venue, stage, theater | a | `ir_ao_show` |
| laz17 | Passear no shopping | semanal | 2 h | 6+ anos | mall | a | `passear_shopping` |
| laz18 | Passear no parque ou na praça | diária | 45 min | qualquer idade | park, plaza, bench | a | `passeio_ar_livre` |
| laz19 | Piquenique e grelhados em grupo | semanal | 3 h | 6+ anos | park, table | a | `passeio_ar_livre` |
| laz20 | Pescar, acampar ou fazer trilha | anual | 8 h | 10+ anos | park | a | `viagem_curta` |
| laz21 | Colecionar e organizar coleções | semanal | 30 min | 8+ anos | shelf, bookshelf | a | `read` |
| laz22 | Cozinhar por hobby e experimentar sabores | semanal | 1 h | 10+ anos | stove | a | `cook` |
| laz23 | Fazer pequenos reparos e marcenaria por hobby | semanal | 1 h 30 min | 12+ anos | table | a | `montar_movel` |
| laz24 | Cuidar da aparência e experimentar estilos | semanal | 30 min | 12+ anos | mirror | a | `cortar_cabelo` |
| laz25 | Passar o tempo olhando o celular | várias vezes ao dia | 15 min | 10+ anos | sofa | d | app `noticias` |
| laz26 | Ler notícias e acompanhar o bairro | diária | 15 min | 10+ anos | sofa, computer | d | app `noticias` |
| laz27 | Brincar sozinho com brinquedos | diária | 1 h | 2–9 anos | toy_box, rug | a | `play_plaza` |
| laz28 | Brincar de faz de conta e inventar histórias | diária | 45 min | 2–9 anos | toy_box, rug | a | `play_plaza` |
| laz29 | Ver as estrelas, as nuvens e o pôr do sol | semanal | 20 min | 6+ anos | bench, park | a | `passeio_ar_livre` |
| laz30 | Aprender um hobby novo | anual | 2 h | 8+ anos | community_center | a | `curso_livre` |
| laz31 | Viajar nas férias | anual | 1 d | 6+ anos | hotel | a | `viagem_curta` |
| laz32 | Não fazer nada e deixar a mente vagar | diária | 30 min | 6+ anos | sofa, bench | a | `rest` |

## Espiritualidade, reflexão e comunidade (neutro)

Sem favorecer nenhuma crença: silêncio, gratidão, serviço e vida comunitária.

| # | Tarefa | Frequência | Duração | Idades | Onde | Tipo | Destino |
|---:|---|---|---|---|---|---|---|
| esp1 | Momento de silêncio, oração ou reflexão pessoal | diária | 10 min | 8+ anos | bed, sofa | a | `meditar` |
| esp2 | Agradecer e anotar o que foi bom no dia | diária | 5 min | 8+ anos | desk, bed | b | `rotina_noite` › `ler_na_cama` |
| esp3 | Ir a um encontro comunitário ou de culto, se a pessoa quiser | semanal | 1 h 30 min | 6+ anos | community_center | a | `encontro_comunitario` |
| esp4 | Participar do festival da cidade | anual | 4 h | 3+ anos | plaza, stage | a | `encontro_comunitario` |
| esp5 | Ajudar em campanhas de doação e mutirões | semanal | 2 h | 12+ anos | community_center | a | `voluntariado` |
| esp6 | Visitar o cemitério ou lembrar pessoas queridas | anual | 1 h | 10+ anos | park | a | `passeio_ar_livre` |
| esp7 | Rituais familiares: refeição em conjunto e festas de fim de ano | anual | 4 h | 3+ anos | table | a | `refeicao_fora` |
| esp8 | Cuidar da própria ética: doar, perdoar, pedir desculpas | ocasional | 20 min | 10+ anos | bench | d | evento `briga_amigo` |
| esp9 | Participar de reunião de moradores e do condomínio | anual | 1 h 30 min | 18+ anos | community_center, condominium | a | `encontro_comunitario` |
| esp10 | Aprender sobre filosofia, história e cultura | semanal | 45 min | 12+ anos | library, bookshelf | a | `study_library` |
| esp11 | Passar tempo em silêncio na natureza | semanal | 45 min | 8+ anos | park | a | `passeio_ar_livre` |
| esp12 | Aniversários, formaturas e cerimônias de passagem | anual | 4 h | 3+ anos | venue, home | d | evento `festa_aniversario` |
| esp13 | Votar e participar de decisões do bairro | anual | 1 h | 18+ anos | community_center, city_hall | a | `encontro_comunitario` |

## Transporte e vida do veículo

Chegar aos lugares e manter bicicleta, moto ou carro em dia.

| # | Tarefa | Frequência | Duração | Idades | Onde | Tipo | Destino |
|---:|---|---|---|---|---|---|---|
| tra1 | Esperar e pegar o ônibus | diária | 30 min | 6+ anos | bus_stop, busstop | d | app `transporte` |
| tra2 | Caminhar até os lugares | várias vezes ao dia | 15 min | 3+ anos | plaza | d | app `transporte` |
| tra3 | Pedalar até o trabalho ou a escola | diária | 20 min | 8+ anos | park | a | `exercise` |
| tra4 | Consultar horários, rotas e preços | diária | 3 min | 12+ anos | computer | d | app `transporte` |
| tra5 | Pagar passagem ou carregar o cartão | semanal | 3 min | 8+ anos | bus_stop | d | app `banco` |
| tra6 | Dirigir no dia a dia | diária | 30 min | 18+ anos | garage | d | app `transporte` |
| tra7 | Abastecer o carro | semanal | 10 min | 18+ anos | gas_station | a | `abastecer` |
| tra8 | Calibrar pneus e conferir óleo e água | semanal | 15 min | 18+ anos | gas_station, garage | a | `cuidar_do_carro` |
| tra9 | Lavar e aspirar o carro | semanal | 40 min | 16+ anos | garage, gas_station | a | `cuidar_do_carro` |
| tra10 | Levar o carro à revisão e à oficina | anual | 2 h | 18+ anos | garage | a | `revisao_carro` |
| tra11 | Pagar estacionamento, pedágio e multas | semanal | 5 min | 18+ anos | computer | d | app `banco` |
| tra12 | Renovar licença do veículo e seguro | anual | 40 min | 18+ anos | city_hall, computer | a | `resolver_documentos` |
| tra13 | Tirar carteira de motorista | ocasional | 10 h | 18+ anos | school, garage | d | app `educacao` |
| tra14 | Trocar pneus, bateria e peças | ocasional | 1 h 30 min | 18+ anos | garage | a | `revisao_carro` |
| tra15 | Manter a bicicleta: corrente, freios e pneus | semanal | 25 min | 10+ anos | garage | a | `cuidar_do_carro` |
| tra16 | Dar carona e combinar caronas | semanal | 20 min | 18+ anos | plaza | d | app `transporte` |
| tra17 | Viajar de ônibus ou trem para outra cidade | ocasional | 4 h | 14+ anos | bus_stop, hotel | a | `viagem_curta` |
| tra18 | Chegar com antecedência e planejar o trajeto | diária | 2 min | 12+ anos | computer | d | app `agenda` |
| tra19 | Lidar com atrasos, greves e imprevistos no trajeto | ocasional | 1 h | 14+ anos | bus_stop | d | evento `chuva_forte` |

## Compras e recados

Tudo o que se resolve fora de casa em lojas e serviços.

| # | Tarefa | Frequência | Duração | Idades | Onde | Tipo | Destino |
|---:|---|---|---|---|---|---|---|
| com1 | Comprar no supermercado | semanal | 1 h | 10+ anos | supermarket | b | `dia_mercado` › `compras_casa` |
| com2 | Comprar na farmácia | semanal | 20 min | 10+ anos | pharmacy | a | `comprar_remedios` |
| com3 | Comprar materiais de construção e ferramentas | ocasional | 40 min | 16+ anos | hardware | a | `comprar_ferragens` |
| com4 | Comprar eletrônicos e eletrodomésticos | anual | 1 h 30 min | 16+ anos | electronics_store | a | `comprar_eletronicos` |
| com5 | Comprar móveis e decoração | anual | 1 h 30 min | 18+ anos | furniture_store | a | `comprar_moveis` |
| com6 | Comprar livros e papelaria | semanal | 30 min | 6+ anos | bookstore, stationery | a | `comprar_material` |
| com7 | Comprar brinquedos e presentes | semanal | 40 min | 14+ anos | toy_store, shop | a | `comprar_presente` |
| com8 | Ir ao correio: enviar e buscar encomendas | semanal | 30 min | 12+ anos | post_office | a | `ir_correio` |
| com9 | Receber entregas e pacotes em casa | semanal | 5 min | 10+ anos | home | b | `dia_contas` › `separar_correspondencia` |
| com10 | Devolver ou trocar um produto | ocasional | 30 min | 14+ anos | shop, counter | a | `ir_correio` |
| com11 | Fazer compras de supermercado online | semanal | 20 min | 16+ anos | computer | d | app `marketplace` |
| com12 | Ir ao banco ou ao caixa eletrônico | semanal | 20 min | 14+ anos | bank, atm | a | `resolver_no_banco` |
| com13 | Ir à lavanderia, ao sapateiro e ao costureiro | semanal | 40 min | 14+ anos | laundromat | a | `lavanderia_publica` |
| com14 | Comprar pão, leite e o básico do dia | diária | 10 min | 8+ anos | bakery, convenience | a | `comprar_pao` |
| com15 | Comprar sorvete ou doce como recompensa | semanal | 15 min | 4+ anos | ice_cream | a | `lanche_na_rua` |
| com16 | Comprar flores, plantas e sementes | semanal | 20 min | 12+ anos | greengrocer, plant | a | `comprar_racao` |
| com17 | Fazer fila e esperar atendimento | diária | 15 min | 10+ anos | counter, checkout | c | necessidade `stress` |
| com18 | Pagar no caixa e conferir o troco | várias vezes ao dia | 2 min | 8+ anos | checkout | c | necessidade `stress` |
| com19 | Resolver pendências na administração da cidade | anual | 1 h 30 min | 18+ anos | city_hall, counter | a | `resolver_documentos` |
| com20 | Ir à polícia ou ao tribunal quando necessário | ocasional | 2 h | 18+ anos | police, courthouse | d | evento `assalto` |
| com21 | Comprar presentes de fim de ano | anual | 2 h | 12+ anos | mall, shop | a | `comprar_presente` |
| com22 | Comprar mantimentos mais baratos em promoção | semanal | 30 min | 14+ anos | supermarket | d | evento `precos_altos` |
| com23 | Cortar cupons e comparar encartes | semanal | 10 min | 16+ anos | table | d | app `marketplace` |
| com24 | Ir ao mercado de rua do bairro | semanal | 45 min | 10+ anos | plaza, greengrocer | a | `comprar_hortifruti` |

## Tarefas digitais

Senhas, atualizações, backups, mensagens e a vida online.

| # | Tarefa | Frequência | Duração | Idades | Onde | Tipo | Destino |
|---:|---|---|---|---|---|---|---|
| dig1 | Atualizar celular, computador e aplicativos | semanal | 15 min | 12+ anos | computer | d | app `agenda` |
| dig2 | Fazer backup de fotos e documentos | semanal | 20 min | 14+ anos | computer | b | `dia_contas` › `arquivar_documentos` |
| dig3 | Limpar a caixa de entrada e o espaço do celular | semanal | 15 min | 12+ anos | computer | d | app `mensagens` |
| dig4 | Trocar senhas e ativar a verificação em duas etapas | anual | 20 min | 14+ anos | computer | c | medidor `paperwork` |
| dig5 | Recarregar o celular e organizar os cabos | diária | 2 min | 8+ anos | nightstand, desk | b | `rotina_noite` › `trancar_casa` |
| dig6 | Pagar assinaturas e planos | semanal | 10 min | 16+ anos | computer | d | app `banco` |
| dig7 | Responder mensagens e e-mails pessoais | várias vezes ao dia | 10 min | 10+ anos | sofa, computer | d | app `mensagens` |
| dig8 | Verificar a agenda e os lembretes | diária | 5 min | 8+ anos | computer | d | app `agenda` |
| dig9 | Marcar consultas e compromissos online | semanal | 10 min | 14+ anos | computer | d | app `saude` |
| dig10 | Fazer chamadas de vídeo com a família | semanal | 30 min | 10+ anos | computer, sofa | d | app `mensagens` |
| dig11 | Publicar, comentar e moderar redes sociais | diária | 15 min | 13+ anos | sofa | d | app `social` |
| dig12 | Proteger-se de golpes, spam e contas falsas | ocasional | 10 min | 12+ anos | computer | c | medidor `paperwork` |
| dig13 | Organizar fotos e álbuns de família | anual | 1 h | 12+ anos | computer | a | `organizar_casa` |
| dig14 | Imprimir e digitalizar documentos | semanal | 15 min | 16+ anos | computer, desk | c | medidor `paperwork` |
| dig15 | Comprar e vender no marketplace | semanal | 30 min | 16+ anos | computer | d | app `marketplace` |
| dig16 | Estudar e trabalhar a distância | diária | 2 h | 14+ anos | computer, desk | d | app `educacao` |
| dig17 | Ajudar os mais velhos a usar a tecnologia | semanal | 30 min | 14+ anos | computer | a | `visitar_familia` |
| dig18 | Controle parental e tempo de tela | diária | 5 min | 18+ anos | computer, tv | c | necessidade `stress` |
| dig19 | Escolher plano de internet e celular | anual | 30 min | 18+ anos | computer | d | app `banco` |
| dig20 | Consertar o celular ou o computador | ocasional | 1 h | 14+ anos | electronics_store, computer | a | `comprar_eletronicos` |

## Datas, tarefas sazonais e anuais

O que volta com o calendário.

| # | Tarefa | Frequência | Duração | Idades | Onde | Tipo | Destino |
|---:|---|---|---|---|---|---|---|
| saz1 | Trocar o armário de verão e inverno | anual | 1 h | 12+ anos | wardrobe | a | `trocar_armario` |
| saz2 | Preparar a casa para o calor ou o frio | anual | 1 h 30 min | 16+ anos | home | a | `faxina_pesada` |
| saz3 | Limpeza de fim de ano | anual | 3 h | 14+ anos | home | a | `faxina_pesada` |
| saz4 | Decorar a casa para festas de fim de ano | anual | 1 h 30 min | 6+ anos | home | a | `festa_fim_de_ano` |
| saz5 | Preparar a refeição de fim de ano | anual | 3 h | 14+ anos | stove, table | a | `assar_doces` |
| saz6 | Comprar presentes e cartões de fim de ano | anual | 2 h | 12+ anos | mall, shop | a | `comprar_presente` |
| saz7 | Festas de fim de ano com a família e os amigos | anual | 6 h | 3+ anos | home, table | a | `festa_fim_de_ano` |
| saz8 | Festival da cidade e comemorações de rua | anual | 4 h | 3+ anos | plaza, stage | a | `encontro_comunitario` |
| saz9 | Aniversário próprio e dos conhecidos | anual | 3 h | 3+ anos | home | d | evento `festa_aniversario` |
| saz10 | Volta às aulas: material, uniforme e matrícula | anual | 2 h | 6+ anos | stationery, school | a | `comprar_material` |
| saz11 | Férias escolares e programação das crianças | anual | 2 h | 16+ anos | home | d | app `agenda` |
| saz12 | Preparar a casa para temporais e inundações | anual | 1 h | 16+ anos | home | d | evento `chuva_forte` |
| saz13 | Revisão anual de seguros, contratos e senhas | anual | 1 h 30 min | 18+ anos | desk | a | `resolver_documentos` |
| saz14 | Check-up anual, dentista e vacinas | anual | 2 h 15 min | 18+ anos | clinic | b | `checkup_anual` › `consulta` |
| saz15 | Declaração anual de impostos | anual | 2 h | 18+ anos | desk | a | `imposto_anual` |
| saz16 | Revisão geral do carro e da bicicleta | anual | 2 h | 18+ anos | garage | a | `revisao_carro` |
| saz17 | Renovar documentos e assinaturas | anual | 1 h 30 min | 18+ anos | city_hall | a | `resolver_documentos` |
| saz18 | Balanço do ano: metas, finanças e resoluções | anual | 1 h | 16+ anos | desk | a | `write` |
| saz19 | Plantio e colheita de estação | anual | 1 h 30 min | 10+ anos | plant | a | `jardinagem` |
| saz20 | Limpeza do ar-condicionado e do aquecedor | anual | 30 min | 16+ anos | home | c | medidor `maintenance` |
| saz21 | Troca de pneus e roupas de estação | anual | 1 h 30 min | 18+ anos | garage, wardrobe | a | `revisao_carro` |
| saz22 | Reajuste do aluguel e renegociação de contratos | anual | 40 min | 18+ anos | realestate | a | `resolver_documentos` |
| saz23 | Viagem de férias | anual | 1 d | 6+ anos | hotel | a | `viagem_curta` |
| saz24 | Aniversário de cidade e eventos públicos | anual | 2 h | 3+ anos | plaza | a | `encontro_comunitario` |

## Tarefas típicas de cada fase da vida

Do bebê ao idoso. Cada linha diz quem faz o quê; o jogo cobre o que o jogador vive hoje e deixa o resto para quando a fase chegar.

| # | Tarefa | Frequência | Duração | Idades | Onde | Tipo | Destino |
|---:|---|---|---|---|---|---|---|
| fas1 | Bebê: mamar, dormir, trocar fralda e ser carregado | várias vezes ao dia | 30 min | 0–2 anos | crib | c | necessidade `satiety` |
| fas2 | Bebê: sorrir, engatinhar e descobrir o mundo | diária | 1 h | 0–2 anos | rug, toy_box | a | `play_plaza` |
| fas3 | Bebê: tomar vacinas e consultas de rotina | semanal | 40 min | 0–2 anos | clinic, health_post | a | `vacina` |
| fas4 | Criança pequena: aprender a falar, andar e usar o banheiro | diária | 30 min | 1–5 anos | toilet, rug | c | necessidade `hygiene` |
| fas5 | Criança pequena: brincar, cochilar e comer papinha | várias vezes ao dia | 45 min | 1–5 anos | toy_box, crib | a | `play_plaza` |
| fas6 | Criança: ir à escola e fazer a lição | diária | 5 h | 6–12 anos | school | a | `attend_class` |
| fas7 | Criança: ajudar em casa com tarefas pequenas | diária | 15 min | 6–12 anos | home | a | `help_home` |
| fas8 | Criança: brincar ao ar livre e com amigos | diária | 1 h | 6–12 anos | playground, plaza | a | `play_plaza` |
| fas9 | Criança: arrumar o quarto e os brinquedos | diária | 10 min | 6–12 anos | toy_box, bed | b | `faxina_casa` › `guardar_objetos` |
| fas10 | Criança: tomar banho e escovar os dentes sozinha | diária | 15 min | 6–12 anos | shower, sink | a | `shower` |
| fas11 | Adolescente: estudar, fazer provas e planejar o futuro | diária | 2 h | 13–17 anos | desk | a | `study_home` |
| fas12 | Adolescente: sair com amigos, esportes e redes sociais | diária | 1 h 30 min | 13–17 anos | plaza, sports_court | a | `hangout` |
| fas13 | Adolescente: cuidar do próprio quarto e da roupa | diária | 20 min | 13–17 anos | bed, wardrobe | a | `help_home` |
| fas14 | Adolescente: primeiros trabalhos informais, mesada e poupança | semanal | 1 h | 14–17 anos | plaza | a | `odd_job` |
| fas15 | Adolescente: primeiras paixões e amizades intensas | ocasional | 1 h | 13–17 anos | plaza | d | evento `primeira_paixao` |
| fas16 | Jovem adulto: sair da casa dos pais e alugar o primeiro lugar | ocasional | 4 h | 18–30 anos | realestate | d | app `imoveis` |
| fas17 | Jovem adulto: aprender a cozinhar, lavar e pagar as contas | diária | 1 h | 18–30 anos | stove, washer, desk | a | `cook` |
| fas18 | Jovem adulto: estudar e trabalhar ao mesmo tempo | diária | 8 h | 18–30 anos | desk | a | `work_shift` |
| fas19 | Jovem adulto: montar a casa e conseguir móveis | ocasional | 3 h | 18–30 anos | furniture_store | a | `comprar_moveis` |
| fas20 | Adulto: dividir tarefas da casa e do cuidado com a família | diária | 1 h 30 min | 25–59 anos | home | a | `limpar_casa` |
| fas21 | Adulto: equilibrar trabalho, casa, saúde e lazer | diária | 1 h | 25–59 anos | home | a | `rest` |
| fas22 | Adulto: planejar finanças, seguros e aposentadoria | semanal | 1 h | 30–59 anos | desk | b | `dia_contas` › `conferir_orcamento` |
| fas23 | Adulto: cuidar de filhos e de pais ao mesmo tempo | diária | 2 h | 30–59 anos | home | d | evento `mae_pede_ajuda` |
| fas24 | Meia-idade: manter exercícios e exames em dia | semanal | 1 h | 40–64 anos | gym, clinic | a | `exercise` |
| fas25 | Idoso: caminhar, alongar e manter-se ativo | diária | 40 min | 60+ anos | park, plaza | a | `caminhada_parque` |
| fas26 | Idoso: controlar remédios, consultas e pressão | diária | 10 min | 60+ anos | nightstand, clinic | d | app `saude` |
| fas27 | Idoso: receber ajuda com compras e limpeza pesada | semanal | 1 h | 65+ anos | home | c | medidor `cleanliness` |
| fas28 | Idoso: visitar parentes e contar histórias | semanal | 2 h | 60+ anos | home, sofa | a | `visitar_familia` |
| fas29 | Idoso: passatempos tranquilos: ler, jardinar e jogar | diária | 1 h | 60+ anos | sofa, plant | a | `read` |
| fas30 | Idoso: cuidar dos netos | semanal | 2 h | 55+ anos | toy_box, home | a | `brincar_com_crianca` |
| fas31 | Idoso: adaptar a casa e planejar quem vai cuidar | ocasional | 2 h | 65+ anos | home | c | medidor `maintenance` |
| fas32 | Idoso: aposentadoria, pensão e papéis | semanal | 30 min | 60+ anos | desk, bank | d | app `banco` |
| fas33 | Idoso: manter a mente ativa: leitura, jogos e conversas | diária | 45 min | 60+ anos | sofa, table | a | `jogos_amigos` |
| fas34 | Idoso: descansar mais e dormir cedo | diária | 1 h | 65+ anos | bed, sofa | a | `nap` |

## O que o jogo ainda não faz

- Não existem filhos do jogador nem animais de estimação como pessoas e bichos individuais: as tarefas de cuidado entram como medidor (plantas e bichos) e como eventos. Quando existirem, os mesmos ids de atividade servem.
- Passeios de longa duração (viagens) são uma atividade única de um dia ou mais, sem mapa de destino.
- As atividades que usam objetos ainda ausentes das casas continuam alcançáveis tocando na casa; quando os objetos chegarem a `world.json`, passam a aparecer também neles.
- Os tipos de lugar novos (academia, cinema, parque, etc.) só ganham estabelecimentos quando `places.json` e `world.json` os criarem; até lá as atividades que dependem só deles ficam sem onde aparecer.

