# OpwnWorld no PC

O arquivo HTML contém o runtime .NET em WebAssembly, a biblioteca C# que o Unity usa, os JSON de conteúdo, uma interface de navegador e Three.js. O navegador executa tudo localmente. Não precisa de conta nem de instalação do Unity. Use Chrome ou Edge recente, de preferência com aceleração gráfica. A visualização usa uma maquete de referência para cada lote. O mapa superior usa as coordenadas da simulação. O deslocamento acontece por destinos, sem controle direto do personagem, física de veículos, gestos ou partidas esportivas em 3D.

## Como testar

1. Baixe o HTML, abra no navegador e escolha **Testar a construtora**. Esse cenário usa um personagem de 26 anos e transfere $ 25 mil da conta do mundo para testes. **Começar uma vida** preserva o início normal.
2. Registre a construtora, escolha Riverside e compre o lote. Mude o uso, a quantidade de pisos, a fachada e a planta. O botão Interior mostra uma prévia. A reserva integral fixa o projeto.
3. Avance um dia por vez e responda aos eventos. Volte em Obras e clique no lote para ver a fase. A entrega ocorre em dois dias mais um por piso quando há fornecedores.
4. Instale dois móveis ou mais. A cada sete dias o jogo procura empresas com funcionários e saldo para alugar o prédio. A receita depende de ocupação. Confira em Obras a primeira iniciativa municipal.
5. Use **Salvar** para manter uma partida nesse navegador e **Baixar save** para guardar um JSON separado. Reabra o mesmo HTML e escolha **Continuar partida salva** ou **Abrir arquivo de partida**. Use apenas arquivos próprios. O armazenamento local depende do navegador e do caminho do HTML.
6. Para compartilhar só uma história, abra Laços, Histórias da família e Cartão de lembranças. Revise o texto com até seis registros. O cartão é texto simples, separado do save.

## Gerar o arquivo

Com SDK .NET 8, Node, Python 3 e o pacote oficial Microsoft.NETCore.App.Runtime.Mono.browser-wasm 8.0.24 extraído em /tmp/runtimes, inclusive licenças, execute na raiz do repositório

```sh
npm ci --prefix tools/Preview3D
dotnet build tools/Play
python3 tools/Play/build.py /tmp/runtimes /tmp/OpwnWorld.html
```

O teste precisa de Playwright no Node e Chromium. Forneça opcionalmente um diretório existente como terceiro argumento para capturas.

```sh
node tools/Play/smoke.cjs /tmp/OpwnWorld.html /usr/bin/chromium
```

O teste intercepta apenas o documento inicial em um contexto offline. Abrir diretamente com file:// depende das políticas de cada dispositivo. A versão para navegador ainda não foi validada no Safari do iPhone.
