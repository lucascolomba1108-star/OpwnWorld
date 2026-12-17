# Checklist do OpwnWorld

Consulte a [lista consolidada de pendências](PENDENCIAS.md) para as prioridades atuais.

O [relatório P1 a P3](AUDITORIA-P123.md) separa os resultados da simulação, da prévia 3D e do teste em aparelho.
As tabelas históricas abaixo registram a evolução das regras desde a versão 0.7. Uma regra implementada
pode compartilhar uma animação com outras atividades. A aprovação visual no Android continua pendente.

## P0 — Profundidade da jogabilidade

| Item | Estado | Como ficou |
|---|---|---|
| Atividades | feito | 398 atividades no catálogo. |
| Eventos | feito | 437 definições, incluindo 205 eventos de vida com gestos escolhidos por ID. |
| Consequências a longo prazo | feito | 64 marcas da vida (pesam a cada estação ou somem com o tempo) e eventos que voltam dias ou anos depois. Qualidades do jogador decidem como um risco termina. |
| Autonomia dos NPCs | parcial | Sobre o que já existia (rotina e iniciativa): aniversários lembrados, indicações para emprego, presentes, convites conforme a popularidade, parentes que chamam para reuniões, amigos antigos que aparecem, concorrentes que reagem, cônjuge que vai embora se for deixado de lado. |
| Memórias, ressentimentos e preferências | feito | Cada NPC guarda lembranças com peso, mágoa que cresce e passa, e gostos (16 em `tastes.json`) que mudam como um presente ou um convite é recebido. |
| Balanceamento econômico | parcial | Imposto de renda progressivo; funcionários experientes rendem o que custam (nenhuma das 377 empresas privadas termina uma vida sem caixa, medido em três vidas); eventos param de se repetir. Em aberto: em valores nominais (os salários sobem de 50 a 70 vezes numa vida) o tesouro termina com muito mais dinheiro que as famílias, e o jogador termina bem mais rico que a família média. |
| Atividades repetitivas e opções sem consequência | feito | Testes barram escolha sem efeito, marca que nada muda e consequência que ninguém agenda; toda atividade é executada ao menos uma vez nos testes; eventos têm intervalo mínimo para não se repetirem. |

## P1 — Infância e adolescência

| Item | Estado | Como ficou |
|---|---|---|
| Mesada e negociação com os pais | feito | Pedido simples, por notas ou por tarefas; promessas cobradas depois; família em aperto recusa. |
| Festas escolares e excursões | feito | Eventos de escola com custo, permissão dos pais e consequências. |
| Grupos de amizade e popularidade | feito | Popularidade de 0 a 100 que anda toda semana; cinco turmas (atletas, estudiosos, artistas, populares, rebeldes). |
| Rivalidades e amizades de infância | feito | Rival de classe derruba a popularidade enquanto durar; amizades antigas voltam na vida adulta. |
| Campeonatos esportivos | feito | Clubes com temporada e final (9 em `clubs.json`); as escolhas antes da final contam. |
| Atividades extracurriculares | feito | Os mesmos clubes: treino, presença e marcas que ficam. |
| Castigos e conflitos familiares | feito | Castigo bloqueia saídas; dá para fugir e ser pego. |
| Exame, bolsas e intercâmbio | implementado | A bolsa e a Agenda permitem viajar para outra cidade. São sete dias com aulas na hospedagem e projeto de pesquisa. |
| Primeiro emprego e estágio | feito | Aprendiz a partir da idade mínima da profissão; estágio para quem cursa a formação exigida, efetivado com o diploma. |
| Personalidade influenciada pela criação | feito | Aos 6, 12 e 18 anos o jeito da casa e as escolhas deixam atributos e marcas. |

## P1 — Carreiras e dinheiro

| Item | Estado | Como ficou |
|---|---|---|
| 58 → 100 profissões | feito | 107 profissões, 61 cursos. |
| Entrevistas interativas | feito | Três perguntas por entrevista; a mesma resposta cai diferente conforme quem entrevista. |
| Chefes e colegas com personalidade | feito | Cinco jeitos de chefiar, tirados da personalidade de quem chefia; clima com a equipe; colega com mágoa atrapalha. |
| Promoções, demissões e negociação salarial | feito | Aumento por resultado, com proposta de fora (que pode ser aceita) ou no blefe; advertências e demissão conforme o chefe. |
| Trabalho remoto e freelancer | feito | 17 profissões de escritório e tecnologia combinam dias em casa; trabalho por conta própria já existia. |
| Empreendimentos com funcionários e concorrência | feito | Equipe, salários, vagas e reformas já existiam; agora há guerra de preços com três respostas possíveis. |
| Financiamentos, empréstimos e score | feito | Score de 0 a 1000, empréstimo pessoal, financiamento de imóvel, inadimplência com consequência. |
| Aluguéis, condomínio e despesas domésticas | feito | Aluguel e contas já existiam; imóvel próprio paga condomínio e imposto; imóvel alugado rende. |
| Mercado imobiliário dinâmico | feito | Valor dos imóveis sobe e desce com a economia e com a tendência do mercado. |
| Heranças e testamentos | feito | Testamento com partes por herdeiro; a casa da família não é vendida; empresas passam ao herdeiro adulto. |

## P2 — Celular

Só a parte de simulação dos aplicativos (o que cada tela mostra e faz); o desenho do celular não foi alterado.
Detalhes e números em `Docs/CELULAR.md`.

| Item | Estado | Como ficou |
|---|---|---|
| Conversas individuais e em grupos | feito | Uma conversa por contato, com o que dizer conforme a situação (desculpas, novidade, convite, desabafo) e resposta conforme a pessoa; quatro grupos (família, turma, trabalho, amigos) com mensagens que pedem resposta. |
| Rede social com publicações e comentários | feito | Feed montado com o que aconteceu de verdade na cidade; o jogador publica, curte e comenta; seguidores e popularidade respondem à qualidade; comentário maldoso fere a relação. |
| Aplicativo de delivery | feito | Restaurantes da cidade, preço maior e taxa, prazo pela distância, até três pedidos. |
| Aplicativo de transporte por corrida | feito | Cotação com adicional noturno e de pico; paga, avança o relógio e leva o jogador. |
| Compras online com prazo de entrega | feito | Preço menor e frete, despacho no dia seguinte, chegada em 2 a 4 dias, cancelamento com reembolso, atraso ocasional. |
| Notificações da cidade | feito | Central de avisos: economia, eventos de rua, vagas, contas na véspera, provas, finais de clube, aniversários e entregas. |
| Aplicativo de música | feito | Seis estilos ligados aos gostos, efeito por hora ouvida, assinatura por estação; gosto em comum ajuda nas conversas. |
| Galeria de fotos | feito | Momentos guardados sozinhos (aniversário, formatura, primeiro emprego, casamento, viagem) e fotos tiradas; dá para rever, enviar e publicar. |
| Agenda com compromissos reais | feito | Calendário de 14 dias com convites aceitos, provas, contas e lembretes do jogador. |

A revisão atual confirma 26 ícones distintos. Encontros permite a adultos conversar e convidar contatos elegíveis.

## P2 — Vida social e familiar

| Item | Estado | Como ficou |
|---|---|---|
| Casamentos e festas personalizáveis | feito | Noivado, quatro estilos de festa, lista de convidados, data, lua de mel, presentes e gente que fica de fora. |
| Divórcio e divisão de patrimônio | feito | Amigável ou na justiça, acordo pré-nupcial, parcelas do que ficou devendo, guarda e pensão. |
| Adoção e criação dos filhos | já existia | Adoção, gravidez, cuidados e orçamento da casa vêm da 0.7. |
| Animais de estimação | feito | Seis espécies; cuidado, custo, companhia, doença, fuga e luto. |
| Árvore genealógica | feito | No aplicativo Família, com os antepassados das gerações já jogadas. |
| Continuar pelos descendentes | feito | Filho, neto ou bisneto assume a partida na mesma cidade. |
| Fofocas e reputação social | feito | A fofoca nas conversas vem da 0.7. Agora quem guarda mágoa forte conta aos amigos (eles se afastam e a reputação cai), quem guarda boa lembrança fala bem, e um pedido de desculpas pode desfazer a mágoa. |
| Eventos familiares e encontros espontâneos | feito | Reuniões de família e encontros na rua chegam como decisões. |

## P3 — Qualidade técnica

| Item | Estado | Como ficou |
|---|---|---|
| Suíte completa | automatizada | O fluxo de integração executa os testes de simulação e as verificações de apresentação. A auditoria local executou uma seleção de testes. |
| Saves antigos | feito | Um save real da 0.7 fica guardado em `tools/SimTests/Fixtures` e precisa abrir, continuar e salvar de novo. |
| Vazamentos de memória | feito | O save crescia sem parar porque os mortos nunca saíam. Agora, uma vez por ano, quem morreu há mais de oito anos e não era ninguém para o jogador sai do registro. No ano 100: 2.201 → 1.123 pessoas, 1.425 → 815 contas, save de 5,4 MB → 3,9 MB. |
| Cálculos por frame | feito (revisão) | Nenhum sistema da simulação roda por frame: tudo acontece na virada do dia e da estação. Medido no servidor de testes, com cerca de 1.100 pessoas: dia comum 7 ms, virada de estação 23 ms (pico de 35 ms), salvar 97 ms, carregar 100 ms. Num celular esses números serão maiores; a virada de estação é o ponto a observar. |
| Simulação de 100 anos | feito | Cem anos pela mesma cidade, por quantas gerações forem precisas, sem erro e sem dinheiro criado ou perdido. |
| Inconsistências entre sistemas | feito | Corrigidas as encontradas: emprego mantido depois de mudar de cidade; ordem de dicionários diferente entre jogo contínuo e jogo carregado; casamento de save antigo sem registro; patrimônio calculado depois da morte. |

## Depois do checklist — esportes e campeonatos

| Item | Estado | Como ficou |
|---|---|---|
| Esportes com times | feito | Futebol, basquete e vôlei, seis times cada, com elencos de moradores de verdade e treinador. |
| Campeonatos | feito | Liga anual de todos contra todos, semifinais e final; tabela, campeões e notícia no celular. |
| Jogar | feito | Peneira, treino, titular ou reserva, lances decididos pelo jogador, lesões, contrato profissional, convite de time mais forte, títulos e marcas. |
| Torcer | feito | Time do coração por esporte e ingresso para assistir no dia. |

Detalhes em `Docs/ESPORTES.md`.

## Depois do checklist — política e oportunidades

| Item | Estado | Como ficou |
|---|---|---|
| Partidos | feito | Três partidos; começa-se frequentando as reuniões e sobe-se de posto até a indicação. |
| Votações | feito | Cada morador adulto vota em cada eleição; no mandato há um projeto por semana para votar, sancionar ou vetar. |
| Carreira política | feito | Conselheiro, prefeito, deputado, senador, ministro (por nomeação) e presidente, com requisitos de idade, reputação, feitos e prestígio no partido. |
| Reputação e feitos | feito | O nome pesa antes da campanha, e a campanha só rende na medida da credibilidade. |
| Consequências | feito | O que passa muda impostos, gasto público, polícia e escolas; promessas são cobradas; escândalos custam o mandato. |
| Oportunidades | feito | Mecanismo geral: preparo decide quais portas existem, sorte decide quando abrem, e dá para bater na porta. |

Carreiras de treinador, agente esportivo e músico, aulas, gravadoras e estádios constam nos itens 9 a 15.
Agenciamento musical e representação de atletas são atividades distintas.

## Lista de pedidos em andamento

Pedidos feitos depois do checklist original, com o estado de cada um.

| # | Pedido | Estado |
|---|---|---|
| 1 | Partidos para frequentar e subir até a candidatura | feito |
| 2 | Carreira política e votações | feito |
| 3 | Deputado, senador, presidente, ministro | feito |
| 4 | Eleição depender de reputação e feitos | feito |
| 5 | Oportunidades (sorte com preparação) | feito |
| 6 | Corrupção na política | feito |
| 7 | Redes sociais | já existia |
| 8 | Influencers | já existia |
| 9 | Carreira de treinador do time | feito (auxiliar, treinador, foco da semana, escalação, lances à beira do campo, diretoria e demissão; ver `Docs/ESPORTES.md`) |
| 10 | Empresário de atletas | feito (carteira de clientes, contratos com comissão, transferências entre clubes, escada de reputação) |
| 11 | Cantor e compositor | feito (compor, tocar, vender canção e receber direitos; ver `Docs/MUSICA.md`) |
| 12 | Aulas de instrumentos | feito (violão, teclado, bateria: prática e aula com morador músico) |
| 13 | Aula de canto | feito (canto como quarto instrumento, sem precisar de item) |
| 14 | Gravadoras | feito (duas gravadoras, contrato com adiantamento, single e álbum, parada, lançamento independente) |
| 15 | Estádios | feito (cinco no mapa, com a Arena Lakeside e os estádios de Riverside, Coral Bay, Silverpine e Willow Creek; público maior, bilheteria, consumo próprio, empregos e shows grandes) |
| 16 | Agências de banco | já existiam (11) |
| 17 | Banco central | feito (lugar no mapa) |
| 18 | Câmara e residência do presidente | feito (Assembleia Nacional e Palácio do Governo; prefeituras nas quatro cidades) |
| 19 | Computador comprável, em casa | feito (tela própria) |
| 20 | Aplicativos no computador | feito (trabalhos, mercado, invasões) |
| 21 | Empregos online | feito |
| 22 | Hacks como quebra-cabeça, com perda ao errar | feito |
| 23 | Contrabando na darkweb | feito (mercado anônimo com retirada) |
| 24 | Assalto a joalherias | feito (plano, grupo, alarme, saída; ver `Docs/ASSALTOS.md`) |
| 25 | Assalto a agências de banco | feito |
| 26 | Assalto ao banco central | feito (o maior: grupo completo e o lugar todo conhecido) |
| 27 | Roubo de carros | já existia |
| 28 | Desmanche | já existia |
| 29 | Lojas de carro por categoria e bairro | feito |
| 30 | Tráfico de drogas | feito como venda na rua, abstrata (três produtos de nome inventado, procura por bairro, parte da facção, polícia e fuga; ver `Docs/TRAFICO.md`) |
| 31 | Compra de armas | feito (pistola pelo mercado anônimo; usada para entrar armado, na troca de tiros e no assalto ao caixa; apreendida na prisão) |
| 32 | Contrabandear armas da polícia | feito (armas desviadas do depósito de apreendidos chegam à facção; quem é da facção compra mais barato e faz a entrega; ver `Docs/POLICIA.md`) |
| 33 | Policial corrupto | feito (desviar e vender armas, vender influência, cobrar proteção, suspeita, inquérito de assuntos internos, prisão; e o caminho honesto de denunciar) |
| 34 | Dinâmica de tiroteio | feito (rodada por rodada: atirar, se abaixar, correr, se render; pode matar) |
| 35 | Dinâmica de dirigir | feito como perseguição (trecho por trecho; carro, direção e motorista contam); sem direção manual, que é da camada visual |
| 36 | Design de tudo | telas organizadas do lado da simulação; ver "O que aparece na tela" |
| 37–42 | Prisão: trabalho voluntário, fuga, rebelião, suborno, gangue, briga | feito (pena semana a semana; ver `Docs/PRISAO.md`) |

### Economia e mundo (pedido seguinte)

| # | Pedido | Estado |
|---|---|---|
| 43 | Outros países, sem poder viajar no primeiro momento | feito (cinco países com moeda, crescimento, inflação e juros próprios; ver `Docs/ECONOMIA.md`) |
| 44 | Países influenciando economia e câmbio | feito (câmbio diário; importados, combustível, exportações e inflação reagem) |
| 45 | Definir os preços dos produtos da empresa | feito (tabela de preços do dono, clientes reagem conforme o tipo de negócio; ver `Docs/PRECOS.md`) |
| 46 | Reajustes | feito (reajuste de preços pela inflação, manual ou automático com gerente; reajuste anual do salário e do aluguel do jogador) |
| 47 | Inflação | já existia como índice geral; agora com quatro famílias de preços, inflação de 12 meses e repasse do câmbio |
| 48 | Taxa de juros | feito (Banco Central com reuniões, passos de 0,25 ponto e motivo no noticiário) |
| 49 | Tudo com noticiário | feito (83 notícias, cada uma dizendo o que muda) |
| 50 | Impacto na economia e na bolsa de valores | feito (bolsa com 12 empresas, índice, dividendos, compra e venda; aplicativo Investimentos) |
| 51 | Eventos aleatórios que encadeiam outros | feito (notícias que disparam outras dias depois) |
| 52 | Juros de fora mexendo na bolsa e nos juros daqui | feito (bancos centrais estrangeiros se reúnem e viram manchete) |

### O que aparece na tela

O jogo encena rotinas de trabalho, atividades, esportes e apresentações. Ações de menu podem ter
efeito imediato e decisões podem exibir uma cena separada. Os testes medem o movimento do esqueleto e
alguns pontos de contato. A revisão em aparelho deve conferir toque, áudio, enquadramento e fluidez.

## Como conferir

Na raiz do projeto, com .NET 8 e Python 3, execute os comandos abaixo em Bash.

```bash
dotnet test tools/SimTests -c Release
dotnet build tools/SceneExport
python3 tools/check_presentation.py /tmp/audit
RIG=1 dotnet run --project tools/SceneExport --no-build -- /tmp/rig
MATCHES=1 dotnet run --project tools/SceneExport --no-build -- /tmp/matches
for q in low medium high; do
  QUALITY=$q STAGING=1 dotnet run --project tools/SceneExport --no-build -- /tmp/stage-$q
done
```

Para conferir os scripts da interface e do editor, use o projeto UnityCompileCheck com as DLLs de referência.
Consulte [o roteiro Android](ANDROID-P0.md) para gerar o jogo no Unity.

## Onde está cada coisa

| Assunto | Código | Documento |
|---|---|---|
| Eventos, marcas, condições e efeitos | `Simulation/Events` | `Docs/CONTEUDO.md` |
| Infância e adolescência | `Simulation/Youth` | `Docs/CONTEUDO.md` |
| Banco, crédito, imóveis e testamento | `Simulation/Economy/BankSystem.cs` | `Docs/CONTEUDO.md` |
| Chefe, colegas, salário, casa e estágio | `Simulation/Career/WorkLife.cs` | `Docs/CONTEUDO.md` |
| Concorrência entre empresas | `Simulation/Business/Competition.cs` | `Docs/CONTEUDO.md` |
| Casamento, divórcio, animais e gerações | `Simulation/Relationships/KinSystem.cs`, `Succession.cs` | `Docs/CONTEUDO.md` |
| Aplicativos do celular | `Simulation/Smartphone` | `Docs/CELULAR.md` |
| Esportes, times e campeonatos | `Simulation/Sports` | `Docs/ESPORTES.md` |
| Política, eleições e oportunidades | `Simulation/Politics`, `Simulation/Opportunity` | `Docs/POLITICA.md` |
| Computador: trabalhos online, invasões e mercado anônimo | `Simulation/Computer`, `Simulation/Crime/CrimeCyber.cs` | `Docs/COMPUTADOR.md` |
| Arquivo dos mortos antigos | `Simulation/NPC/NpcArchive.cs` | este documento |
