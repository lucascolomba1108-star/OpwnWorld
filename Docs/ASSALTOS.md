# Assaltos planejados, tiroteio e fuga

Três sistemas que se encaixam: o **assalto** (joalheria, agência de banco, Banco Central), a **troca de tiros** e a
**fuga**. Tudo é regra de jogo: chances mostradas antes de cada escolha, consequências em dinheiro, pena e saúde.
O código está em `Simulation/Crime/CrimeHeist.cs`, `CrimeAction.cs`, `HeistPages.cs` e `HeistDefs.cs`; os números, em
`Resources/Content/heists.json`.

## A ideia

Um assalto não é uma rolagem só. É uma sequência de escolhas em que **o alarme é o relógio**: cada momento lá dentro
enche a sacola e sobe o alarme. Sair cedo é sair andando com pouco. Ficar é levar mais e sair correndo, ou não sair.

Nada muda de mãos antes de o jogador estar longe: o que está na sacola de quem é preso nunca saiu do lugar.

## 1. O plano

Em joalherias, agências e no Banco Central aparece **Planejar um assalto** (só para quem já tem algum passado fora da
lei: ninguém vê essa opção no próprio banco por acaso). A tela mostra:

| O que | Como se descobre |
|---|---|
| O que você sabe do lugar (0 a 100%) | **Observar o lugar**: 1 h com o lugar aberto. Inteligência e furtividade ensinam mais por visita |
| Seguranças | a partir de 30% |
| Cofre (simples, reforçado, dos mais difíceis) | a partir de 50% |
| O que há para levar (valor aproximado) | a partir de 70% |
| Polícia na região | sempre (vem do bairro e do que a prefeitura decidiu) |

Quem **trabalha no lugar** já começa conhecendo 60%. O passado conta.

Conhecer o lugar deixa o alarme mais lento, melhora as chances de entrada, acelera o cofre e deixa menos provas.

### O grupo

Quatro funções, cada uma ocupada por um **morador de verdade** (a parte dele vai para a conta dele):

| Função | O que faz | Habilidade | Parte (nível médio) |
|---|---|---|---|
| Motorista | dirige na fuga | Direção | 12% |
| Técnico | cuida do alarme e ajuda no cofre | Elétrica | 14% |
| Cobertura | segura a porta; ajuda a render e no tiroteio | Segurança | 12% |
| Olheiro | avisa cedo: o alarme anda mais devagar | — | 7% |

A cada temporada, três pessoas aceitariam cada função. Gente melhor cobra mais e **só segue um nome conhecido**
(nome na rua). O grupo se desfaz depois do serviço. Quem é fraco pode falar demais depois (mais provas no caso).

### Os três alvos

| | Joalheria | Agência de banco | Banco Central |
|---|---|---|---|
| Leva | peças (precisam de comprador) | dinheiro do caixa da agência (no máximo 30% do que ela tem) | dinheiro da reserva do país |
| Nome na rua | 10 | 35 | 90 |
| Conhecer o lugar | 30% | 50% | 100% |
| Grupo | 0 a 2 | 1 a 3 | 3 a 4 |
| Seguranças | 1 | 2 | 4 |
| Polícia no lugar depois | 7 dias | 14 dias | 56 dias |
| Gravidade (pena) | 3 | 4 | 4 |

### Duas formas de entrar

- **De madrugada, sem barulho**: das 22h às 5h, com kit de arrombamento. O alarme anda mais devagar.
- **De dia, armado**: com o lugar aberto, com uma arma. Mais rápido e mais barulhento.

## 2. Lá dentro

Primeiro a entrada, com duas opções (cada uma mostra a chance):

- Sem barulho: **forçar a porta dos fundos** (furtividade) ou **cuidar do alarme antes** (elétrica ou o técnico; dando
  certo, o alarme anda a pouco mais da metade).
- Armado: **anunciar o assalto** (carisma, porte, tamanho do grupo) ou **render os seguranças primeiro** (segurança ou
  a cobertura; dando certo, ninguém reage lá dentro; dando errado, tiro).

Depois, a cada momento:

- **Encher a sacola**: o que está à mão. Uma parte do total fica no cofre.
- **Trabalhar no cofre**: leva vários momentos. Aberto, o resto fica à mão.
- **Sair agora**.

Cada escolha soma ao alarme. Segurança que não foi rendido pode reagir.

| Alarme ao sair | O que acontece |
|---|---|
| abaixo de 55 | sai andando: menos atenção da polícia e metade das provas |
| de 55 a 99 | fuga, com vantagem maior quanto mais cedo saiu |
| 100 | a polícia está na porta: **sair atirando**, **correr pela lateral** ou **se render** |

## 3. Troca de tiros

Rodada por rodada, com duas barras: a **pressão deles** e a **sua cobertura**.

| Escolha | Efeito |
|---|---|
| Atirar | chance de acertar (Segurança, a cobertura do grupo, a sua posição); acertando, a pressão cai. Quem atira se expõe |
| Ficar abaixado | risco bem menor, cobertura melhor; mas chegam mais viaturas |
| Correr para fugir | chance cai com a pressão; falhando, o risco é maior |
| Largar a arma e se render | preso, vivo, pena pela metade |

A cada rodada chegam reforços. Com a pressão em zero o caminho abre e começa a fuga.

Ferido até saúde 15, o jogador fica **gravemente ferido** e é avisado: continuar é arriscar a vida. Atingido de novo
nesse estado, pode morrer (o jogo segue pela sucessão, como em qualquer morte) ou cair e ser preso.

Ter atirado abre um caso à parte, **troca de tiros** (gravidade 4), mais pesado a cada pessoa atingida.

## 4. Fuga

Trecho por trecho, com duas barras: a **vantagem** (0 = alcançado, 100 = sumiu) e o **estado do carro** (ou o fôlego).

Cada trecho é um lugar (avenida livre, trânsito parado, feira de rua, ruas estreitas, ponte, rua em obras, saída da
cidade, estacionamento) que favorece uma das saídas:

| Escolha | Efeito |
|---|---|
| Pisar fundo / correr com tudo | abre muita vantagem; errando, o carro (ou o fôlego) sofre |
| Cortar caminho | abre um pouco, com pouco risco |
| Largar o carro e sumir | só com vantagem de 60 ou mais; acaba a fuga de uma vez |
| Parar e se render | preso, pena pela metade |

A cada trecho entram mais viaturas. Carro no limite é batida: ferimento, prisão e, se o carro é do jogador, conserto.

**Com o que se foge** (nesta ordem): o carro roubado que estiver escondido, o veículo do próprio jogador (categoria e
estado contam; **a placa é anotada**, mais provas), o carro do motorista do grupo, bicicleta, a pé. A pé quase não dá
para ganhar na corrida: a saída é sumir no meio das pessoas.

Conta a **Direção** do jogador ou a do motorista, a que for maior.

## 5. Como acaba

| Fim | Consequência |
|---|---|
| Saiu andando ou despistou | a sua parte vai para o dinheiro guardado (ou vira mercadoria para vender); cada um do grupo recebe a sua; atenção da polícia; um caso aberto; nome na rua; notícia no celular |
| Alcançado, batida, caiu ferido | preso em flagrante; nada saiu do lugar; a arma é apreendida (mais um caso: porte) |
| Rendeu-se | o mesmo, com a pena pela metade |
| Largou tudo no meio (fez outra coisa) | nada levado, caso aberto, lugar fechado por um tempo |

O dinheiro sai da conta da agência (ou do tesouro, no Banco Central) e vai para as contas do jogador e do grupo: o
total do mundo não muda. Dinheiro de assalto é dinheiro guardado: precisa ser lavado para ser usado.

## Armas

A pistola (mercado anônimo do computador) agora serve para: entrar armado, atirar na troca de tiros e melhorar a
chance do assalto ao caixa. Ser preso com ela é apreensão e um caso a mais.

## Para a camada visual

Enquanto algo acontece, `sim.crime.Busy` é verdadeiro e a tela vem de `sim.crime.OperationPage()`. O estado para
animar está em:

| Estado | Campos úteis |
|---|---|
| `sim.crime.Heist` | `phase` (entry, inside, police), `approach` (quiet, armed), `alarm`, `bagged`, `vaultOpen`, `guardsDown`, `crew`, `log` |
| `sim.crime.Fight` | `pressure`, `cover`, `round`, `critical`, `log` |
| `sim.crime.Chase` | `lead`, `damage`, `segment` (id do trecho), `ride` (foot, bike, hot, own, crew), `rideName`, `log` |
| `sim.crime.LastOperation` | o texto de como terminou |

## Testes

`Tests/EditMode/HeistTests.cs`: conteúdo, quem vê a opção, observar o lugar, exigências para entrar, grupo de
moradores reais, saída limpa, divisão do dinheiro com conservação do total, polícia na porta e rendição, troca de
tiros, risco de morte, fuga, carros, largar no meio, Banco Central e salvar no meio de uma fuga.
