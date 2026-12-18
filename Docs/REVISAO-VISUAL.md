# Revisão de modelos e materiais

O primeiro passe usa como referência o lote da cooperativa em Oak Hollow, a escola de Riverside, a prefeitura do Centro e o shopping de Golden Hills. Para comparar revisões, mantenha câmera, horário, nível de qualidade e estágio de produção iguais. Guarde também uma vista aproximada em ângulo baixo. Uma captura do exportador permite revisar a malha, mas ainda é preciso verificar a cena no Unity e no aparelho.

## Como reproduzir

Na raiz do projeto, execute os comandos abaixo. Use diretórios separados para preservar as capturas. A opção de demonstração só preenche o lote na exportação.

```sh
FARM_DEMO=1 QUALITY=high SPOTS='lote@campo:20,152,16;pigs@campo:24.8,152.2,12;escola:231,405,24;paco:229,252,25;shopping:445,208,28' dotnet run --project tools/SceneExport -- /tmp/arte/milho
for tier in low medium high; do
    FARM_DEMO=soy QUALITY="$tier" SPOTS="soy$tier@campo:20,152,16" dotnet run --project tools/SceneExport --no-build -- "/tmp/arte/soja-$tier"
done
```

Parâmetros do visualizador em horário 11, câmera wide e HUD desligado.

| Cena | Zoom | Rotação | Altura do foco | Inclinação |
|---|---:|---:|---:|---:|
| Lote | 5 | 184 | 1 | 45 |
| Porcos | 1,85 | 209 | 0,54 | 33 |
| Escola | 10 | 28 | 3 | 37 |
| Prefeitura | 10 | 19 | 5 | 38 |
| Shopping | 14 | 25 | 3 | 38 |

## O que conferir a cada alteração

- Ver a silhueta na câmera de jogo e girar ao redor do objeto. Procurar partes flutuando, cortes, faces invertidas, membros atravessados e sombras deslocadas.
- Comparar solo seco e irrigado, soja e milho, árvore antes e depois da frutificação, leitão e porco adulto. Conferir o avanço de estágio depois de salvar e carregar.
- Conferir escala dos materiais, repetição, ladrilhos, textura nos cantos, reflexos e cintilação. Verificar se cada janela tem espessura e se os elementos acima da entrada deixam a placa legível.
- Repetir com chuva, à noite e nas três qualidades. Em baixa, o jogo desliga texturas de superfície e sombras. A forma e as cores precisam sustentar a leitura.
- Medir tempo por quadro, memória, tempo de montagem e chamadas de desenho no Android. Conferir o descarregamento ao mudar de bairro. Não estimar FPS a partir do número de triângulos.

## Ainda em aberto

A alimentação e o repouso dos animais, a interação das mãos com as plantas, a diversificação das plantas térreas e o restante dos modelos da cidade precisam de passes próprios. A revisão da cobertura e das janelas não aprova automaticamente o térreo ou o interior.

## Residências e verificação por mapa

A cobertura acompanha o recorte da casa. A escolha usa o lote e a variante do imóvel, sem consumir a sequência aleatória da partida. Confira os quatro lados, especialmente os caixilhos norte e leste, a posição da chaminé e o encontro das águas-furtadas com a neve. Piscinas, varais e espreguiçadeiras na cobertura são elementos de cenário. A circulação continua no térreo.

Para repetir a comparação em quatro mapas e recapturar só a serra, use os comandos abaixo. BUILDING_MAP aceita cidade, neve, campo ou praia. A exportação parcial mantém os números de prancha e escreve um índice separado com sufixo _partial.

~~~sh
QUALITY=high SPOTS='laje:609,398,19;neve@neve:239,40,17;praia@praia:107,154,15;casa:227,385,12:home_player;rua:227,385,18;campo@campo:203,41,20;alta:611,38,19;centro:17,205,17' dotnet run --project tools/SceneExport -- /tmp/arte/bairros
QUALITY=high BUILDING_MAP=neve BUILDINGS=1 dotnet run --project tools/SceneExport --no-build -- /tmp/arte/fachadas
RIG=1 dotnet run --project tools/SceneExport --no-build -- /tmp/arte/poses
~~~

O teste de mandíbula percorre 480 quadros de um ciclo de oito segundos e mede a menor altura dos vértices da cabeça sobre a cama do curral. Confira também a relação do focinho com o cocho em cena. A prévia estática não reproduz esse ciclo.

No visualizador HTML de cenas empacotadas, arraste para deslocar, use dois dedos para girar e aproximar ou use os botões. Início restaura o enquadramento. Para definir a vista inicial específica de uma cena, o JSON pode incluir `"label": "Colina", "camera": [12, 200, 33, 2]`. A ordem é zoom, rotação horizontal, inclinação e altura de foco.

## Frota, arborização e luz dos postes

O trânsito e as vagas usam sedã, perua, picape, cupê, sedã de luxo, supercarro e moto. A moto recebe piloto apenas no trânsito. O catálogo tem 12 veículos. O Vértice GT está nas concessionárias que vendem modelos de luxo. O caminhão pertence à cena de frete e não está à venda.

Com carteira e um carro em condições de uso, selecione um destino distante no mapa. **Dirigir** abre um trecho de 180 metros com três faixas. Use Esquerda e Direita para trocar de faixa. Frear reduz a velocidade até tocar em Acelerar. Chegar ao final executa a viagem. A viagem rápida continua disponível em separado.

Em caso de colisão, a viagem é interrompida e o carro fica amassado. A velocidade relativa determina a perda de condição. Ao chegar a 20% ou menos após uma batida, o veículo precisa de conserto. Pelo mapa, procure **Transporte** e uma oficina. Selecione o carro, pré-visualize a pintura e o acabamento das rodas e confirme em **Aplicar**. O reparo tem cobrança separada e mantém a personalização. Sair descarta apenas as alterações ainda sem confirmação.

Para gerar as seis carrocerias e as duas vistas da oficina, execute `CAR_STUDY=1 dotnet run --project tools/SceneExport -- /tmp/carros`. Os arquivos car0 a car7 podem ser abertos no visualizador 3D.

Para gerar as amostras, use a mesma pasta de saída nos comandos abaixo.

~~~sh
STREET_STUDY=1 dotnet run --project tools/SceneExport -- /tmp/rua
FREIGHT=1 dotnet run --project tools/SceneExport --no-build -- /tmp/rua
CAST_ONLY=1 STUDIO=1 dotnet run --project tools/SceneExport --no-build -- /tmp/rua
SPOTS='dia:227,381,18' dotnet run --project tools/SceneExport --no-build -- /tmp/rua
NIGHT=1 SPOTS='noite:227,381,18' dotnet run --project tools/SceneExport --no-build -- /tmp/rua
node tools/Preview3D/build.mjs /tmp/rua/Modelos.html /tmp/rua/{garagem,frota,viagem,jardim,studio}.json
node tools/Preview3D/build.mjs /tmp/rua/Ruas.html /tmp/rua/{dia,noite}.json
~~~

O teste STAGING verifica seleção por proximidade e desligamento ao nascer do dia. Os limites de luzes locais de postes são quatro em alta, duas em média e zero em baixa. As janelas mantêm a iluminação visual nas três qualidades. No Android, medir o tempo por quadro ao girar a câmera e atravessar o limite de dois trechos da rua durante a noite. Verificar reflexos, a troca de postes e o contato das rodas com o solo em ladeiras.
