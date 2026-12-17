# Pendências do OpwnWorld

Lista consolidada do jogo e da expansão de Willow Creek. Itens marcados foram implementados. A verificação em Unity e Android permanece aberta. Os demais itens incluem correções e propostas de expansão.

## Entregas verificáveis desta revisão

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
- [x] **Volumes urbanos.** Regras de cobertura para 240 térreos e seis edifícios mais altos. O shopping mantém a galeria própria. Os volumes superiores em L e U são cenográficos. Foram conferidas amostras pelo exportador.
- [x] **Cidade.** Cinco arenas compactas, novas paradas, serviços redistribuídos e acessos de trânsito revistos na revisão anterior.

## P0 — Fazenda e arquitetura para o próximo teste

- [ ] **Ordenha no Android.** Validar enquadramento e leitura do medidor em tela vertical. Pausar, sair e conferir que não entrou leite. Concluir e conferir 20 L após recarregar. Testar retorno ao menu, descarte e entrega. Criar animações específicas para servir ração e fazer queijo.
- [ ] **Percurso no Android.** Concluir uma safra e um lote de porcos sem comandos de teste. Reabrir o jogo em cada fase. Medir o tempo até a primeira venda e anotar qualquer tela ou gesto confuso.
- [ ] **Lote no mapa.** Testar os três acessos, obstrução pelo celeiro, toque nos animais, caminho até o portão e recarregamento ao cruzar bairros. Evitar passagem do personagem por cercas, mangueira ou porcos.
- [ ] **Ações físicas.** Validar alinhamento do regador. Criar ferramentas e movimentos próprios para semear, alimentar, colher, ensacar e carregar. Sincronizar mãos, cotovelos, tronco, pés, recipiente e produto. Exibir a mudança no momento do contato.
- [ ] **Tempo e sucessão.** Testar avanços de um ano e aposentadoria. Conferir lotes, animais, estoque e fretes no herdeiro e cobrir a venda da empresa e contratos futuros.
- [ ] **Contas e equilíbrio.** Medir lucro por hora e por estação em recessão, estabilidade e expansão. Comparar com salário rural. Validar frete com 499, 500 e 501 kg, preço negativo, toque repetido e falência do transportador.
- [ ] **Interface rural.** Conferir o retorno ao painel no aparelho. A oferta já mostra o valor por unidade após o frete. Calcular a margem após custos de produção e criar a primeira missão guiada.
- [ ] **Plantas reais.** Gerar térreos em L, U e com pátios atravessáveis. Adaptar fundações, paredes, colisões, interiores, portas, acesso de serviço e corte da câmera. Hoje o térreo continua retangular.
- [ ] **Edifícios especiais.** Redesenhar a experiência interna do shopping com praça de alimentação, circulação, vitrines, lojas e acesso de carga. Conferir hospital, escolas, prefeitura, fórum, presídio e estádios de perto e à noite.
- [ ] **Auditoria visual.** Conferir as 241 bases térreas originais, os 43 edifícios altos com laje e os 127 demais. Capturar imagens nos três níveis de qualidade. Priorizar Riverside, Centro e Maple Grove e corrigir telhados repetidos lado a lado.

## P1 — Simulação rural e logística

- [ ] **Terra.** Comprar, arrendar, ampliar, demarcar e vender glebas. Medir área útil, produtividade, fertilidade, acesso à água e custo de manutenção.
- [ ] **Campo.** Tornar os campos grandes ao norte cultiváveis por talhão. Permitir várias culturas ao mesmo tempo, preparo do solo, plantadeira, fertilização, irrigação e colheita parcial.
- [ ] **Solo.** Calcular umidade, nutrientes, compactação, erosão, rotação e pousio. Exibir previsão de rendimento e explicação das perdas.
- [ ] **Clima.** Incluir seca prolongada e calor. Refletir o clima no acesso por estrada de terra.
- [ ] **Água.** Criar poço, reservatório, bomba, irrigação por gotejamento e pivô. Cobrar consumo de energia e manutenção. Permitir irrigação automática.
- [ ] **Sementes e frutas.** Incluir trigo, feijão, café, cana, hortaliças, laranja, banana e uva. Diferenciar mudas, época de plantio, sementes guardadas, poda, qualidade e colheitas recorrentes.
- [ ] **Sanidade vegetal.** Criar inspeção de pragas, prevenção, assistência agronômica e perdas graduais informadas ao jogador.
- [ ] **Porcos.** Individualizar peso, idade, fome, água, saúde, higiene, espaço e bem-estar. Incluir reprodução, nascimento, desmame e veterinário. Conferir a caminhada e animar alimentação e repouso.
- [ ] **Outros animais.** Vincular os animais visíveis no pasto à quantidade de cabeças de cada lote. Incluir criação de corte, galinhas, ovos, ovelhas e lã com pasto, abrigo e ração adequados.
- [ ] **Ração e resíduos.** Moer milho, formular ração, reservar alimento para o inverno, limpar instalações, compostar resíduos e aproveitar adubo.
- [ ] **Máquinas.** Ampliar a atividade do trator para o mapa aberto. Permitir dirigir colheitadeira e caminhão. Implementar engate, implementos, piloto de linha, consumo, desgaste, manutenção, aluguel e revenda.
- [ ] **Estoque.** Estender os limites do silo a galpões e produtos processados. Rastrear lotes por data, umidade, qualidade e validade. Estender a refrigeração e as perdas da manga a outros perecíveis.
- [ ] **Frete físico.** Exibir caminhão chegando, carregamento, viagem, descarga e comprovante. Validar a persistência e a liquidação já implementadas no aparelho.
- [ ] **Transporte próprio.** Escolher entre contratar e dirigir. Comparar diesel, pedágio, manutenção, seguro, retorno vazio, prazo e risco de avaria. Usar veículo próprio para animais e refrigerados.
- [ ] **Rotas.** Oferecer entregas fracionadas, consolidação de cargas e fila de veículos. Calcular distância por estrada, interdições, atraso e capacidade da doca.
- [ ] **Compradores.** Conectar feira, restaurantes, supermercados, fábricas e exportadores a estoques reais. Permitir negociação de quantidade, qualidade, destino, prazo e multa.
- [ ] **Commodities.** Exibir histórico de preço e volume, tendência, demanda, custos de produção e comparação de rotas. Incluir safras de concorrentes e efeito regional nos preços ao consumidor.
- [ ] **Financiamento.** Simular crédito rural, juros, parcelas, garantias, seguro agrícola e indenização. Evitar duplicação de receitas entre a fazenda empresarial e o lote.
- [ ] **Equipe.** Contratar, treinar e pagar funcionários. Delegar colheita e trato durante viagens. Exibir a rotina dos trabalhadores na cena.

## P2 — Expansão rural e urbana

- [ ] **Agroindústria.** Criar laticínio, conservas e beneficiamento. Modelar instalações de processamento e controlar estoque de embalagens e insumos.
- [ ] **Gestão.** Acrescentar calendário, extrato por safra, mapa de talhões e alertas de caixa à cooperativa no celular.
- [ ] **Vida rural.** Incluir feira semanal, leilões, cooperativa com outros produtores, vizinhos, ajuda da família, aprendizado supervisionado e missões de entrega.
- [ ] **Construção.** Posicionar curral, galinheiro, silo, estufa, cercas, estradas internas e depósitos sem bloquear rotas. Permitir expansão e reforma.
- [ ] **Produção avançada.** Adicionar estufas, apicultura, piscicultura, manejo florestal e energia solar conforme o desempenho em aparelhos modestos.
- [ ] **Áudio e ambiente.** Sincronizar motores, chuva, vento, animais, poeira e marcas de pneus. Reduzir detalhes à distância e medir memória em colheitas grandes.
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
- [ ] **Desempenho.** Medir tempo por quadro, memória, coleta de lixo e aquecimento em Android de entrada nas três qualidades. Percorrer divisas de bairros e multidões, viajar, salvar, virar estação e assistir a cinco sets. Registrar modelo e versão do Android.
- [ ] **Mãos e interações.** Validar em câmera próxima a entrada e saída da manchete e o contato com a bola em 1×, 4× e 12×, com alturas e roupas variadas. Conferir cada dedo contra objetos, o próprio corpo e outras pessoas, sobretudo aperto de mão, abraço, bebê, copo, microfone, celular, instrumentos e ferramentas. Verificar apoio dos pés e deslizamento. Os testes de pulso não cobrem todas essas colisões.
- [ ] **Autonomia dos moradores**, parcial no checklist. Conferir presença física do convidado, deslocamento até objetos livres, reação a interrupções e retomada da rotina. Há convites em que o convidado fica fora da cena.
- [ ] **Economia**, parcial no checklist. Investigar diferenças de renda entre bairros, aluguéis, atrasos, patrimônio imobiliário, empresas com equipe reduzida e concentração de dinheiro no tesouro e no jogador. Repetir simulações de várias gerações com sementes diferentes e comparar com partidas humanas.

## P1 — O que o jogador ainda percebe na cena

- [ ] **Ações genéricas.** O catálogo ainda usa alongamento para trenó, cavalo, surfe e raquetes de neve. Faltam veículo, montaria, prancha, apoios, rédeas e pegadas adequadas. Abastecer usa arrumação, costurar usa dobra, pintar quadro usa escrita e treino de arremesso usa drible. Diferenciar objetos e ciclos. Completar o contexto de pesca, esqui e hóquei com linha e captura, deslocamento na neve, patins e disco.
- [ ] **Profissões e eventos.** Há 107 rotinas e 46 gestos profissionais principais distintos. Conferir equipamento e mobiliário em cada estabelecimento real. Separar ações que compartilham o mesmo gesto. Rever viagens, cerimônias, polícia, prisão, política, gestão e ações automáticas que podem aparecer em texto ou palco separado. Testar menus dinâmicos e atalhos que pulam a cena.
- [ ] **Casa, escola e família.** Testar criança, adolescente, adulto e idoso em camas, cadeiras e bancadas. Mover móveis, bloquear caminho e conferir alternativa, cancelamento e retorno do controle. Testar pets, escola, bolsas, intercâmbio e volta, filhos, heranças e sucessão. Conferir tempo, dinheiro, efeitos e recompensas uma única vez.
- [ ] **Esportes.** Hoje as partidas reconstroem lances com decisões e placar oficial. Faltam controle livre com bola, histórico fiel de passes, colisões físicas, arbitragem, faltas, substituições e mais variação. Conferir autoria das cestas no basquete, lesão, ingresso, premiação, treinador, empresário, titular, reserva e torcedor. Testar pular, rever e retomar. O ponto exato do replay não é salvo.
- [ ] **Música.** Conferir cada instrumento, canto, banda, plateia, sincronização do áudio com gestos e encerramento. Suspender durante escolha e testar cobrança e recompensa únicas.
- [ ] **Celular.** Encontros usa contatos adultos e a agenda existente. Os 26 ícones estão mapeados. Testar desbloqueios, notificações, retorno ao mapa e navegação dos aplicativos. Mensagens e lembretes usam opções predefinidas.

## P2 — Mundo, acabamento e acesso

- [ ] **Bairros e arquitetura.** Revisar diversidade de fachadas, interiores, densidade, relevo e transição entre áreas populares, intermediárias, residenciais de alto padrão e empresariais. Verificar ocupação de apartamentos e imóveis de aluguel. Conferir curvas do trânsito, rotas de pedestres e pontos sem acesso.
- [ ] **Arte e áudio.** Revisar rostos, roupas, materiais, sombras, telhados, pisos, vidro e iluminação à noite e na chuva. Comparar troca de detalhe e legibilidade nas três qualidades. Diversificar estádios e torcida simplificada. Validar ambiência, volume e oclusão.
- [ ] **Aprendizado e acessibilidade.** Validar primeira sessão com pessoas novas, tutorial, tamanho do texto, contraste e modo canhoto. O roadmap propõe dez pessoas por 30 minutos sem ajuda.

## P3 — Distribuição e decisões de produto

- [ ] Rodar integração no GitHub para o commit publicado, testes no motor e regressão Android. Atualizar documentos históricos e registrar evidências de versão, dispositivo e desempenho.
- [ ] Definir escopo de salvamento opcional em nuvem, tradução para inglês e espanhol, telemetria com consentimento e eventual monetização. São escolhas do roadmap, sem necessidade de bloquearem o teste local.

## Como interpretar a auditoria das mãos

O comparativo usa as poses isoladas do projeto. O teste de manchete projeta os vértices das duas mãos após a animação sobre o eixo dos ombros e exige separação positiva inferior a 15 mm. A verificação inclui 52 quadros após a transição em cada uma de 12 combinações de idade e detalhe, além de 26 quadros em cada uma de dez recepções no simulador de partida. O teste da bola usa a distância entre seu centro e o ponto médio dos pulsos. É uma aproximação do contato com os antebraços.

Para reproduzir, compile tools/SceneExport e use os modos RIG=1, MATCHES=1, REVIEW=platform e REVIEW=equipment. Execute também tools/check_presentation.py. Os nomes técnicos das poses permitem cruzar a cobertura com HandRig.cs, ActionCatalog.cs e ActivityProps.cs.
