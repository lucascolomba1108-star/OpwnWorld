# Auditoria do OpwnWorld · P1, P2 e P3

Esta revisão parte de `6849e9b` na branch `audit-claude`. O projeto Unity em C# é o alvo. O protótipo independente de `tools/Mobile` e os APKs antigos não recebem estas alterações.

## O que mudou e como testar

| Prioridade | Entrega | Como conferir |
|---|---|---|
| P1 | Três vidas e recuperação de gravação | Abra uma vida em cada espaço. A antiga fica em Vida 1. Se a leitura falhar e houver cópia, o menu oferece recuperar a gravação anterior. Falhas de escrita geram aviso. |
| P1 | Celular e navegação | Há 26 símbolos distintos para os aplicativos desbloqueados, transição de painel, rolagem no menu inicial, controle analógico gradual e tolerância de toque para pessoas e objetos. Testar texto, teclado e bordas em telas pequenas. |
| P1 | Quatro estádios | Toque na bilheteria ao lado da entrada. Cada local tem cor e cobertura próprias. Todos mantêm a mesma quadra de 16 × 12 no mapa. O campo de partida é outra cena. |
| P1 | Personagens | Há variações de postura e caminhada, olhar para o interlocutor, ajustes de expressão, aproximação em apertos de mão e abraços, correções na bola e nos saltos. |
| P2 | Celular → Agenda → Vida no bairro | Ative convites. A cada três dias, se houver um vínculo elegível, um conhecido pode propor horta, música ou histórias da família. A atividade altera a relação e pode dar comida, prática musical ou uma reação familiar. O convidado pode ficar fora da cena quando não há espaço ou quando seu avatar já está longe. |
| P2 | Escola e intercâmbio | Clube de leitura para menores de 18 anos, jornal dos 12 aos 17, viagens para estudantes dos 12 aos 17. A aprovação da bolsa também leva à cidade de destino. A temporada dura sete dias no calendário do jogo. Assista às aulas na hospedagem e pesquise em três dias diferentes. A volta concede comunicação e disciplina se o projeto estiver completo. |
| P2 | Imóveis e economia | Quatro pinturas para casa e negócios próprios, com custo corrigido pelos preços. A Agenda mostra renda, parcelas, aluguel, atrasos e poder de compra. As fachadas e os interiores usam cores do bairro. |
| P3 | Som, torcida e desempenho | Ambiência por cidade, efeitos de atividades, bandeiras reagindo aos pontos, dicas contextuais e controle de qualidade no painel do personagem. Em locais cheios, moradores distantes usam modelos mais simples. O ajuste automático de qualidade já existia. |
| P3 | Integração contínua | O fluxo de push e pull request executa a suíte .NET, confere os ícones, testa as cenas em três qualidades e guarda relatórios identificados pelo commit. A execução remota depende da publicação do fluxo no GitHub e de Actions habilitado. |

## O que os testes mostram

Foram aprovados 127 casos distintos de simulação ao longo das rodadas locais. A contagem exclui repetições entre suítes. Os testes de cenas e articulações são adicionais.

- Os scripts C# compilaram com referências do Unity, com e sem código do editor. A ferramenta de exportação compilou com um aviso de API obsoleta em `Simulation/Core/Json.cs`.
- O cenário de teste executou e encerrou 398 atividades, 107 rotinas profissionais, 19 ações de música e esporte e as nove ações de bairro nas qualidades baixa, média e alta. Ele usa uma casa de teste e controladores simulados. A execução não comprova que todo estabelecimento tem o móvel certo.
- O catálogo cobre 437 eventos. Os 205 eventos de vida antes recebiam conversa por padrão. Agora há 25 gestos nesse grupo, com 43 conversas intencionais. As profissões combinam 44 gestos em 107 rotinas. A verificação também consulta 93 IDs ou prefixos de ações. A extração estática não percorre todos os menus dinâmicos.
- Foram avaliados 71 movimentos em quatro idades e três níveis de detalhe, totalizando 852 casos. Os 20 movimentos com pontos de contato monitorados tiveram 20.640 amostras com peso de ajuste completo. O maior desvio do pulso em relação ao alvo foi 4 mm. No drible, o alvo girava com a bola e o desvio chegava a 24 cm. O novo cálculo usa o centro da bola. As medidas não verificam colisão de cada dedo com a superfície.
- Nos cumprimentos, a distância máxima entre pulsos ficou em 20,2 cm na amostra. O teste do abraço verifica as poses dos dois personagens e a limpeza da cena. Rever mãos e braços em alturas desiguais, móveis próximos e terrenos inclinados.
- O salto de arremesso, cortada e bloqueio estava desconectado da função que animava o corpo. A manchete também precisava de pose própria. Os testes agora verificam a postura no instante da ação. Foram conferidos 303 resultados sintéticos e amostrados 327 lances. Em dez finalizações por modalidade, a maior distância entre articulação e centro da bola foi 13,1 cm no futebol, 22,7 cm no basquete e 23,1 cm no vôlei. Esses valores incluem o raio da bola e a distância do pulso ou tornozelo até a superfície de contato.
- A versão 0.7 abriu no teste de migração. Foram simulados arquivo temporário parcial, interrupção durante renomeação, arquivo inválido, recuperação de cópia, erro de escrita e exclusão. A mensagem de erro de gravação nos registros de cena é provocada pelo teste de diretório inválido.

## Pendências por risco

1. **Android e Unity.** Ainda falta instalar um build desta revisão, testar suspensão durante gravação, modo avião, retorno de partida, troca de vida, teclado e toque em tela pequena. Medir tempo de quadro, memória e aquecimento em locais cheios. Não há FPS de aparelho neste relatório.
2. **Economia.** A simulação de 100 anos conservou o dinheiro total e passou por duas gerações, com um sucessor escolhido da cidade. No ano 60, em preços iniciais, o caixa familiar médio descontados os atrasos foi −8.140,80 em Golden Hills e +4.392,85 em Riverside. No ano 100, o tesouro atingiu 12,28 milhões e o saldo pessoal mais poupança menos empréstimos chegou a 79.634,09. Essas contas têm escopos diferentes. O CSV acompanha os bairros do mapa ativo em cada ano. Repetir com outras sementes, medir patrimônio imobiliário e investigar a capacidade de pagar aluguéis antes de recalibrar impostos.
3. **Variedade visual.** As cenas compartilham gestos, a torcida ainda é simplificada, várias decisões aparecem em um palco separado e ações administrativas podem ser imediatas. A pintura altera materiais. Os estádios seguem uma planta comum. Faltam revisão artística no aparelho, sincronização de áudio e teste de contatos em cada ambiente.
4. **Regressões.** A rodada local usou suítes selecionadas. Falta a suíte integral do commit no GitHub e uma execução com o motor real. O teste de mídia externa usa o exportador do projeto. O vídeo mostra seis movimentos isolados em um cenário de teste.
