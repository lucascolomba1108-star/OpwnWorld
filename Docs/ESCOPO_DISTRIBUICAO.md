# Distribuição do OpwnWorld

Escopo de planejamento para o teste local e para uma eventual distribuição pública. Esta revisão mantém o teste local jogável sem cadastro e sem cobrança. Nenhum serviço externo foi ativado.

## Salvamento opcional em nuvem

A partida local permanece acessível sem conexão. A primeira versão de sincronização deve funcionar por espaço de salvamento, após adesão explícita. A gravação local termina antes de qualquer envio. Usar a interface ISaveStorage, preservar o arquivo anterior e validar o conteúdo com SaveSerializer antes de substituir uma partida. O formato atual é a versão 2. A versão 1 usa outro calendário e fica fora da migração automática.

Se dois aparelhos modificarem o mesmo espaço desde a sincronização, mostrar o personagem, a geração, o dia e a data de gravação das duas versões. Oferecer manter ambas ou escolher qual restaurar após criar cópia local. Não mesclar saldos, dívidas ou entregas de partidas divergentes. Interromper a rede durante envio, receber arquivo corrompido e restaurar em aparelho novo são casos de aceitação. Desligar a sincronização preserva os arquivos locais. Excluir a cópia remota é uma ação separada.

## Idiomas

Manter português do Brasil como idioma inicial e oferecer inglês e espanhol latino-americano por escolha do jogador. Migrar primeiro o início, o HUD, o telefone e os avisos de gravação. Depois entram profissão, atividades, eventos e diálogos. Preservar identificadores de ações, itens e lugares no arquivo salvo. Usar a tradução na apresentação e recorrer ao português para chaves ausentes. Testar pluralização, moeda, horários, textos longos e alternância de idioma com uma carga em trânsito.

## Diagnóstico e consentimento

O painel de desempenho continua local. Uma versão futura pode oferecer envio voluntário de versão, categoria do aparelho, qualidade, P95 do tempo de quadro, contagem de falhas e etapa do tutorial. Excluir texto livre, contatos, nomes, coordenadas, identificadores de publicidade e arquivos de partida. Antes de ativar qualquer coleta, definir responsável, destino, retenção e exclusão e revisar o tratamento de dados de menores. Recusar ou revogar preserva o acesso ao jogo. Confirmar ausência de tráfego de diagnóstico com o envio desativado.

## Monetização

Manter o piloto gratuito. Se houver distribuição comercial, avaliar uma compra única do jogo. Ficam fora do piloto publicidade, venda de moeda, vantagem econômica paga, recuperação de partidas mediante pagamento e compras aleatórias. Preço, loja, provedor de nuvem e eventual contrato de dados ficam reservados à decisão do responsável pela publicação.
