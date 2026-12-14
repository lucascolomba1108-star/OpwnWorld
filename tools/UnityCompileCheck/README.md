# UnityCompileCheck

Projeto .NET auxiliar que compila o código de `Assets/OpwnWorld/Simulation`, `Assets/OpwnWorld/Game`
(e, opcionalmente, `Assets/OpwnWorld/Editor`) **fora do Unity**, contra DLLs de referência públicas.

**É apenas uma verificação de sintaxe e de API.** Ele não roda o jogo, não valida cenas, shaders,
URP nem o comportamento em runtime, e as DLLs são do Unity 2021.3 / 2020.3 (o projeto mira o Unity 6).
Um build limpo aqui significa "o C# compila contra a API estável do Unity", nada além disso.
O teste de verdade é abrir o projeto no Unity 6 e apertar Play.

## DLLs de referência

Não são versionadas. Baixe do nuget.org e descompacte (um `.nupkg` é um zip):

```bash
mkdir -p unityrefs && cd unityrefs
for pv in unityengine.modules/2021.3.33 unity3d.unityengine.ui/2020.3.21 unity3d.sdk/2021.1.14.1; do
  p=${pv%/*}; v=${pv#*/}
  curl -sSL -o $p.nupkg https://api.nuget.org/v3-flatcontainer/$p/$v/$p.$v.nupkg
  mkdir -p $p && (cd $p && unzip -q -o ../$p.nupkg)
done
```

Estrutura esperada:

```
unityrefs/unityengine.modules/lib/net45/UnityEngine.*.dll
unityrefs/unity3d.unityengine.ui/lib/UnityEngine.UI.dll
unityrefs/unity3d.sdk/lib/UnityEditor.dll        (só usado com IncludeEditor=true)
```

O pacote `unity3d.sdk` também traz um `UnityEngine.dll` monolítico; ele **não** é referenciado,
pois conflita com os módulos.

## Como rodar

```bash
dotnet build tools/UnityCompileCheck -p:UnityRefs=/caminho/para/unityrefs
```

```bash
dotnet build tools/UnityCompileCheck -p:UnityRefs=/caminho/para/unityrefs -p:IncludeEditor=true
```

Sem `-p:UnityRefs=...` o projeto usa o caminho padrão do ambiente onde foi criado.

## Limitações conhecidas

- O `UnityEditor.dll` de referência é de 2021.1 e foi compilado contra o `UnityEngine.dll` monolítico;
  o compilador resolve os tipos pelos módulos via *type forwarding*, mas avisos de versão são esperados.
- A configuração do URP em `Editor/ProjectSetup.cs` é feita por reflexão, justamente para não depender
  de tipos do URP em tempo de compilação — portanto este check **não** valida essa parte.
