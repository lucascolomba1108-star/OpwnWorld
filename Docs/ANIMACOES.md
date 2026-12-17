# OpwnWorld — Lista para a camada visual: tudo o que está sem animação

> Inventário anterior à integração visual de 0.8. Veja [Partidas e profissões](PARTIDAS.md) para o estado de 0.9 e [Movimentos](MOVIMENTOS.md) para os testes anteriores.


Este documento é para quem cuida de gráficos, animação, interface e som. Ele lista **tudo** o que a simulação já faz
e que hoje não é mostrado na tela, ou é mostrado só como texto. Foi gerado a partir do conteúdo e do código no
commit em que entrou; as tabelas do fim trazem cada atividade e cada evento pelo id.

## 1. Como é hoje

O que a camada visual (`Assets/OpwnWorld/Game`) tem:

- **Personagem:** 9 poses (`Stand, Sit, Sleep, Talk, Wave, Eat, WorkAtDesk, Celebrate, SadSlump`) e 5 roupas
  (`Casual, SchoolUniform, Work, Scrubs, Sleepwear`). Andar é a única animação contínua.
- **Uma ação qualquer** (`GameController.ActionRoutine`): o personagem assume uma pose escolhida pelo começo do
  verbo (`ActionPose`), por 0,85 s; um cartão mostra o verbo e o salto do relógio; depois vem o resultado em texto.
  Só 6 poses são usadas em ações (as outras três aparecem em encontros de rua e cumprimentos).
- **Moradores (NPCs):** aparecem onde a agenda deles manda, parados; só usam `Stand`, `Talk` e `Wave`.
- **Decisões** (eventos, lances de partida, debates, entrevistas): um cartão de texto com botões.
- **Celular e computador:** páginas genéricas (`UiPage`: cabeçalho, texto, linha, barra, botão), todas com a mesma cara.
- **Som:** ambiente, chuveiro, passos e toque (`Atmosphere.cs`). Nada mais.
- **Sistemas que a camada visual não lê em nenhum ponto:** esportes, política, computador, crime, banco, infância
  (`sim.sports`, `sim.politics`, `sim.computer`, `sim.crime`, `sim.bank`, `sim.youth`): tudo deles aparece só por
  páginas e opções genéricas.

## 2. Ganchos que a simulação já oferece

| Gancho | Onde | Para quê |
|---|---|---|
| `InteractionOption.progressVerb` | toda ação | hoje escolhe a pose; pode escolher a animação. A lista completa de verbos está na seção 8 |
| `InteractionOption.id` | toda ação | identifica a ação sem depender do texto (ex.: `rally`, `canvass`, `tryout_<time>`, `play_<time>`, `watch_<time>`, `computer`, `parcel`, `cars`) |
| `ActivityDef.id`, `verb`, `category`, `places` | 392 atividades | escolher animação e objeto de cena por atividade |
| `EventDef.context` e `id` | 308 eventos | escolher ilustração ou cena por tipo de decisão |
| `InteractionOption.page` | computador | abre uma tela própria; pode virar uma interface de computador |
| `sim.sports.FixtureOn(time, dia)`, `Table`, `Squad`, `ScoreLine` | esportes | montar a partida, o placar e a tabela |
| `sim.politics.Race`, `Poll`, `Chamber`, `Mandate`, `MyRace` | política | montar comício, debate, apuração, plenário |
| `sim.computer.Hack` | invasões | desenhar a fechadura (sequência, tentativas, histórico) |
| `sim.kin.Pets`, `sim.kin.Tree()`, `state.kin.wedding` | família | animais da casa, árvore, festa de casamento |
| `sim.state.crime` (heat, cases, serving) | crime | perseguição, prisão, cela |
| `sim.npcs.ActivityAt(npc, agora)` | moradores | o que cada morador está fazendo (hoje só vira texto) |

Se for útil, a simulação pode ganhar um campo `scene` em cada ação para dizer exatamente qual cena tocar.

## 3. Personagem: o que falta

**Animações** (nenhuma existe hoje além de andar e das 9 poses):

- Corpo: correr, pular, cair, levantar, carregar caixa, empurrar, agachar, subir escada, dançar, nadar, pedalar,
  dirigir (volante), andar de moto, montar num ônibus.
- Casa: cozinhar, lavar louça, varrer, passar pano, lavar e estender roupa, passar roupa, arrumar cama, tomar banho,
  escovar dentes, pentear, vestir, regar plantas, consertar (ferramenta na mão), pintar parede, jardinagem.
- Trabalho: digitar, atender no balcão, operar caixa, servir mesa, cozinhar em cozinha profissional, martelar,
  soldar, examinar paciente, dar aula no quadro, dirigir veículo de trabalho, entregar pacote, cortar cabelo,
  fotografar, filmar, apresentar, patrulhar.
- Esporte: chutar, cabecear, driblar, defender (goleiro), arremessar, enterrar, quicar bola, sacar, bloquear,
  levantar, cortar, alongar, comemorar gol, lamentar derrota, cair lesionado, levantar troféu.
- Social: abraçar, beijar, apertar mão, dar presente, brindar, rir, chorar, discutir, pedir em casamento (ajoelhar),
  dançar a dois, segurar bebê, brincar com criança, passear com cachorro, fazer carinho em animal.
- Público: discursar no palanque, panfletar, bater de porta em porta, debater no púlpito, votar na urna, levantar a
  mão no plenário, assinar documento, dar entrevista.
- Música: tocar violão, teclado, bateria, cantar ao microfone.
- Crime: furtar da prateleira, bater carteira, arrombar porta, forçar carro, render, apontar arma, atirar, proteger-se,
  correr da polícia, ser algemado, mãos para o alto, ficar na cela.

**Roupas** (existem 5): faltam uniforme de cada time (18), roupa de ginástica, farda policial, uniforme por profissão
(cozinheiro, mecânico, garçom, entregador, segurança, bombeiro, piloto e os demais), traje formal, roupa de casamento,
roupa de banho, roupa de frio (Silverpine), roupa de preso, terno de campanha.

**Expressão e estado:** cansaço, fome, doença, estresse, felicidade e idade já existem como números; só a idade muda o boneco.

## 4. Moradores (NPCs)

- Mostrar o que cada um está fazendo: trabalhando no posto, comendo, sentado, comprando, treinando, dormindo.
- Usar as mesmas animações e roupas do jogador (uniforme de trabalho, de time, de escola).
- Multidões: torcida num jogo, público de comício e de show, fila de votação, convidados de casamento, plateia de
  debate, protesto, velório.
- Reações: comemorar, vaiar, aplaudir, cumprimentar o jogador conforme a afinidade, virar o rosto quando há mágoa.

## 5. O que cada sistema precisa mostrar

### 5.1 Casa e rotina

- **328 atividades sem pose própria** (de 392): hoje todas viram "parado". Lista completa na seção 9.
- Objetos em uso: fogão aceso, chuveiro ligado, TV ligada, luz acesa, cama desfeita, louça suja, roupa no varal.
- Sujeira, bagunça e conserto da casa (os medidores de manutenção existem na simulação e não aparecem).
- Móveis comprados e posicionados já aparecem; falta animar o uso de cada um.

### 5.2 Trabalho (107 profissões)

- Toda profissão usa a mesma pose "à mesa". Falta a animação e o posto de cada uma (lista na seção 10).
- Uniforme por profissão.
- Entrevista de emprego (24 perguntas): cena de entrevista, entrevistador reagindo.
- Reunião de gestão, pedir aumento, apresentar proposta de fora, blefe descoberto, demissão, promoção.
- Trabalho de casa: personagem no computador de casa em horário de expediente.
- Estágio, primeiro dia, aposentadoria.
- Empresa do jogador: movimento de clientes, vitrine em promoção durante guerra de preços, reforma.

### 5.3 Escola e infância

- Aula, prova, recreio; os 9 clubes da escola (Time de futebol da escola, Time de basquete da escola, Equipe de natação, Banda da escola, Grupo de teatro, Clube de xadrez, Clube de ciências, Clube de debate, Grupo de voluntariado): treino, ensaio e a final de cada um.
- Castigo (ficar em casa), sair escondido, ser pego.
- Mesada, pedir aos pais, festas e excursões, formatura.
- Turmas (atletas, estudiosos, artistas, populares, rebeldes) e popularidade: nada disso é visível.

### 5.4 Relações e família

- Conversa por assunto: hoje duas pessoas na pose "conversando".
- Presente, encontro, beijo, briga, reconciliação, término.
- Pedido de casamento e noivado.
- Casamento: quatro estilos (registro civil, festa em casa, salão, grande celebração), convidados, lua de mel.
- Divórcio: conversa amigável e tribunal.
- Gravidez, nascimento, bebê, cuidar de filho em cada idade, adoção.
- Reunião de família, encontro com amigo antigo na rua, aniversário, velório.
- Árvore da família: hoje é uma lista de linhas.
- Fim de vida e continuar como descendente: hoje uma tela de botões.

### 5.5 Animais de estimação (6 espécies: cachorro, gato, coelho, pássaro, hamster, peixe)

- Nenhum animal da casa aparece no mundo. Faltam modelo, animação e lugar na casa para cada espécie.
- Passear com cachorro, banho, brincar, alimentar, veterinário, tosa.
- Animal feliz, triste, doente; fuga; morte.

### 5.6 Dinheiro, banco e imóveis

- Agência de banco: atendimento, caixa eletrônico.
- Compra de imóvel, mudança (caminhão, caixas), imóvel alugado com inquilino, placa de venda.
- Empréstimo, cobrança, inadimplência.

### 5.7 Veículos (11 modelos: bicicleta, bicicleta elétrica, scooter, carro usado, compacto novo, sedã, suv, esportivo, motocicleta, picape, sedã de luxo)

- O veículo do jogador não aparece: nem estacionado em casa, nem em uso. Falta um modelo 3D por veículo.
- Ir de um bairro a outro é um salto de tempo: falta dirigir, pedalar, andar de moto (ou ao menos uma cena de viagem).
- Lojas de carro: vitrine com os modelos da categoria do bairro (populares e usados, linha média, luxo).
- Aula de direção e exame, abastecer, oficina, carro quebrado.
- Ônibus entre cidades e avião ("No ônibus", "Na estrada", "Voando"): hoje só texto.
- Corrida por aplicativo: carro chegando e levando o jogador.

### 5.8 Celular

- **11 aplicativos com ícone genérico**: Família, Marketplace, Entregas, Corridas, Avisos, Música, Galeria, Esportes, Política, Oportunidades, Sombra. Só existem 21 ícones (`IconId`).
- Mensagens: bolhas de conversa (hoje linhas de lista), grupos.
- Pixy: fotos nas publicações (não há imagem nenhuma), curtidas e comentários.
- Galeria: as fotos são só títulos; falta gerar ou compor uma imagem de cada momento.
- Música: não há áudio nenhum; seis estilos sem som.
- Entregas: entregador chegando à porta; Marketplace: pacote entregue.
- Agenda e avisos: calendário desenhado (hoje lista).
- Tabela de campeonato, apuração de eleição, árvore da família, extrato do banco: todas listas de texto.

### 5.9 Computador

- Tela própria: hoje aparece no mesmo painel do celular. Falta uma interface de computador (área de trabalho, janelas).
- Fechadura do hack: hoje botões A a H em lista. Falta um teclado visual, a sequência em casas, o histórico de tentativas com marcadores (certo no lugar, certo fora do lugar), barra de tentativas, efeito de erro, de vitória e de contra-ataque.
- Trabalhos online: personagem digitando, estrelas do cliente.
- Mercado anônimo e retirada da encomenda no armazém, aeroporto ou rodoviária (com risco de flagrante).

### 5.10 Esportes (3 esportes, 18 times)

- Times sem identidade visual: escudo, cores e uniforme de cada um: Riverside Rovers, Maple Grove United, Golden Hills Athletic, Coral Bay Gulls, Silverpine Lynx, Willow Creek Harvest, Riverside Hoops, Maple Grove Owls, Lakeside Herons, Coral Bay Tides, Silverpine Peaks, Willow Creek Foxes, Golden Hills Aces, Old Town Guild, Hillcrest Hawks, Coral Bay Waves, Silverpine Frost, Willow Creek Larks.
- Partida: campo ou quadra com os dois times, bola, placar, tempo. Hoje é um cartão de texto.
- 15 lances decididos pelo jogador (pênalti, contra-ataque, último arremesso, saque no set point e outros): cada um pede uma cena.
- Treino do time e peneira.
- Torcida e arquibancada ao assistir; ingresso.
- Lesão, banco de reservas, substituição.
- Título: comemoração, troféu, festa na cidade.
- Tabela, artilharia, campeões: hoje listas.
- Não existe estádio: os times jogam em quadras e campos comuns.

### 5.11 Política (3 partidos: Aliança Solidária, União Cívica, Frente Liberal)

- Partidos sem identidade visual: símbolo e cor de cada um (as cores estão em `politics.json`).
- Reunião do partido, panfletagem na praça, evento do partido.
- Comício: palanque, microfone, público. Porta em porta: o candidato batendo nas casas.
- Propaganda: cartazes, faixas e adesivos pela cidade com o nome do candidato.
- Debate: palco, púlpitos, adversário, plateia; 8 momentos decididos pelo jogador.
- Dia de eleição: seção de votação, urna, fila. Apuração: tela de resultado com barras por candidato.
- Posse, sessão da câmara (plenário, voto a favor, contra, abstenção), sanção e veto.
- Atender os moradores no gabinete; protesto na porta; coletiva de imprensa; escândalo.
- Efeito das leis na cidade: mais ou menos policiais nas ruas, escolas melhores ou piores (os números mudam, nada visível muda).

### 5.12 Lugares

- Lugares novos sem interior nem fachada próprios (usam o prédio genérico): **joalheria** (3), **Banco Central**, **Assembleia Nacional**, **Palácio do Governo**. As prefeituras novas (Coral Bay, Silverpine, Willow Creek) e as cinco lojas de carro novas usam o interior que já existia para esses tipos.
- A escola particular (1) também usa interior genérico. Áreas abertas (praças, parques, quadras, praias, píer, pista de esqui, rinque de gelo, fazendas) não têm objetos de uso além dos de cenário.
- Quadras e campos: sem marcação por esporte, sem traves, cestas ou rede; sem arquibancada.
- Praças: sem palanque quando há comício.
- Presídio: existe o prédio; faltam cela, pátio, oficina e sala de visita (as dinâmicas de prisão estão sendo feitas).

### 5.13 Crime

- Furto em loja, bater carteira, arrombar casa, levar um carro, assalto ao caixa: cada um é hoje um cartão "Agindo".
- Facção: vigiar a rua, pegar e entregar encomenda, cobrar comerciantes, mandar ficar quieto; esconderijo.
- Vender mercadoria roubada, lavar dinheiro na casa de penhores, desmanche no ferro-velho (prensa).
- Polícia: patrulha visível conforme a presença em cada bairro, abordagem, flagrante, algemas, viatura.
- Julgamento no fórum e prisão: hoje texto e salto de tempo.
- Procurado: nenhum sinal visual do nível de procura.

### 5.14 Eventos (308)

- 154 de vida, 54 de trabalho, 42 de consequências, 24 de entrevista de emprego, 15 de lances de partida, 8 de gestão, 8 de momentos de debate, 2 de escola, 1 de prisão. Todos são cartões de texto com botões; nenhum tem ilustração, cena ou reação dos envolvidos. Lista completa na seção 11.
- Os 30 encontros de rua já têm objetos de cena; faltam animação das pessoas envolvidas.
- Marcas da vida (74) e feitos: aparecem só como texto na ficha do personagem.

### 5.15 Som e música

- Sem trilha, sem música dos seis estilos do aplicativo, sem som de multidão, de partida, de comício, de sirene, de carro, de festa, de notificação por tipo.

## 6. Entrou depois desta lista (já está na simulação, sem nenhum visual)

### 6.1 Assalto planejado (joalheria, agência de banco, Banco Central) — `Docs/ASSALTOS.md`

Estado para ler: `sim.crime.Heist` (`phase`: entry, inside, police; `approach`: quiet, armed; `alarm`, `bagged`, `vaultOpen`, `guardsDown`, `crew`, `log`). A tela vem de `sim.crime.OperationPage()`.

- Observar o lugar: personagem parado do outro lado da rua, olhando; segurança que repara.
- Tela do plano: planta do lugar que vai se revelando com o que se sabe (seguranças, cofre, câmeras).
- O grupo: os quatro papéis (motorista, técnico, cobertura, olheiro) como moradores reais, com retrato; reunião antes.
- Entrada sem barulho, de madrugada: porta dos fundos sendo forçada; painel do alarme sendo desligado.
- Entrada armada, de dia: anunciar o assalto (clientes e funcionários no chão); render os seguranças; segurança que reage e atira.
- Lá dentro: encher a sacola nas vitrines ou nos caixas; trabalhar no cofre (várias etapas); cofre abrindo.
- Barra de alarme visível o tempo todo; sirenes ao longe a partir de 80; viaturas na porta em 100.
- Sair andando (ninguém percebeu) e sair correndo (viatura virando a esquina).
- Cada alvo com interior próprio: joalheria com vitrines e cofre nos fundos; agência com caixas, botão de pânico e cofre; Banco Central com corredores, portas de segurança e cofre grande.
- Rendição: mãos para cima, algemas, viatura.

### 6.2 Troca de tiros

Estado: `sim.crime.Fight` (`pressure`, `cover`, `round`, `critical`, `log`).

- Animações: sacar, atirar em pé e abaixado, ficar atrás de cobertura, correr abaixado, ser atingido, cair, ferido grave (mancando, mão no ferimento), largar a arma e se render, morte.
- Polícia: viaturas chegando a cada rodada, policiais atrás das portas, avanço quando a pressão sobe, recuo quando cai.
- Comparsa de cobertura atirando junto.
- Efeitos: clarão e som de tiro, vidro quebrando, impacto na cobertura, sirenes.
- As duas barras (pressão deles, sua cobertura) e a saúde.

### 6.3 Fuga e perseguição

Estado: `sim.crime.Chase` (`lead`, `damage`, `segment`, `ride`: foot, bike, hot, own, crew; `rideName`).

- Os oito trechos como cenários: avenida livre, trânsito parado, feira de rua, ruas estreitas, ponte, rua em obras, saída da cidade, estacionamento coberto.
- De carro: arrancar, costurar no trânsito, cortar por dentro, raspar em carro parado, carro soltando fumaça conforme `damage`, batida.
- A pé e de bicicleta: correr, pular obstáculo, tropeçar, sem fôlego.
- Largar o carro e sumir no meio das pessoas.
- Viaturas atrás, mais a cada trecho; distância visível conforme `lead`.
- Motorista do grupo ao volante quando o carro é dele.
- Fim: sumiu (viaturas passando direto), alcançado (cercado), batida (tirado do carro), rendição.

### 6.4 Prisão — `Docs/PRISAO.md`

Estado: `sim.state.crime.prison` (rotina, comportamento, respeito, tensão, plano de fuga, gangue, solitária).

- Cenários: cela (comum e melhor), pátio, oficina, sala de estudo, refeitório, sala de visitas, solitária, muro e portão.
- As seis rotinas da semana: ficar na sua, trabalho na oficina, estudar, exercício no pátio, andar com a gangue, planejar a fuga.
- Uniforme de preso; guardas com uniforme.
- Briga no pátio (vitória, derrota, guardas separando).
- Suborno de guarda (cinco regalias) e denúncia.
- Gangue da ala: pedir proteção, entrar, pagar favor.
- Fuga em três lances; recaptura; vida de foragido (cartaz de procurado, se esconder).
- Rebelião em dois lances, com os três lados (participar, se esconder, ajudar os guardas).
- Visita da família e do parceiro pelo vidro; semanas sem visita.
- Saída pelo portão, com o resumo da pena.
- Os 19 acontecimentos da prisão (`events_prison.json`) são cartões de texto.

### 6.5 Venda na rua — `Docs/TRAFICO.md`

- Comprar mercadoria no esconderijo (três produtos de nome inventado: Bruma, Faísca, Vértice); mochila com limite.
- Vender em bar, casa noturna, praça, parque, terminal e shopping: abordagem de comprador, troca rápida de mão.
- Viatura encostando: começa a fuga (6.3).
- Indicador de procura do bairro (esquina "gasta" depois de muita venda).
- Vender nas ruas da facção sem ser de lá: recado, ameaça.

### 6.6 Armas

- A pistola nunca aparece: sacar, guardar, apontar no assalto ao caixa, apreensão na prisão.

### 6.7 Carreira musical — `Docs/MUSICA.md`

Estado: `sim.state.music` (instrumentos e níveis, canções, agenda de shows, show em curso, fãs, banda, contrato, discos).

- Quatro instrumentos com modelo e animação de tocar: violão, teclado, bateria, canto (microfone). Os itens existem na loja e não aparecem na casa nem na mão.
- Praticar sozinho em casa; aula particular com um morador músico (os dois tocando).
- Compor: caderno, instrumento no colo.
- Os cinco tipos de apresentação: tocar na praça (chapéu para gorjeta), noite de microfone aberto no bar, show pago (casa noturna, casa de shows, teatro), abrir o show de um nome maior, festival.
- Palco, luz, caixas de som, público que cresce com a fama e reage (o estado do show tem `crowd`).
- Os 14 lances de show (`events_music.json`, contexto `show`) são cartões de texto: corda que arrebenta, pedido da plateia, bis.
- Banda: os integrantes são moradores reais tocando juntos; ensaio; alguém saindo.
- Gravadora: sala de reunião, assinatura de contrato, estúdio de gravação, capa do disco (single e álbum).
- Parada de sucessos e discos no celular (hoje listas); aplicativo "Carreira musical" com ícone genérico.
- Fama: cinco degraus (de desconhecido a ídolo) sem nenhum sinal no mundo: cartazes, fãs pedindo foto, gente reconhecendo na rua.
- Som: não existe áudio de instrumento nem das canções (seis estilos).

### 6.8 Treinador e empresário de atletas — `Docs/ESPORTES.md`

Estado: `sim.state.sports.coaching` (papel, time, foco da semana, confiança da diretoria, partida em curso) e `sim.state.sports.agency` (clientes, reputação, negócios).

- Treinador à beira do campo: em pé na área técnica, gesticulando, prancheta, conversa no intervalo, substituição.
- Os 11 lances de contexto `coach` (`events_sports_careers.json`) são cartões de texto.
- Dirigir e auxiliar o treino: os quatro focos da semana (físico, tático, descanso, base) com o elenco em campo.
- Tela de escalação (quem começa, quem fica no banco, quem está lesionado): hoje uma lista.
- Diretoria: sala de reunião, barra de confiança, demissão, apresentação de novo treinador, taça como treinador.
- Vaga aberta num clube: anúncio, candidatura, escolha.
- Empresário: observar treino e peneira, propor representação a um atleta, reunião de contrato com o clube, assinatura, transferência (atleta com a camisa nova).
- Carteira de clientes e mercado: hoje listas no aplicativo Esportes.

### 6.9 Estádios

Quatro campos do mapa agora são do tipo `stadium`, no mesmo terreno e com o mesmo id de antes (nada mudou de lugar): `quadra_gh_2` (Estádio Golden Hills), `quadra_lago` (Arena Lakeside), `quadra_vila` (Estádio de Coral Bay) e `campo_wc` (Estádio de Willow Creek). Hoje aparecem como a quadra que eram.

- Modelo de estádio: gramado ou quadra, arquibancadas, bilheteria, placar, refletores, vestiário, bares.
- Público nas arquibancadas em dia de jogo, com as cores do time da casa (`sim.sports.Crowd(time)` dá o tamanho).
- Funcionários: seguranças, atendentes, vendedor, limpeza, recepção.
- Palco montado no gramado para show grande (o show pago agora aceita estádio para quem tem fama nacional).
- Final de campeonato com estádio cheio e entrega de taça.

### 6.10 Polícia por dentro — `Docs/POLICIA.md`

Estado: `sim.state.crime.badge` (suspeita, armas desviadas, estoque do depósito, comércios que pagam proteção, inquérito).

- Delegacia por dentro: depósito de apreendidos (prateleiras, armas etiquetadas), sala de assuntos internos, cela.
- Desviar uma arma do depósito (olhar para os lados, esconder na mochila); ser visto.
- Vender armas desviadas no esconderijo da facção; a facção recebendo a caixa.
- O lado do criminoso: comprar arma desviada no esconderijo; buscar a entrega ao lado da delegacia e levar ao esconderijo; ser pego no caminho.
- Vender influência: avisar a facção, sumir com um inquérito, aliviar a própria ficha, liberar um detido (hoje botões).
- Cobrar proteção dos comércios do bairro: visita ao comerciante, envelope; comerciante que reclama.
- Barra de suspeita; inquérito de assuntos internos (interrogatório, as quatro respostas); prisão do policial dentro da delegacia, distintivo entregue.
- O caminho honesto: denunciar um esquema; operação na facção depois da denúncia.
- Os 13 acontecimentos de `events_badge.json` são cartões de texto.
- Farda e viatura do jogador policial não existem no visual.

### 6.11 Economia, mundo e bolsa — `Docs/ECONOMIA.md`

Estado: `sim.state.macro` (países, câmbio, ações com histórico de 28 dias, carteira, notícias na fila).

- Gráfico de linha para cada ação e para o índice (hoje só números e uma barra entre mínima e máxima).
- Faixa de cotações, setas de alta e baixa, cores de ganho e perda na carteira.
- Painel de câmbio; bandeira e mapa para os cinco países inventados (Valdória, Meridia, Aurélia, Ilhas Kestrel, Zantara).
- Noticiário: a manchete do dia num telejornal, numa banca ou num letreiro da cidade (hoje só lista no celular).
- Preços visíveis no mundo: placa do posto e etiquetas do mercado mudando com combustível e alimentos.
- Comunicado do Banco Central em dia de reunião; fachada do Banco Central com movimento.
- Dias de pânico e de euforia na bolsa: tela vermelha ou verde, gente comentando na rua.
- Ícones próprios para os aplicativos Investimentos e Economia.
- Os 10 eventos de `events_macro.json` são cartões de texto.

### 6.12 Preços e reajustes — `Docs/PRECOS.md`

- Tela de preços do negócio: hoje texto e botões. Falta um controle visual (régua de preço contra a concorrência, clientes entrando e saindo conforme o preço, margem).
- Etiquetas e cardápio do negócio do jogador mudando quando ele reajusta; fila maior com preço baixo, loja vazia com preço alto.
- Clientes reclamando de um aumento brusco.
- Aviso de reajuste anual do salário (contracheque) e do aluguel (carta do proprietário).

## 8. Verbos das ações dos sistemas (o que chega em `progressVerb`)

| Verbo | Pose de hoje |
|---|---|
| Trabalhando | à mesa |
| Em reunião | conversando |
| Negociando | conversando |
| Conversando | conversando |
| Em entrevista | conversando |
| Em aula | sentado |
| Fazendo a prova | à mesa |
| Fazendo matrícula | parado |
| Se inscrevendo | parado |
| Assinando contrato | parado |
| Comprando | parado |
| Entregando | parado |
| No ônibus | parado |
| Na estrada | parado |
| Voando | parado |
| Saindo de fininho | parado |
| Treinando | parado |
| Na peneira | parado |
| Jogando | parado |
| Torcendo | parado |
| Discursando | parado |
| Panfletando | parado |
| Debatendo | parado |
| Atendendo | parado |
| Retirando | parado |
| Agindo | parado |
| Apagando registros | parado |
| Plantando pistas | parado |
| Pegando a encomenda | parado |
| Desmontando | parado |
| Sumido | parado |
| Acertando os recibos | parado |
| Recuperando as forças | parado |

As atividades têm 361 verbos diferentes; cada um está na tabela da seção 9.

## 9. Todas as atividades (392), por área

Pose de hoje: **parado** quer dizer que não há nada específico.

### Rotinas (10)

| id | Atividade | Verbo | Pose de hoje | Onde |
|---|---|---|---|---|
| `rotina_manha` | Rotina da manhã | Começando o dia | parado | bed, home |
| `rotina_noite` | Rotina da noite | Fechando o dia | parado | bed, home |
| `faxina_casa` | Faxina da casa | Fazendo a faxina | parado | home |
| `dia_mercado` | Dia de mercado | Fazendo as compras da semana | parado | home, supermarket |
| `dia_roupa` | Dia de lavar roupa | Cuidando da roupa | parado | home, washer |
| `refeicao_completa` | Refeição completa | Cozinhando e comendo | parado | home, stove, table |
| `dia_contas` | Dia das contas e papéis | Pondo os papéis em dia | parado | home, desk |
| `manutencao_casa` | Manutenção da casa | Cuidando da casa | parado | home |
| `dia_academia` | Dia de academia | Treinando | parado | gym |
| `checkup_anual` | Check-up anual | Fazendo o check-up | parado | clinic, hospital |

### Sono (8)

| id | Atividade | Verbo | Pose de hoje | Onde |
|---|---|---|---|---|
| `sleep` | Dormir | Dormindo | dormindo | bed |
| `nap` | Cochilar | Cochilando | dormindo | bed, sofa |
| `rest` | Descansar | Descansando | sentado | sofa, bench, gazebo |
| `sesta_crianca` | Sesta | Dormindo a sesta | dormindo | crib, bed, home |
| `meditar` | Meditar | Meditando | sentado | bed, yoga_mat, park, beach |
| `acordar_cama` | Acordar e arrumar a cama | Acordando | parado | bed, home |
| `ler_na_cama` | Ler na cama | Lendo na cama | sentado | bed, nightstand, home |
| `trocar_roupa_cama` | Trocar a roupa de cama | Trocando a roupa de cama | parado | bed, home |

### Higiene (13)

| id | Atividade | Verbo | Pose de hoje | Onde |
|---|---|---|---|---|
| `shower` | Tomar banho | Tomando banho | parado | shower |
| `banheiro_manha` | Banheiro e rosto | No banheiro | parado | toilet, home |
| `higiene_bucal` | Escovar os dentes | Escovando os dentes | parado | sink, home |
| `banho_relaxante` | Banho de banheira | Relaxando na banheira | parado | bathtub, home |
| `arrumar_se` | Arrumar-se e vestir-se | Se arrumando | parado | shower, sink, mirror, home |
| `cuidar_unhas` | Cuidar das unhas | Cuidando das unhas | parado | sink, sofa, home |
| `cortar_cabelo` | Cortar o cabelo | Cortando o cabelo | parado | salon, barber, salon_chair |
| `tratamento_cabelo` | Tratamento de cabelo | No salão | parado | salon, salon_chair |
| `manicure` | Fazer as unhas | Fazendo as unhas | parado | salon, spa |
| `dia_de_spa` | Dia de spa | No spa | parado | spa, salon |
| `spa_limpeza_de_pele` | Limpeza de pele | Cuidando da pele | parado | spa |
| `barbearia_barba` | Fazer a barba | Fazendo a barba | parado | barber |
| `salao_coloracao` | Pintar o cabelo | Fazendo a coloração | parado | salon |

### Roupas (6)

| id | Atividade | Verbo | Pose de hoje | Onde |
|---|---|---|---|---|
| `preparar_amanha` | Preparar o dia seguinte | Planejando o dia seguinte | parado | wardrobe, home |
| `passar_roupa` | Passar a roupa | Passando roupa | parado | table, home |
| `trocar_armario` | Trocar e organizar o armário | Trocando o armário | parado | wardrobe, home |
| `comprar_roupas` | Comprar roupas | Comprando roupas | parado | clothing_store, clothes_rack, mall |
| `roupas_provar` | Provar roupas | Provando roupas | parado | clothing_store |
| `roupas_brecho` | Garimpar no brechó | Garimpando roupas | parado | clothing_store |

### Comida (34)

| id | Atividade | Verbo | Pose de hoje | Onde |
|---|---|---|---|---|
| `eat_home` | Fazer uma refeição | Comendo | comendo | fridge, table |
| `cook` | Praticar culinária | Cozinhando | parado | stove |
| `planejar_compras` | Planejar as compras | Planejando as compras | parado | table, desk, home |
| `compras_casa` | Compras da casa no supermercado | Fazendo compras | parado | supermarket, shelf, checkout, supermarket |
| `comprar_hortifruti` | Comprar frutas e verduras | Comprando frutas e verduras | parado | greengrocer |
| `comprar_acougue` | Comprar carne e peixe | No açougue | parado | butcher |
| `comprar_pao` | Comprar pão e o básico | Comprando pão | parado | bakery |
| `guardar_compras` | Guardar as compras | Guardando as compras | parado | fridge, shelf, home |
| `cozinhar_refeicao` | Cozinhar uma refeição | Cozinhando | parado | kitchen_sink, counter, home |
| `cafe_da_manha` | Café da manhã | Tomando café da manhã | comendo | table, fridge, home |
| `assar_doces` | Assar pães e doces | Assando | parado | stove, home |
| `refeicao_fora` | Comer fora | Comendo fora | comendo | restaurant |
| `pedir_comida` | Pedir comida por entrega | Esperando a entrega | parado | home, table |
| `lanche_na_rua` | Lanche ou café na rua | Fazendo um lanche | parado | cafe, ice_cream, bakery |
| `lavar_louca` | Lavar a louça | Lavando a louça | parado | kitchen_sink, home |
| `levar_comida` | Levar comida para alguém | Levando comida | parado | home |
| `shopping_praca_alimentacao` | Almoçar na praça de alimentação | Almoçando | comendo | mall |
| `cafe_expresso` | Tomar um café rápido | Tomando um café | parado | cafe |
| `pizzaria_em_familia` | Pizza em família | Comendo pizza | comendo | pizzeria |
| `pizzaria_oficina` | Aprender a fazer pizza | Abrindo a massa | parado | pizzeria |
| `restaurante_almoco_rapido` | Almoço rápido | Almoçando | comendo | restaurant |
| `restaurante_aula_cozinha` | Aula de cozinha | Aprendendo na cozinha | parado | restaurant |
| `padaria_oficina_paes` | Oficina de panificação | Sovando a massa | parado | bakery |
| `hotel_cafe_da_manha` | Café da manhã no hotel | Tomando café da manhã | comendo | hotel |
| `posto_lanche` | Lanche no posto | Comendo um lanche | comendo | gas_station |
| `hortifruti_suco_natural` | Tomar um suco natural | Tomando suco | parado | greengrocer |
| `hortifruti_receitas` | Aprender receitas com o feirante | Aprendendo receitas | parado | greengrocer |
| `acougue_cortes` | Aprender sobre cortes de carne | Aprendendo sobre cortes | parado | butcher |
| `acougue_encomenda_festa` | Encomendar carnes para a festa | Fazendo a encomenda | parado | butcher |
| `conveniencia_lanche_madrugada` | Lanche da madrugada | Comendo um lanche | comendo | convenience |
| `pao_fermentacao` | Fazer pão de fermentação natural | Sovando a massa | parado | stove, home |
| `fazer_conservas` | Fazer conservas e geleias | Fervendo as frutas | parado | stove, kitchen_sink, home |
| `preparar_refeicoes_semana` | Preparar as refeições da semana | Cozinhando em lote | parado | stove, counter, home |
| `colher_temperos` | Colher temperos da horta | Colhendo temperos | parado | plant, home |

### Casa (14)

| id | Atividade | Verbo | Pose de hoje | Onde |
|---|---|---|---|---|
| `help_home` | Ajudar em casa | Ajudando em casa | parado | home |
| `varrer_aspirar` | Varrer, aspirar e passar pano | Varrendo | parado | home, rug |
| `tirar_po` | Tirar o pó e limpar espelhos | Tirando o pó | parado | shelf, bookshelf, table, tv, home |
| `limpar_banheiro` | Limpar o banheiro | Limpando o banheiro | parado | toilet, sink, shower, bathtub, home |
| `limpar_cozinha` | Limpar a cozinha | Limpando a cozinha | parado | kitchen_sink, stove, counter, home |
| `levar_lixo` | Levar o lixo para fora | Levando o lixo | parado | trash_bin, home |
| `guardar_objetos` | Guardar o que está fora do lugar | Arrumando | parado | home, shelf |
| `arrumar_sala` | Arrumar a sala | Arrumando a sala | parado | sofa, table, rug, home |
| `limpar_casa` | Limpeza geral da casa | Fazendo a faxina | parado | home |
| `faxina_pesada` | Faxina pesada | Fazendo a faxina pesada | parado | home |
| `organizar_casa` | Organizar gavetas e armários | Organizando | parado | wardrobe, shelf, home |
| `arrumacao_rapida` | Dar um jeito na casa | Dando um jeito na casa | parado | home |
| `trancar_casa` | Fechar a casa para a noite | Fechando a casa | parado | stove, home |
| `moveis_planejar_reforma` | Planejar a reforma | Medindo e planejando | parado | furniture_store |

### Lavanderia (8)

| id | Atividade | Verbo | Pose de hoje | Onde |
|---|---|---|---|---|
| `separar_roupa` | Separar a roupa suja | Separando a roupa | parado | washer, wardrobe, home |
| `lavar_roupa` | Lavar a roupa | Lavando roupa | parado | washer, home |
| `estender_secar` | Estender a roupa | Estendendo a roupa | parado | clothesline, washer, home |
| `dobrar_guardar` | Dobrar e guardar a roupa | Dobrando a roupa | parado | wardrobe, table, home |
| `roupa_completa` | Lavar roupa (ciclo completo) | Cuidando da roupa suja | parado | washer, clothesline, home |
| `lavanderia_publica` | Lavanderia pública | Na lavanderia | parado | laundromat |
| `lavanderia_cobertores` | Lavar edredons e cobertores | Lavando os cobertores | parado | laundromat |
| `lavanderia_ler_esperando` | Ler enquanto a roupa lava | Lendo na lavanderia | sentado | laundromat |

### Manutenção (11)

| id | Atividade | Verbo | Pose de hoje | Onde |
|---|---|---|---|---|
| `home_repairs` | Fazer reparos em casa | Consertando | parado | home |
| `checar_casa` | Revisar a casa | Conferindo a casa | parado | lamp, home |
| `pintar_parede` | Pintar uma parede | Pintando | parado | home |
| `montar_movel` | Montar ou consertar um móvel | Montando um móvel | parado | table, shelf, home |
| `chamar_tecnico` | Chamar o técnico | Resolvendo com o técnico | parado | home |
| `controle_pragas` | Controlar pragas | Combatendo pragas | parado | kitchen_sink, home |
| `cuidar_plantas` | Cuidar das plantas | Cuidando das plantas | parado | plant, home |
| `jardinagem` | Jardinagem | Fazendo jardinagem | parado | plant, home |
| `ferragens_oficina_bricolagem` | Oficina de bricolagem | Aprendendo bricolagem | parado | hardware |
| `compostagem` | Fazer compostagem | Cuidando da composteira | parado | plant, trash_bin, home |
| `consertar_eletrodomestico` | Consertar um eletrodoméstico | Consertando | parado | table, home |

### Dinheiro (19)

| id | Atividade | Verbo | Pose de hoje | Onde |
|---|---|---|---|---|
| `separar_correspondencia` | Separar a correspondência | Separando a correspondência | parado | desk, table, home |
| `pagar_contas` | Conferir e pagar as contas | Cuidando das contas | parado | desk, table, computer, home |
| `conferir_orcamento` | Fazer o orçamento da semana | Fazendo o orçamento | parado | desk, computer, home |
| `resolver_no_banco` | Resolver no banco | No banco | parado | bank, counter |
| `imposto_anual` | Declaração anual de impostos | Fazendo a declaração anual | parado | desk, computer, home |
| `arquivar_documentos` | Arquivar documentos | Arquivando documentos | parado | desk, shelf, home |
| `resolver_documentos` | Resolver documentos e contratos | Resolvendo documentos | parado | city_hall, counter |
| `banco_poupanca` | Abrir uma conta poupança | Abrindo uma poupança | parado | bank |
| `banco_investimento` | Conversar sobre investimentos | Falando com o gerente | parado | bank |
| `lan_imprimir` | Imprimir e digitalizar documentos | Imprimindo | parado | internet_cafe |
| `prefeitura_taxas` | Pagar taxas e licenças | Esperando na fila | parado | city_hall |
| `delegacia_registrar` | Registrar uma ocorrência | Prestando depoimento | parado | police |
| `penhor_vender_usados` | Vender objetos usados | Negociando o preço | parado | pawn_shop |
| `forum_consultar_processo` | Consultar um processo | Consultando documentos | parado | courthouse |
| `conveniencia_pagar_contas` | Pagar contas no balcão | Pagando contas | parado | convenience |
| `guardar_mesada` | Guardar a mesada no cofrinho | Contando as moedas | parado | desk, home |
| `comparar_precos_online` | Comparar preços e ofertas | Comparando ofertas | parado | computer, desk, home |
| `planejar_aposentadoria` | Planejar a aposentadoria | Fazendo as contas do futuro | parado | desk, computer, home |
| `negociar_divida` | Negociar uma dívida | Negociando | conversando | desk, computer, home |

### Saúde e exercício (38)

| id | Atividade | Verbo | Pose de hoje | Onde |
|---|---|---|---|---|
| `exercise` | Exercitar-se | Se exercitando | parado | plaza |
| `consulta` | Consulta médica particular | Em consulta | parado | hospital |
| `consulta_publica` | Atendimento no posto de saúde | Aguardando atendimento | sentado | hospital |
| `caminhada_parque` | Caminhar ou correr | Caminhando | parado | plaza, park, plaza, sports_court, beach |
| `treino_academia` | Treinar na academia | Treinando | parado | gym, treadmill, weights, exercise_bike |
| `aquecer_alongar` | Aquecer e alongar | Alongando | parado | yoga_mat, gym |
| `ioga` | Ioga ou pilates | Fazendo ioga | parado | yoga_mat, community_center |
| `esporte_quadra` | Esporte coletivo | Jogando | parado | sports_court |
| `nadar` | Nadar | Nadando | parado | pool_club |
| `comprar_remedios` | Comprar remédios | Na farmácia | parado | pharmacy, counter |
| `exames` | Fazer exames | Fazendo exames | parado | clinic, hospital |
| `dentista` | Ir ao dentista | No dentista | parado | clinic, exam_table |
| `vacina` | Tomar vacina | Tomando vacina | parado | health_post, clinic |
| `autocuidado_saude` | Medir pressão e peso | Cuidando da saúde | parado | exam_table, home |
| `terapia` | Terapia | Em sessão de terapia | parado | clinic, counter |
| `passeio_ar_livre` | Passeio ao ar livre | Tomando ar fresco | parado | park, plaza, bench, beach, pier |
| `banho_de_mar` | Tomar banho de mar | No mar | parado | beach |
| `parque_pedalar` | Pedalar no parque | Pedalando | parado | park |
| `quadra_arremessos` | Treinar arremessos | Treinando | parado | sports_court |
| `piscina_aula_natacao` | Aula de natação | Aprendendo a nadar | parado | pool_club |
| `piscina_hidroginastica` | Hidroginástica | Fazendo hidroginástica | parado | pool_club |
| `academia_aula_coletiva` | Aula coletiva de ginástica | Fazendo a aula | parado | gym |
| `academia_personal` | Treino com personal | Treinando com o personal | parado | gym |
| `academia_sauna` | Sauna após o treino | Relaxando na sauna | parado | gym |
| `spa_massagem` | Massagem relaxante | Recebendo massagem | parado | spa |
| `farmacia_consulta_farmaceutica` | Conversar com o farmacêutico | Tirando dúvidas | parado | pharmacy |
| `farmacia_vitaminas` | Comprar vitaminas | Escolhendo vitaminas | parado | pharmacy |
| `posto_palestra_saude` | Palestra de saúde | Assistindo à palestra | sentado | health_post |
| `posto_curativo` | Atendimento de enfermagem | Sendo atendido | parado | health_post |
| `clinica_fisioterapia` | Sessão de fisioterapia | Fazendo fisioterapia | parado | clinic |
| `clinica_nutricao` | Consulta de nutrição | Conversando com a nutricionista | conversando | clinic |
| `praia_volei` | Vôlei de praia | Jogando vôlei | parado | beach |
| `praia_surfar` | Surfar | Pegando ondas | parado | beach |
| `pista_aula_esqui` | Aula de esqui | Aprendendo a esquiar | parado | ski_slope |
| `rink_aula_artistica` | Aula de patinação artística | Treinando no gelo | parado | ice_rink |
| `treino_em_casa` | Treino em casa | Treinando em casa | parado | yoga_mat, home |
| `treino_time` | Treino do time | Treinando | parado | — |
| `partida_oficial` | Partida oficial | Jogando | parado | — |

### Estudo (23)

| id | Atividade | Verbo | Pose de hoje | Onde |
|---|---|---|---|---|
| `study_home` | Estudar | Estudando | à mesa | desk, table |
| `study_library` | Estudar na biblioteca | Estudando | à mesa | bookshelf |
| `practice_code` | Praticar programação | Programando | à mesa | desk |
| `attend_class` | Assistir aula | Assistindo aula | sentado | — |
| `practice_design` | Praticar design | Desenhando no computador | à mesa | desk |
| `comprar_material` | Comprar material escolar | Comprando material | parado | stationery, bookstore |
| `estudar_idioma` | Estudar um idioma | Estudando idiomas | à mesa | desk, computer, home |
| `curso_livre` | Curso ou oficina | Em aula extra | parado | community_center, school |
| `ajudar_licao` | Ajudar na lição de casa | Ajudando na lição | parado | desk, table, home |
| `reuniao_escola` | Reunião na escola | Na reunião da escola | parado | school, teacher_desk |
| `campus_estudar` | Estudar no campus | Estudando no campus | à mesa | college |
| `campus_palestra` | Assistir a uma palestra aberta | Assistindo à palestra | sentado | college |
| `campus_grupo_estudo` | Grupo de estudo | Estudando em grupo | à mesa | college |
| `biblioteca_pesquisar` | Pesquisar um tema | Pesquisando | parado | library |
| `cafe_estudar` | Estudar no café | Estudando no café | à mesa | cafe |
| `lan_curso_informatica` | Curso de informática | Aprendendo informática | parado | internet_cafe |
| `forum_assistir_julgamento` | Assistir a um julgamento | Acompanhando o julgamento | parado | courthouse |
| `delegacia_palestra_seguranca` | Palestra de segurança | Ouvindo a palestra | parado | police |
| `bombeiros_primeiros_socorros` | Curso de primeiros socorros | Aprendendo primeiros socorros | parado | fire_station |
| `escola_estudar_biblioteca` | Estudar na biblioteca da escola | Estudando | à mesa | school |
| `escola_clube_ciencias` | Clube de ciências | Fazendo experimentos | parado | school |
| `bombeiros_simulacro` | Simulacro de incêndio | Participando do simulacro | parado | fire_station |
| `cowork_sala_silenciosa` | Estudar na sala silenciosa | Estudando concentrado | à mesa | coworking |

### Trabalho (15)

| id | Atividade | Verbo | Pose de hoje | Onde |
|---|---|---|---|---|
| `odd_job` | Fazer serviços avulsos | Fazendo serviços avulsos | parado | plaza, bus_stop |
| `work_shift` | Trabalhar | Trabalhando | à mesa | — |
| `bolsa_saida` | Conferir bolsa e chaves | Saindo de casa | parado | table, nightstand, home |
| `hora_extra_casa` | Trabalho extra em casa | Trabalhando em casa | à mesa | desk, computer, home |
| `voluntariado` | Voluntariado | Fazendo voluntariado | parado | community_center |
| `ajudar_na_colheita` | Ajudar na colheita | Na colheita | parado | farm |
| `cowork_dia_de_trabalho` | Trabalhar no coworking | Trabalhando concentrado | à mesa | coworking |
| `hospital_voluntariado` | Voluntariado no hospital | Auxiliando no hospital | parado | hospital |
| `venue_montar_palco` | Ajudar a montar o palco | Montando o palco | parado | venue |
| `cowork_reuniao_planejamento` | Reunião de planejamento | Planejando | parado | coworking |
| `comicio` | Comício | Discursando | parado | — |
| `porta_a_porta` | Campanha de porta em porta | Conversando | conversando | — |
| `atender_moradores` | Atender os moradores | Atendendo | parado | — |
| `debate_eleitoral` | Debate eleitoral | Debatendo | parado | — |
| `trabalho_online` | Trabalho online | Trabalhando | à mesa | — |

### Filhos (19)

| id | Atividade | Verbo | Pose de hoje | Onde |
|---|---|---|---|---|
| `brincar_com_crianca` | Brincar com a criança | Brincando com a criança | parado | toy_box, rug, playground |
| `levar_escola` | Levar à escola | Levando a criança à escola | parado | daycare, school |
| `biblioteca_hora_historia` | Hora do conto na biblioteca | Ouvindo uma história | parado | library |
| `cinema_infantil` | Sessão infantil no cinema | Vendo o filme | parado | cinema |
| `shopping_brinquedoteca` | Brinquedoteca do shopping | Brincando | parado | mall |
| `sorveteria_com_criancas` | Sorvete com as crianças | Tomando sorvete | parado | ice_cream |
| `brinquedos_escolher` | Escolher um brinquedo | Escolhendo um brinquedo | parado | toy_store |
| `brinquedos_testar` | Testar brinquedos na loja | Testando brinquedos | parado | toy_store |
| `bombeiros_visita` | Visitar o quartel dos bombeiros | Conhecendo o quartel | parado | fire_station |
| `praia_castelo_de_areia` | Construir castelos de areia | Construindo na areia | parado | beach |
| `creche_brincar` | Brincar na creche | Brincando | parado | daycare |
| `creche_hora_historia` | Hora da história | Ouvindo a história | parado | daycare |
| `delegacia_visita_escolar` | Visita guiada à delegacia | Conhecendo a delegacia | parado | police |
| `trocar_fraldas` | Trocar fraldas e vestir o bebê | Cuidando do bebê | parado | crib, home |
| `dar_mamadeira` | Alimentar o bebê | Alimentando o bebê | parado | crib, chair, home |
| `ninar_bebe` | Ninar o bebê | Ninando | parado | crib, armchair, home |
| `contar_historia_crianca` | Contar uma história para a criança | Contando uma história | parado | bed, crib, home |
| `passeio_com_carrinho` | Passeio com o carrinho | Passeando com o bebê | parado | park, plaza |
| `ensinar_bicicleta` | Ensinar a andar de bicicleta | Correndo ao lado | parado | park, plaza |

### Idosos (12)

| id | Atividade | Verbo | Pose de hoje | Onde |
|---|---|---|---|---|
| `visitar_familia` | Visitar a família | Visitando a família | parado | home, sofa |
| `acompanhar_consulta` | Acompanhar a uma consulta | Acompanhando consulta | parado | clinic, hospital |
| `centro_convivencia_idosos` | Convivência com os mais velhos | Conversando e jogando | conversando | community_center |
| `hospital_visitar_doente` | Visitar um doente | Visitando um doente | parado | hospital |
| `correio_enviar_encomenda` | Enviar uma encomenda a um parente | Despachando a encomenda | parado | post_office |
| `terminal_buscar_parente` | Buscar um parente no terminal | Esperando no terminal | parado | bus_terminal |
| `videochamada_parentes` | Videochamada com parentes | Conversando por vídeo | conversando | computer, desk, home |
| `ligar_para_avos` | Ligar para os avós | Conversando ao telefone | conversando | sofa, home |
| `compras_para_idoso` | Fazer as compras de um idoso | Fazendo as compras | parado | supermarket |
| `cuidar_de_parente` | Cuidar de um parente idoso | Fazendo companhia e ajudando | parado | sofa, home |
| `almoco_de_domingo` | Almoço de domingo em família | Almoçando em família | comendo | table, home |
| `passear_com_idoso` | Levar um idoso para passear | Passeando devagar | parado | park, plaza |

### Animais (10)

| id | Atividade | Verbo | Pose de hoje | Onde |
|---|---|---|---|---|
| `passear_cachorro` | Passear com o cachorro | Passeando com o cachorro | parado | park, plaza, plaza, beach |
| `veterinario` | Ir ao veterinário | No veterinário | parado | vet |
| `comprar_racao` | Comprar ração, mudas e terra | Comprando ração | parado | pet_shop |
| `petshop_banho_e_tosa` | Banho e tosa do pet | Levando o pet ao banho | parado | pet_shop |
| `petshop_visitar_animais` | Visitar os animais para adoção | Visitando os bichinhos | parado | pet_shop |
| `vet_vacinar_pet` | Vacinar o bichinho | Vacinando o pet | parado | vet |
| `vet_adestramento` | Aula de adestramento | Adestrando o cachorro | parado | vet |
| `alimentar_pet` | Alimentar o pet | Servindo a ração | parado | pet_bed, home |
| `brincar_com_pet` | Brincar com o pet | Brincando com o pet | parado | pet_bed, rug, home |
| `banho_no_cachorro` | Dar banho no cachorro | Dando banho no cachorro | parado | bathtub, home |

### Vida social (25)

| id | Atividade | Verbo | Pose de hoje | Onde |
|---|---|---|---|---|
| `hangout` | Sair com amigos | Passando um tempo com amigos | conversando | bench, fountain, fountain_grand, gazebo |
| `socialize` | Socializar | Conversando | conversando | — |
| `receber_amigos` | Receber amigos em casa | Recebendo amigos | parado | sofa, table, home |
| `bar_com_amigos` | Bar com amigos | No bar | parado | bar, bar_counter, bar_stool |
| `sair_a_noite` | Sair para dançar | Dançando | parado | nightclub |
| `jogos_amigos` | Jogos com amigos | Jogando | parado | pool_table, arcade, bar |
| `comprar_presente` | Comprar presentes | Escolhendo presentes | parado | shop, mall, stationery |
| `quadra_torneio` | Torneio do bairro | Disputando o torneio | parado | sports_court |
| `bar_petiscos` | Petiscos e conversa | Beliscando e conversando | parado | bar |
| `bar_perguntas` | Noite de perguntas e respostas | Competindo em dupla | parado | bar |
| `cafe_conversa` | Conversa de café | Conversando no café | conversando | cafe |
| `livraria_clube_leitura` | Clube de leitura | Debatendo o livro | parado | bookstore |
| `cowork_networking` | Evento de networking | Conversando com profissionais | conversando | coworking |
| `balada_concurso_danca` | Concurso de dança | Competindo na pista | parado | nightclub |
| `aeroporto_receber_amigo` | Receber um amigo no aeroporto | Esperando no desembarque | parado | airport |
| `rink_hoquei` | Hóquei no gelo | Jogando hóquei | parado | ice_rink |
| `barbearia_conversa` | Papo na barbearia | Batendo papo | parado | barber |
| `escola_recreio` | Brincar no recreio | Brincando no recreio | parado | school |
| `pizzaria_jogo_com_amigos` | Pizza e jogo com os amigos | Comendo e torcendo | comendo | pizzeria |
| `sorveteria_de_rua_quente` | Milkshake e conversa | Tomando milkshake | parado | ice_cream |
| `jogo_cartas_amigos` | Jogo de cartas com amigos | Jogando cartas | parado | table, home |
| `festa_aniversario_casa` | Festa de aniversário em casa | Recebendo os convidados | parado | table, home |
| `jogar_online_amigos` | Jogar online com amigos | Jogando online | parado | computer, tv, home |
| `reuniao_partido` | Reunião do partido | Em reunião | conversando | — |
| `panfletagem` | Panfletagem | Panfletando | parado | — |

### Parceria (9)

| id | Atividade | Verbo | Pose de hoje | Onde |
|---|---|---|---|---|
| `tempo_a_dois` | Tempo a dois | Passando tempo juntos | parado | sofa, table, home |
| `ir_ao_cinema` | Ir ao cinema | No cinema | parado | cinema, cinema_seat, cinema_screen |
| `restaurante_jantar_requintado` | Jantar requintado | Jantando | comendo | restaurant |
| `sorveteria_sundae` | Sundae para dividir | Dividindo um sundae | parado | ice_cream |
| `balada_dancar_a_dois` | Dançar a dois | Dançando a dois | parado | nightclub |
| `praia_por_do_sol` | Caminhar ao pôr do sol | Caminhando na beira do mar | parado | beach |
| `jantar_romantico` | Jantar romântico em casa | Jantando a dois | comendo | table, stove, home |
| `massagem_no_sofa` | Massagem no sofá | Fazendo carinho | parado | sofa, home |
| `planejar_viagem_a_dois` | Planejar uma viagem juntos | Olhando destinos | parado | computer, table, home |

### Lazer (62)

| id | Atividade | Verbo | Pose de hoje | Onde |
|---|---|---|---|---|
| `read` | Ler um livro | Lendo | sentado | sofa, bookshelf, bench, gazebo |
| `play_plaza` | Brincar | Brincando | parado | playground |
| `draw` | Desenhar e criar | Criando | parado | desk, table |
| `practice_music` | Praticar música | Tocando | parado | sofa, bench, gazebo |
| `sew` | Costurar | Costurando | parado | table |
| `write` | Escrever | Escrevendo | à mesa | desk, table |
| `assistir_tv` | Assistir TV, séries e filmes | Assistindo TV | sentado | tv, sofa, home |
| `ouvir_musica` | Ouvir música e podcasts | Ouvindo música | parado | sofa, armchair, home |
| `jogar_video` | Videogame | Jogando | parado | computer, arcade, tv |
| `visitar_museu` | Visitar museu | Visitando o museu | parado | museum, library |
| `ir_ao_show` | Ir a um show | No show | parado | venue, stage, theater |
| `passear_shopping` | Passear no shopping | Passeando no shopping | parado | mall |
| `viagem_curta` | Viajar | Viajando | parado | hotel |
| `tomar_sol` | Tomar sol na areia | Tomando sol | parado | beach |
| `pescar` | Pescar | Pescando | parado | pier |
| `esquiar` | Esquiar | Esquiando | parado | ski_slope |
| `descer_de_treno` | Descer de trenó | No trenó | parado | ski_slope |
| `patinar_no_gelo` | Patinar no gelo | Patinando | parado | ice_rink |
| `colher_frutas` | Colher frutas no pomar | No pomar | parado | farm |
| `biblioteca_ler` | Ler na biblioteca | Lendo em silêncio | sentado | library |
| `museu_visita_guiada` | Visita guiada no museu | Seguindo o guia | parado | museum |
| `museu_oficina_arte` | Oficina de arte no museu | Criando na oficina | parado | museum |
| `teatro_peca` | Assistir a uma peça | Assistindo à peça | sentado | theater |
| `teatro_oficina` | Oficina de teatro | Ensaiando cenas | parado | theater |
| `cinema_sozinho` | Filme sozinho no cinema | Vendo o filme | parado | cinema |
| `shopping_vitrines` | Olhar vitrines | Olhando vitrines | parado | mall |
| `parque_piquenique` | Piquenique no parque | Fazendo piquenique | parado | park |
| `parque_fotografar` | Fotografar a natureza | Fotografando | parado | park |
| `praca_xadrez` | Jogar xadrez na praça | Jogando xadrez | parado | plaza |
| `praca_musica_ao_vivo` | Ouvir música ao vivo na praça | Ouvindo música | parado | plaza |
| `piscina_dia_em_familia` | Dia de piscina em família | Curtindo a piscina | parado | pool_club |
| `bar_karaoke` | Karaokê | Cantando no karaokê | parado | bar |
| `livraria_folhear` | Folhear livros na livraria | Folheando livros | parado | bookstore |
| `lan_jogar_em_rede` | Jogar em rede | Jogando em rede | parado | internet_cafe |
| `centro_danca` | Aula de dança | Dançando | parado | community_center |
| `centro_artesanato` | Oficina de artesanato | Fazendo artesanato | parado | community_center |
| `hotel_diaria_descanso` | Diária de descanso | Descansando no hotel | sentado | hotel |
| `brinquedos_kit_montar` | Montar um kit de construção | Montando o kit | parado | toy_store |
| `papelaria_cartoes` | Fazer cartões artesanais | Recortando e colando | parado | stationery |
| `concessionaria_test_drive` | Test drive | Dirigindo o test drive | parado | car_dealer |
| `terminal_viagem_onibus` | Viagem de ônibus intermunicipal | Viajando de ônibus | parado | bus_terminal |
| `aeroporto_viagem_aviao` | Voo curto | Voando | parado | airport |
| `pier_fotografar_por_do_sol` | Fotografar o pôr do sol | Fotografando | parado | pier |
| `pier_passeio_barco` | Passeio de barco | Navegando | parado | pier |
| `fazenda_cavalo` | Passeio a cavalo | Cavalgando | parado | farm |
| `penhor_garimpar` | Garimpar achados raros | Procurando relíquias | parado | pawn_shop |
| `venue_aprender_com_banda` | Aprender com a banda | Ensaiando com a banda | parado | venue |
| `aeroporto_mirante` | Ver os aviões no mirante | Observando os aviões | parado | airport |
| `musica_compor` | Compor uma canção | Compondo | parado | desk, table, home |
| `musica_em_familia` | Tocar e cantar em família | Fazendo música juntos | parado | sofa, home |
| `pintar_quadro` | Pintar um quadro | Pintando | parado | desk, table, home |
| `montar_maquete` | Montar uma maquete | Montando a maquete | parado | table, desk, home |
| `costurar_peca_nova` | Costurar uma peça nova | Costurando | parado | table, home |
| `tricotar_bordar` | Tricotar ou bordar | Tricotando | parado | sofa, armchair, home |
| `escrever_diario` | Escrever no diário | Escrevendo | à mesa | desk, nightstand, bed, home |
| `escrever_conto` | Escrever um conto | Escrevendo o conto | à mesa | desk, home |
| `montar_quebra_cabeca` | Montar um quebra-cabeça | Montando as peças | parado | table, home |
| `jogo_tabuleiro_familia` | Jogo de tabuleiro em família | Jogando em família | parado | table, home |
| `noite_filme_familia` | Noite de filme em família | Assistindo juntos | sentado | tv, sofa, home |
| `album_fotos` | Montar um álbum de fotos | Colando fotos | parado | table, desk, home |
| `dancar_na_sala` | Dançar na sala | Dançando | parado | rug, home |
| `assistir_partida` | Assistir à partida | Torcendo | parado | — |

### Espírito (10)

| id | Atividade | Verbo | Pose de hoje | Onde |
|---|---|---|---|---|
| `encontro_comunitario` | Encontro comunitário | No encontro da comunidade | parado | community_center |
| `centro_coral` | Coral comunitário | Cantando no coral | parado | community_center |
| `vet_abrigo` | Ajudar no abrigo de animais | Cuidando dos bichos | parado | vet |
| `hospital_doar_sangue` | Doar sangue | Doando sangue | parado | hospital |
| `prefeitura_audiencia` | Audiência pública | Participando da audiência | parado | city_hall |
| `forum_jurado` | Servir como jurado | Julgando o caso | parado | courthouse |
| `lista_de_gratidao` | Fazer uma lista de gratidão | Anotando agradecimentos | parado | desk, bed, home |
| `mutirao_limpeza_bairro` | Mutirão de limpeza do bairro | Recolhendo o lixo | parado | plaza, park |
| `doar_roupas_brinquedos` | Doar roupas e brinquedos | Separando doações | parado | wardrobe, toy_box, home |
| `reuniao_condominio` | Reunião de condomínio | Participando da reunião | parado | condominium |

### Transporte (4)

| id | Atividade | Verbo | Pose de hoje | Onde |
|---|---|---|---|---|
| `abastecer` | Abastecer o carro | Abastecendo | parado | gas_station |
| `cuidar_do_carro` | Cuidar do carro ou da bicicleta | Cuidando do carro | parado | gas_station, garage |
| `revisao_carro` | Levar à oficina | Na oficina | parado | garage |
| `terminal_comprar_passagem` | Comprar passagem e planejar a rota | Comprando passagens | parado | bus_terminal |

### Compras (15)

| id | Atividade | Verbo | Pose de hoje | Onde |
|---|---|---|---|---|
| `comprar_ferragens` | Comprar ferramentas e materiais | Na loja de ferragens | parado | hardware |
| `comprar_eletronicos` | Comprar eletrônicos | Escolhendo aparelhos | parado | electronics_store |
| `comprar_moveis` | Comprar móveis | Escolhendo móveis | parado | furniture_store |
| `ir_correio` | Ir ao correio | No correio | parado | post_office |
| `livraria_comprar_livro` | Comprar um livro | Escolhendo um livro | parado | bookstore |
| `eletro_testar_aparelhos` | Testar aparelhos novos | Testando aparelhos | parado | electronics_store |
| `eletro_consertar_celular` | Consertar o celular | Aguardando o conserto | sentado | electronics_store |
| `moveis_escolher_decoracao` | Escolher a decoração | Escolhendo a decoração | parado | furniture_store |
| `ferragens_copiar_chaves` | Fazer cópia de chaves | Copiando chaves | parado | hardware |
| `concessionaria_negociar` | Negociar um carro | Negociando o preço | parado | car_dealer |
| `conveniencia_essencial` | Comprar o essencial às pressas | Comprando o essencial | parado | convenience |
| `super_cacar_promocoes` | Caçar promoções | Comparando preços | parado | supermarket |
| `correio_retirar_pacote` | Retirar um pacote | Retirando o pacote | parado | post_office |
| `concessionaria_avaliar_usado` | Avaliar um carro usado | Inspecionando o carro | parado | car_dealer |
| `penhor_comprar_instrumento` | Comprar um instrumento usado | Testando instrumentos | parado | pawn_shop |

### Digital (7)

| id | Atividade | Verbo | Pose de hoje | Onde |
|---|---|---|---|---|
| `create_content` | Criar conteúdo | Gravando conteúdo | parado | home, plaza |
| `curso_online` | Fazer um curso online | Assistindo às aulas | sentado | computer, desk, home |
| `vender_usados_online` | Vender coisas usadas na internet | Anunciando | parado | computer, desk, home |
| `revisar_assinaturas` | Revisar assinaturas e senhas | Organizando contas | parado | computer, desk, home |
| `projeto_programacao` | Projeto de programação | Programando um projeto | à mesa | computer, home |
| `editar_fotos` | Editar fotos | Editando fotos | parado | computer, home |
| `aula_idioma_online` | Aula de idioma com professor online | Conversando na aula | conversando | computer, desk, home |

### Sazonal (9)

| id | Atividade | Verbo | Pose de hoje | Onde |
|---|---|---|---|---|
| `festa_fim_de_ano` | Festas de fim de ano | Decorando a casa | parado | home |
| `pista_raquetes` | Passeio de raquetes de neve | Caminhando na neve | parado | ski_slope |
| `pista_boneco_de_neve` | Fazer um boneco de neve | Modelando a neve | parado | ski_slope |
| `fazenda_animais` | Alimentar os animais e coletar ovos | Cuidando dos animais | parado | farm |
| `tirar_neve_calcada` | Tirar a neve da calçada | Removendo a neve | parado | home, plaza |
| `lareira_aconchego` | Ficar junto da lareira | Aquecendo-se | parado | sofa, armchair, home |
| `chocolate_quente_biscoitos` | Chocolate quente e biscoitos caseiros | Assando biscoitos | parado | stove, home |
| `montar_arvore_decoracao` | Montar a decoração de fim de ano | Enfeitando a casa | parado | home, table |
| `ceia_de_fim_de_ano` | Ceia e troca de presentes | Celebrando | parado | table, home |

### Fases da vida (11)

| id | Atividade | Verbo | Pose de hoje | Onde |
|---|---|---|---|---|
| `brincar_no_tapete` | Brincar no tapete | Brincando no tapete | parado | rug, toy_box, home |
| `montar_blocos` | Montar com blocos | Montando blocos | parado | toy_box, table, home |
| `faz_de_conta` | Brincar de faz de conta | Imaginando histórias | parado | toy_box, home |
| `ouvir_historia_dormir` | Ouvir uma história antes de dormir | Ouvindo a história | parado | bed, crib, home |
| `tempo_no_quarto` | Tempo no quarto | Relaxando no quarto | parado | bed, desk, home |
| `estudar_exame_admissao` | Estudar para o exame de admissão | Estudando para o exame | à mesa | desk, table, home |
| `preparar_curriculo` | Preparar o currículo | Escrevendo o currículo | à mesa | desk, computer, home |
| `ensaiar_entrevista` | Ensaiar uma entrevista | Ensaiando diante do espelho | parado | mirror, home |
| `banda_de_garagem` | Ensaiar com a banda de garagem | Ensaiando com a banda | parado | home |
| `marcenaria_aposentado` | Marcenaria de aposentado | Lixando a madeira | parado | table, home |
| `contar_historias_netos` | Contar histórias aos netos | Contando histórias | parado | sofa, armchair, home |

## 10. Profissões (107): todas usam a pose "à mesa"

| Profissão | Onde trabalha |
|---|---|
| Caixa de supermercado | Supermercado |
| Repositor | Supermercado |
| Vendedor | Loja |
| Garçom | Restaurante |
| Cozinheiro | Restaurante |
| Motorista | Transportadora |
| Professor | Escola pública |
| Médico | Hospital |
| Dentista | Clínica odontológica |
| Advogado | Escritório de advocacia |
| Programador | Empresa de tecnologia |
| Analista financeiro | Banco |
| Corretor de imóveis | Imobiliária |
| Influenciador digital | por conta própria |
| Empresário | por conta própria |
| Atendente de balcão | Padaria |
| Entregador | Central de entregas |
| Porteiro | Condomínio residencial |
| Vigilante | Empresa de segurança |
| Auxiliar de limpeza | Hospital |
| Pedreiro | Construtora |
| Eletricista | Construtora |
| Mecânico | Oficina mecânica |
| Cabeleireiro | Salão de beleza |
| Costureira | Confecção |
| Padeiro | Padaria |
| Técnico de enfermagem | Hospital |
| Enfermeiro | Hospital |
| Farmacêutico | Farmácia |
| Agente comunitário de saúde | Posto de saúde |
| Auxiliar de classe | Escola pública |
| Professor de educação infantil | Creche |
| Professor universitário | Faculdade |
| Assistente administrativo | Escritório de contabilidade |
| Recepcionista | Clínica odontológica |
| Contador | Escritório de contabilidade |
| Bancário | Banco |
| Operador de telemarketing | Central de atendimento |
| Técnico de informática | Empresa de tecnologia |
| Analista de sistemas | Empresa de tecnologia |
| Designer | Agência de publicidade |
| Assistente jurídico | Escritório de advocacia |
| Juiz | Fórum |
| Funcionário público | Prefeitura |
| Policial | Batalhão de polícia |
| Bombeiro | Quartel dos bombeiros |
| Agente de limpeza urbana | Prefeitura |
| Músico | Casa de shows |
| Jornalista | Redação de jornal |
| Fotógrafo | Redação de jornal |
| Faxineiro autônomo | por conta própria |
| Vendedor ambulante | por conta própria |
| Motorista de aplicativo | por conta própria |
| Catador de recicláveis | por conta própria |
| Professor particular | por conta própria |
| Operário | Fábrica |
| Almoxarife | Armazém |
| Agricultor | Fazenda |
| Ator | Teatro |
| Editor de vídeo | Agência de publicidade |
| Produtor cultural | Teatro |
| Açougueiro | Açougue |
| Florista | Loja |
| Agente de viagens | Aeroporto |
| Joalheiro | Shopping center |
| Encanador | Construtora |
| Soldador | Fábrica |
| Marceneiro | Loja de móveis |
| Operador de empilhadeira | Armazém |
| Supervisor de produção | Fábrica |
| Mecânico de aeronaves | Aeroporto |
| Jardineiro | Parque |
| Engenheiro civil | Construtora |
| Barista | Café |
| Bartender | Bar |
| Mensageiro de hotel | Hotel |
| Guia de turismo | Museu |
| Instrutor de esqui | Pista de esqui |
| Comissário de bordo | Aeroporto |
| Piloto | Aeroporto |
| Veterinário | Clínica veterinária |
| Fisioterapeuta | Hospital |
| Psicólogo | Hospital |
| Nutricionista | Hospital |
| Paramédico | Hospital |
| Técnico de laboratório | Hospital |
| Bibliotecário | Biblioteca |
| Treinador esportivo | Academia |
| Secretário executivo | Escritório de advocacia |
| Analista de recursos humanos | Empresa de tecnologia |
| Auditor | Escritório de contabilidade |
| Analista de dados | Empresa de tecnologia |
| Especialista em segurança digital | Banco |
| Técnico de redes | Empresa de tecnologia |
| Desenvolvedor de jogos | Empresa de tecnologia |
| Arquiteto | Construtora |
| Promotor | Fórum |
| Notário | Fórum |
| Defensor público | Fórum |
| Assistente social | Posto de saúde |
| Salva-vidas | Praia |
| Agente penitenciário | Presídio |
| Tatuador | por conta própria |
| Pescador | por conta própria |
| Personal trainer | por conta própria |
| Tradutor | por conta própria |
| Manicure | por conta própria |

## 11. Todos os eventos (308), por tipo

### Vida (154)

| id | Título |
|---|---|
| `bullying` | Provocação na escola |
| `prova_surpresa` | Prova surpresa |
| `dinheiro_achado` | Dinheiro na calçada |
| `festa_aniversario` | Convite de aniversário |
| `gripe` | Gripe forte |
| `mae_pede_ajuda` | Uma mãozinha em casa |
| `vizinho_bico` | Serviço para o vizinho |
| `elogio_professora` | Elogio na frente da turma |
| `briga_amigo` | Briga com um amigo |
| `contas_atrasadas` | Contas atrasadas em casa |
| `jovem_aprendiz` | Vaga no programa de aprendiz |
| `show_talentos` | Show de talentos |
| `cachorro_rua` | Cachorro de rua |
| `colar_licao` | "Me deixa copiar?" |
| `assalto` | Assalto |
| `concurso_redacao` | Concurso de redação |
| `pai_irritado` | Dia difícil em casa |
| `primeira_paixao` | Frio na barriga |
| `conserto_urgente` | Conserto urgente |
| `amigo_pede_emprestado` | Um amigo em apuros |
| `convite_festa` | Festa no fim de semana |
| `precos_altos` | Tudo mais caro |
| `dor_de_dente` | Dor de dente |
| `oficina_comunitaria` | Oficinas gratuitas |
| `chuva_forte` | Temporal |
| `a_dica_investimento` | Dica de investimento |
| `a_compra_credito` | Compra a crédito |
| `a_fiador_pedido` | Pedido de fiador |
| `a_golpe_telefone` | Ligação suspeita |
| `a_heranca_parente` | Herança inesperada |
| `a_noite_jogo` | Noite de cartas |
| `a_seguro_escolha` | Seguro para a casa |
| `a_aluguel_sobe` | Aluguel mais alto |
| `a_vizinho_barulho` | Barulho de madrugada |
| `a_vazamento` | Vazamento no teto |
| `a_arrombamento` | Casa arrombada |
| `a_amigo_cigarro` | Um cigarro na saída |
| `a_tosse_check` | A tosse que não passa |
| `a_bebida_demais` | As noites que viraram rotina |
| `a_check_up` | Check-up de rotina |
| `a_lesao_esporte` | Joelho estalou |
| `a_burnout` | Esgotamento no trabalho |
| `a_comecar_exercicio` | Hora de se mexer |
| `a_terapia` | Falar com alguém |
| `a_queda` | Escorregão |
| `a_festa_aposentadoria` | Uma nova fase |
| `a_reencontro_turma` | Reencontro da turma |
| `a_eleicao_apoio` | Candidato pede apoio |
| `a_praia_tempestade` | Ressaca na orla |
| `a_praia_pesca` | Pesca ao amanhecer |
| `a_neve_nevasca` | Nevasca |
| `a_neve_calcada` | Calçada coberta de neve |
| `a_neve_inverno` | Inverno comprido |
| `a_campo_colheita` | Tempo de colheita |
| `a_campo_seca` | Estiagem |
| `a_amigo_reaparece` | Um velho amigo reaparece |
| `a_amigo_muda_cidade` | Despedida |
| `a_amigo_inveja` | Promoção do amigo |
| `a_padrinho_casamento` | Convite para padrinho |
| `a_proposta_mudar` | Proposta em outra cidade |
| `a_estudar_adulto` | Voltar a estudar |
| `a_talento_tardio` | Um talento escondido |
| `a_crise_meia_idade` | E se fosse diferente? |
| `f_ciume` | Mensagem no celular |
| `f_aniversario_esquecido` | Data esquecida |
| `f_planejar_casamento` | Vamos nos casar? |
| `f_crise_casal` | Dormindo de costas |
| `f_tentacao` | Um convite perigoso |
| `f_separacao_bens` | A conversa que vocês evitavam |
| `f_bebe_noite` | Noites em claro |
| `f_primeiro_dia_escola` | Primeiro dia de aula |
| `f_boletim_ruim` | Boletim vermelho |
| `f_adolescente_rebelde` | Porta batida |
| `f_estudos_filho` | A mensalidade da faculdade |
| `f_pai_idoso` | Mais frágil a cada dia |
| `f_almoco_briga` | Almoço de domingo |
| `f_testamento` | Pôr as coisas em ordem |
| `f_parente_hospede` | Só por uns dias |
| `f_boato` | Comentário no bairro |
| `f_segredo_contado` | Fica entre nós |
| `f_tomar_lado` | Escolher um lado |
| `m_oferta_credito` | O banco ligou |
| `m_cobranca` | Ligação de cobrança |
| `m_renegociar` | Feirão de renegociação |
| `m_dinheiro_facil` | Dinheiro fácil |
| `m_fiador` | Um nome emprestado |
| `m_gerente` | Convite do gerente |
| `m_oficina_financas` | Oficina de dinheiro |
| `m_vazamento` | Cano estourado |
| `m_assembleia` | Reunião do prédio |
| `m_conversa_heranca` | Quem fica com o quê |
| `m_primeira_conta` | Conta no seu nome |
| `p_partido_disputa` | Disputa interna |
| `p_partido_piano` | Carregar o piano |
| `p_partido_chapa` | Convite para apoiar uma chapa |
| `p_partido_favor` | Colega pede um favor |
| `p_partido_direcao` | Divergência com a direção |
| `p_camp_doador` | Um doador com interesse |
| `p_camp_boato` | Boato contra você |
| `p_camp_apoio` | Apoio de uma figura conhecida |
| `p_camp_voluntarios` | Voluntários desanimados |
| `p_camp_entrevista` | Entrevista ao jornal |
| `p_cargo_morador` | Morador pede ajuda no gabinete |
| `p_cargo_propina` | Empresa oferece propina |
| `p_cargo_partido_voto` | Pressão do partido para votar |
| `p_cargo_protesto` | Protesto na porta |
| `p_cargo_jornalista` | Jornalista investigando |
| `p_cargo_parente` | Nomear um parente |
| `p_cargo_obra` | Obra atrasada |
| `p_cargo_emergencia` | Enchente na cidade |
| `p_cargo_aliado` | Aliado pego em escândalo |
| `p_cargo_inauguracao` | Convite para uma inauguração |
| `p_rua_voto` | Político pede seu voto na rua |
| `p_rua_abaixoassinado` | Abaixo-assinado do bairro |
| `s_noite_antes` | Véspera de jogo |
| `s_treino_extra` | Treino extra |
| `s_colega_ciume` | Vestiário |
| `s_imprensa` | Microfone |
| `s_patrocinio` | Proposta de uma loja |
| `s_fa_crianca` | Autógrafo |
| `s_escolinha` | Escolinha do bairro |
| `s_dor_persistente` | Dor que não passa |
| `s_jogo_do_seu_time` | Dia de decisão |
| `y_mesada_aumento` | Hora de pedir aumento |
| `y_economizar_ou_gastar` | O brinquedo da vitrine |
| `y_irmao_empresta` | Pedido de empréstimo |
| `y_autorizacao_passeio` | Passeio da turma |
| `y_baile_escola` | Baile da escola |
| `y_grupo_convite` | O grupo popular |
| `y_defender_colega` | Na frente de todos |
| `y_segredo_amigo` | Um segredo |
| `y_amigo_mudou` | Despedida |
| `y_rival_nasce` | Quem é o melhor? |
| `y_selecao_time` | Seleção do time |
| `y_olimpiada` | Olimpíada de matemática |
| `y_escolher_atividade` | Atividade depois da aula |
| `y_recital` | Recital |
| `y_voluntariado` | Dia de voluntariado |
| `y_vidraca_quebrada` | Vidraça quebrada |
| `y_boletim_ruim` | O boletim |
| `y_castigo` | De castigo |
| `y_pais_discutem` | Voz alta na cozinha |
| `y_cigarro` | Cigarro oferecido |
| `y_matar_aula` | Matar aula |
| `y_festa_alcool` | Festa sem adultos |
| `y_cola_esquema` | Esquema de respostas |
| `y_desafio_perigoso` | Pular da ponte |
| `y_preparar_exame` | Preparação para o exame |
| `y_bolsa_estudos` | Bolsa de estudos |
| `y_intercambio_oferta` | Intercâmbio |
| `y_primeira_entrevista` | Primeira entrevista |
| `y_dividir_brinquedo` | Brinquedo novo |
| `y_dizer_verdade` | Quem pegou o doce? |
| `y_escola_nova_timida` | Primeiro dia na escola nova |

### Trabalho (54)

| id | Título |
|---|---|
| `w_cliente_grosso` | Cliente difícil |
| `w_diferenca_caixa` | Diferença no fechamento |
| `w_cobrir_colega` | "Cobre pra mim?" |
| `w_hora_extra` | Hora extra |
| `w_erro` | Você errou |
| `w_treinamento` | Treinamento interno |
| `w_elogio` | Elogio de cliente |
| `w_ideia` | Uma boa ideia |
| `wp_saude_lotado` | Emergência lotada |
| `wp_saude_dose` | Dose estranha no prontuário |
| `wp_saude_gratidao` | Paciente agradecido |
| `wp_educ_aluno` | Aluno ficando para trás |
| `wp_educ_briga` | Confusão na sala |
| `wp_com_meta` | Meta da semana |
| `wp_com_vencido` | Produto vencido |
| `wp_serv_gorjeta` | Gorjeta generosa |
| `wp_serv_imprevisto` | Imprevisto no expediente |
| `wp_ofic_material` | Material de segunda |
| `wp_ofic_por_fora` | Serviço extra |
| `wp_ofic_atalho` | Atalho perigoso |
| `wp_esc_prazo` | Prazo impossível |
| `wp_esc_planilha` | Erro antigo na planilha |
| `wp_tec_fora_do_ar` | Sistema fora do ar |
| `wp_tec_mudou` | O cliente mudou de ideia |
| `wp_dir_prazo` | Prazo fatal |
| `wp_dir_tese` | A verdade inconveniente |
| `wp_pub_jeitinho` | Um favorzinho |
| `wp_pub_temporal` | Dia de caos na cidade |
| `wp_pub_ocorrencia` | Ânimos exaltados |
| `wp_art_branco` | Branco criativo |
| `wp_art_repercussao` | Trabalho comentado |
| `wp_aut_calote` | Cliente enrolado |
| `wp_aut_indicacao` | Indicação de cliente |
| `wp_aut_parado` | Dia parado |
| `wp_noite_sono` | O peso da madrugada |
| `wp_noite_calma` | Noite tranquila |
| `w_chefe_credito` | A ideia era sua |
| `w_oferta_concorrente` | Uma proposta por fora |
| `w_projeto` | O projeto é seu, se quiser |
| `w_remoto` | Trabalhar de casa |
| `w_boato_cortes` | Boato de cortes |
| `w_corte` | A lista saiu |
| `w_piada` | A piada de sempre |
| `w_erro_grave` | Ninguém viu |
| `w_confianca` | As chaves |
| `w_mentor` | Posso te dar umas dicas? |
| `w_refazer` | Às seis da tarde |
| `w_salario_colega` | Mesmo trabalho, outro valor |
| `w_festa_firma` | Festa da empresa |
| `w_abaixo_assinado` | A folha passando |
| `w_agrado_cliente` | Um agrado |
| `w_promocao_disputa` | A vaga de cima |
| `w_chefe_novo` | Chefe novo |
| `wp_aut_contrato` | Cliente fixo |

### Consequências (42)

| id | Título |
|---|---|
| `a_dica_balanco` | O balanço do investimento |
| `a_parcelas` | As parcelas apertam |
| `a_fiador_cobranca` | A dívida chegou ao seu nome |
| `a_exame_retorno` | Retorno do exame |
| `a_terapia_balanco` | Três meses de conversa |
| `a_candidato_favor` | O candidato venceu |
| `a_vizinho_retribui` | Sopa quente |
| `a_favor_cobrado` | Hora de retribuir |
| `f_dia_casamento` | O grande dia |
| `f_dividas_casamento` | A fatura da festa |
| `f_crise_balanco` | Depois da tempestade |
| `f_segredo_descoberto` | O segredo veio à tona |
| `f_filho_sai_de_casa` | O quarto vazio |
| `f_heranca_irmaos` | A divisão do patrimônio |
| `k_reuniao_familia` | A família se reúne |
| `k_encontro_rua` | Quanto tempo! |
| `m_fiador_conta` | A assinatura cobra |
| `m_vazamento_volta` | O remendo cedeu |
| `m_fachada_pronta` | Fachada nova |
| `p_f_doador_cobra` | O doador cobra |
| `p_f_investigacao` | A investigação |
| `p_f_nepotismo` | O parente na folha |
| `p_f_obra_conta` | A conta da obra |
| `w_colega_retribui` | Uma mão lava a outra |
| `w_projeto_reconhecido` | O projeto deu certo |
| `w_remoto_isolamento` | Dias iguais |
| `w_erro_descoberto` | Descobriram |
| `w_mentor_indica` | Quem ensinou não esqueceu |
| `w_abaixo_resultado` | A resposta da empresa |
| `y_f_poupanca` | O cofrinho encheu |
| `y_f_passeio` | O dia do passeio |
| `y_f_coragem_colega` | Um novo amigo |
| `y_f_amigo_volta` | Uma mensagem inesperada |
| `y_f_rival_adulto` | Velhos conhecidos |
| `y_f_final_campeonato` | A grande final |
| `y_f_resultado_olimpiada` | Resultado da olimpíada |
| `y_f_pais_descobrem` | A verdade vem à tona |
| `y_f_tosse` | A tosse não passa |
| `y_f_cola_descoberta` | A conta chegou |
| `y_f_resultado_exame` | Resultado do exame |
| `y_f_intercambio_volta` | De volta do intercâmbio |
| `y_f_primeiro_pagamento` | Seu primeiro pagamento |

### Entrevista de emprego (24)

| id | Título |
|---|---|
| `iv_fale_sobre_voce` | Entrevista: quem é você |
| `iv_ponto_fraco` | Entrevista: o seu defeito |
| `iv_por_que_aqui` | Entrevista: por que aqui |
| `iv_conflito` | Entrevista: um conflito |
| `iv_pressao` | Entrevista: pressão |
| `iv_cinco_anos` | Entrevista: o futuro |
| `iv_salario` | Entrevista: quanto você quer |
| `iv_buraco` | Entrevista: o tempo parado |
| `iv_teste` | Entrevista: um teste surpresa |
| `iv_atraso` | Entrevista: cinco minutos |
| `iv_pergunta_final` | Entrevista: a sua vez |
| `iv_equipe` | Entrevista: sozinho ou em grupo |
| `iv_erro` | Entrevista: um erro seu |
| `iv_estudante` | Entrevista: a escola |
| `iv_com_cliente` | Entrevista: o cliente irritado |
| `iv_serv_pressa` | Entrevista: tudo ao mesmo tempo |
| `iv_ofi_seguranca` | Entrevista: o prazo e o capacete |
| `iv_sau_urgencia` | Entrevista: a noite difícil |
| `iv_edu_turma` | Entrevista: a turma agitada |
| `iv_esc_planilha` | Entrevista: o número errado |
| `iv_tec_quadro` | Entrevista: o problema no quadro |
| `iv_dir_etica` | Entrevista: o pedido do cliente |
| `iv_pub_regra` | Entrevista: a regra e a fila |
| `iv_art_portfolio` | Entrevista: o seu trabalho |

### Lances de partida (15)

| id | Título |
|---|---|
| `mt_fut_penalti` | Pênalti no fim |
| `mt_fut_contra_ataque` | Contra-ataque |
| `mt_fut_dividida` | Bola dividida |
| `mt_fut_marcacao` | O camisa dez deles |
| `mt_bas_ultimo_arremesso` | Último ataque |
| `mt_bas_falta` | Quatro faltas |
| `mt_bas_rebote` | Garrafão |
| `mt_bas_jogada` | Jogada ensaiada |
| `mt_vol_saque` | Saque no set point |
| `mt_vol_bloqueio` | O oposto deles |
| `mt_vol_levantamento` | Bola quebrada |
| `mt_vol_tie_break` | Set decisivo |
| `mt_provocacao` | Provocação |
| `mt_cansaco` | Sem pernas |
| `mt_torcida` | A arquibancada |

### Gestão (8)

| id | Título |
|---|---|
| `m_custos` | Pressão por resultados |
| `m_marketing` | Divulgação |
| `m_conflito` | Conflito na equipe |
| `m_fornecedor` | Negociação com fornecedor |
| `m_destaque` | Funcionário destaque |
| `m_horario` | Abrir aos domingos? |
| `m_funcionario_fraco` | Quem não rende |
| `m_concorrente` | Abriu ao lado |

### Momentos de debate (8)

| id | Título |
|---|---|
| `pd_mediador` | Pergunta difícil do mediador |
| `pd_ataque_pessoal` | Ataque pessoal |
| `pd_numero_errado` | Número errado |
| `pd_tema_estranho` | Tema que você não domina |
| `pd_prometer_impossivel` | Prometer o impossível |
| `pd_plateia_hostil` | Plateia hostil |
| `pd_minuto_final` | O minuto final |
| `pd_passado` | Pergunta sobre o passado |

### Escola (2)

| id | Título |
|---|---|
| `youth_convite_castigo` | Convite proibido |
| `youth_final_decisao` | A final está chegando |

### Prisão (1)

| id | Título |
|---|---|
| `arrest` | Na delegacia |

## 12. Encontros de rua (30)

Já têm objeto de cena; listados para conferência.

| id | Título |
|---|---|
| `st_carteira` | Carteira no chão |
| `st_musico` | Músico de rua |
| `st_limonada` | Barraca de limonada |
| `st_cachorro` | Cachorro perdido |
| `st_lanche` | Carrinho de lanches |
| `st_doacao` | Coleta para o abrigo |
| `st_compras` | Sacola rasgada |
| `st_giz` | Desenhos de giz |
| `st_bazar` | Venda de garagem |
| `st_xadrez` | Mesa de xadrez |
| `st_feira` | Banca de frutas |
| `st_vazamento` | Vazamento na rua |
| `st_gato` | Cartaz de gato perdido |
| `st_pesquisa` | Pesquisa de opinião |
| `st_skate` | Turma do skate |
| `st_bicicleta` | Ciclista no chão |
| `st_moeda` | Moeda brilhando |
| `st_abaixo` | Abaixo-assinado |
| `st_fotografo` | Fotógrafo de rua |
| `st_amostra` | Degustação grátis |
| `st_pombos` | Pombos na praça |
| `st_obra` | Obra na calçada |
| `st_turista` | Turista perdido |
| `st_sorvete` | Carrinho de sorvete |
| `st_livros` | Caixa de troca de livros |
| `st_ginastica` | Aula ao ar livre |
| `st_malabares` | Artista de rua |
| `st_guardachuva` | Guarda-chuva esquecido |
| `st_horta` | Horta comunitária |
| `st_crianca` | Criança perdida |

## 13. Entraram depois desta lista: atividades e eventos novos

Com eles, o jogo tem **398 atividades** e **397 eventos**. Todos os eventos abaixo são cartões de texto, e nenhuma das atividades novas tem pose ou animação própria.

### Atividades novas (6)

| id | Nome | Verbo |
|---|---|---|
| `musica_aula` | Aula de música | Em aula de música |
| `musica_praca` | Tocar na praça | Tocando na praça |
| `musica_microfone` | Microfone aberto | No microfone aberto |
| `musica_show` | Show ao vivo | No palco |
| `musica_ensaio` | Ensaio da banda | Ensaiando |
| `musica_ensinar` | Dar aula de música | Dando aula |

### Carreira musical (29, `events_music.json`)

| id | Título | Tipo |
|---|---|---|
| `mu_afinacao` | Corda fora do tom | lance de show |
| `mu_pedido_plateia` | Alguém pede uma música | lance de show |
| `mu_crianca_dancando` | Uma criança dança | lance de show |
| `mu_fiscal_praca` | O fiscal da praça | lance de show |
| `mu_microfone_falha` | O som falha | lance de show |
| `mu_barulho_de_copos` | Barulho de copos | lance de show |
| `mu_olheiro_na_plateia` | Alguém anota algo | lance de show |
| `mu_dono_pede_sucessos` | O dono quer sucessos | lance de show |
| `mu_solo_improviso` | Espaço para improviso | lance de show |
| `mu_plateia_fria` | Plateia fria | lance de show |
| `mu_banda_erra` | A entrada errada | lance de show |
| `mu_bis` | Pedem mais uma | lance de show |
| `mu_chuva_no_palco` | Começa a chover | lance de show |
| `mu_pedem_autografo` | Fãs na saída | lance de show |
| `mu_vizinho_reclama` | Barulho demais | vida |
| `mu_inspiracao_noite` | Uma melodia no meio da noite | vida |
| `mu_cordas_gastas` | Cordas gastas | vida |
| `mu_jam_de_amigos` | Uma noite de música entre amigos | vida |
| `mu_video_viraliza` | Um vídeo seu se espalha | vida |
| `mu_professor_elogio` | Elogio de um professor | vida |
| `mu_dono_oferece_noites` | O dono do bar oferece noites fixas | vida |
| `mu_noites_resultado` | As noites no bar | consequência |
| `mu_critica_publica` | Uma crítica no jornal | vida |
| `mu_gravadora_pressiona` | A gravadora quer mudar o som | vida |
| `mu_fas_esperam` | Fãs na porta | vida |
| `mu_cancao_parecida` | Uma canção muito parecida | vida |
| `mu_cancao_resposta` | A resposta do outro artista | consequência |
| `mu_conflito_na_banda` | Quem manda na banda? | vida |
| `mu_convite_escola` | Uma escola chama você | vida |

### Prisão (19, `events_prison.json`)

| id | Título | Tipo |
|---|---|---|
| `pr_provocacao` | Olhar atravessado | prisão |
| `pr_pedagio` | Pedágio no corredor | prisão |
| `pr_favor_gangue` | A gangue cobra | prisão |
| `pr_guarda_corrupto` | Um agente puxa conversa | prisão |
| `pv_visita` | Dia de visita | prisão |
| `pr_oficina` | Turno extra na oficina | prisão |
| `pr_aula` | Professor voluntário | prisão |
| `pr_contrabando_oferta` | Oferta de contrabando | prisão |
| `pr_doenca` | Febre na ala | prisão |
| `pr_plano_fuga` | Plano que corre a ala | prisão |
| `pr_novato` | O novato | prisão |
| `pr_calor` | Noite de calor | prisão |
| `pr_reincidente` | Rosto conhecido | prisão |
| `pr_carta` | Carta de casa | prisão |
| `pe_1` | Fora da cela | prisão |
| `pe_2` | O pátio | prisão |
| `pe_3` | O último obstáculo | prisão |
| `pt_1` | A ala explode | prisão |
| `pt_2` | O que fica de pé | prisão |

### Treinador e empresário de atletas (28, `events_sports_careers.json`)

| id | Título | Tipo |
|---|---|---|
| `mc_intervalo` | Intervalo difícil | lance à beira do campo |
| `mc_segurar` | Resultado a defender | lance à beira do campo |
| `mc_tudo_ou_nada` | Tudo ou nada | lance à beira do campo |
| `mc_lesao_titular` | Titular no chão | lance à beira do campo |
| `mc_arbitro` | Lance polêmico | lance à beira do campo |
| `mc_pedido_tempo` | Pedido de tempo | lance à beira do campo |
| `mc_aposta_base` | Aposta da base | lance à beira do campo |
| `mc_torcida_contra` | A torcida contra | lance à beira do campo |
| `mc_fut_bola_parada` | Bola parada decisiva | lance à beira do campo |
| `mc_bas_ultima_posse` | Última posse | lance à beira do campo |
| `mc_vol_sequencia` | Sequência do adversário | lance à beira do campo |
| `mc_conversa_diretoria` | Conversa com a diretoria | vida |
| `mc_craque_reclama` | O craque reclama | vida |
| `mc_sonda_outro_clube` | Um clube sonda você | vida |
| `mc_briga_treino` | Briga no treino | vida |
| `mc_curso_treinadores` | Curso para treinadores | vida |
| `mc_velho_tecnico` | O conselho do velho técnico | vida |
| `mc_imprensa_critica` | A crítica no jornal | vida |
| `mc_aux_prancheta` | A prancheta do treinador | vida |
| `mc_aux_ciume` | Ciúme de um colega da comissão | vida |
| `ag_cliente_reclama` | O cliente que ninguém procura | vida |
| `ag_rival_empresario` | Outro empresário na porta | vida |
| `ag_pai_do_garoto` | O pai do garoto | vida |
| `ag_clausula_pesada` | Cláusula pesada | vida |
| `ag_jantar_dirigente` | Jantar com o dirigente | vida |
| `ag_cliente_lesionado` | Cliente machucado | vida |
| `ag_seminario_contratos` | Seminário de contratos | vida |
| `ag_polemica_redes` | Polêmica nas redes | vida |

### Polícia por dentro (13, `events_badge.json`)

| id | Título | Tipo |
|---|---|---|
| `bd_colega_parte` | Uma parte para você | vida |
| `bd_lojista_ajuda` | Um pedido de "ajuda" | vida |
| `bd_inquerito` | Assuntos internos | vida |
| `bd_jornalista` | Perguntas da imprensa | vida |
| `bd_faccao_favor` | Um favor da facção | vida |
| `bd_superior_notou` | O olhar do superior | vida |
| `bd_colega_duvida` | Um colega em dúvida | vida |
| `bd_auditoria` | Contagem no depósito | vida |
| `bd_denuncia_anonima` | Uma denúncia anônima | vida |
| `bd_recruta` | O novato | trabalho |
| `bd_elogio` | Reconhecimento | trabalho |
| `bd_ex_colega` | Um ex-colega | vida |
| `bd_oferta_arma` | Pistola barata | vida |
