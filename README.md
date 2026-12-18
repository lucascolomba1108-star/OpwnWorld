# OpwnWorld

[Auditoria de desempenho, jogabilidade, HUD e arte 3D](Docs/AUDITORIA.md)

Simulador de vida 3D para celular (retrato), single-player e offline. Você começa como uma criança de
6 anos numa família pobre, num bairro pequeno, e vive a vida inteira: escola, amizades, primeiro emprego,
carreira, dinheiro, moradia, negócios e envelhecimento.

A cidade é fictícia e nenhum país é citado: nomes, moeda (`$`), escola, saúde, comida e festas são universais.

- **Motor:** Unity 6 (6000.0 LTS) + URP, C#
- **Plataformas-alvo:** Android e iOS, orientação retrato
- **Estilo:** low-poly estilizado, tudo gerado por código (não há prefabs nem texturas no repositório)

Documentação: [arquitetura técnica](Docs/ARQUITETURA.md) · [roadmap](Docs/ROADMAP.md)

## Estado atual (leia antes de abrir)

| Parte | Estado |
|---|---|
| Simulação (regras do jogo) | Implementada e testada fora do Unity: mais de 500 testes automáticos, incluindo partidas aleatórias que "tocam" em tudo o que a interface oferece |
| Conteúdo (profissões, eventos, mapa, famílias...) | Pronto em JSON e validado no carregamento |
| Camada Unity (mundo 3D, câmera, toque, interface) | Escrita e **compilada contra DLLs de referência do Unity**, mas **ainda não executada dentro do editor** |

O ambiente em que este protótipo foi escrito não tem o Unity Editor. Por isso a camada visual só pôde ser
verificada por compilação. Na primeira abertura no Unity 6 é esperado encontrar ajustes que só aparecem
rodando (materiais, texto, toque). Veja "Limitações conhecidas".

## Como abrir e jogar

1. Instale o **Unity 6 (6000.0 LTS)** pelo Unity Hub, com os módulos *Android Build Support* e/ou *iOS Build Support*.
2. No Unity Hub: **Add → Add project from disk** e escolha a pasta deste repositório.
3. Na primeira abertura o Unity baixa os pacotes e importa os arquivos `.meta` versionados. Em seguida o script
   `OpwnWorld/Configurar projeto` roda sozinho: cria a cena `Assets/Scenes/Main.unity`, os assets
   do URP e ajusta as configurações do player (retrato). Se não rodar, use o menu **OpwnWorld → Configurar projeto**.
4. Abra a cena `Main` e aperte **Play**. Use a aba *Game* em proporção de retrato (por exemplo 1080×1920).

Controles: toque (ou clique) no chão para andar; toque numa pessoa, objeto ou lugar para interagir; pinça
(ou roda do mouse) para o zoom. Os cinco atalhos de baixo abrem Personagem, Celular, Mapa, Agenda e Avançar tempo.

### Gerar para Android

*File → Build Profiles → Android → Switch Platform → Build*. A cena `Main` já entra na lista de cenas pelo
script de configuração.

O mesmo script deixa o build do Android como um celular fraco precisa: código compilado antes (IL2CPP) para
64 bits (ARM64) e para aparelhos antigos de 32 bits (ARMv7), coletor de lixo incremental e renderização em
thread própria. Ele só troca o que estiver numa opção mais lenta. `Assets/link.xml` impede que a remoção de
código não usado apague o que o jogo acessa por reflexão (os dados da simulação e os ajustes de qualidade do
URP). Nada disso foi testado: nenhum build foi gerado ainda.

## Comandos (fora do Unity)

Requer o **.NET SDK 8**. Tudo roda a partir da raiz do repositório.

Testes da simulação:

```bash
dotnet test tools/SimTests/SimTests.csproj
```

Viver uma vida inteira em linha de comando (semente e idade final), útil para balanceamento:

```bash
dotnet run --project tools/SimRunner 2026 40
```

Compilar a camada Unity contra DLLs de referência (veja `tools/UnityCompileCheck/README.md` para baixá-las):

```bash
dotnet build tools/UnityCompileCheck -p:UnityRefs=/caminho/para/unityrefs
```

Dentro do Unity os mesmos testes aparecem em *Window → General → Test Runner → EditMode*.

Regerar os mapas das quatro cidades (`world.json` e a parte gerada de `places.json`) e os eventos de rua
(`street.json`) a partir dos scripts que os descrevem:

```bash
python3 tools/WorldGen/city.py Assets/OpwnWorld/Resources/Content/world.json Assets/OpwnWorld/Resources/Content/places.json
```

```bash
python3 tools/WorldGen/street_gen.py Assets/OpwnWorld/Resources/Content/street.json
```

Prévia 3D sem Unity (roda os construtores reais do jogo contra um `UnityEngine` falso, exporta a cena e tira
capturas com three.js; requer também Node.js e `npm install` em `tools/Preview3D`):

```bash
dotnet run --project tools/SceneExport -- tools/Preview3D/out
```

```bash
node tools/Preview3D/build.mjs
```

```bash
node tools/Preview3D/shots.mjs tools/Preview3D/out/shots
```

Para revisar só os personagens (18 retratos de corpo, rosto e perfil, em cerca de 15 s):

```bash
cd tools/SceneExport && CAST_ONLY=1 dotnet run -c Release -- ../Preview3D/out/cast
```

```bash
cd tools/Preview3D && BASE=cast node shots.mjs out r_
```

Para ver a casa do jogador mobiliada pelas regras do jogo, com uma peça "na mão" sobre um lugar livre:

```bash
cd tools/SceneExport && FURNISH=1 INTERIORS=home_player dotnet run -c Release -- ../Preview3D/out/scene
```

Para exportar só um trecho do mapa (nome, centro `x,z` e raio em metros; `@praia` escolhe Coral Bay, `@neve`
Silverpine e `@campo` Willow Creek; sem ele é Northvale) e fotografá-lo, com uma entrada correspondente em `tools/Preview3D/shots.mjs`:

```bash
cd tools/SceneExport && SPOTS="pier@praia:205,22,45;parque:300,150,40" dotnet run -c Release -- ../Preview3D/out/scene
```

Para testar o trânsito sem abrir o jogo (10 minutos simulados por bairro; imprime carros, curvas, menor distância
entre carros e filas presas):

```bash
cd tools/SceneExport && TRAFFIC_SIM=1 dotnet run -c Release -- ../Preview3D/out/scene
```

A prévia mostra a geometria, as cores e as texturas geradas pelo código do jogo, mas a iluminação é a do
three.js, não a do URP. Serve para revisar formas e proporções, não o resultado final de render.

### Qualidade gráfica, mundo por pedaços e painel de desempenho

O mundo é construído em pedaços de 28 x 28 m e só existe em 3D perto da câmera: os pedaços próximos são montados
aos poucos (alguns milissegundos por quadro), os distantes são destruídos com suas malhas. Pessoas, carros e o
balanço das árvores também só existem/animam perto do jogador. O interior de um prédio só é montado na primeira
vez que ele é aberto.

Há três níveis de qualidade, escolhidos sozinhos na abertura pela memória, processador e GPU do aparelho (e
salvos se o jogador escolher outro): **Baixa** (sem sombras nem MSAA, 30 fps, escala de render 0,8, cores lisas sem
texturas de superfície, sem tufos de grama, raio do mundo menor, personagens simplificados, zoom máximo menor),
**Média** e **Alta** (o visual completo). O painel de desempenho fica desligado; abre com **três dedos na tela** (ou
F3 no teclado) e mostra FPS, tempo de quadro, draw calls, triângulos e memória (quando o build expõe esses
contadores), o nível atual e um botão para trocar de nível. É a única fonte de números reais de um aparelho.

Além disso, os níveis Média e Baixa usam versões mais leves dos mesmos modelos: sebes, arbustos e copas de árvore
com menos folhas soltas na Média; as árvores simplificadas na Baixa, onde nada balança e por isso a vegetação se
funde nas malhas de cada pedaço (uma chamada de desenho por material, não por planta). O relevo dos telhados
(telhas em meia-cana, costuras do metal) só existe na Alta.

Um pedaço do mundo é construído em passos pequenos, alguns por quadro: o chão e a fusão do chão, cada prédio e
cada fusão das suas malhas (paredes, detalhes, telhado, casca), os objetos de doze em doze e a fusão deles. Na
qualidade Baixa, medido num servidor e sem o Unity, o passo típico leva 0,5 ms e o mais longo de 8 a 13 ms (antes
da divisão eram 2,5 ms e de 10 a 30 ms); o custo real num celular nunca foi medido.

Durante o jogo, um regulador (`FrameGovernor`) observa o tempo real de cada quadro. Se três janelas seguidas de
2,5 s ficarem mais de 22% acima da meta (30 ou 60 fps), o jogo alivia um degrau: na Alta, primeiro 30 fps, depois
resolução e sombras menores, depois o nível Média; na Média, resolução e sombras, depois a Baixa; na Baixa,
resolução 70% e menos gente na rua, por fim resolução 60% e um raio de mundo menor. Engasgos isolados e quadros
longos (carregar um lugar, voltar do segundo plano) não contam, e nada acontece nos primeiros segundos. O jogo
nunca sobe de volta sozinho: o nível a que chegou fica salvo para a próxima abertura, e "Automática" no painel
volta a julgar o aparelho do zero. Se o jogador escolheu um nível, o regulador só mexe em resolução e sombras
dentro dele. O painel mostra "aliviada Nx". A lógica tem testes (`FrameGovernorTests`); nunca rodou num aparelho.

Para medir cada nível sem o Unity, a exportação aceita `QUALITY=low|medium|high` (padrão: high). `CHUNKS=1` lista os
triângulos de cada pedaço e `BREAKDOWN=1` os soma por tipo de objeto (com `NOCOMBINE=1`, peça por peça); as cenas
`*_perto` são o que um celular mantém ao redor do ponto inicial no nível escolhido. `STEPS=1` (com `SPOTS`) mede quanto dura cada
passo da construção dos pedaços ao redor de um ponto, na primeira vez e de novo:

```bash
cd tools/SceneExport && QUALITY=low CHUNKS=1 dotnet run -c Release -- ../Preview3D/out/scene
```

## Dependências

| Dependência | Versão | Para quê |
|---|---|---|
| Unity | 6000.0 LTS | Motor |
| `com.unity.render-pipelines.universal` | 17.0.3 | URP |
| `com.unity.ugui` | 2.0.0 | Interface |
| `com.unity.test-framework` | 1.4.5 | Testes no editor |
| .NET SDK | 8.0 | Só para os projetos de `tools/` |
| NUnit | 3.14 | Testes fora do Unity |

Nenhuma API paga, nenhum serviço online, nenhum asset de terceiros.

## Estrutura

```
Assets/OpwnWorld/
  Simulation/        Regras e estado do jogo, C# puro (sem UnityEngine)
  Resources/Content/ Conteúdo em JSON
  Game/              Camada Unity: mundo 3D, câmera, toque, interface, save em arquivo
  Editor/            Configuração automática do projeto
  Tests/EditMode/    Testes NUnit da simulação
Docs/                Arquitetura e roadmap
tools/               Projetos .NET para testar e compilar fora do Unity
```

## Como o tempo passa

- **Um ano tem 28 dias:** quatro estações (Primavera, Verão, Outono, Inverno) de sete dias cada. Cada estação é
  uma semana, de segunda a domingo; o aniversário chega a cada 28 dias. Uma vida dos 6 aos 80 anos tem uns 2.000 dias.
- **Todo dia conta.** Dormir passa uma noite e só. "Avançar o tempo" pula trechos quando você quiser.
- **Dinheiro por semana:** salário, aluguel, contas, mesada, cursos, aposentadoria, juros e lucro das empresas caem
  uma vez por semana, na segunda-feira que abre a estação. Os preços do dia a dia (lanche, mercado, ônibus,
  academia) são os mesmos de sempre.
- **A vida anda mais rápido por dia:** aprender, a escola, a carreira, o envelhecimento e a vida dos vizinhos
  rendem 12 vezes mais por dia que num ano de 336 dias, para que cada idade chegue com o mesmo nível.
- **O corpo não mudou:** fome, sono, higiene, humor e estresse por hora; a duração das atividades; o horário das
  lojas; a arrumação da casa, que se desgasta dia a dia.
- Detalhes em `Docs/ARQUITETURA.md` (seção 4) e `Docs/ROTINAS.md`.

## O que já dá para fazer no jogo

- Andar por toque por uma cidade inteira num mapa só (Northvale, 640 x 656 m, dez bairros: Riverside, Centro,
  Maple Grove, Golden Hills, Foundry Row, Blackwater, Lakeside, Oldtown, Hillcrest e Northfield): dá para ir a pé de
  casa até o escritório; o ônibus urbano só encurta a caminhada. Cada bairro tem a arquitetura da sua classe social,
  as casas têm cômodos e há parques, praças, quadras, lago, fábricas, aeroporto, rodoviária e presídio
- Viajar para **Coral Bay**, a cidade de praia (410 x 352 m; orla Seafront, vila de pescadores Harbor Village, bairro
  nobre Palm Heights e Bayport): de ônibus de viagem pela rodoviária (2 h 30), de avião pelo aeroporto (50 min, bem
  mais caro) ou pela estrada com o seu veículo. Lá há mar, areia, dois píeres com farol e marina, quiosques,
  salva-vidas e vôlei de praia; dá para tomar banho de mar, tomar sol e pescar. A arquitetura é outra: casas
  caiadas de telha de barro com portas e janelas coloridas na vila, prédios brancos com sacadas na orla. Quem mora
  em cada cidade trabalha e passeia na própria cidade
- Viajar de ônibus de viagem para duas cidades pequenas, cada uma com a sua arquitetura: **Silverpine**, na neve
  (330 x 218 m; chalés de base de pedra e madeira escura, cabanas de tora, telhados íngremes cobertos de neve,
  pista de esqui com teleférico, lago congelado para patinar, bosque de pinheiros e montanhas ao fundo), e
  **Willow Creek**, no interior (330 x 228 m; casas de tábua com varanda, lojas de fachada alta com calçada de
  madeira, celeiros vermelhos de telhado em mansarda, três fazendas com lavoura, trigo, pasto, silos e lago).
  Dá para esquiar, descer de trenó, patinar, colher frutas e ajudar na colheita; a fazenda emprega agricultores.
  Em Silverpine todo mundo anda de manga comprida e calça; a praça de Willow Creek tem barracas de feira. A base
  da pista e as fazendas têm ponto de ônibus.
  O lago congelado e o lago das fazendas têm margem irregular: no mapa, zonas do tipo `none` devolvem ao chão
  comum as células que a margem tira do retângulo do lago (`lake` em `tools/WorldGen/city.py`).
  Não há aeroporto nem escola nelas. Um emprego só pode ser assumido na cidade onde se mora: as vagas das outras
  cidades aparecem com o aviso de que é preciso se mudar (alugando uma casa lá)
- Crime e polícia (a partir dos 18 anos): furtos, arrombamento, assalto e golpes virtuais com chance de dar certo,
  rastros que a polícia investiga e formas de apagá-los; contrabando; a gangue de Blackwater, com seis
  degraus de hierarquia (de Olheiro a Chefe) e serviços próprios; investigação, multa e presídio (de 2 a 28 dias). Ficha
  suja fecha algumas profissões. Tudo é regra de jogo abstrata, sem técnicas reais
- Fábricas: trabalhar na linha ou no almoxarifado e, sendo dono, criar produtos, definir padrão e preço e vendê-los
- Dormir, comer, tomar banho, estudar, brincar, descansar; cada ação consome tempo de calendário
- Ir à escola, fazer provas, passar de ano, concluir a escola secundária, fazer cursos e universidade
- Conversar, fazer amigos, namorar, casar
- Formar família (app **Família** no celular): convidar o(a) parceiro(a) para morar junto, casar (o cônjuge se muda
  para a sua casa), tentar ter um filho (a gravidez dura 21 dias, três quartos do ano), adotar, cuidar e brincar com
  os filhos e ajudar na lição; filhos adultos com emprego saem de casa. O orçamento da casa é compartilhado: cada
  adulto mantém a própria conta e paga a sua parte das despesas (proporcional à renda, meio a meio, você paga tudo
  ou tudo em comum); crianças têm custo semanal próprio (creche, material, roupas)
- Entrar no programa de aprendiz, conseguir emprego, ser promovido, pedir aumento, ser demitido
- Receber mesada e salário, ajudar em casa, poupar, alugar a própria moradia, comprar um estabelecimento
- Administrar a empresa que você comprou (app **Empresas**): ver receita, custos, lucro e caixa da semana; contratar
  entre os candidatos disponíveis, promover, dar bônus e demitir (com rescisão); escolher a política salarial (pagar
  mais melhora o desempenho, pagar menos faz gente pedir demissão), o nível de divulgação, quanto do lucro é
  distribuído, abrir vagas extras, reformar, colocar e retirar dinheiro do caixa e vender o negócio. Equipe
  incompleta vende menos; equipe bem paga eleva a qualidade
- Mobiliar a casa (app **Casa e móveis**): comprar 35 móveis na loja (entrega em casa), posicionar cada um na grade
  do chão, mover, girar, guardar e revender. No modo **Arrumar a casa** você toca num móvel para pegá-lo e no chão
  para escolher o lugar: o piso fica verde ou vermelho e o jogo explica por que não cabe (parede, outro móvel,
  entrada bloqueada, passagem fechada). Os móveis que vieram com a casa também podem mudar de lugar ou ser guardados
  (menos cama, fogão, geladeira e banheiro). Cada peça é um objeto de verdade: ocupa espaço, dá conforto (com retorno
  decrescente para peças repetidas) e traz as atividades do seu tipo para dentro de casa (banheira, esteira,
  computador, tapete de ioga...). Na mudança de casa os móveis vão junto
- Ter veículos (app **Transporte**): tirar a habilitação na autoescola (4 aulas, a partir dos 16), comprar bicicleta,
  scooter ou carro na concessionária, abastecer, fazer revisão, revender; o veículo ativo encurta o trajeto entre
  bairros e para o trabalho, gasta combustível, desgasta e pode quebrar se ficar sem manutenção
- Trânsito nas ruas: carros circulam pelas faixas, viram nas esquinas, dão preferência nos cruzamentos, param para
  pedestres e ficam mais numerosos nos horários de pico; os carros estacionados ficam junto ao meio-fio
- Montar a rotina semanal e avançar até o fim do dia, até amanhã, uma semana (estação), um ano, até o aniversário ou até algo importante, com resumo
- Responder a eventos com decisões que mudam atributos, dinheiro e relações
- Usar o celular (banco, mensagens, empregos, educação, saúde, notícias, agenda, social, imóveis, empresas, família, transporte, casa e móveis)
- Envelhecer (o boneco muda), pedir aposentadoria a partir dos 60 (app Empregos; aos 75 a empresa aposenta você) e morrer; salvar e continuar
- 107 profissões com ramos de carreira, turnos e trabalhos avulsos; 61 cursos; chefes com jeito próprio, negociação de
  salário, dias de trabalho em casa e estágio
- 382 atividades e 250 eventos com decisões, marcas que ficam para a vida e consequências que voltam anos depois
- Infância com mesada negociada, castigo, popularidade, turmas e clubes; banco com score, empréstimo, financiamento,
  imóveis e testamento
- Noivado, casamento com festa, divórcio com partilha, animais de estimação, árvore da família e a opção de continuar
  a partida como filho, neto ou bisneto
- Futebol, basquete e vôlei com ligas de seis times, tabela, semifinais e final todo ano; dá para entrar num time,
  treinar, decidir os lances das partidas, virar profissional ou só torcer ([Docs/ESPORTES.md](Docs/ESPORTES.md))
- Três partidos, eleições em que cada morador vota e uma carreira de conselheiro a presidente, com campanha, debates,
  projetos de lei que mudam impostos, polícia e escolas, promessas cobradas e escândalos ([Docs/POLITICA.md](Docs/POLITICA.md))
- Treinador e empresário de atletas: comissão técnica, foco da semana, escalação, lances à beira do campo, diretoria,
  carteira de clientes, contratos e transferências; quatro estádios no mapa ([Docs/ESPORTES.md](Docs/ESPORTES.md))
- Carreira musical: instrumentos e canto, canções, shows da praça ao estádio, fãs, banda, gravadoras, discos e parada
  ([Docs/MUSICA.md](Docs/MUSICA.md))
- Computador em casa: trabalhos online, invasões como quebra-cabeça e mercado anônimo ([Docs/COMPUTADOR.md](Docs/COMPUTADOR.md))
- Assaltos planejados (joalheria, agência, Banco Central), troca de tiros e fuga, decididos escolha a escolha
  ([Docs/ASSALTOS.md](Docs/ASSALTOS.md)); venda na rua ([Docs/TRAFICO.md](Docs/TRAFICO.md))
- Prisão semana a semana: rotinas, gangue, brigas, suborno, fuga, rebelião e visitas ([Docs/PRISAO.md](Docs/PRISAO.md))
- Cinco outros países, câmbio, Banco Central com reuniões, preços de comida, combustível, energia e importados,
  notícias que disparam outras notícias e uma bolsa com doze empresas ([Docs/ECONOMIA.md](Docs/ECONOMIA.md))
- Policial por fora: armas desviadas, influência, proteção, inquérito ([Docs/POLICIA.md](Docs/POLICIA.md))
- O dono define os preços do negócio e reajusta pela inflação; salário e aluguel do jogador têm reajuste anual
  ([Docs/PRECOS.md](Docs/PRECOS.md))
- O que ainda não tem animação nem visual, item por item: [Docs/ANIMACOES.md](Docs/ANIMACOES.md)
- Estado do checklist de simulação: [Docs/CHECKLIST.md](Docs/CHECKLIST.md)
- Diálogos por assunto com os moradores (132 assuntos, 871 falas), que variam com idade, relação e humor
- Moradores com rotina própria: trabalham, estudam, fazem compras, convivem entre si
- Visual procedural detalhado: casas com telhado, janelas e varanda; árvores, postes, praça, fonte e parquinho;
  personagens com corpo contínuo (malha única com esqueleto de 13 ossos), mãos com dedos, rosto esculpido,
  cabelo modelado e roupas (a calça é uma peça só da cintura a cada perna); janelas e postes acendem à noite
- Cidades habitadas: cerca de 970 moradores de todas as idades nas quatro cidades (uns 530 em Northvale, 180 em
  Coral Bay, 140 em Silverpine e 100 em Willow Creek); toda casa de família tem duas pessoas ou mais e
  toda empresa tem ao menos um funcionário, do primeiro dia em diante. Uma vez por semana, casa que esvaziou
  recebe uma família, quem ficou sozinho recebe um parente e empresa sem ninguém contrata (as economias de quem
  chega vêm de fora, sem criar dinheiro). O teto é de 1.400 moradores (`NpcSystem.MaxPopulation`)

NPCs com iniciativa: quem gosta do personagem não espera ser tocado. Amigos, família e paqueras mandam convites pelo celular (sair, visitar, pedir uma mão, encontro), com lugar, dia e janela de horário; o convite aparece em **Mensagens** e pode ser aceito ou recusado ali ou pessoalmente. Um convite aceito é um compromisso de verdade: o NPC muda o próprio dia para estar lá, espera, e lembra se você faltou (faltar pesa bem mais do que recusar a tempo; ignorar fica no meio). Quem recebeu ajuda fica devendo um favor e aparece numa semana ruim (mensagem de apoio ou compras pagas do próprio bolso). Depois de dois bons encontros, é o NPC quem pede em namoro. Com a agenda rodando sozinha (avançar tempo, pulos), o personagem responde e comparece por conta própria. Na rua, até duas pessoas por dia vêm cumprimentar.

## Limitações conhecidas

- **Não foi executado no Unity Editor.** A camada visual compila, mas não foi vista rodando.
- A verificação de compilação usa DLLs do Unity 2021.3/2020.3; o projeto mira o Unity 6. APIs estáveis foram
  preferidas, mas pode haver avisos ou pequenos ajustes na primeira abertura.
- O projeto usa o Input clássico do Unity (`Input.touches`, `Input.mousePosition`). Se o editor estiver com
  *Active Input Handling* em "Input System Package (New)", troque para "Both" ou "Input Manager (Old)" em
  *Project Settings → Player*.
- A configuração do URP é feita por reflexão no script de editor e nunca foi executada. Se falhar, o script
  avisa no Console e o jogo usa o pipeline padrão.
- Inclua o arquivo `.meta` de cada novo recurso e pasta no Git. Confira os identificadores com `python3 tools/check_unity_assets.py`.
- As quatro cidades, a viagem entre elas, o mar, a tela de diálogo, as luzes noturnas, as torres translúcidas, os
  eventos de rua e as telas de crime nunca foram vistos rodando no Unity, só na prévia fora dele (ou nos testes).
- O mundo só existe em 3D perto da câmera. Nos três trechos de referência (um bairro arborizado de Northvale, as
  cabanas de Silverpine e os sítios de Willow Creek) a exportação fora do Unity conta de 615 mil a 790 mil
  triângulos na qualidade Alta, de 440 mil a 470 mil na Média e cerca de 200 mil a 220 mil na Baixa (com 370 a
  620 objetos desenhados; na Baixa, carro, poste e canteiro têm um modelo próprio, mais leve: o carro caiu de
  3.644 para 1.460 triângulos). São contagens da exportação, não medições de quadros por segundo: o desempenho em
  celular nunca foi medido.
- Com cerca de 970 moradores, um dia comum de jogo custa de 2 a 4 ms de simulação e o dia que abre a estação
  (acerto semanal e um trimestre da vida dos moradores) de 20 a 30 ms, com picos de até 85 ms; o save tem 1,3 MB
  numa vida nova e 4,6 MB depois de 60 anos de jogo (o tamanho tem teto: histórico, extrato e lembranças são
  limitados por pessoa). Tudo medido num servidor, não num celular. As 438 empresas têm 1.646 vagas para uns 550 a 600 empregados, então a maioria funciona com
  equipe reduzida. Na tela aparecem no máximo 12, 22 ou 36 moradores de uma vez (qualidade
  Baixa, Média ou Alta; conhecidos do personagem sempre aparecem); esse limite nunca foi visto no Unity.
- Prédios de apartamentos contam como uma casa só, e as casas para alugar ficam vazias até o jogador alugar.
- Cada personagem tem cerca de 14 mil triângulos no detalhe máximo (zoom próximo), 8 mil no zoom normal e
  2,6 mil com a câmera afastada; a troca segue o zoom (`NpcVisualManager.UpdateDetail`) e, como o resto da
  camada visual, só foi vista na prévia fora do Unity. A pele da malha (`SkinnedMeshRenderer`) também nunca
  rodou no Unity. No nível mais barato a prévia acusa de 14 a 16 triângulos invertidos na cabeça.
- A IA dos moradores não tem testes próprios e deixou a simulação de uma vida inteira cerca de 3x mais lenta;
  o salvamento do novo estado dos moradores não foi testado.
- Poses e roupas por profissão existem no código, mas só os eventos de rua usam poses; os moradores ainda
  não sentam, comem nem trabalham em pose.
- Não há som. A animação é procedural (caminhar, acenar, sentar etc. calculados em código), sem clipes
  feitos por animador.
- O balanceamento foi ajustado com vidas simuladas automaticamente, não com partidas reais.
- Leitura e gravação de dados: os arquivos de conteúdo (2,8 MB, lidos a cada abertura) e o save são lidos direto
  para os objetos do jogo, sem a árvore intermediária de antes: ler todo o conteúdo caiu de 59 para 38 ms e de 47
  para 19 MB de memória temporária; abrir um save de 3 MB, de 45 para 31 ms e de 36 para 17 MB. A tela inicial lê
  só o cabeçalho do save (de 47 para 8 ms, sem memória temporária). Transformar a vida em texto continua custando
  de 18 a 32 ms (melhorou uns 10%), então o save de cada dia espera um momento em que a pausa não aparece (fim de
  uma atividade ou personagem parado) e o arquivo é gravado em outra thread; sair do jogo grava na hora. Números
  de servidor, no .NET 8: num celular com IL2CPP os tempos são outros e nunca foram medidos. O formato do save
  não mudou (comparado byte a byte com o gravador anterior em vidas de 0, 2 e 10 anos).
- Um único slot de save.

## Próximos passos

1. Abrir no Unity 6, apertar Play e corrigir o que aparecer (primeiro item em aberto do roadmap).
2. Gerar um build Android e testar toque, desempenho e área segura num aparelho real.
3. Seguir o [roadmap](Docs/ROADMAP.md): polimento, animações e personagens, mais profissões.
