# Auditoria do OpwnWorld

O intervalo `ed15b18..a82e933` reúne 65 commits de Claude e mudanças em 166 arquivos. A revisão cobre o conjunto de alterações, com inspeção dirigida aos trechos de maior custo e risco, testes da simulação e amostragem visual nas quatro cidades. O projeto Unity e o APK de teste têm implementações diferentes. As quatro cidades completas continuam no Unity. O APK 0.4 usa o protótipo offline em Three.js com oito bairros compactos e regras próprias.

## 1. Eficiência

| Medida | Antes | Após os ajustes |
|---|---:|---:|
| 30 rotas no protótipo, mediana de 7 lotes | 8,4 ms | 0,7 ms |
| Quadros 3D desenhados em 2 s sob o mapa aberto | 13 | 0 |
| HTML offline gerado a partir do projeto | 1.356.105 bytes | 759.995 bytes |
| Reconstrução do cenário inicial no exportador C#, 12 blocos e 137 etapas | 782 ms | 363 ms |
| Etapas dessa reconstrução acima de 16 ms | 9 | 1 |

As duas primeiras linhas comparam a versão jogável 0.3 à 0.4 no Chromium com SwiftShader, tela de 360 × 780. A terceira compara o empacotamento de a82e933 à correção. A versão desse commit incorporava as cidades inteiras no protótipo, que ainda usava coordenadas e índices dos bairros antigos. Mantive os bairros originais em compact.json e filtrei os dados das profissões.

O cálculo de rotas reaproveita a grade e os buffers de busca. A cena deixa de ser redesenhada sob os menus ou em interiores parados. A pinça muda a projeção sem realocar a superfície de desenho. Ruas de larguras diferentes compartilham texturas.

No C#, o carregador consulta um índice por bloco e limita a busca aos arredores da câmera. As contagens de triângulos dos grupos de cenário coincidiram nos seis recortes. Os tempos acima são observações de uma reconstrução com cache aquecido em cada versão, com outros processos ativos. Houve pouca diferença na vila (351 para 353 ms). Persistem picos no primeiro carregamento. Os tempos não medem FPS no Android.

Corrigi também o próprio diagnóstico. O exportador estimava a visibilidade olhando para o início da partida mesmo em outra área. Com o foco certo, a vila passou de zero para 118 chamadas de desenho estimadas no zoom 9. No bairro moderno, o mesmo zoom mostra 54.884 triângulos e 131 chamadas.

## 2. Jogabilidade

- O mapa Unity descartava a extremidade leste de bairros largos. Northfield, Bayport, Seafront, Summit Base e Willow Farms agora têm trechos navegáveis, abrindo no trecho do jogador quando aplicável.
- O toque distingue arrastar de selecionar, limpa o gesto ao perder foco e verifica todos os alvos quando a lista rápida enche. Uma rota bloqueada avisa o jogador.
- A semente do trânsito passou a ser estável. Carros verificam o espaço físico na entrada e na conversão e continuam respeitando veículos diretamente à frente após esperar. Em dez minutos simulados por cidade e nível gráfico, nenhum dos 12 cenários terminou com carro parado por mais de 20 s. No campo em qualidade alta, a menor distância entre centros passou de 0,1 para 2,3 m com a mesma semente. Ainda pode haver sobreposição em curvas.
- No protótipo, o mapa ordena os destinos por distância caminhável, sinaliza locais sem caminho e oferece atalho para o encontro do dia. O calendário diferencia hoje de amanhã.

## 3. HUD

No Unity, separei as áreas de idade, hora e saldo, ajustei a escala do texto e ampliei o toque nas necessidades e nos bairros. O HUD reaproveita os textos de valores que não mudaram. No protótipo, destaquei o destino e o aviso de pouca energia. As capturas da interface são do protótipo. A disposição do HUD nativo ainda precisa de validação em execução.

## 4. Texturas e cena

Reforcei as bordas e sombras de telhas, a argamassa dos tijolos, o desgaste de pisos e os reflexos dos vidros, mantendo a resolução do Unity. Descartei dados auxiliares após o envio das texturas. O modo baixo continua poupando texturas de superfície. O protótipo recebeu variações no asfalto, na grama e nos vidros. A prévia do exportador permite conferir a composição, mas a iluminação final depende do Unity 6.

## Verificação

- Simulação C# com 235 testes aprovados, nenhuma falha e nenhum teste ignorado em 12 min 51 s. Inclui três partidas aleatórias e a busca de caminhos para os locais do mapa inicial.
- Compilação de jogo e Editor com DLLs de referência, zero erros e avisos nas duas variantes. O exportador separado ainda sinaliza SYSLIB0050 em Json.cs no .NET 8.
- Chromium com Playwright passou nos testes de controles, rotina, economia, interiores, salvamento e desempenho. O APK de teste tem assinaturas v2 e v3, o mesmo certificado da 0.3 e o mesmo HTML testado. Não foi instalado em aparelho físico.

### Como repetir

Com .NET 8 e as referências descritas no README, rode na raiz do projeto. Para o navegador, siga [o guia do protótipo](../tools/Mobile/README.md).

```sh
dotnet test tools/SimTests
dotnet build tools/UnityCompileCheck -p:UnityRefs="$UNITY_REFS" -p:IncludeEditor=true
export SPOTS='spawn:227,380,36;vila:495,326,36;moderno:439,132,36;praia1@praia:100,44,36;neve@neve:25,11,36;campo@campo:25,11,36'
QUALITY=medium STEPS=1 dotnet run --project tools/SceneExport -- /tmp/opwn-scenes
for q in low medium high
do
  QUALITY=$q TRAFFIC_SIM=1 dotnet run --project tools/SceneExport
done
```

## Checklist de validação pendente

- [ ] **Prioridade alta** — Medir tempo por quadro, memória e pausas do coletor no Unity Profiler em Android de entrada, na primeira caminhada e ao cruzar uma divisa. Investigar primeiro a criação de prédios e a junção de malhas.
- [ ] **Prioridade alta** — Testar as extremidades dos cinco bairros, datas longas, saldo grande, recorte da câmera frontal e cancelamento de gestos no HUD nativo.
- [ ] **Prioridade média** — Conferir as curvas com carrocerias visíveis e comparar pisos e telhas à noite nas três qualidades. Validar o nível baixo antes de aumentar o custo gráfico.
