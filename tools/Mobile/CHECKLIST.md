# OpwnWorld 0.3 • Liberdade de escolha

O jogador escolhe como passar o dia. Uma escolha interessante muda pelo menos uma possibilidade futura. A prioridade é testar isso no celular.

## Implementado no protótipo

- [x] Tirar o objetivo obrigatório e o controle fixo. Guiar a personagem com um toque ou arrastando o dedo.
- [x] Permitir mudar nome, camiseta, cabelo e tom de pele. Registrar as últimas 80 entradas no diário.
- [x] Entrar na casa, na kitnet alugada e na sala de aula, tocar nos móveis e sair para a rua.
- [x] Criar quadrinhos e marmitas, guardar itens, presentear e vender em praças.
- [x] Estudar, treinar, participar de torneios, fazer shows ou seguir uma carreira com remuneração ligada ao estudo.
- [x] Marcar encontros, lembrar a interação mais recente e alterar a amizade ao cumprir ou perder um compromisso.
- [x] Liberar namoro, casamento e separação aos 18 anos.
- [x] Cobrar aluguel a cada três dias, avisar antes da cobrança e oferecer retorno à família se faltar dinheiro.

## Verificação da versão

- [x] Conferir a assinatura do APK 0.3 e comparar o certificado com a versão 0.2.
- [x] Conferir toque no chão, fachada, controle por arrasto, pinça, mapa e conversa no Chromium.
- [x] Conferir rotas dos móveis, estoque, encontro, ausência, aluguel e retomada de partida no Chromium.
- [x] Abrir partida simulada no formato 0.2, usar a escrivaninha por toque, verificar o diário e recarregar a camiseta escolhida.
- [x] Verificar as rotas dos oito bairros, ônibus, aniversário e salário no Chromium.
- [ ] Instalar como atualização no Android, sem desinstalar a versão anterior. Conferir dados após fechar e reabrir o aplicativo.
- [ ] Verificar a interface em aparelhos com recorte e telas pequenas. Fazer escola → praça → ônibus → volta para casa com uma mão.
- [ ] Medir quadros por segundo, temperatura e memória por dez minutos na Vila e na Avenida Lima Nova. Meta inicial de 30 quadros por segundo.
- [ ] Testar suspensão, rotação e recuperação após perda do contexto WebGL no aparelho.

## Próximas etapas

1. **Dar autonomia aos moradores.** Definir casa, escola, trabalho e agenda individual. Fazer um amigo chamar o jogador por iniciativa própria. Hoje os pedestres ainda se repetem entre bairros.
2. **Dar profundidade aos relacionamentos.** Adicionar decisões do outro personagem, mudança de casa, orçamento compartilhado e família. Hoje namoro e casamento têm regras simples de idade e amizade.
3. **Ampliar o uso dos espaços.** Animar sentar, cozinhar e estudar. Incluir posicionamento de móveis, mercado e escritório visitáveis. Hoje as ações dos objetos abrem menus.
4. **Dar continuidade aos negócios.** Incluir fornecedores, custos, concorrência, clientes habituais e contratação de funcionários.
5. **Revisar a cidade e os personagens.** Diferenciar ruas e arquitetura de cada bairro, testar tráfego, escadarias, personagens articulados e animações no aparelho.
6. **Integrar ao projeto principal.** Avaliar o que levar ao Unity. A versão móvel em Three.js ainda tem uma simulação e arquivos de partida próprios.
