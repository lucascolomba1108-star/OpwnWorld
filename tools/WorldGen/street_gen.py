import json, sys
OUT = sys.argv[1]
def N(k,v): return {"type":"need","key":k,"value":v}
def A(k,v): return {"type":"attr","key":k,"value":v}
def M(v): return {"type":"money","key":"","value":v}
def F(v): return {"type":"food","key":"","value":v}
def can(v): return [{"type":"moneyAbove","key":"","value":v}]
def age(lo=None,hi=None):
    c=[]
    if lo is not None: c.append({"type":"ageMin","key":"","value":lo})
    if hi is not None: c.append({"type":"ageMax","key":"","value":hi})
    return c
def C(label,result,effects,conditions=None): return {"label":label,"result":result,"conditions":conditions or [],"effects":effects}
E_=[]
def ev(id,title,text,marker,choices,h0=7,h1=20,zone="sidewalk",weight=1.0,conditions=None,districts=None):
    E_.append({"id":"st_"+id,"title":title,"text":text,"context":"street","marker":marker,"hourMin":h0,"hourMax":h1,"zone":zone,
               "weight":weight,"districts":districts or [],"conditions":conditions or [],"choices":choices})

ev("carteira","Carteira no chão","Há uma carteira caída na calçada. Dentro, alguns documentos e dinheiro.","wallet",[
 C("Entregar na delegacia","Você entregou a carteira. O policial anotou seu nome e agradeceu a honestidade.",[A("reputation",0.8),N("happiness",4)]),
 C("Procurar o dono por perto","Depois de perguntar a algumas pessoas, você achou o dono, que insistiu em dar uma recompensa.",[M(15),A("communication",0.4),N("energy",-3),N("happiness",5)]),
 C("Ficar com o dinheiro","Você guardou o dinheiro e deixou a carteira onde estava. Ninguém viu, mas você sabe.",[M(30),A("reputation",-0.8),N("stress",5)]),
],h0=6,h1=23)
ev("musico","Músico de rua","Um músico toca violão na calçada. Algumas pessoas param para ouvir.","musician",[
 C("Parar e ouvir um pouco","Você ficou algumas músicas. Foi um bom respiro no meio do dia.",[N("happiness",6),N("stress",-5)]),
 C("Deixar uma gorjeta de {money:3}","O músico agradeceu com um aceno e tocou a próxima olhando para você.",[M(-3),N("happiness",8),N("stress",-5)],can(3)),
 C("Pedir para cantar junto","Você cantou um refrão. Desafinou um pouco, mas arrancou aplausos.",[A("charisma",0.5),A("creativity",0.4),N("happiness",7),N("stress",2)]),
 C("Seguir andando","Você seguiu seu caminho.",[]),
],h0=9,h1=21,zone="plaza")
ev("limonada","Barraca de limonada","Duas crianças montaram uma barraquinha de limonada e chamam quem passa.","stand",[
 C("Comprar um copo por {money:2}","Gelada e doce demais, do jeito que criança faz. As duas comemoraram a venda.",[M(-2),N("satiety",5),N("happiness",5)],can(2)),
 C("Dar dicas de como vender","Você sugeriu uma placa maior e um sorriso. Elas adoraram a ideia.",[A("communication",0.4),N("happiness",3)]),
 C("Só acenar e passar","Você acenou e continuou.",[]),
],h0=10,h1=17)
ev("cachorro","Cachorro perdido","Um cachorro com coleira anda de um lado para o outro, sem dono por perto.","dog",[
 C("Ler a coleira e avisar o dono","A coleira tinha um telefone. O dono chegou em minutos, aliviado.",[A("reputation",0.6),N("happiness",8),N("energy",-3)]),
 C("Fazer carinho","O cachorro abanou o rabo e ficou um tempo ao seu lado.",[N("happiness",7),N("stress",-6),N("hygiene",-3)]),
 C("Manter distância","Você preferiu não chegar perto.",[]),
],h0=6,h1=21)
ev("lanche","Carrinho de lanches","Um carrinho de lanches parou na esquina. O cheiro está ótimo.","cart",[
 C("Comprar um lanche por {money:6}","Quente, bem servido e feito na hora.",[M(-6),N("satiety",28),N("happiness",4)],can(6)),
 C("Comprar só uma bebida por {money:2}","Uma bebida gelada para seguir o dia.",[M(-2),N("satiety",6),N("energy",3)],can(2)),
 C("Resistir e seguir","Você respirou fundo e passou reto.",[A("discipline",0.2)]),
],h0=11,h1=22)
ev("doacao","Coleta para o abrigo","Uma voluntária recolhe doações para o abrigo de animais do bairro.","person",[
 C("Doar {money:5}","A voluntária agradeceu e entregou um adesivo do abrigo.",[M(-5),N("happiness",6),A("reputation",0.3)],can(5)),
 C("Doar {money:25}","Uma doação generosa. Seu nome foi para a lista de apoiadores.",[M(-25),N("happiness",10),A("reputation",0.9)],can(25)),
 C("Perguntar como ajudar de outro jeito","Você descobriu que o abrigo precisa de gente para passear com os cães aos sábados.",[A("communication",0.3),N("happiness",2)]),
 C("Agradecer e recusar","Você agradeceu e seguiu.",[]),
],h0=9,h1=18,zone="plaza")
ev("compras","Sacola rasgada","A sacola de compras de uma senhora rasgou e as frutas rolaram pela calçada.","box",[
 C("Ajudar a recolher","Você juntou tudo e ainda ajudou a levar até a esquina. Ela insistiu que você ficasse com algumas frutas.",[A("reputation",0.5),N("happiness",6),N("energy",-3),F(1)]),
 C("Avisar e seguir","Você avisou que uma laranja tinha rolado para longe e continuou.",[N("happiness",1)]),
],h0=8,h1=19)
ev("giz","Desenhos de giz","Alguém cobriu um trecho da calçada com desenhos de giz coloridos. Sobraram alguns gizes numa caixa.","chalk",[
 C("Desenhar também","Você acrescentou seu desenho. Ficou melhor do que esperava.",[A("creativity",0.7),N("happiness",6),N("hygiene",-2)]),
 C("Admirar por um momento","Tem um dragão, um foguete e um sol enorme. Deu vontade de sorrir.",[N("happiness",4),N("stress",-2)]),
 C("Passar com cuidado para não pisar","Você contornou os desenhos.",[]),
],h0=8,h1=18)
ev("bazar","Venda de garagem","Um vizinho espalhou objetos usados em uma mesa: livros, brinquedos, ferramentas.","stand",[
 C("Comprar um livro por {money:4}","Um livro bem cuidado, com anotações a lápis nas margens.",[M(-4),A("intelligence",0.6),N("happiness",4)],can(4)),
 C("Pechinchar por diversão","Você negociou por dez minutos e saiu com um desconto simbólico e uma boa conversa.",[A("communication",0.6),A("charisma",0.3),N("happiness",3)]),
 C("Só olhar","Nada que você precise hoje.",[]),
],h0=9,h1=16)
ev("xadrez","Mesa de xadrez","Um senhor arruma as peças em uma mesa de xadrez e procura adversário.","table",[
 C("Jogar uma partida","Você perdeu, mas ele explicou onde foi o erro. Deu para aprender bastante.",[A("intelligence",0.8),A("discipline",0.3),N("energy",-4),N("happiness",4)]),
 C("Assistir a uma partida","Ver os outros jogando também ensina. E ninguém cobra pela torcida.",[A("intelligence",0.3),N("stress",-3)]),
 C("Dizer que fica para a próxima","Ele sorriu e disse que está ali quase todo dia.",[]),
],h0=9,h1=18,zone="plaza")
ev("feira","Banca de frutas","Uma banca de frutas com preços de fim de feira. O vendedor oferece uma prova.","stand",[
 C("Levar uma sacola por {money:8}","Frutas maduras para a semana, por um bom preço.",[M(-8),F(3),N("happiness",3)],can(8)),
 C("Aceitar a prova","Um pedaço de fruta doce e suculenta.",[N("satiety",4),N("happiness",2)]),
 C("Agradecer e seguir","Você agradeceu e continuou.",[]),
],h0=7,h1=13)
ev("vazamento","Vazamento na rua","Um cano estourou e a água jorra no meio da calçada.","works",[
 C("Avisar a prefeitura","Você ligou e passou o endereço. Em pouco tempo uma equipe apareceu.",[A("reputation",0.6),A("communication",0.3)]),
 C("Brincar na água","Você se molhou inteiro. Valeu cada segundo.",[N("happiness",10),N("hygiene",-6),N("stress",-5)],age(None,14)),
 C("Desviar","Você atravessou a rua para não se molhar.",[]),
],h0=6,h1=22)
ev("gato","Cartaz de gato perdido","Um cartaz no poste: gato cinza desaparecido, com foto e telefone. Você acha que viu um parecido.","cat",[
 C("Procurar pelos arredores","Depois de olhar embaixo de alguns carros, lá estava ele. A família veio buscar e agradeceu muito.",[N("energy",-6),N("happiness",9),A("reputation",0.6),M(10)]),
 C("Ligar e dizer onde viu","Você passou a informação. Pode ser que ajude.",[A("communication",0.3),N("happiness",2)]),
 C("Seguir em frente","Você torceu para que encontrem.",[]),
],h0=7,h1=20)
ev("pesquisa","Pesquisa de opinião","Um pesquisador com prancheta pede cinco minutos para perguntas sobre o bairro.","person",[
 C("Responder","Você deu suas opiniões sobre transporte e praças e ganhou um vale de agradecimento.",[M(4),A("communication",0.3),N("energy",-2)]),
 C("Dizer que está com pressa","Ele agradeceu mesmo assim.",[]),
],h0=9,h1=18,conditions=age(12))
ev("skate","Turma do skate","Um grupo anda de skate e alguém oferece o skate para você tentar.","group",[
 C("Tentar uma manobra","Você caiu duas vezes e acertou na terceira. O grupo comemorou.",[A("fitness",0.6),N("happiness",7),N("health",-2),N("energy",-6)],age(None,45)),
 C("Só andar em linha reta","Devagar e com cuidado, mas você conseguiu.",[A("fitness",0.3),N("happiness",4),N("energy",-3)]),
 C("Assistir","Você ficou um tempo vendo as manobras.",[N("stress",-2)]),
],h0=14,h1=20,zone="plaza")
ev("bicicleta","Ciclista no chão","Um ciclista caiu ao desviar de um buraco. Está sentado no meio-fio, com o joelho ralado.","bike",[
 C("Ajudar e ficar até ele se recuperar","Você ajudou a levantar a bicicleta e esperou até ele se sentir bem. Ele agradeceu muito.",[A("reputation",0.7),N("happiness",5),N("energy",-3)]),
 C("Perguntar se precisa de algo","Ele disse que estava bem, só precisava de um minuto.",[A("communication",0.2)]),
 C("Seguir","Outras pessoas já estavam ajudando.",[]),
],h0=6,h1=21)
ev("moeda","Moeda brilhando","Algo brilha no chão, perto do meio-fio.","coin",[
 C("Pegar","Uma moeda. Não é muito, mas dizem que dá sorte.",[M(1),N("happiness",2)]),
 C("Deixar para quem precisar mais","Você deixou a moeda onde estava.",[N("happiness",1)]),
],h0=6,h1=23,weight=0.7)
ev("abaixo","Abaixo-assinado","Moradores recolhem assinaturas para pedir mais árvores e uma faixa de pedestres nova.","person",[
 C("Assinar","Seu nome entrou na lista. Cada assinatura conta.",[A("reputation",0.3),N("happiness",2)],age(16)),
 C("Ajudar a recolher assinaturas","Você passou meia hora conversando com quem passava. Juntou uma folha inteira.",[A("communication",0.7),A("charisma",0.4),N("energy",-5)],age(12)),
 C("Ler o cartaz e seguir","Parece uma boa causa.",[]),
],h0=9,h1=18,zone="plaza")
ev("fotografo","Fotógrafo de rua","Um fotógrafo faz retratos de quem passa para um projeto sobre o bairro.","person",[
 C("Posar para um retrato","Ele mostrou a foto na câmera. Ficou ótima, e vai para uma exposição.",[A("charisma",0.5),N("happiness",5)]),
 C("Perguntar sobre a câmera","Ele explicou abertura, foco e luz. Você entendeu mais do que esperava.",[A("creativity",0.6),A("intelligence",0.2)]),
 C("Recusar com educação","Você agradeceu e seguiu.",[]),
],h0=9,h1=18)
ev("amostra","Degustação grátis","Uma promotora oferece amostras de um biscoito novo em uma mesinha.","stand",[
 C("Provar","Crocante e bom. Você ganhou ainda um cupom de desconto.",[N("satiety",5),N("happiness",3)]),
 C("Provar e pedir mais um","Ela riu e deixou você pegar mais um.",[N("satiety",9),N("happiness",3),A("charisma",0.2)]),
 C("Passar reto","Você seguiu.",[]),
],h0=10,h1=19)
ev("pombos","Pombos na praça","Um senhor joga migalhas e dezenas de pombos se juntam em volta do banco.","birds",[
 C("Sentar e observar","Alguns minutos parados, só olhando o movimento. Fez bem.",[N("stress",-7),N("happiness",3)]),
 C("Correr no meio deles","Os pombos levantaram voo todos de uma vez. O senhor não achou tanta graça.",[N("happiness",6),A("reputation",-0.2)],age(None,12)),
 C("Seguir","Você contornou a revoada.",[]),
],h0=7,h1=18,zone="plaza")
ev("obra","Obra na calçada","Uma equipe conserta a calçada. Há cones, uma faixa e um operário explicando o desvio.","works",[
 C("Perguntar como é o trabalho","Ele explicou como se nivela o piso e por que usam aquela mistura. Curioso.",[A("intelligence",0.4),A("communication",0.2)]),
 C("Seguir pelo desvio","Você deu a volta.",[N("energy",-1)]),
],h0=7,h1=17)
ev("turista","Turista perdido","Um casal de turistas olha o mapa de um lado e de outro, visivelmente perdido.","person",[
 C("Explicar o caminho","Você explicou com calma e ainda indicou um bom lugar para comer. Eles agradeceram muito.",[A("communication",0.7),N("happiness",4)]),
 C("Levar até lá","Você acompanhou os dois até o destino. No caminho, contaram de onde vinham.",[A("communication",0.5),A("charisma",0.4),N("energy",-5),N("happiness",5)]),
 C("Dizer que também não sabe","Você indicou o ponto de ônibus, que tem um mapa.",[]),
],h0=9,h1=20)
ev("sorvete","Carrinho de sorvete","O sino do carrinho de sorvete toca na esquina.","cart",[
 C("Comprar um sorvete por {money:3}","Derreteu rápido, mas valeu.",[M(-3),N("satiety",8),N("happiness",8)],can(3)),
 C("Deixar para outro dia","Você seguiu, pensando no sabor que pediria.",[A("discipline",0.2)]),
],h0=11,h1=19)
ev("livros","Caixa de troca de livros","Uma caixinha de madeira no poste: leve um livro, deixe um livro.","box",[
 C("Levar um livro","Você escolheu um romance de capa gasta. Promete devolver ou trazer outro.",[A("intelligence",0.5),N("happiness",3)]),
 C("Folhear ali mesmo","Você leu um capítulo em pé, sem perceber o tempo passar.",[A("intelligence",0.3),N("stress",-3)]),
 C("Seguir","Hoje não.",[]),
],h0=6,h1=21)
ev("ginastica","Aula ao ar livre","Um grupo faz alongamento e exercícios leves, com um instrutor animado. A aula é gratuita.","group",[
 C("Participar","Vinte minutos de exercício. Você suou, mas saiu mais leve.",[A("fitness",0.7),N("energy",-8),N("stress",-6),N("health",2),N("hygiene",-4)]),
 C("Só alongar","Uns minutos de alongamento já ajudam.",[A("fitness",0.2),N("stress",-3)]),
 C("Seguir","Você acenou e continuou.",[]),
],h0=6,h1=10,zone="plaza")
ev("malabares","Artista de rua","Um artista faz malabarismo com claves e convida alguém da plateia.","musician",[
 C("Aceitar o convite","Você segurou as claves, errou tudo e fez a plateia rir junto.",[A("charisma",0.6),N("happiness",8),N("stress",2)]),
 C("Aplaudir e deixar {money:2}","Ele agradeceu com uma reverência exagerada.",[M(-2),N("happiness",6)],can(2)),
 C("Assistir de longe","O número foi bom.",[N("happiness",3)]),
],h0=10,h1=20,zone="plaza")
ev("guardachuva","Guarda-chuva esquecido","Um guarda-chuva em bom estado ficou encostado em um banco.","umbrella",[
 C("Entregar na loja mais próxima","A atendente guardou atrás do balcão, caso o dono volte.",[A("reputation",0.4),N("happiness",2)]),
 C("Deixar onde está","O dono pode voltar para buscar.",[]),
],h0=6,h1=22,weight=0.7)
ev("horta","Horta comunitária","Vizinhos cuidam de canteiros numa área do bairro e procuram quem ajude a regar.","garden",[
 C("Ajudar a regar","Meia hora de regador na mão. Você levou um maço de temperos para casa.",[N("energy",-5),N("stress",-6),N("happiness",5),F(1)]),
 C("Aprender a plantar uma muda","Uma moradora ensinou a profundidade certa e quanto regar.",[A("intelligence",0.3),A("discipline",0.3),N("hygiene",-3)]),
 C("Elogiar e seguir","A horta está bonita.",[N("happiness",1)]),
],h0=7,h1=17,zone="park")
ev("crianca","Criança perdida","Uma criança pequena chora perto do poste. Diz que se perdeu da mãe.","child",[
 C("Ficar com ela e procurar a mãe","Vocês deram a volta no quarteirão e encontraram a mãe, desesperada. Ela não sabia como agradecer.",[A("reputation",0.9),N("happiness",8),N("stress",4),N("energy",-4)]),
 C("Levar até a delegacia","Os policiais localizaram a família em poucos minutos.",[A("reputation",0.6),N("happiness",5),N("energy",-3)]),
 C("Pedir ajuda a um adulto por perto","Uma comerciante assumiu e ligou para a polícia.",[A("communication",0.3)]),
],h0=9,h1=19)
json.dump({"events":E_},open(OUT,'w',encoding='utf-8'),indent=1,ensure_ascii=False)
open(OUT,'a').write("\n")
print(len(E_), sorted(set(e['marker'] for e in E_)))
