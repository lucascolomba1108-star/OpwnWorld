# Pendências do OpwnWorld

Revisão da branch audit-claude após o ajuste das mãos. A lista reúne o checklist, o roteiro de Android, os relatórios de auditoria, o inventário de movimentos e o roadmap. As prioridades abaixo são uma proposta para a próxima versão. Os testes de cena usam código do jogo com uma camada de compatibilidade. A confirmação visual em aparelho permanece aberta.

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
- [ ] **Celular.** Encontros continua bloqueado por configuração em apps.json. Os 26 ícones estão mapeados. Testar desbloqueios, notificações, retorno ao mapa e navegação dos aplicativos. Mensagens e lembretes usam opções predefinidas.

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
