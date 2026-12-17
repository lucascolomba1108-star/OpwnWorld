# Interiores dos quatro mapas

A revisão acrescentou 1.859 peças à planta inicial. Em 273 residências entraram 815 peças. Em 142 estabelecimentos entraram 1.044. Na clínica odontológica, o segundo posto de atendimento ganhou prioridade sobre uma prateleira. Esse rearranjo alterou um endereço adicional sem aumentar a contagem. Os números comparam os dados de uma partida nova com a revisão 9e901a7.

| Mapa | Edifícios | Residências | Objetos internos |
| --- | ---: | ---: | ---: |
| Cidade | 597 | 319 | 11.674 |
| Praia | 171 | 103 | 3.576 |
| Neve | 113 | 79 | 2.209 |
| Campo | 86 | 55 | 1.899 |
| Total | 967 | 556 | 19.358 |

## O que conferir ao entrar

- Na casa inicial, observe a cozinha, o banheiro e a posição do sofá em relação à TV. Em casas maiores procure mesas de cabeceira, estantes junto às mesas de trabalho e tapetes na sala de jantar.
- Na biblioteca do lago, confira o livro aberto e a iluminação das mesas, o piso de taco e o pátio lateral. Na casa de shows, confira as cadeiras voltadas ao palco e o acesso de serviço entre as alas.
- No hospital, verifique as faixas junto aos leitos e o monitor da recepção. No parlamento, confira a orientação dos assentos. Nos celeiros, as estantes têm sacos e caixas de insumos.
- Gire a câmera nos dois sentidos. Relógios, quadros e prateleiras acompanham o recorte das respectivas paredes. Esses detalhes, os pisos e as passadeiras são visuais. Só os objetos da simulação recebem as interações previstas no jogo.

## Alcance da auditoria

O teste de navegação parte do ponto inicial de cada mapa e percorre os caminhos livres nas quatro direções. Valida os acessos dos edifícios e a posição de interação de 19.367 objetos. Nove deles ficam no exterior e pertencem aos estabelecimentos. São dois equipamentos de abastecimento, quatro espreguiçadeiras e três tratores. O teste também procura sobreposição entre os móveis sólidos da mesma planta e peças que saíram do edifício.

O exportador abre o térreo de cada prédio, verifica o catálogo de modelos e interrompe a execução se o construtor de algum móvel falhar. A verificação visual foi por amostra. O visualizador auxiliar tem iluminação e oclusão diferentes do motor. O teste de grade não mede o espaço que um braço ocupa durante uma animação.

O gerador descartou 42 pedidos de componentes que não couberam nas plantas pequenas. Entre eles estão 13 lixeiras e 10 vasos. A lanchonete continua com pouco espaço para mesas. O bazar tem menos expositores que o modelo inicial previa. As plantas antigas personalizadas em arquivos salvos precisam de teste de migração no Unity.

## Como repetir

Na raiz do projeto com o SDK .NET instalado, execute em Bash.

```bash
dotnet test tools/SimTests -c Release --filter 'FullyQualifiedName~InteriorTests|FullyQualifiedName~TownTests|FullyQualifiedName~FurnitureTests'
dotnet build tools/SceneExport
for q in low medium high
do
    QUALITY=$q BUILDINGS=1 INTERIORS=1 AUDIT_ONLY=1 dotnet run --project tools/SceneExport --no-build -- "/tmp/interiores-$q"
done
```

No aparelho, abra o painel com três dedos. No teclado, use F3. O P95 usa os últimos 180 quadros ou os já medidos desde a abertura do painel. O indicador GC conta coletas da geração zero desde o início da medição. Trocar a qualidade reinicia a amostra. Compare a primeira entrada e o retorno ao mesmo cômodo.

## Economia da cidade

Três simulações de cem anos chegaram à segunda geração. No último ano, entre os dez bairros monitorados, só Golden Hills e Hillcrest tinham contas em atraso. São dívidas agregadas das famílias, incluindo despesas de moradia e serviços. A análise ainda não isolou a causa dos atrasos.

| Semente | Atrasos em Golden Hills | Atrasos em Hillcrest | Empresas privadas sem funcionários no último retrato |
| --- | ---: | ---: | ---: |
| 3 | 2.035,70 | 31.400,03 | 0 |
| 17 | 19.246,08 | 110.909,13 | 0 |
| 61 | 23.903,43 | 99.329,14 | 0 |

Os valores estão corrigidos pelo índice de preços do jogo. Para repetir a análise, use as variáveis ECONOMY_SEED e ECONOMY_AUDIT com o teste AHundredYearsThroughTheGenerations. Cada execução precisa de um caminho CSV próprio.
