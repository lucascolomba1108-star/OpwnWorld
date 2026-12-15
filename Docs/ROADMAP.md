# OpwnWorld — Roadmap de implementação

O projeto avança em etapas verificáveis. Cada etapa termina com algo que pode ser conferido: um teste, uma
execução em linha de comando ou uma tela jogável.

## Etapa 0 — Fundação (feita)

- [x] Estrutura do projeto Unity 6 + URP (pacotes, assemblies, script de configuração do editor)
- [x] Camada de simulação independente do motor, com leitor de JSON e aleatoriedade determinística
- [x] Projetos auxiliares para testar e compilar fora do Unity (`tools/`)

## Etapa 1 — Simulação do MVP (feita, coberta por testes)

- [x] Calendário de ano curto (4 estações de 7 dias), relógio e virada de dia/estação/ano
- [x] Personagem com atributos, necessidades, habilidades, histórico e envelhecimento
- [x] Necessidades (saúde, energia, alimentação, higiene, bem-estar, estresse)
- [x] Dinheiro e despesas: contas da casa, mesada, orçamento pessoal, poupança
- [x] Economia fechada com ciclo de expansão e recessão
- [x] Escola básica do 1º ano à escola secundária, provas, aprovação, cursos e universidade
- [x] Motor genérico de profissões com 15 profissões em dados
- [x] Relacionamentos (família, colegas, amigos, namoro, casamento)
- [x] 14 famílias e 34 moradores com rotina, emprego e vida abstrata
- [x] Eventos com decisões (vida, trabalho, gestão)
- [x] Rotina semanal automática e avanço de vida com resumo e interrupção
- [x] Celular com aplicativos liberados por idade e condição
- [x] Compra e administração de estabelecimentos
- [x] Salvar e carregar
- [x] Velhice: aposentadoria do jogador, herança e chegada de novas famílias quando o bairro esvazia

## Etapa 2 — Mundo jogável em 3D (código escrito; falta validar no editor)

- [x] Bairro pobre gerado por código: casa do jogador, casas vizinhas, escola, supermercado, praça, bazar,
      lanchonete, ponto de ônibus
- [x] Câmera isométrica ortográfica com seguimento suave e zoom por pinça
- [x] Movimento por toque com desvio de obstáculos
- [x] Corte de paredes e telhado ao entrar em prédios
- [x] Bonecos low-poly que mudam com a idade
- [x] Vizinhos visíveis no lugar onde estão
- [x] HUD mínimo, painel contextual, celular, agenda, mapa e avanço de vida
- [ ] **Abrir no Unity 6, apertar Play e corrigir o que só aparece rodando** (materiais, texto, toque)
- [ ] Gerar build Android e testar em aparelho

## Etapa 3 — Polimento do MVP

- [ ] Animações de andar e de ação (hoje o boneco desliza e balança)
- [ ] Sons e música ambiente
- [ ] Ciclo visual de dia e noite mais rico, clima
- [ ] Tutorial curto no primeiro dia
- [ ] Ajuste fino de balanceamento com partidas reais
- [ ] Acessibilidade: tamanho de fonte, contraste, modo canhoto

## Etapa 4 — Cidade maior

- [ ] Bairro comercial e bairro nobre como mapas próprios (hoje são destinos do ônibus, fora do mapa)
- [ ] Carregamento de bairros sob demanda
- [ ] Moradias melhores visitáveis, veículos
- [ ] Mais vizinhos, com filhos, heranças e mudanças de casa

## Etapa 5 — Profundidade

- [ ] 100+ profissões (só dados) e carreiras com ramificações
- [ ] Investimentos, crédito e financiamento
- [ ] Filhos do jogador e continuidade por gerações
- [ ] Saúde detalhada (doenças crônicas, plano de saúde)
- [ ] Política local, crimes e justiça
- [ ] Aplicativos do celular marcados como "Em breve" (investimentos, marketplace, relacionamentos, transporte)

## Etapa 6 — Lançamento

- [ ] Salvamento na nuvem opcional
- [ ] Localização (inglês, espanhol)
- [ ] Monetização que não venda progresso nem crie energia artificial (cosméticos, expansões)
- [ ] Telemetria de balanceamento com consentimento

## Como medir cada etapa

| Etapa | Critério de pronto |
|---|---|
| 1 | `dotnet test tools/SimTests/SimTests.csproj` passa; `SimRunner` vive uma vida inteira com dinheiro conservado |
| 2 | Do início ao primeiro salário sem sair do celular: andar, estudar, trabalhar, avançar um ano, salvar e voltar |
| 3 | Dez pessoas jogam 30 minutos sem precisar de explicação |
| 4+ | Novo conteúdo entra só por dados, sem regressão nos testes |
