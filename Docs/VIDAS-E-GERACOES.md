# Uma cidade que se lembra da sua família

**Proposta para OpwnWorld** · Estudo de direção de jogo e produto

A melhor razão para comprar este jogo seria querer descobrir o que acontece com a família que você criou. A melhor razão para abrir outra partida seria saber que, com o mesmo começo, aquela família poderia ter mudado a cidade de outro jeito.

Minha recomendação é testar essa promessa com duas gerações, uma rua e uma decisão que mude um lugar de verdade. O jogador pode querer viver uma vida inteira no mesmo bairro. Uma campanha focada em riqueza, fama ou poder excluiria essa possibilidade.

## 1. O que aprender com Spore

### Como ganhou atenção

Will Wright já era conhecido por SimCity e The Sims. A demonstração pública de 2005 mostrava uma ideia fácil de contar e difícil de imaginar funcionando. Uma criatura desenhada pelo próprio jogador saía do editor, aprendia a andar com o corpo que ele inventou e podia, muito depois, ocupar a galáxia. A tecnologia virava uma cena que valia mostrar a alguém.

Em junho de 2008, antes do jogo completo de setembro, o Creature Creator chegou em uma versão limitada gratuita e uma versão paga. A pessoa experimentava a melhor parte da proposta e já tinha algo seu antes de comprar o restante. A Sporepedia ajudava a distribuir criações. Um desenho estranho podia circular como imagem ou vídeo e depois reaparecer no universo de outro jogador. A distribuição era assíncrona, sem exigir que amigos jogassem juntos.

A EA anunciou um milhão de cópias vendidas em menos de três semanas. Esse marco histórico mede o lançamento. Não revela quanto tempo as pessoas permaneceram, quantas vieram pelo editor ou por que cada uma pagou.

### O que podia sustentar uma sessão

| Mecanismo | O que o jogador queria descobrir | Tradução original para OpwnWorld |
|---|---|---|
| Criar e ver em movimento | Como vai andar o bicho que inventei? | Como a família que montei se comporta no café da manhã? |
| Escolhas com efeito visível | Como minhas peças mudam o que consigo fazer? | O que muda se eu emprestar a bicicleta, guardar o dinheiro ou dividir o quarto? |
| Mudança de escala | O que aparece depois da criatura, tribo e civilização? | Como um hábito de criança afeta meu trabalho, minha casa e, se eu quiser, a vizinhança? |
| Descoberta assíncrona | Que criação diferente vou encontrar? | Posso importar a família ou comércio de um amigo e descobrir o rumo que tomam na minha cidade? |
| Autoria e surpresa | Quero mostrar o absurdo que aconteceu | Um cartão opcional com a foto antiga, a atual e a consequência da escolha, sem dados pessoais reais |
| Recomeço | E se eu tivesse evoluído de outro jeito? | Voltar a uma decisão em uma cópia do save e comparar duas versões do mesmo lugar |

**O alerta mais importante** é a perda de profundidade na transição entre fases. As cinco etapas de Spore variavam muito de gênero. Críticas da época destacavam a força dos editores e a simplicidade de certas etapas, além da repetição no espaço. O lançamento também sofreu reação contra o DRM. Nesta proposta, virar adulto tem de aumentar a liberdade sem inutilizar tudo que se aprendeu na infância. O jogador continua podendo cozinhar, jogar bola, visitar a avó e errar.

**Limite da pesquisa** — A rede deste ambiente devolveu HTTP 403 ao consultar EA, Steam e Wikipédia. O contexto histórico acima vem de conhecimento prévio. Os mecanismos de retenção e compra são hipóteses de design. Não consultei métricas internas, séries atuais de jogadores nem pesquisas de intenção de compra. Antes de usar o marco comercial em um pitch, conferir o comunicado de setembro de 2008 da EA sobre o primeiro milhão.

Pontos de partida para conferência, sem verificação online nesta rodada — [EA](https://www.ea.com/games/spore/spore), [Sporepedia](https://www.spore.com/sporepedia), [jogo na Steam](https://store.steampowered.com/app/17390/SPORE/), [Galactic Adventures](https://store.steampowered.com/app/24720/Spore_Galactic_Adventures/). A existência de expansões mostra oferta comercial, sem estabelecer a taxa de conversão.

## 2. O que já existe e onde a experiência se rompe

A leitura dos arquivos de conteúdo encontrou **410 IDs distintos de atividades**, 107 entradas de profissões, 63 cursos, 9 clubes, 132 tópicos de diálogo e 26 aplicativos. São registros de catálogo. A contagem não atesta que todos tenham um minijogo, uma animação própria ou uma consequência persistente.

- `Youth/YouthSystem.cs` já relaciona mesada, escola, castigo, popularidade e clubes. `NPC/NpcMinds.cs` trata de metas, humor, lembranças e reações. `NPC/InitiativeSystem.cs` permite que moradores tomem iniciativa.
- `Relationships/FamilySystem.cs` e `KinSystem.cs` já cobrem gravidez, adoção, coabitação, separação, pensão, testamento e animais. Há ações de cuidado de bebês e idosos, terapia, fisioterapia, voluntariado, aniversário e montagem de álbum. Uma atividade disponível é um ponto de partida para uma relação que continua amanhã.
- `Relationships/Succession.cs` procura filhos, netos e bisnetos. É possível continuar a partir dos seis anos, sujeito a condições como um responsável para menores. O código transfere fazendas, itens e parte dos atributos. Reputação pode começar em até 40% da anterior como piso, se a própria já não for maior. Mantém até 12 registros de ancestrais com nome, datas, causa da morte e patrimônio deixado.
- Na sucessão, o jogo limpa memórias, rancores e fofocas sobre o protagonista anterior. Isso evita que o herdeiro seja tratado como se fosse a pessoa falecida. Também remove uma fonte valiosa de histórias. O telefone é recriado preservando notícias. Móveis e garagem são reiniciados se o sucessor mora em outra casa.

**A primeira mudança técnica que eu faria** seria registrar separadamente um pequeno conjunto de fatos testemunhados antes da troca de protagonista. Cada fato guardaria quem fez o quê, com quem, quando, onde, quem viu e o que mudou. O filho não herda a culpa. Um vizinho pode lembrar que a mãe o ajudou e decidir oferecer um estágio. Outro, que nunca ouviu essa história, não reage. Limitar registros por pessoa e por endereço, manter marcos familiares e testar migração de saves antigos.

## 3. Um teste de 20 minutos

O cenário usa uma rua de São Paulo fictícia com uma oficina, um ponto de ônibus e uma quadra. Oferecer avanço de tempo opcional para o teste. A passagem acelerada serve para enxergar consequências em uma sessão.

1. **Minutos 0 a 3** — Escolher duas pessoas da casa, um vínculo e um objeto de valor afetivo. A criança tenta consertar uma bicicleta. Alguém aparece para ajudar ou pedir a ferramenta emprestada.
2. **Minutos 3 a 8** — Só há tempo para uma coisa. Ajudar a vizinha na oficina, disputar a final da escola ou cuidar do irmão para o responsável trabalhar. Cada caminho tem um benefício legítimo. Uma pessoa observa e pode lembrar.
3. **Minutos 8 a 14** — Na adolescência, a oficina oferece um turno, o time pede ajuda com um campeonato ou o irmão convida para um projeto. O convite menciona a escolha anterior. Recusar abre outra saída.
4. **Minutos 14 a 18** — Na vida adulta, transformar a garagem em oficina, usar a quadra para uma escolinha ou organizar uma rede de cuidados. Mostrar fachada, rotina e moradores diferentes ao passar pela rua.
5. **Minutos 18 a 20** — Jogar uma cena como descendente, aprendiz ou pessoa próxima, sem exigir filhos. A bicicleta pode estar em uso, exposta ou ter sido vendida. Um morador conta uma história precisa. Permitir continuar livremente ou comparar outro caminho sem destruir o save.

**Critério de sucesso** — Depois da sessão, o jogador consegue dizer sem dica o que mudou, por causa de qual ação e quem percebeu. Se ele só lembra que ganhou pontos, a consequência ficou abstrata demais.

## 4. Experiências humanas para aprofundar

A lista distingue lacunas prováveis de sistemas existentes que precisam de continuidade. A análise é de código e catálogos, sem uma partida completa de todas as rotas.

| Prioridade | Experiência | Próxima situação jogável | Como verificar |
|---|---|---|---|
| P0 | Memória familiar | Um vizinho reconhece o nome da mãe e conta uma história específica | Uma testemunha lembra depois de salvar e recarregar. Um desconhecido não lembra |
| P0 | Amizade duradoura | Dois colegas criam uma tradição, mudam de escola e se reencontram | O reencontro recupera a tradição e permite retomá-la ou encerrar o ciclo |
| P0 | Tempo de cuidado | O plantão coincide com a saída da creche e a consulta da avó | Dividir tarefas muda cansaço, dinheiro e disponibilidade de duas pessoas |
| P0 | Mudança do bairro | Convencer vizinhos a recuperar a quadra ou montar uma feira | A obra altera geometria, rotas, horários e frequência de pessoas no save |
| P0 | Vida sem descendentes | Escolher afilhado, aprendiz ou amigo como continuador da história | É possível concluir o arco sem casamento, filhos ou patrimônio |
| P0 | Objetos de estimação | A bicicleta usada passa por conserto, venda e reencontro | O mesmo objeto conserva desgaste, donos e foto antiga |
| P1 | Primeira infância | Jogar como responsável em cenas breves de linguagem, vínculo e sono | A rotina de cuidado afeta lembranças e confiança, sem definir o futuro |
| P1 | Puberdade e identidade | Conversar com um adulto confiável, mudar de visual ou de grupo | Respostas respeitam privacidade e evitam impor um caminho único |
| P1 | Família após a separação | Definir dias em cada casa, férias, transporte e decisões escolares | A agenda funciona junto com a pensão e permite renegociar |
| P1 | Famílias recompostas | Mediar relação com padrastos, irmãos de casas diferentes ou família escolhida | O parentesco não concede intimidade automática |
| P1 | Saúde de longo prazo | Consultas, manejo de condição crônica, adaptação e acompanhamento terapêutico | Plano de cuidado muda opções futuras, sem cura instantânea |
| P1 | Deficiência e acessibilidade | Escolher uma rota acessível, adaptar casa ou trabalho e cobrar melhorias | Uma rampa altera a navegação real e beneficia outras pessoas |
| P1 | Envelhecimento | Negociar autonomia, aposentadoria, moradia, redes de apoio e mentoria | A pessoa idosa decide e inicia ações, inclusive recusando ajuda |
| P1 | Luto ao longo do tempo | Aniversários, lembranças contraditórias e escolhas sobre pertences | Familiares reagem de formas diferentes meses depois do funeral |
| P1 | Trabalho e vocação | Ter um mentor, mudar de área, perder a vaga e reutilizar competências | Um contato e uma técnica aprendida abrem um caminho diferente |
| P1 | Moradia e desigualdade | Comparar aluguel, tempo de ônibus, segurança e apoio da vizinhança | Mudar de endereço altera o dia e os vínculos, sem tratar pobreza como caráter |
| P1 | Relação com a comunidade | Participar de uma associação, coletivo cultural, grupo religioso ou secular | Cada grupo mantém uma agenda e permite entrar ou sair livremente |
| P2 | Saúde reprodutiva | Planejamento familiar, infertilidade, menopausa e decisão de não ter filhos | Conteúdo sensível opcional, com trajetórias de igual valor |
| P2 | Migração e pertencimento | Recomeçar em outra cidade, manter vínculos e voltar para uma visita | Pessoas e lugares continuam evoluindo durante a ausência |
| P2 | Cultura e autoria | Criar receita, festa, música ou uniforme que outros moradores adotem | A criação reaparece em outra casa, clube ou geração |
| P2 | História compartilhável | Exportar um cartão de família, casa ou negócio com prévia de permissões | Compartilhamento optativo, dados fictícios e importação segura, sem scripts |

## 5. O que vender e como verificar a vontade de pagar

Em uma adaptação para celular eu testaria uma demonstração gratuita com uma história curta completa e compra única para continuar no mesmo save com tempo livre, editor completo e múltiplas gerações. A pessoa precisa conhecer o limite antes de começar. O cartão final, o save local e a opção de repetir a demonstração ficam disponíveis mesmo sem comprar.

A primeira oferta deveria aparecer depois de uma consequência positiva que a própria pessoa criou. Nunca no funeral, na doença ou sob ameaça de perder uma família. Manter acessibilidade, segurança do save e representação básica fora de cobranças extras. Só considerar expansões após comprovar que o jogo base sustenta uma segunda vida. Exemplos de expansão seriam outra região com profissões e festas próprias ou ferramentas avançadas de criação.

**Teste proposto para o Brasil** — Primeiro observar 12 a 20 pessoas sem conduzir suas escolhas. Dividir entre fãs de criação, simulação social e gestão. Em seguida comparar, com público maior e distribuição aleatória, uma abertura focada no editor e outra em uma escolha com consequência. Medir por grupo e plataforma.

| Pergunta | Medida |
|---|---|
| A promessa ficou clara? | Tempo até a primeira ação que muda a cena e percentual que descreve a relação de causa e efeito |
| O que fez voltar? | Retorno nos dias 1 e 7, primeiro reencontro visto e continuação voluntária de uma história |
| Existe apego? | Quantos escolhem rever uma pessoa ou lugar quando não há prêmio nem objetivo obrigatório |
| A próxima geração interessa? | Inícios de segunda geração entre pessoas que chegaram à opção, acompanhados de minutos jogados nela |
| Qual oferta parece justa? | Em protótipo, testar R$ 19,90 e R$ 29,90 como hipóteses, deixando claro que não há cobrança. Depois medir compra real, reembolso e receita líquida por instalação em teste autorizado |

Cliques em uma oferta não são vendas. Comparar a receita por instalação junto com retenção, reembolso e relatos de frustração. Não há base aqui para prever faturamento ou afirmar que um preço é ideal.

## 6. Ordem de desenvolvimento

1. Registrar testemunhas, marcos familiares e histórico de um objeto. Criar testes de sucessão e compatibilidade de saves.
2. Construir a rua e as três consequências. Validar também a recusa e a vida sem filhos.
3. Exibir duas fotos da mesma rua no celular do jogo, com a frase de quem testemunhou a mudança. Oferecer exportação opcional do cartão.
4. Testar a sessão em Android, incluindo a área arborizada e a troca de geração. Medir desempenho e verificar se as escolhas ficam claras sem explicação.
5. Só ampliar a quantidade de bairros e conteúdos quando os jogadores procurarem espontaneamente novas histórias na rua existente.
