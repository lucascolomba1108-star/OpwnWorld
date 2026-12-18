# Cidade em obras

## Decisões da primeira versão

- A cidade aproveita onze lotes de 8 × 7 m no mapa existente. A prefeitura inicia até sete obras conforme o número de famílias e de locações. Dois endereços ficam reservados à iniciativa do jogador. A cada estação de sete dias, pode começar uma obra pública se houver demanda e fonte de financiamento. O perímetro viário continua fixo.
- O registro da construtora é por personagem. O terreno pode ser comprado antes do registro. Notícias e Vida no bairro abrem a gestão no Unity. O teste para PC oferece o atalho Obras.
- Cada obra tem uma conta de reserva própria. A cada etapa sai uma parcela para um funcionário e um fornecedor locais. A obra pública usa saldo do Tesouro ou empréstimo de uma empresa com caixa. O contrato de financiamento prevê 5% de juros totais e amortização com 80% do aluguel. Cada transferência tem uma origem e um destino. A conta agregada do mundo e o Tesouro continuam podendo assumir saldos negativos no restante da economia.
- O prédio aceita um a seis pisos. A planta, a fachada, o uso e o número de pisos ficam fixos após a contratação. Só o térreo é navegável. Até seis móveis ocupam posições predeterminadas, com troca entre elas. O acesso pode passar de dois para três metros. Integrantes da associação também podem custear essa melhoria nos prédios municipais.
- A cada estação, uma empresa com funcionários e pelo menos quatro aluguéis em caixa pode alugar um único prédio mobiliado. O locador não pode controlar a empresa locatária. Até duas pessoas por piso passam a trabalhar na filial ou usar o alojamento na rotina diária. A empresa de origem e o domicílio legal continuam os mesmos.
- A sucessão transfere terrenos, registro e obras em execução. O save conserva o estado dos projetos e recria o mapa ao carregar. O conteúdo original continua disponível para novas partidas.

## Acompanhamento das 21 experiências

Referência em [Vidas e gerações](VIDAS-E-GERACOES.md). A coluna de validação indica o que falta implementar ou comprovar antes de fechar cada experiência.

| Prioridade e tema | Entregue nesta etapa | Próxima validação ou lacuna |
|---|---|---|
| P0 Memória familiar | Registro por testemunha e lembranças preservadas na sucessão | Diálogo espontâneo e teste da memória específica de um vizinho |
| P0 Amizade | Convite recorrente, passeio e encerramento | Reencontro contextual depois de mudar de escola |
| P0 Cuidado | Apoio, custos e cansaço na busca dos filhos | Conflitos reais entre creche, consulta e plantão |
| P0 Bairro | Construção, entrada ampliada, associação, circulação de funcionários | Votação, feira e recuperação de quadra |
| P0 Continuidade | Pessoa adulta de confiança como sucessora, imóveis herdáveis | Testar no cliente nativo uma vida sem filhos até o fim |
| P0 Objeto de estimação | Bicicleta com desgaste, reparo, presente e devolução | Revenda com histórico de donos e foto |
| P1 Primeira infância | História e sono com efeitos na criança | Lembrança de longo prazo pela criança |
| P1 Identidade | Conversa privada sem registro | Aparência e mudança de grupo |
| P1 Separação | Visitas de fim de semana ligadas à guarda e pensão | Férias, transporte e renegociação escolar |
| P1 Família recomposta | Rede de apoio escolhida por confiança | Mediação com padrastos e irmãos |
| P1 Saúde | Acompanhamento periódico com retorno | Condições crônicas individualizadas e terapia |
| P1 Acessibilidade | Entrada ampliada muda a grade compartilhada | Percurso completo sem barreiras e adaptações de trabalho |
| P1 Envelhecimento | Recusa por confiança e mentoria | Decisões autônomas de moradia e apoio |
| P1 Luto | Aniversário e consulta às memórias | Reações divergentes e escolha de pertences |
| P1 Trabalho | Aprendizado de comunicação com mentor | Indicação profissional e reaproveitamento de experiência |
| P1 Moradia | Comparação de aluguel, caução e caminhada estimada | Comparar ônibus, segurança e apoio |
| P1 Comunidade | Associação e coletivo musical com encontro semanal e saída livre | Agenda organizada pelos próprios moradores |
| P2 Planejamento | Pausa reversível das tentativas de gravidez | Percursos opcionais de fertilidade e menopausa |
| P2 Migração | Viagens existentes, mudança de endereço registrada e obras persistentes | Reencontro ao retornar e evolução cultural em cidades distantes |
| P2 Cultura | Música em dupla retomada no coletivo | Adoção independente da criação por outras casas |
| P2 Compartilhamento | Prévia, leitura e exportação de cartão de texto no PC | Versão nativa e seleção individual dos registros |

## Limites técnicos

O cliente de teste usa a simulação em C# e telas próprias. Minijogos, ações que dependem do Unity, cenas e animações nativas precisam de uma compilação nativa. Ainda exigem avaliação em aparelho o custo de reconstruir a cidade durante obras, o desempenho com várias construções simultâneas e a aparência dos prédios em todos os níveis de detalhe. Faltam expansão de ruas e serviços para fora do mapa, estoque físico de materiais, contratos de construção para terceiros e unidades independentes nos pisos superiores.
