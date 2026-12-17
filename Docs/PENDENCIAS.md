# Pendências do OpwnWorld

Lista consolidada do jogo e da expansão de Willow Creek. Itens marcados foram implementados. A verificação em Unity e Android permanece aberta. Os demais itens incluem correções e propostas de expansão.

## Entregas verificáveis desta revisão

- [x] **Interiores.** O mapa ganhou 1.859 peças. A [revisão dos interiores](INTERIORES.md) mostra as contagens por região, os limites da auditoria e os testes necessários no aparelho.
- [x] **Pátios.** A biblioteca do lago e a casa de shows têm térreos em L e U, com acesso secundário, colisões por ala e teste de circulação.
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
- [ ] **Plantas reais.** Ampliar as duas plantas piloto para outros lotes. Conferir o corte da câmera e a colisão dos dois acessos no aparelho.
- [ ] **Edifícios especiais.** Conferir circulação do shopping em Unity e doca com veículo. O fórum recebeu frontão e balança, as escolas ganharam brises coloridos e a torre do relógio ganhou telhado de terracota. Validar luzes de entrada em Unity. Rever também a sinalização do hospital, da prefeitura, do presídio e das arenas.
- [ ] **Auditoria visual.** Revisar individualmente o catálogo, começando por Riverside, Centro e Maple Grove. Conferir recortes, repetições, fundos, entradas e transições na rua. A exportação em lote cobre os modelos, a inspeção manual foi por amostragem.

## P1 — Simulação rural e logística

- [ ] **Terra.** Dois terrenos fixos por fazenda têm compra, arrendamento, renovação e revenda. Faltam demarcação livre, expansão e custos de manutenção por área.
- [ ] **Campo.** Os dois talhões recebem culturas independentes, preparo, água, adubo e colheita parcial. Estender ao restante dos campos e permitir operar a plantadeira.
- [x] **Solo.** Calcular umidade, nutrientes, compactação, erosão, rotação e pousio. Exibir previsão de rendimento e explicação das perdas.
- [x] **Clima.** Incluir seca prolongada e calor. Refletir o clima no acesso por estrada de terra.
- [x] **Água.** Criar poço, reservatório, bomba, irrigação por gotejamento e pivô. Cobrar consumo de energia e manutenção. Irrigação automática disponível. Pivô simulado no manejo.
- [x] **Sementes e frutas.** Incluir trigo, vagem, café, cana, hortaliças, laranja, banana e uva. Diferenciar mudas, época de plantio, sementes guardadas, poda, qualidade e colheitas recorrentes.
- [x] **Sanidade vegetal.** Criar inspeção de pragas, prevenção, assistência agronômica e perdas graduais informadas ao jogador.
- [ ] **Porcos.** Peso, idade, fome, sede, higiene, saúde, reprodução assistida e desmame estão simulados. Conferir focinho no cocho, mastigação e repouso em Unity. Mostrar o nascimento e o desmame na cena.
- [ ] **Outros animais.** Vincular também o rebanho distante ao produtor. Incluir criação de corte, galinhas, ovos, ovelhas e lã com pasto, abrigo e ração.
- [x] **Ração e resíduos.** Moer milho, formular ração, reservar alimento para o inverno, limpar instalações, compostar resíduos e aproveitar adubo.
- [ ] **Máquinas.** Ampliar a atividade do trator para o mapa aberto. Permitir dirigir colheitadeira e caminhão. Implementar engate, implementos, piloto de linha, consumo, desgaste, manutenção, aluguel e revenda.
- [ ] **Estoque.** Os talhões têm data, umidade, qualidade e validade por lote. Estender o rastreamento de origem e validade ao fubá, ao suco e à ração.
- [ ] **Frete físico.** Exibir caminhão chegando, carregamento, viagem, descarga e comprovante. Validar a persistência e a liquidação já implementadas no aparelho.
- [ ] **Transporte próprio.** Escolher entre contratar e dirigir. Comparar diesel, pedágio, manutenção, seguro, retorno vazio, prazo e risco de avaria. Usar veículo próprio para animais e refrigerados.
- [ ] **Rotas.** Milho e soja já permitem frete parcial e carga conjunta. Estender aos demais produtos compatíveis e criar fila de veículos. Calcular distância por estrada, interdições, atraso e capacidade da doca.
- [ ] **Compradores.** Conectar feira, restaurantes, supermercados, fábricas e exportadores a estoques reais. Permitir negociação de quantidade, qualidade, destino, prazo e multa.
- [ ] **Commodities.** Incluir safras de concorrentes, demanda regional e reflexo no preço ao consumidor.
- [ ] **Financiamento.** Conferir a separação das receitas da empresa e do lote ao contratar, vender a empresa, receber indenização e trocar de geração.
- [ ] **Equipe.** Contratar, treinar e pagar funcionários. Delegar colheita e trato durante viagens. Exibir a rotina dos trabalhadores na cena.

## P2 — Expansão rural e urbana

- [ ] **Agroindústria.** Criar laticínio, conservas e beneficiamento. Modelar instalações de processamento e controlar estoque de embalagens e insumos.
- [ ] **Gestão.** A agenda ordena prazos e mostra a situação dos dois terrenos e da parcela. Faltam extrato por safra, mapa interativo de talhões e alertas de caixa para as demais despesas.
- [ ] **Vida rural.** Incluir feira semanal, leilões, cooperativa com outros produtores, vizinhos, ajuda da família, aprendizado supervisionado e missões de entrega.
- [ ] **Construção.** Posicionar curral, galinheiro, silo, estufa, cercas, estradas internas e depósitos sem bloquear rotas. Permitir expansão e reforma.
- [ ] **Produção avançada.** Adicionar estufas, apicultura, piscicultura, manejo florestal e energia solar conforme o desempenho em aparelhos modestos.
- [ ] **Áudio e ambiente.** Validar o motor do trator e a ordenhadeira no aparelho. Sincronizar chuva, vento, animais, poeira e marcas de pneus. Medir memória em colheitas grandes.
- [ ] **Bairros.** Variar fachadas térreas por uso e renda, esquinas, vitrines, materiais, recuos, marquises, jardins, desgaste e iluminação. Rever transições de relevo e ruas.
- [ ] **Infraestrutura.** Criar estacionamento, docas, acessibilidade, entrada de ambulância e saída após eventos. Verificar escolas e clínicas fora da capital, tempos de ônibus e congestionamento.
- [ ] **Estádios.** Diferenciar arquitetura e capacidade por clube. Conferir bilheteria, torcida, vestiários, comércio e dispersão. Integrar melhor a arena da partida ao estádio visitável.

## P3 — Validação longa e opções de expansão

- [ ] **Simulação longa.** Executar vários anos com seca, excesso de oferta, crédito caro e quebra de safra. Comparar patrimônio de pequenos e grandes produtores e testar recuperação após prejuízo.
- [ ] **Mercado avançado.** Avaliar contratos futuros, preço mínimo, câmbio, exportação e cobertura de risco depois de estabilizar o mercado à vista.
- [ ] **Personalização.** Avaliar criação livre de fazenda e modo de gestão simplificado com o mesmo salvamento. Definir limites de escala conforme medições de desempenho.

## P0 — Antes de chamar o jogo de pronto para teste amplo

- [ ] **Unity 6 e APK completo.** Importar o projeto, conferir referências e arquivos .meta, pipeline de renderização, entrada por toque, cenas, fontes e materiais. Gerar e instalar o APK desta revisão. O antigo APK WebView tem conteúdo e salvamento próprios.
- [ ] **Uma vida jogável.** Fazer no aparelho a jornada de criar personagem, caminhar, estudar, interagir, conseguir emprego, receber, pagar despesas, avançar o ano, salvar, reabrir e trocar de vida. Repetir offline e após interromper uma gravação ou uma decisão. Verificar restauração de backup e migração.
- [ ] **Controle, câmera e HUD.** Testar toque curto, arrasto, dois dedos, cancelamento, navegação em ladeiras, interiores e portas, paredes ocultas, retorno de diálogos, fila de ações e câmera de partidas. Conferir teclado, recortes de tela, datas e saldos longos, área de toque, rolagem e transições do celular.
- [ ] **Desempenho.** Usar o painel de três dedos com P95 e contador de coletas. Medir tempo por quadro, memória, coleta de lixo e aquecimento em Android de entrada nas três qualidades. Percorrer divisas de bairros e multidões, viajar, salvar, virar estação e assistir a cinco sets. Registrar modelo e versão do Android.
- [ ] **Mãos e interações.** Validar em câmera próxima a entrada e saída da manchete e o contato com a bola em 1×, 4× e 12×, com alturas e roupas variadas. Conferir cada dedo contra objetos, o próprio corpo e outras pessoas, sobretudo aperto de mão, abraço, bebê, copo, microfone, celular, instrumentos e ferramentas. Verificar apoio dos pés e deslizamento. Os testes de pulso não cobrem todas essas colisões.
- [ ] **Autonomia dos moradores**, parcial no checklist. Conferir presença física do convidado, deslocamento até objetos livres, reação a interrupções e retomada da rotina. Os convites locais de família, música e jardim agora reservam um personagem. Rever os demais.
- [ ] **Economia**, parcial no checklist. Investigar diferenças de renda entre bairros, aluguéis, atrasos, patrimônio imobiliário, empresas com equipe reduzida e concentração de dinheiro no tesouro e no jogador. As três simulações de cem anos concentraram os atrasos finais em Golden Hills e Hillcrest. Isolar a causa e comparar com partidas humanas.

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
- [ ] Definir escopo de salvamento opcional em nuvem, tradução para inglês e espanhol, telemetria com consentimento e eventual monetização. São escolhas do roadmap, sem necessidade de bloquearem o teste local.

## Alcance dos testes desta revisão

O exportador de cenas usa uma implementação auxiliar das APIs do motor. As capturas mostram a geometria gerada. A iluminação, os efeitos, a colisão e a entrada por toque precisam de teste dentro do Unity. A compilação contra as referências da Unity, com e sem o código de editor, também não produz um APK.

- O verificador de apresentação percorre 219 rotas e 26 ícones. A encenação automática exercita 410 atividades e 107 profissões nas três qualidades. Várias compartilham poses.
- A auditoria dos personagens verifica 1.068 combinações de pose, idade e detalhe. A simulação de partidas cobre 101 confrontos por modalidade e renderiza 36 lances de futebol, 99 de basquete e 192 de vôlei.
- A fazenda de amostra usa trigo, laranja, porcos e equipamentos. A correção das normais das folhas eliminou o alerta nas três qualidades. A prévia de câmera próxima mostra a baia. A prova de funcionamento no aparelho ainda está aberta.

## Como interpretar a auditoria das mãos

O comparativo usa as poses isoladas do projeto. O teste de manchete projeta os vértices das duas mãos após a animação sobre o eixo dos ombros e exige separação positiva inferior a 15 mm. A verificação inclui 52 quadros após a transição em cada uma de 12 combinações de idade e detalhe, além de 26 quadros em cada uma de dez recepções no simulador de partida. O teste da bola usa a distância entre seu centro e o ponto médio dos pulsos. É uma aproximação do contato com os antebraços.

Para reproduzir, compile tools/SceneExport e use os modos RIG=1, MATCHES=1, REVIEW=platform e REVIEW=equipment. Execute também tools/check_presentation.py. Os nomes técnicos das poses permitem cruzar a cobertura com HandRig.cs, ActionCatalog.cs e ActivityProps.cs.
