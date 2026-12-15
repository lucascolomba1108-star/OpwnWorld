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
| Time | `GameCalendar`, `TimeSystem` | Calendário, relógio e a virada de dia/mês/ano |
| Character | `CharacterState`, `CharacterPages` | Atributos, necessidades, aparência, histórico; página do personagem |
| Health | `NeedsSystem` | Fome, energia, higiene, estresse, bem-estar, saúde e envelhecimento |
| Economy | `EconomySystem` | Contas, transferências, ciclo macroeconômico, contas da casa, orçamento pessoal |
| Business | `BusinessSystem` | Receita, folha, fornecedores, lucro, compra de estabelecimentos |
| Career | `CareerSystem` | Motor genérico de profissões: vagas, entrevista, turnos, avaliação, promoção, demissão |
| Education | `EducationSystem` | Escola básica, provas, aprovação, exame de admissão, cursos |
| Relationships | `RelationshipSystem` | Afinidade, tipos de vínculo, ações sociais, namoro e casamento |
| NPC | `WorldGenerator`, `NpcSystem` | Geração da população e vida abstrata dos vizinhos (emprego, formatura, casal, filhos, aposentadoria, morte) e chegada de novos moradores quando a população encolhe |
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

- O relógio é um `long` de minutos desde 01/jan/2026. O jogo começa em 01/fev/2026 às 06:30.
- **Calendário simplificado:** 12 meses de 28 dias (336 dias por ano), todo mês começa na segunda-feira.
  Isso torna a rotina semanal e o avanço por mês exatos e fáceis de entender.
- **Todo tempo passa por `TimeSystem.Advance(minutos, atividade)`**. Não existe outro caminho.
- Ações consomem tempo de calendário, não tempo real: dormir 8 h é uma animação curta e um salto do relógio.
- Enquanto o jogador só passeia, 1 segundo real = 1 minuto de jogo (controlado pelo `GameController`,
  usando `Time.unscaledDeltaTime`; `Time.timeScale` nunca é alterado).

Ordem da virada de dia: escola → trabalho → (se virou o mês) macroeconomia → receita das empresas → folha de
pagamento → aposentadorias e bicos → contas das casas → orçamento pessoal → fechamento das empresas → juros da
poupança → mensalidades → vida dos vizinhos → celular; depois relações (semanal), aniversário, saúde e sorteio
de evento.

### Avançar a vida

`LifeSkipper` executa a rotina semanal dia a dia até o destino (resto do dia, próximo dia, semana, mês, três
meses, ano, próximo aniversário ou "até algo acontecer", com limite máximo). Ele **para sozinho** quando um
evento exige decisão, e ao final entrega um resumo (dinheiro que entrou e saiu, mudanças de atributos,
acontecimentos importantes). A interface chama `Step` em fatias para mostrar progresso sem travar.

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
| Meses de 28 dias | Rotina semanal e avanço mensal exatos |
| JSON em vez de ScriptableObjects | Conteúdo legível, versionável e carregável fora do Unity |
| Interface em uGUI criada por código | Sem prefabs para manter; uma única `PageView` desenha todas as páginas de dados |
| Configuração do URP por reflexão no script de editor | Não quebra a compilação se a API do URP mudar entre versões |
| Entrada pelo Input clássico (toque + mouse) | Funciona no editor e no aparelho sem pacote extra |
| Aleatoriedade com semente salva no estado | Mesma semente, mesma vida: testes reproduzíveis |
| Vizinhos distantes simulados de forma abstrata (mensal) | Custo baixo; só quem está no mesmo lugar ganha corpo 3D |
| Outros bairros acessíveis pelo ponto de ônibus, fora do mapa | Mantém o MVP no bairro pobre sem bloquear carreira e faculdade |

## 9. Testes e verificação

| Verificação | Comando | O que prova |
|---|---|---|
| Testes da simulação (NUnit) | `dotnet test tools/SimTests/SimTests.csproj` | Regras: calendário, necessidades, escola, economia, progressão, save |
| Partidas aleatórias (dentro dos testes) | `dotnet test tools/SimTests/SimTests.csproj --filter FullyQualifiedName~Fuzz` | Décadas de toques aleatórios em lugares, objetos, pessoas, celular, agenda e avanço de tempo sem exceção e com dinheiro conservado |
| Vida inteira em linha de comando | `dotnet run --project tools/SimRunner 2026 40` | Balanceamento e conservação de dinheiro |
| Compilação da camada Unity | `dotnet build tools/UnityCompileCheck` | O C# compila contra DLLs de referência do Unity (não substitui abrir no editor) |

Os mesmos testes aparecem no Test Runner do Unity (EditMode) pela pasta `Assets/OpwnWorld/Tests/EditMode`.
