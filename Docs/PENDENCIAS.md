# Pendências do OpwnWorld

Lista consolidada do jogo e da expansão de Willow Creek. Itens marcados foram implementados. A verificação em Unity e Android permanece aberta. Os demais itens incluem correções e propostas de expansão.

## Acompanhamento das 52 pendências

Nove itens concluídos nesta rodada e 43 em aberto, incluindo implementações parciais. Foram concluídos estoque, rotas, commodities, financiamento, equipe, gestão, simulação longa rural, avaliação do mercado avançado e definição de escopo da distribuição. Os dois últimos são estudos de produto. A lista abaixo conserva os dois grupos P0, da fazenda e do jogo completo. Os itens anteriores à primeira seção P0 já estavam entregues e ficam fora da contagem.

A regressão passou em 155 casos. Após as alterações em rotas e preços, outros 74 testes de fazenda, economia, família e atrasos passaram. Os dois grupos têm testes em comum. O código C# compilou com e sem os scripts do editor usando as referências do Unity. O teste SIGHT cobriu paredes, desnível, giro, recorte, silo e árvore. A geração dos 967 térreos passou no exportador. A inspeção visual continua por amostra.

Consulte o [guia da fazenda](FAZENDA.md), a [auditoria dos quatro mapas](INTERIORES.md) e o [roteiro do APK](ANDROID-P0.md). A verificação do GitHub está no fluxo Game checks do branch audit-claude.

## Entregas verificáveis desta revisão

- [x] **Interiores.** O mapa ganhou 1.859 peças. A [revisão dos interiores](INTERIORES.md) mostra as contagens por região, os limites da auditoria e os testes necessários no aparelho.
- [x] **Pátios.** A biblioteca do lago, a casa de shows e outros 22 prédios têm térreos em L e U, com acesso secundário, colisões por ala e teste de circulação.
- [x] **Fazenda.** Pausa das máquinas ao perder o foco e retorno ao painel após cancelar. O menu mantém a colheita entre as opções principais do lugar.


- [x] **Preparo do solo.** Atividade de trator com troca de faixa, reversão automática, duas câmeras, grade e rodas articuladas. O simulado roda em cenário separado. Falta condução livre pelo mapa.
- [x] **Produção.** Capacidade de grãos, silo, moinho, prensa, venda antecipada, geada, granizo e seguro de safra. Menu dividido por área, com retorno após ação quando não há eventos interrompendo.
- [x] **Projetos escolares.** Fotografia a partir de 6 anos, feira de ciências aos 8, rádio aos 12 e festival aos 13. Cada projeto tem três etapas manuais até os 17 anos. O aplicativo Educação indica a próxima etapa. Cada conclusão rende três pontos de popularidade e contato com colegas. Os movimentos vêm do catálogo existente.
- [x] **Cena e controles.** Fachadas posteriores, janelas dos pavilhões, brises e acabamentos das lojas. Ajustes no cabelo, ombros, íris e amplitude da passada lenta. Troca de páginas do celular por gesto e contagem de mensagens, avisos e convites no HUD.


- [x] **Personagens e câmera.** Ajustes no caimento das roupas, proporção, pálpebras e marcas de idade. Novo enquadramento próximo, desaceleração em curvas e distância restante no HUD.
- [x] **Mapa e partidas.** Busca por categoria, filtro de horário e destino no mapa. Desafio opcional de precisão nas decisões do atleta. O controle individual dos jogadores em campo continua pendente.
- [x] **Leiteria da cooperativa.** Compra de uma vaca por lote, trato diário, ordenhadeira em 3D, estoque por validade, câmara fria, queijo e venda com frete. O celular mostra produção e perdas. Use `DAIRY=1` no exportador para ver três etapas da ordenha.
- [x] **Manejo.** Rotação, fertilidade, composto, chuva e irrigação automática. Regador com movimento próprio, gotejadores, câmara fria e caminhada dos porcos. Consulte a prévia com REVIEW=farm e FARM_DEMO=1 em execuções separadas do exportador.
- [x] **Gestão.** Consulta de previsão, histórico de cotações, estoque e entregas pelo celular. Vencimento por safra de manga e recebimento de frete após a viagem simulada. Lotes transferidos na sucessão.

- [x] **Cooperativa.** Três fazendas com lotes independentes, sementes, milho, soja, irrigação, colheita, replantio, manga, leitões, engorda, estoque, venda e salvamento. Consulte o [guia de Willow Creek](FAZENDA.md).
- [x] **Mercado.** Cotações por produto, estação, oferta recente e economia. Duas rotas com preço bruto, frete por distância, peso e capacidade, pagamento à transportadora e caixa do produtor.
- [x] **Cena rural.** Canteiros, árvore com mangas e dois porcos por lote ativo. A aparência muda com o progresso. O celeiro e o lote oferecem ações pelo menu.
- [x] **Volumes urbanos.** Regras de cobertura para térreos e edifícios mais altos. O shopping mantém a galeria própria. Os volumes superiores em L e U são cenográficos. Foram conferidas amostras pelo exportador.
- [x] **Cidade.** Cinco arenas compactas, novas paradas, serviços redistribuídos e acessos de trânsito revistos na revisão anterior.

## Ampliação desta rodada

- [x] **Movimentos.** Semear, servir ração, mexer o queijo, colher, ensacar e carregar ganharam movimentos e objetos. Trenó, montaria, surfe, raquetes de neve, abastecimento, costura, pintura e lance livre têm ciclos próprios. A montaria e o trenó ainda acontecem no lugar.
- [x] **Navegação.** Testes de caminho nas três fazendas, proteção da baia, mangueira, silo e câmara fria. Seis destinos distintos no shopping e entrada lateral para carga.
- [x] **Sucessão e vendas.** Contrato, estoque, porcos e frete em trânsito no herdeiro após recarga. Testes de 499, 500 e 501 kg, retorno insuficiente, repetição de toque e indisponibilidade do transportador.
- [x] **Gestão.** Guia de primeira entrega, custos diretos, margem, histórico de abertura e volume despachado pela família. Crédito com garantia, juros, parcelas e retomada.
- [x] **Catálogo.** 967 edifícios exportados em três qualidades. Variantes de cobertura para reduzir repetições entre lojas próximas. Para reproduzir, use BUILDINGS=1 no SceneExport e consulte tools/SceneExport/building_catalog.py.

- [x] **Celular e HUD.** Posição da tela inicial e rolagem dos aplicativos mantidas na sessão do personagem. Data mais curta e saldo com unidades até trilhões. A verificação de botões cobre a existência de uma ação na tela inicial dos apps, sem executar compras ou outras operações.
- [x] **Entrada e câmera.** A câmera considera paredes térreas e desnível na rua. O modo SIGHT=1 do exportador testa a geometria. A entrada descarta contatos iniciados com o menu aberto, trocas de dedo e gestos cancelados. A validação no aparelho segue aberta.

## P0 — Fazenda e arquitetura para o próximo teste

- [ ] **Ordenha no Android.** Validar enquadramento e leitura do medidor em tela vertical. Pausar, sair e conferir que não entrou leite. Concluir e conferir 20 L após recarregar. Testar retorno ao menu, descarte e entrega. Conferir os novos gestos de servir ração e fazer queijo.
- [ ] **Percurso no Android.** Concluir uma safra e um lote de porcos sem comandos de teste. Reabrir o jogo em cada fase. Medir o tempo até a primeira venda e anotar qualquer tela ou gesto confuso.
- [ ] **Lote no mapa.** Conferir no celular o toque, a aproximação e as colisões do corpo com cercas e animais. Repetir a viagem entre bairros. Os testes automáticos usam a grade de navegação.
- [ ] **Ações físicas.** Conferir as transições dos sete movimentos rurais na cena real, incluindo pés, dedos, recipientes, contato e o instante da mudança do produto.
- [ ] **Tempo e sucessão.** Repetir no aparelho após aposentadoria, venda da empresa e avanço anual. Comparar o resultado com a sucessão coberta por testes.
- [x] **Contas e equilíbrio.** Comparação de milho e soja com o salário inicial nas quatro estações e três fases da economia em [Renda rural](RENDA_RURAL.csv). Testes de recuperação da transportadora e substituição pública após 24 horas sem conta, com recarga e pagamento único. A ausência da conta representa a interrupção definitiva do serviço.
- [ ] **Interface rural.** Testar retorno ao painel, legibilidade da margem e conclusão do guia no celular.
- [ ] **Plantas reais.** Há 24 pátios com acessos de serviço, incluindo 22 novos. Conferir o corte da câmera e a colisão das duas entradas no aparelho.
- [ ] **Edifícios especiais.** Conferir circulação do shopping em Unity e doca com veículo. O fórum recebeu frontão e balança, as escolas ganharam brises coloridos e a torre do relógio ganhou telhado de terracota. Validar luzes de entrada em Unity. Rever também a sinalização do hospital, da prefeitura, do presídio e das arenas.
- [ ] **Auditoria visual.** As 2.901 miniaturas das 967 fachadas passaram na checagem de recorte. A revisão das pranchas em alta identificou repetição de telhados, especialmente nos chalés de neve e nas casas de laje. Foram corrigidos os letreiros e o acabamento das entradas norte e leste. Há variação residencial por lote, águas-furtadas, painéis, lajes e terraços. As janelas dos pavimentos superiores agora cobrem também fundos e laterais. Falta percorrer os fundos e as transições na rua em Unity, inclusive à noite.

## P1 — Simulação rural e logística

- [ ] **Terra.** Dois terrenos fixos por fazenda têm compra, arrendamento, renovação e revenda. Faltam demarcação livre, expansão e custos de manutenção por área.
- [ ] **Campo.** Dois talhões recebem culturas independentes e colheita parcial. A plantadeira opera milho e soja no canteiro. Estender o uso de máquinas ao restante dos campos.
- [x] **Solo.** Calcular umidade, nutrientes, compactação, erosão, rotação e pousio. Exibir previsão de rendimento e explicação das perdas.
- [x] **Clima.** Incluir seca prolongada e calor. Refletir o clima no acesso por estrada de terra.
- [x] **Água.** Criar poço, reservatório, bomba, irrigação por gotejamento e pivô. Cobrar consumo de energia e manutenção. Irrigação automática disponível. Pivô simulado no manejo.
- [x] **Sementes e frutas.** Incluir trigo, vagem, café, cana, hortaliças, laranja, banana e uva. Diferenciar mudas, época de plantio, sementes guardadas, poda, qualidade e colheitas recorrentes.
- [x] **Sanidade vegetal.** Criar inspeção de pragas, prevenção, assistência agronômica e perdas graduais informadas ao jogador.
- [ ] **Porcos.** A maternidade no lote mostra leitões e sua evolução até o desmame. Faltam a sequência do parto, a transferência animada e a inspeção de focinho, mastigação e repouso em Unity. A mandíbula acompanha a cabeça e abre durante a pausa. O teste RIG mede a amplitude e a folga até o piso.
- [ ] **Outros animais.** Galinheiro e aprisco têm animais, alimentação, ovos, tosquia, lã e venda. Vincular o rebanho distante ao produtor e incluir criação de corte.
- [x] **Ração e resíduos.** Moer milho, formular ração, reservar alimento para o inverno, limpar instalações, compostar resíduos e aproveitar adubo.
- [ ] **Máquinas.** Há piloto de linha, plantadeira, combustível, desgaste, manutenção, aluguel e revenda. Faltam engate manual, direção em mapa aberto, colheitadeira e caminhão.
- [x] **Estoque.** Os talhões têm data, umidade, qualidade e validade por lote. Fubá, suco e ração registram origem, fabricação, uso e validade. Há migração dos saldos anteriores.
- [ ] **Frete físico.** O acompanhamento mostra coleta, esteira, trajeto e descarga em cena própria. A entrega gera recibo e foi testada após recarga. Faltam validação no aparelho, representação de todas as cargas do comboio e transporte de animais.
- [ ] **Transporte próprio.** Escolher entre contratar e dirigir. Comparar diesel, pedágio, manutenção, seguro, retorno vazio, prazo e risco de avaria. Usar veículo próprio para animais e refrigerados.
- [x] **Rotas.** Cargas parciais, combinações por compatibilidade, doca de 500 kg por 30 minutos, distância pela malha de Willow Creek e desvio com granizo. O trecho interurbano é uma distância de balanceamento.
- [ ] **Compradores.** A feira de sábado consome estoque e paga diretamente. Faltam restaurantes, supermercados, fábricas, exportadores e negociação de volume, qualidade, destino, prazo e multa.
- [x] **Commodities.** A oferta estimada das fazendas concorrentes, a procura regional e o preço das compras domésticas estão conectados. Ainda não há inventário individual de cada comprador.
- [x] **Financiamento.** Testes cobrem contratação, venda da empresa com carga em trânsito, indenização por perda, sucessão, crédito com garantia e separação das contas do lote e do celeiro.
- [x] **Equipe.** Um diarista contratado pode receber treinamento e autorização para trato e colheita durante viagens. A diária depende de trabalho e saldo. A representação aparece no lote nos dias de serviço. Conferir a animação no teste de ações físicas.

## P2 — Expansão rural e urbana

- [ ] **Agroindústria.** Criar laticínio, conservas e beneficiamento. Modelar instalações de processamento e controlar estoque de embalagens e insumos.
- [x] **Gestão.** Extrato de oito estações, mapa interativo dos talhões e alerta de caixa para parcela, diária, regas e renovação. A leitura no telefone real entra na validação da interface rural.
- [ ] **Vida rural.** A feira funciona pelo menu aos sábados. Faltam banca física, leilões, outros produtores, vizinhos, ajuda da família, aprendizado supervisionado e missões de entrega.
- [ ] **Construção.** Posicionar curral, galinheiro, silo, estufa, cercas, estradas internas e depósitos sem bloquear rotas. Permitir expansão e reforma.
- [ ] **Produção avançada.** Adicionar estufas, apicultura, piscicultura, manejo florestal e energia solar conforme o desempenho em aparelhos modestos.
- [ ] **Áudio e ambiente.** Validar o motor do trator e a ordenhadeira no aparelho. Sincronizar chuva, vento, animais, poeira e marcas de pneus. Medir memória em colheitas grandes.
- [ ] **Bairros.** Variar fachadas térreas por uso e renda, esquinas, vitrines, materiais, recuos, marquises, jardins, desgaste e iluminação. Rever transições de relevo e ruas.
- [ ] **Infraestrutura.** Criar estacionamento, docas, acessibilidade, entrada de ambulância e saída após eventos. Verificar escolas e clínicas fora da capital, tempos de ônibus e congestionamento.
- [ ] **Estádios.** Diferenciar arquitetura e capacidade por clube. Conferir bilheteria, torcida, vestiários, comércio e dispersão. Integrar melhor a arena da partida ao estádio visitável.

## P3 — Validação longa e opções de expansão

- [x] **Simulação longa.** [Comparação de quatro anos](FAZENDA.md#comparação-de-quatro-anos) com dois portes, seca, excesso de oferta, crédito caro e quebra de safra. O cenário isolado mede dívida, caixa e prazo de recuperação.
- [x] **Mercado avançado.** [Comparação de estratégias](FAZENDA.md#avaliação-do-mercado-avançado) com venda antecipada, futuros, piso, câmbio e exportação em 30 observações. Concluída a avaliação. A implementação das propostas depende de validação do mercado à vista.
- [ ] **Personalização.** Avaliar criação livre de fazenda e modo de gestão simplificado com o mesmo salvamento. Definir limites de escala conforme medições de desempenho.

## P0 — Antes de chamar o jogo de pronto para teste amplo

- [ ] **Unity 6 e APK completo.** Os 390 identificadores de arquivos e pastas foram versionados e verificados. O build verifica cena, URP, material, recursos e ARM64. Faltam importação real, fontes, entrada, compilação do APK e instalação. O WebView usa outro salvamento.
- [ ] **Uma vida jogável.** Fazer no aparelho a jornada de criar personagem, caminhar, estudar, interagir, conseguir emprego, receber, pagar despesas, avançar o ano, salvar, reabrir e trocar de vida. Repetir offline e após interromper uma gravação ou uma decisão. Verificar restauração de backup e migração.
- [ ] **Controle, câmera e HUD.** Testar toque curto, arrasto, dois dedos, cancelamento, navegação em ladeiras, interiores e portas, paredes ocultas, retorno de diálogos, fila de ações e câmera de partidas. Conferir teclado, recortes de tela, datas e saldos longos, área de toque, rolagem e transições do celular.
- [ ] **Desempenho.** Usar o painel de três dedos com P95 e contador de coletas. Medir tempo por quadro, memória, coleta de lixo e aquecimento em Android de entrada nas três qualidades. Percorrer divisas de bairros e multidões, viajar, salvar, virar estação e assistir a cinco sets. Registrar modelo e versão do Android.
- [ ] **Mãos e interações.** O replay preserva os quadros de contato. O exportador verificou 18 recepções em seis combinações de velocidade e taxa de quadros. Validar em câmera próxima a entrada e saída da manchete e o contato com a bola em 1×, 4× e 12×, com alturas e roupas variadas. Conferir cada dedo contra objetos, o próprio corpo e outras pessoas, sobretudo aperto de mão, abraço, bebê, copo, microfone, celular, instrumentos e ferramentas. Verificar apoio dos pés e deslizamento. Os testes de pulso não cobrem todas essas colisões.
- [ ] **Autonomia dos moradores**, parcial no checklist. Conferir presença física do convidado, deslocamento até objetos livres, reação a interrupções e retomada da rotina. Os convites locais de família, música e jardim agora reservam um personagem. Rever os demais.
- [ ] **Economia.** [Três partidas de cem anos](INTERIORES.md#economia-da-cidade) cobrem 20 bairros. Aluguel representa 77% dos atrasos de Hillcrest. Investigar renda das famílias afetadas, patrimônio imobiliário, empresas com equipe reduzida e concentração de dinheiro no tesouro e no jogador.

## P1 — O que o jogador ainda percebe na cena

- [ ] **Ações genéricas.** Permitir deslocamento de trenó, cavalo, prancha e raquetes pelo terreno. Completar a pesca com linha e captura, o esqui com deslocamento e o hóquei com patins e disco.
- [ ] **Profissões e eventos.** Há 107 rotinas e 46 gestos profissionais principais distintos. Conferir equipamento e mobiliário em cada estabelecimento real. Separar ações que compartilham o mesmo gesto. Rever viagens, cerimônias, polícia, prisão, política, gestão e ações automáticas que podem aparecer em texto ou palco separado. Testar menus dinâmicos e atalhos que pulam a cena.
- [ ] **Casa, escola e família.** Testar criança, adolescente, adulto e idoso em camas, cadeiras e bancadas. Mover móveis, bloquear caminho e conferir alternativa, cancelamento e retorno do controle. Testar pets, escola, bolsas, intercâmbio e volta, filhos, heranças e sucessão. Conferir tempo, dinheiro, efeitos e recompensas uma única vez.
- [ ] **Esportes.** Hoje as partidas reconstroem lances com decisões e placar oficial. Faltam controle livre com bola, histórico fiel de passes, colisões físicas, arbitragem, faltas, substituições e mais variação. Conferir autoria das cestas no basquete, lesão, ingresso, premiação, treinador, empresário, titular, reserva e torcedor. Testar pular, rever e retomar. O ponto exato do replay não é salvo.
- [ ] **Música.** Conferir cada instrumento, canto, banda, plateia, sincronização do áudio com gestos e encerramento. Suspender durante escolha e testar cobrança e recompensa únicas.
- [ ] **Celular.** Encontros usa contatos adultos e a agenda existente. Os 26 aplicativos foram abertos em teste com verificação de permissões por idade e posse de smartphone. Conferir no aparelho as notificações, a volta ao mapa e a restauração da rolagem ao reabrir os apps. Mensagens e lembretes usam opções predefinidas.

## P2 — Mundo, acabamento e acesso

- [ ] **Bairros e arquitetura.** Revisar diversidade de fachadas, interiores, densidade, relevo e transição entre áreas populares, intermediárias, residenciais de alto padrão e empresariais. Verificar ocupação de apartamentos e imóveis de aluguel. Conferir curvas do trânsito, rotas de pedestres e pontos sem acesso.
- [ ] **Arte e áudio.** Revisar rostos, roupas, materiais, sombras, telhados, pisos, vidro e iluminação à noite e na chuva. Comparar troca de detalhe e legibilidade nas três qualidades. Diversificar estádios e torcida simplificada. Validar ambiência, volume e oclusão.
- [ ] **Aprendizado e acessibilidade.** Validar primeira sessão com pessoas novas, tutorial, tamanho do texto, contraste e modo canhoto. O roadmap propõe dez pessoas por 30 minutos sem ajuda.

## P3 — Distribuição e decisões de produto

- [ ] Rodar integração no GitHub para o commit publicado, testes no motor e regressão Android. Atualizar documentos históricos e registrar evidências de versão, dispositivo e desempenho.
- [x] [Escopo proposto para distribuição](ESCOPO_DISTRIBUICAO.md) com salvamento opcional em nuvem, idiomas, consentimento e monetização. O teste continua local. Os serviços não foram implementados nem ativados.

## Alcance dos testes desta revisão

O exportador de cenas usa uma implementação auxiliar das APIs do motor. As capturas mostram a geometria gerada. A iluminação, os efeitos, a colisão e a entrada por toque precisam de teste dentro do Unity. A compilação contra as referências da Unity, com e sem o código de editor, também não produz um APK.

- O verificador de apresentação percorre 279 rotas e 26 ícones. A encenação automática exercita 410 atividades e 107 profissões nas três qualidades. Várias compartilham poses.
- A auditoria dos personagens verifica 1.068 combinações de pose, idade e detalhe. A simulação de partidas cobre 101 confrontos por modalidade e renderiza 36 lances de futebol, 99 de basquete e 192 de vôlei.
- A fazenda de amostra usa trigo, laranja, porcos e equipamentos. A correção das normais das folhas eliminou o alerta nas três qualidades. A prévia de câmera próxima mostra a baia. A prova de funcionamento no aparelho ainda está aberta.

## Como interpretar a auditoria das mãos

O comparativo usa as poses isoladas do projeto. O teste de manchete projeta os vértices das duas mãos após a animação sobre o eixo dos ombros e exige separação positiva inferior a 15 mm. A verificação inclui 52 quadros após a transição em cada uma de 12 combinações de idade e detalhe, além de 26 quadros em cada uma de dez recepções no simulador de partida. O teste da bola usa a distância entre seu centro e o ponto médio dos pulsos. É uma aproximação do contato com os antebraços.

Para reproduzir, compile tools/SceneExport e use os modos RIG=1, MATCHES=1, REVIEW=platform e REVIEW=equipment. Execute também tools/check_presentation.py. Os nomes técnicos das poses permitem cruzar a cobertura com HandRig.cs, ActionCatalog.cs e ActivityProps.cs.
