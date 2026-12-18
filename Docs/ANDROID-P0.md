# OpwnWorld no Android

## Instalar no aparelho

O APK 0.6 é o protótipo independente em WebView para Android 8 ou superior, com OpenGL ES 3.0. O jogo em Unity tem o identificador com.opwnworld.game e o protótipo usa br.opwnworld.playtest. Podem coexistir e não compartilham o progresso.

1. Baixe o APK de uma fonte confiável. Em Arquivos, abra Downloads e toque no APK.
2. Se o sistema pedir, abra Configurações e permita que esse navegador ou gerenciador de arquivos instale apps desconhecidos.
3. Volte, toque em Instalar e depois em Abrir. Desative a permissão concedida. Mantenha o Play Protect ligado.
4. Para preservar o progresso, evite desinstalar uma versão existente se o Android recusar uma atualização. Confira a assinatura e a versão do pacote.

## Metadados de uma cópia anterior

Os identificadores dos 337 arquivos e 52 pastas em Assets agora estão no Git. Foram gerados fora do editor. Se a cópia antiga tiver arquivos .meta locais ainda sem commit, preserve a pasta antes de atualizar. Para testar a importação sem interferir em cenas e materiais locais, use uma cópia limpa do branch audit-claude. O editor pode completar opções de importação. Confira as diferenças antes de salvar alterações no Git.

O verificador `python3 tools/check_unity_assets.py` procura identificadores ausentes, repetidos e órfãos nos arquivos versionados. O comando de APK também confere cena, URP, material, mapa, imagem do telefone, shader de texto e ARM64 antes da compilação. Nenhuma destas verificações substitui a instalação no aparelho.

## Gerar o APK do jogo completo

1. No Unity Hub, instale 6000.0.23f1 com Android Build Support, Android SDK & NDK Tools e OpenJDK. Use o editor ativado e abra a pasta que contém Assets, Packages e ProjectSettings.
2. Aguarde a importação, escolha Android em File > Build Profiles e troque a plataforma. Se o editor solicitar reinício por causa da entrada de toque, reinicie.
3. Execute OpwnWorld > Gerar APK Android. Verifique o Console e use Builds/OpwnWorld.apk somente depois da mensagem de sucesso. Para testes locais, a assinatura padrão do editor é suficiente. Mantenha a mesma chave nas atualizações.
4. Copie o arquivo para Downloads no celular e siga os passos acima.

Em uma máquina de compilação com editor ativado e módulos Android instalados, configure UNITY_EDITOR com o caminho do executável e rode na raiz do projeto.

```bash
"$UNITY_EDITOR" -batchmode -quit -projectPath "$PWD" -buildTarget Android -executeMethod OpwnWorld.EditorTools.ProjectSetup.BuildAndroid -logFile -
```

## Validação pendente no dispositivo

- Iniciar em modo retrato, girar a câmera, caminhar, interagir com um objeto e abrir e fechar o celular.
- Na carreira musical, testar cada instrumento comprado e canto. Confirmar que o tempo, energia e dinheiro mudam uma única vez por toque.
- Num show com banda, verificar os integrantes, a plateia, o áudio e o encerramento. Suspender o jogo durante uma escolha, reabrir e concluir apenas uma vez.
- Como treinador, iniciar uma partida e sair durante uma decisão. Após retomar, conferir placar, replay, estatísticas e fim do jogo. Como empresário, assistir à partida de um cliente e conferir a marca azul.
- Repetir em qualidade baixa, média e alta. Registrar modelo, Android, memória, tempo de quadro e quedas durante viagens e salvamentos.

## Testes fora do editor

Rode com .NET 8 na raiz. Os testes de cena usam uma implementação parcial das APIs Unity. O teste de animação verifica cobertura, o de encenação verifica comandos e limpeza, e o de partidas verifica placar e apresentação.

```bash
dotnet test tools/SimTests -c Release
MOTION=1 dotnet run --project tools/SceneExport -- /tmp/movimentos
RIG=1 dotnet run --project tools/SceneExport -- /tmp/articulacoes
MATCHES=1 dotnet run --project tools/SceneExport -- /tmp/partidas
for q in low medium high; do
  STAGING=1 QUALITY=$q dotnet run --project tools/SceneExport -- /tmp/cenas-$q
done
REVIEW=concert dotnet run --project tools/SceneExport -- /tmp/palco
```
