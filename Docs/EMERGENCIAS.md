# Emergências e sucessão

## Como testar

1. No mapa, escolha um destino distante com um carro próprio, carteira e combustível. Toque em **Dirigir**. O cinto começa afivelado. A escolha fica bloqueada assim que o percurso começa.
2. Mantenha a faixa do veículo à frente. Compare a colisão em velocidade normal com uma colisão após frear. Verifique a parada, a câmera, o som de impacto e a indicação do valor do conserto. **Socorro** abre a sequência de atendimento. Sair depois do impacto mantém as consequências.
3. No app **Saúde**, confira a recuperação. No app **Família**, confira o luto. Na oficina, confira o desconto e a remoção do amassado sem perda de cor ou rodas. Tente repetir o conserto para conferir que o desconto não se repete.
4. No evento de assalto, entregar o dinheiro evita os ferimentos. Fugir exige preparo físico. A opção de reagir avisa sobre o risco de morte.
5. Depois de uma morte, avance pelo velório e pelo sepultamento até o resumo. Escolha um descendente elegível. Pelo app **Família**, abra o cemitério e visite o túmulo. Sem sucessor elegível, a opção de começar outra vida permanece disponível.

## Regras iniciais de balanceamento

Estes valores são parâmetros de jogo. A colisão usa a velocidade relativa em metros por segundo. A intensidade de 8 aciona o airbag. A partir de 10, dirigir sem cinto acrescenta 9% de risco de morte direta. O fogo tem chance de 25% se o impacto alcançar 10 e deixar o carro quebrado. Danos que zeram a saúde também podem matar. A lógica do percurso manual é independente da viagem rápida.

O seguro integra a parcela semanal de imposto e seguro. Se essa parcela ficar em atraso, a cobertura fica suspensa até o pagamento seguinte. A oficina desconta 70% do aumento do orçamento causado pela colisão coberta, arredondado para baixo. O crédito é vinculado ao veículo e consumido no reparo. A indenização vai para a oficina.

Reagir ao assalto tem 5% de risco direto de morte, além do risco de esgotar a saúde. O ferimento custa 34 ou 60 pontos de saúde. No confronto armado, continuam valendo as regras da troca de tiros.

O atendimento pode terminar no local, em observação por seis horas ou em cirurgia com internação de 24 horas. Receber alta avança o relógio uma única vez. A recuperação reduz temporariamente a velocidade a pé e a saúde máxima. Uma nova lesão leve preserva uma recuperação mais longa em andamento. Lesões críticas têm 22% de chance de deixar uma limitação permanente de mobilidade.

Amigos próximos sofrem três dias de luto e familiares diretos sofrem sete. A perda afeta felicidade e estresse. A sucessão preserva o registro dos túmulos e o luto individual. A cena de visita pode ser aberta novamente pelo celular.

## Validação visual

Para exportar os quatro cenários com os construtores 3D do jogo, rode os comandos na raiz do projeto.

```bash
EMERGENCY_STUDY=1 dotnet run --project tools/SceneExport -- /tmp/cenas
node tools/Preview3D/build.mjs /tmp/Cenas.html /tmp/cenas/emergency{0,1,2,3}.json
```

A galeria mostra os modelos em poses fixas. A conferência de som, vibração, transições, partículas, movimento e desempenho em dispositivo exige o jogo em execução. O resgate, o hospital e as cerimônias são cenas separadas. O guincho representa a retirada do veículo e o acesso ao reparo continua disponível na oficina.
