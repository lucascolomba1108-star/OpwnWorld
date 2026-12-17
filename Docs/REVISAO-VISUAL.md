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
