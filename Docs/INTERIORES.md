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

## Acessos de serviço

A biblioteca e a casa de shows foram os primeiros exemplos. Mais 22 edifícios receberam plantas com pátio, perfazendo 24. A geração reposiciona móveis nas alas e preserva os identificadores. Os testes cobrem a circulação na grade. A transição da câmera por cada porta ainda requer avaliação em Unity.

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

O [retrato do ano 100](ECONOMIA_100_ANOS.csv) agrega 20 bairros de quatro mapas por partida, mesmo quando o personagem viaja. As colunas de tesouro e patrimônio pessoal repetem o valor global em cada linha. Não some essas colunas por bairro.

| Semente | Hillcrest | Golden Hills | Palm Heights | Summit Base |
| --- | ---: | ---: | ---: | ---: |
| 3 | 102.235,83 | 21.510,97 | 30.935,38 | 3.337,26 |
| 17 | 92.826,75 | 12.925,92 | 33.413,43 | 0 |
| 61 | 29.283,58 | 1.861,78 | 3.885,64 | 0 |

São atrasos agregados das famílias em moeda corrigida pelo índice do jogo. Em Hillcrest, o aluguel representa 172.442,38 dos 224.346,16 em atraso nas três partidas somadas. Os dados isolam o tipo de despesa, mas ainda é preciso medir quais famílias entram em atraso, por quanto tempo e com que renda. As dívidas novas mantêm o credor original mesmo após mudança de residência. A migração preserva os débitos antigos sem inventar um destinatário.

Para repetir, rode o teste AHundredYearsThroughTheGenerations com ECONOMY_SEED igual a 3, 17 ou 61 e ECONOMY_AUDIT apontando para um CSV próprio em cada execução. Filtre Ano igual a 100 e confira 20 linhas por semente.
