# OpwnWorld • Teste móvel 0.6

Versão experimental offline independente do Unity. O empacotamento usa compact.json para os dois bairros originais e os nomes dos locais da versão 0.3. Lê de professions.json apenas os campos usados pelo protótipo. A simulação JavaScript usa regras próprias e o Three.js desenha modelos próprios. As seis regiões adicionais são versões compactas exclusivas deste teste. As partidas não são compatíveis com a simulação C#.

Comece aos 6 anos, sem uma missão fixa. Durante a exploração, cada segundo em 1× vale um minuto. Pausa, 2× e 4× ajustam o ritmo. Os menus suspendem o relógio e as ações consomem sua própria duração. Às 22h o relógio espera pela escolha de dormir. Cada três dias formam um ano. Para experimentar uma fase mais tarde, abra Ações e escolha Dormir ou avançar o ano. Avançar diretamente até o aniversário pula a mesada, mantém a cobrança do aluguel e pode fazer você perder encontros.

## O que experimentar

- **Criar e vender.** Entre na casa e toque na escrivaninha para desenhar. Na cozinha, compre ingredientes e prepare marmitas. Vá à praça pelo mapa para abrir uma banca, vender quadrinhos ou fazer um show. Criatividade e amizade melhoram a renda.
- **Estudar e trabalhar.** Entre na escola e toque na mesa do professor ou nas carteiras. A aula e a lição da escrivaninha rendem um ponto extra no dia seguinte. Aos 14 anos e com 3 pontos de estudo, já dá para trabalhar no mercado. A experiência por carreira fica salva e a escolaridade aumenta o pagamento em até 30%.
- **Construir laços.** Conheça alguém na rua ou em Pessoas. Marque um passeio e encontre a pessoa em qualquer praça no dia seguinte. Faltar afeta a amizade. A partir dos 18, com amizade suficiente, é possível iniciar um namoro, casar ou terminar.
- **Morar por conta própria.** Aos 18 anos a kitnet custa R$ 450 na entrada e a cada três dias. A cobrança usa primeiro a carteira, depois o banco. Se não conseguir pagar, o personagem volta para a casa da família. Toque no sofá para pintar o ambiente.
- **Personalizar.** Toque no nome para mudar o nome da personagem, escolher cores ou recomeçar. Toque no relógio para abrir a carteira. O aplicativo Atividade guarda as 80 entradas mais recentes.

O salvamento usa o armazenamento local do navegador ou WebView após ações e chegadas. Remover o aplicativo ou limpar os dados apaga o progresso. Para Android 8 ou superior, use WebView atualizado com WebGL e OpenGL ES 3. O APK é assinado apenas para testes e dispensa permissões de rede.

## Reproduzir em Linux x86-64

Na pasta tools/Mobile, com Python 3, Java 21, curl, tar, zip, unzip e openssl, use um diretório privado fora do Git. Guarde a senha e test.p12 para assinar futuras atualizações. Não os distribua.

```sh
work=$(mktemp -d)
bash dependencies.sh "$work"
export TEST_PASS=$(openssl rand -hex 24)
bash apk.sh "$work" "$work/OpwnWorld.apk"
python3 -m http.server 8777 --bind 127.0.0.1 --directory "$work/assets"
```

O arquivo assets/index.html contém o jogo inteiro. Para testar em outro terminal com Node, Playwright e Chromium, execute `node smoke.cjs http://127.0.0.1:8777`. Defina CHROMIUM_PATH se necessário. O teste usa um perfil temporário e acelera os últimos aniversários.

Para gerar só o HTML, instale three@0.160.0 e rode `python3 build.py node_modules/three /tmp/opwn-web`.

## Celular e controles

O celular tem nove apps. Toque no indicador inferior ou deslize a partir dele para cima para voltar à tela inicial. Repita para fechar. Em Agenda ou Ações, monte uma sequência de até seis tarefas pessoais. Toque em uma entrada para removê-la ou na barra amarela para interromper a fila. A sequência fica só na memória.

Gire dois dedos ou use o botão de seta circular. Q e E giram a câmera, R restaura o ângulo. Mantenha o dedo sobre a rua ou uma fachada e solte para escolher uma interação próxima.

O papel de parede é compartilhado com o Unity e incluído no HTML pelo build.py. Para regenerar sua arte procedural, rode `node wallpaper.cjs`.

## Testes

- Toque no chão para caminhar ou arraste um dedo para guiar o personagem. Faça pinça ou use a roda do mouse para mudar o zoom.
- Com teclado, use WASD ou setas, espaço para parar ou interagir e Esc para cancelar o trajeto. Na tela, o botão de enquadramento alterna o zoom e o X cancela a caminhada até um endereço.
- Toque na fachada ou escolha um endereço no mapa. Durante a caminhada, use Chegar agora para pular o trajeto. Dentro de casa ou da escola toque no móvel ou use o mapa para chegar até ele. Para voltar à rua, escolha Sair.
- Testes adicionais com o servidor acima e Node no diretório tools/Mobile

```sh
node controls.cjs http://127.0.0.1:8777
node hud.cjs http://127.0.0.1:8777
node device.cjs http://127.0.0.1:8777
node playback.cjs http://127.0.0.1:8777
node freedom.cjs http://127.0.0.1:8777
node interior.cjs http://127.0.0.1:8777
node smoke.cjs http://127.0.0.1:8777
node performance.cjs http://127.0.0.1:8777
```

Cada teste usa uma sessão temporária do Chromium. SHOTS pode indicar uma pasta existente para capturas em controls.cjs e interior.cjs.
