# OpwnWorld — Arquitetura técnica

Simulador de vida 3D para celular (retrato), single-player e offline. Este documento descreve como o
protótipo está organizado, por que foi organizado assim e onde mexer para evoluir cada parte.

## 1. Visão geral

O projeto tem duas camadas com uma fronteira rígida entre elas:

| Camada | Pasta | Assembly | Depende do Unity? |
|---|---|---|---|
| **Simulação** (regras e estado) | `Assets/OpwnWorld/Simulation` | `OpwnWorld.Simulation` (`noEngineReferences: true`) | Não |
| **Jogo** (mundo 3D, câmera, toque, interface, arquivos) | `Assets/OpwnWorld/Game` | `OpwnWorld.Game` | Sim |

Toda a regra do jogo (tempo, economia, carreira, escola, relações, eventos, rotina, salvamento) vive na
camada de simulação, em C# puro. A camada de jogo só **mostra** o estado e **encaminha** os toques do
jogador. Consequências práticas:

- a simulação roda e é testada fora do Unity (`dotnet test`, `tools/SimRunner`);
- avançar dez anos de vida não depende de animação, física nem de `Time.timeScale` (que nunca é alterado);
- trocar a apresentação (outro estilo visual, outra interface) não toca nas regras.

```
 toque ─► InputRouter ─► InteractionController ─► Simulation.interactions (opções)
                                   │                       │
                                   ▼                       ▼
                         PlayerController           InteractionOption.execute()
                         (caminha até o alvo)               │
                                                            ▼
                                             sistemas da simulação alteram GameState
                                                            │
        HUD / telas ◄── GameUI ◄── GameController.AfterTimeChanged() ◄──┘
```

## 2. Conteúdo orientado a dados

Todo o conteúdo fica em JSON em `Assets/OpwnWorld/Resources/Content/` e é carregado por
`ContentDatabase.Load`, que também valida as referências cruzadas (profissão inexistente, lugar sem tipo...).

| Arquivo | O que define |
|---|---|
| `activities.json` | Atividades (dormir, estudar, brincar...): duração, efeito por hora nas necessidades, ganhos, onde podem ser feitas |
| `places.json` | Tipos de estabelecimento (vagas, o que vendem, horário, receita) e os lugares da cidade |
| `professions.json` | 15 profissões: requisitos, níveis, salários, habilidade principal, pesos de atributos |
| `courses.json` | Cursos superiores, cursos curtos e EJA |
| `items.json` | Itens e melhorias da casa |
| `events.json` | Eventos de vida, de trabalho e de gestão, com condições, escolhas e efeitos |
| `apps.json` | Aplicativos do celular e quando são liberados |
| `population.json` | Famílias iniciais e listas de nomes |
| `economy.json` | Parâmetros da economia (custo de vida, impostos, mesada, padrão de vida) |
| `world.json` | Mapa do bairro: zonas, prédios, portas, móveis e objetos de cenário |

Criar uma profissão nova, um evento novo ou um estabelecimento novo é editar JSON; não exige código.

**Por que JSON e não ScriptableObjects?** A especificação pede "ScriptableObjects ou equivalente". JSON foi
escolhido porque (a) a simulação precisa ler o conteúdo fora do Unity para ser testada, (b) é fácil de
revisar em diff e de editar por qualquer ferramenta. A serialização usa um leitor próprio
(`Core/Json.cs`), sem dependências.

## 3. Módulos da simulação

`Core/Simulation.cs` é a raiz de composição: cria os sistemas e guarda o `GameState`. Não é um
"GameManager" — não contém regras, só liga as partes.

| Módulo | Arquivos | Responsabilidade |
|---|---|---|
| Core | `Simulation`, `GameState`, `Json`, `Rng` | Composição, estado serializável, JSON, aleatoriedade determinística |
| Time | `GameCalendar`, `TimeSystem` | Calendário de ano curto (4 estações de 7 dias), relógio e a virada de dia/estação/ano |
| Character | `CharacterState`, `CharacterPages` | Atributos, necessidades, aparência, histórico; página do personagem |
| Health | `NeedsSystem` | Fome, energia, higiene, estresse, bem-estar, saúde e envelhecimento |
| Economy | `EconomySystem` | Contas, transferências, ciclo macroeconômico, contas da casa, orçamento pessoal |
| Business | `BusinessSystem` | Receita, folha, fornecedores, lucro, compra de estabelecimentos |
| Career | `CareerSystem` | Motor genérico de profissões: vagas, entrevista, turnos, avaliação, promoção, demissão |
| Education | `EducationSystem` | Escola básica, provas, aprovação, exame de admissão, cursos |
| Relationships | `RelationshipSystem` | Afinidade, tipos de vínculo, ações sociais, namoro e casamento |
| NPC | `WorldGenerator`, `NpcSystem` | Geração da população e vida abstrata dos vizinhos (por estação) (emprego, formatura, casal, filhos, aposentadoria, morte) e chegada de novos moradores quando a população encolhe |
| Events | `EventSystem`, `Effects` | Sorteio de eventos pelo contexto do jogador; vocabulário de condições e efeitos |
| Interaction | `InteractionSystem`, `ActivitySystem`, `InteractionTypes` | Opções contextuais de lugares, pessoas e objetos |
| Inventory | `InventorySystem` | Compras, itens, melhorias da casa |
| Routine | `RoutineSystem`, `LifeSkipper` | Rotina semanal automática e avanço de vida |
| Smartphone | `PhoneSystem` | Aplicativos do celular como páginas de dados |
| World | `WorldMap`, `HousingSystem` | Mapa lógico (portas, móveis, quem está onde) e moradia |
| Navigation | `NavGrid` | A* em grade com custos (calçada mais barata que rua) |
| SaveSystem | `SaveSystem` | Serialização do estado, versão do save, resumo do slot |
| UI | `UiPage` | Modelo de página (cabeçalho, linha, botão) independente de motor |
| Household | `HouseholdSystem`, `UpkeepState`, `ActivityCategories` | Manutenção do lar: oito medidores (limpeza, roupa, louça, lixo, suprimentos, papéis, reparos, plantas e bichos), consequências do descuido, piloto automático das tarefas e pacotes de rotina. Catálogo completo em `Docs/ROTINAS.md` |

### Separação pedida na especificação

- **Estado:** classes `*State` em `Core/GameState.cs` e `Character/CharacterState.cs` — só campos públicos.
- **Regras:** classes `*System` — não guardam estado próprio que precise ser salvo.
- **Conteúdo:** classes `*Def` em `Content/ContentDefs.cs`, preenchidas pelos JSON.
- **Visual:** `Assets/OpwnWorld/Game/World`, `Character`, `Core/IsoCameraRig`.
- **Interface:** `Assets/OpwnWorld/Game/UI`.

Todos os personagens, contas, famílias e empresas têm **ID persistente** (`chr_12`, `acc_4`, `biz_supermarket`).
Referências entre objetos são sempre por ID, o que mantém o save simples e estável.

## 4. Tempo

### Como o tempo passa (resumo para quem não programa)

- **Um ano tem 28 dias.** São quatro estações — Primavera, Verão, Outono e Inverno — de sete dias cada. Cada estação
  é exatamente uma semana, de segunda a domingo, e toda estação começa numa segunda-feira. O aniversário volta a cada
  28 dias. Uma vida dos 6 aos 80 anos tem cerca de 2.000 dias, e a ideia é que **cada dia seja jogado**.
- **Datas** aparecem como "Seg, dia 3 da Primavera de 2026". Não existe mês em nenhum texto do jogo: durações
  aparecem em dias, estações e anos ("2 anos e 1 estação").
- **Dormir passa uma noite e só.** "Avançar o tempo" continua existindo para pular trechos: até o fim do dia, amanhã,
  próxima semana (estação), próximo ano, até o meu aniversário e até algo importante.
- **Dinheiro recorrente cai uma vez por semana**, na segunda-feira que abre a estação: salário, aluguel, contas da
  casa, aposentadoria e bicos, mesada, curso, juros da poupança, receita e folha das empresas. Uma semana de salário é
  um quarto do antigo salário mensal, então o poder de compra no dia a dia é o mesmo: **os preços do dia a dia não
  mudaram** (lanche, mercado, academia, ônibus, roupas, custo das atividades).
- **Patrimônio que precisa caber numa vida foi dividido por 12** (uma vida tem 12 vezes menos dias): bens duráveis
  (bicicleta, celular, computador, móveis, reforma), preço de compra e caixa inicial das empresas, economias iniciais
  das famílias, heranças (que são o saldo de quem morre), metas de poupança e limites de dinheiro do código.
- **A vida anda 12 vezes mais rápido por dia** para que cada idade chegue com o mesmo nível de antes: aprender
  atributos e habilidades, a escola, a carreira (experiência, promoções, aumentos), cursos e faculdade (o conteúdo
  continua em meses; cada estação de aulas conta três meses), o envelhecimento e a mortalidade por ano, a vida dos
  vizinhos (empregos, namoros, casamentos, nascimentos, mudanças, mortes), seguidores e empresas.
- **O corpo não mudou:** fome, energia, higiene, humor e estresse por hora; a duração das atividades em minutos; o
  horário dos lugares; e o desgaste diário dos medidores da casa (as taxas e prazos da casa acompanham a cobrança
  semanal).
- **Escola:** o ano letivo é o ano do jogo, com 20 dias de aula (segunda a sexta das quatro estações, sem férias).
  Há uma prova na sexta-feira de cada estação e o boletim fecha o ano na sexta-feira do Inverno.
- **Eventos:** em média um a cada dois dias, nunca mais de uma decisão por dia. Os intervalos mínimos entre eventos
  da vida foram divididos por 12, então eventos anuais ou de uma fase da vida mantêm a chance por ano.

### Detalhes técnicos

- O relógio é um `long` de minutos desde o dia 1 da Primavera de 2026. O jogo começa nesse dia, às 06:30.
- `GameCalendar` guarda as constantes: `DaysPerSeason = 7`, `SeasonsPerYear = 4`, `DaysPerYear = 28`,
  `MonthsPerSeason = 3` (quanto uma estação avança o que o conteúdo mede em meses) e `LifePace = 12` (quanto um dia
  rende de aprendizado em relação a um dia do ano antigo de 336 dias). `PerSeason(p)` converte uma chance mensal em
  chance por estação.
- **Todo tempo passa por `TimeSystem.Advance(minutos, atividade)`**. Não existe outro caminho.
- Ações consomem tempo de calendário, não tempo real: dormir 8 h é uma animação curta e um salto do relógio.
- Enquanto o jogador só passeia, 1 segundo real = 1 minuto de jogo (controlado pelo `GameController`,
  usando `Time.unscaledDeltaTime`; `Time.timeScale` nunca é alterado).
- Vizinhos e carreira avançam por estação em três passos mensais (`NpcSystem.SeasonTick`, `CareerSystem.Payroll`),
  o que mantém as taxas por ano; o dinheiro desses passos se move uma vez só.
- O save tem versão 2. Um save da versão 1 (calendário de 336 dias) é recusado com uma mensagem, em vez de abrir com
  datas e valores errados.

Ordem da virada de dia: escola → trabalho → (se começou uma estação) macroeconomia → receita das empresas → folha de
pagamento → aposentadorias e bicos → contas das casas → orçamento pessoal → fechamento das empresas → juros da
poupança → curso → vida dos vizinhos → celular; depois relações (toda segunda-feira), aniversário, saúde e sorteio
de evento.

### Avançar a vida

`LifeSkipper` executa a rotina semanal dia a dia até o destino (fim do dia, amanhã, próxima semana, próximo ano,
próximo aniversário ou "até algo acontecer", com limite de um ano). Ele **para sozinho** quando um evento exige
decisão, e ao final entrega um resumo (dinheiro que entrou e saiu, mudanças de atributos, acontecimentos
importantes). A interface chama `Step` em fatias para mostrar progresso sem travar.

### Rede de proteção

O jogo não pune descuido com morte súbita. A rotina automática come, toma banho e dorme quando o corpo
precisa, mesmo que a agenda diga outra coisa; sem comida e sem dinheiro, o personagem recorre a um prato por
dia no restaurante popular; e antes dos 65 anos um colapso de saúde termina em internação, não em fim de
jogo. A morte acontece na velhice, com chance crescente a partir dos 70 anos.

## 5. Economia fechada

Dinheiro nunca é criado nem destruído depois do início do jogo: todo pagamento é uma
`EconomySystem.Transfer` entre contas (pessoas, famílias, empresas, tesouro e a conta "mundo", que
representa o resto da cidade). O `SimRunner` confere isso ao final de uma vida inteira
(`Dinheiro total na economia: ... diferença 0.00`).

- Salário sai do caixa da empresa; imposto vai para o tesouro; aposentadoria sai do tesouro.
- Compras do jogador e das famílias viram receita das lojas.
- Empresa que não consegue pagar a folha atrasa salário e demite.
- Preços e salários seguem um ciclo (expansão, estabilidade, recessão) com inflação, juros e desemprego.

## 6. Interações genéricas

Qualquer coisa tocável vira um `InteractionTarget` (lugar, pessoa ou objeto). O `InteractionSystem` pergunta a
cada provedor (`IInteractionProvider`) que opções ele tem para aquele alvo — escola, carreira, atividades,
loja, casa, social, transporte — e devolve uma lista de `InteractionOption` (rótulo, detalhe, se está
habilitada e por quê, ação ou sub-opções). A interface desenha a lista num painel inferior e some com ela
quando a interação termina.

Um estabelecimento novo ganha "Fazer compras", "Procurar emprego", "Trabalhar", "Administrar" e "Comprar
estabelecimento" automaticamente, a partir do seu tipo em `places.json`.

## 7. Camada Unity

Nada é montado à mão no editor: a cena contém só câmera e luz, e tudo é criado em código quando o jogo inicia
(`GameController`, via `RuntimeInitializeOnLoadMethod`). Não há prefabs nem assets binários.

| Arquivo | Papel |
|---|---|
| `Core/GameController` | Inicialização, novo jogo/continuar/salvar, relógio do passeio, execução de ações |
| `Core/IsoCameraRig` | Câmera ortográfica isométrica (50° de inclinação, 45° de giro), segue o jogador, zoom |
| `Core/PlayerController` | Avatar do jogador, corte de paredes/telhado ao entrar em prédios |
| `World/WorldBuilder` e afins | Gera o bairro em low-poly a partir de `world.json` |
| `Character/CharacterModel` | Boneco procedural cuja altura e proporção mudam com a idade |
| `NPC/NpcVisualManager` | Mostra os vizinhos que estão no mesmo lugar que o jogador |
| `Navigation/PathMover` | Caminha pelo caminho calculado pelo `NavGrid` |
| `Interaction/InputRouter` | Toque, arrasto e pinça (e mouse no editor) |
| `Interaction/InteractionController` | Tocar no chão anda; tocar em lugar/pessoa/objeto aproxima e abre opções |
| `UI/*` | HUD mínimo, painel contextual, celular, agenda, mapa, avanço de vida |
| `SaveSystem/FileSaveStorage` | Grava o save em `Application.persistentDataPath/saves` |
| `Editor/ProjectSetup` | Cria a cena e os assets de URP na primeira abertura do projeto |

Convenções do mundo: 1 célula = 1 m; a câmera olha para +x/+z, então só as faces sul e oeste dos prédios são
visíveis e as portas ficam nelas. Dentro de um prédio, paredes da frente baixam e o telhado some.

## 8. Decisões técnicas não especificadas

| Decisão | Motivo |
|---|---|
| Unity 6 (6000.0 LTS) + URP | LTS atual com suporte a Android e iOS |
| Simulação em C# puro, sem `UnityEngine` | Testável fora do editor; regras independentes de quadro e física |
| Ano curto: 4 estações de 7 dias | Cada dia é jogado; a estação é uma semana, então rotina, pagamento e escola se alinham |
| JSON em vez de ScriptableObjects | Conteúdo legível, versionável e carregável fora do Unity |
| Interface em uGUI criada por código | Sem prefabs para manter; uma única `PageView` desenha todas as páginas de dados |
| Configuração do URP por reflexão no script de editor | Não quebra a compilação se a API do URP mudar entre versões |
| Entrada pelo Input clássico (toque + mouse) | Funciona no editor e no aparelho sem pacote extra |
| Aleatoriedade com semente salva no estado | Mesma semente, mesma vida: testes reproduzíveis |
| Vizinhos distantes simulados de forma abstrata (por estação, em passos mensais) | Custo baixo; só quem está no mesmo lugar ganha corpo 3D |
| Outros bairros acessíveis pelo ponto de ônibus, fora do mapa | Mantém o MVP no bairro pobre sem bloquear carreira e faculdade |

## 9. Testes e verificação

| Verificação | Comando | O que prova |
|---|---|---|
| Testes da simulação (NUnit) | `dotnet test tools/SimTests/SimTests.csproj` | Regras: calendário (ano curto), necessidades, escola, economia, progressão, eventos, save |
| Partidas aleatórias (dentro dos testes) | `dotnet test tools/SimTests/SimTests.csproj --filter FullyQualifiedName~Fuzz` | Décadas de toques aleatórios em lugares, objetos, pessoas, celular, agenda e avanço de tempo sem exceção e com dinheiro conservado |
| Vida inteira em linha de comando | `dotnet run --project tools/SimRunner 2026 40` | Balanceamento (linhas `SNAP` aos 12, 18, 25, 40, 60 anos e na morte) e conservação de dinheiro |
| Compilação da camada Unity | `dotnet build tools/UnityCompileCheck` | O C# compila contra DLLs de referência do Unity (não substitui abrir no editor) |

Os mesmos testes aparecem no Test Runner do Unity (EditMode) pela pasta `Assets/OpwnWorld/Tests/EditMode`.
