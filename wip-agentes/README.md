# Trabalho em andamento (ainda não integrado)

Cópia de segurança do que estava sendo feito em paralelo e ainda **não** entrou em `Assets/`. Cada arquivo é um
patch do git, tirado no meio do trabalho: pode não compilar e não passou pelos testes.

| Patch | Conteúdo | Commit base |
|---|---|---|
| `dialogos.patch` | sistema de diálogos, `dialogues.json`, tela de conversa | `76895be` |
| `ia-npcs.patch` | rotinas, humor, memória e vida social dos NPCs | `76895be` |
| `profissoes.patch` | novas profissões, cursos e carreiras | `76895be` |
| `construcoes-texturas-desempenho.patch` | fachadas, chão, texturas por código, junção de malhas | `76895be` |
| `personagens.patch` | personagens detalhados (malhas de corpo, rosto, cabelo) | `cc5512a` |
| `moveis-interiores.patch` | móveis detalhados e decoração interna | `cc5512a` |
| `rua-arvores-veiculos.patch` | árvores, veículos, mobiliário urbano | `cc5512a` |

Para aplicar um deles sobre o commit base:

```bash
git checkout -b teste <commit-base>
```

```bash
git apply --3way wip-agentes/<arquivo>.patch
```

Quando um trabalho é concluído e integrado em `Assets/`, o patch correspondente é removido desta pasta.
