using System.Collections.Generic;

namespace OpwnWorld.Game
{
    // Stable simulation IDs. Several activities share a movement, independent of translated labels.
    public static class ActionCatalog
    {
        public static readonly Dictionary<string, CharacterPose> Activities = new Dictionary<string, CharacterPose>();
        public static readonly Dictionary<string, CharacterPose> Jobs = new Dictionary<string, CharacterPose>();

        static void Register(Dictionary<string, CharacterPose> table, CharacterPose pose, string ids)
        {
            foreach (var id in ids.Split(' ')) table.Add(id, pose);
        }

        public struct Routine
        {
            public CharacterPose opening, ending;
            public OutfitKind uniform;
        }
        public static readonly Dictionary<string,Routine> Routines = new Dictionary<string,Routine>();

        static void Job(string id, CharacterPose start, CharacterPose main, CharacterPose end, CharacterPose dress)
        {
            Jobs.Add(id,main);
            Routines.Add(id,new Routine {opening=start, ending=end, uniform=Uniform(dress)});
        }

        static ActionCatalog()
        {
            Register(Activities, CharacterPose.Cycle, "parque_pedalar ensinar_bicicleta");
            Register(Activities, CharacterPose.Bounce, "quadra_arremessos");
            Register(Activities, CharacterPose.Volley, "praia_volei");
            Register(Activities, CharacterPose.Carry, "odd_job comprar_roupas compras_casa comprar_hortifruti comprar_acougue");
            Register(Activities, CharacterPose.Carry, "comprar_pao guardar_compras levar_comida levar_lixo guardar_objetos");
            Register(Activities, CharacterPose.Carry, "comprar_remedios comprar_material bolsa_saida voluntariado comprar_racao");
            Register(Activities, CharacterPose.Carry, "comprar_presente comprar_ferragens comprar_eletronicos comprar_moveis ir_correio");
            Register(Activities, CharacterPose.Carry, "dia_mercado dia_roupa livraria_comprar_livro eletro_testar_aparelhos hospital_voluntariado");
            Register(Activities, CharacterPose.Carry, "correio_enviar_encomenda terminal_buscar_parente acougue_encomenda_festa super_cacar_promocoes correio_retirar_pacote");
            Register(Activities, CharacterPose.Carry, "concessionaria_avaliar_usado terminal_comprar_passagem penhor_comprar_instrumento compras_para_idoso doar_roupas_brinquedos");
            Register(Activities, CharacterPose.Cook, "cook cozinhar_refeicao assar_doces refeicao_completa pizzaria_oficina");
            Register(Activities, CharacterPose.Cook, "restaurante_aula_cozinha padaria_oficina_paes hortifruti_receitas acougue_cortes pao_fermentacao");
            Register(Activities, CharacterPose.Cook, "fazer_conservas preparar_refeicoes_semana");
            Register(Activities, CharacterPose.Dance, "sair_a_noite ir_ao_show festa_fim_de_ano centro_danca balada_dancar_a_dois");
            Register(Activities, CharacterPose.Dance, "balada_concurso_danca dancar_na_sala festa_aniversario_casa");
            Register(Activities, CharacterPose.Drink, "bar_com_amigos cafe_expresso hortifruti_suco_natural chocolate_quente_biscoitos");
            Register(Activities, CharacterPose.Drive, "viagem_curta concessionaria_test_drive terminal_viagem_onibus");
            Register(Activities, CharacterPose.Look, "aeroporto_viagem_aviao pier_passeio_barco");
            Register(Activities, CharacterPose.Stretch, "descer_de_treno fazenda_cavalo");
            Register(Activities, CharacterPose.Tidy, "abastecer lavar_louca");
            Register(Activities, CharacterPose.Eat, "eat_home cafe_da_manha refeicao_fora lanche_na_rua shopping_praca_alimentacao");
            Register(Activities, CharacterPose.Eat, "parque_piquenique bar_petiscos restaurante_jantar_requintado restaurante_almoco_rapido sorveteria_com_criancas");
            Register(Activities, CharacterPose.Eat, "sorveteria_sundae hotel_cafe_da_manha posto_lanche conveniencia_lanche_madrugada sorveteria_de_rua_quente");
            Register(Activities, CharacterPose.Eat, "almoco_de_domingo jantar_romantico ceia_de_fim_de_ano");
            Register(Activities, CharacterPose.Exercise, "exercise treino_academia dia_academia academia_aula_coletiva");
            Register(Activities, CharacterPose.Exercise, "bombeiros_simulacro treino_em_casa");
            Register(Activities, CharacterPose.Fix, "home_repairs montar_movel controle_pragas");
            Register(Activities, CharacterPose.Fix, "revisao_carro manutencao_casa eletro_consertar_celular ferragens_oficina_bricolagem ferragens_copiar_chaves");
            Register(Activities, CharacterPose.Fix, "venue_montar_palco compostagem consertar_eletrodomestico marcenaria_aposentado");
            Register(Activities, CharacterPose.Fold, "sew trocar_roupa_cama preparar_amanha passar_roupa trocar_armario");
            Register(Activities, CharacterPose.Fold, "separar_roupa lavar_roupa estender_secar dobrar_guardar roupa_completa");
            Register(Activities, CharacterPose.Fold, "lavanderia_publica roupas_provar roupas_brecho lavanderia_cobertores costurar_peca_nova");
            Register(Activities, CharacterPose.Fold, "tricotar_bordar trocar_fraldas");
            Register(Activities, CharacterPose.Guitar, "musica_aula musica_praca musica_ensaio");
            Register(Activities, CharacterPose.Sing, "musica_microfone musica_show");
            Register(Activities, CharacterPose.Teach, "musica_ensinar");
            Register(Activities, CharacterPose.Guitar, "practice_music venue_aprender_com_banda");
            Register(Activities, CharacterPose.Guitar, "musica_compor musica_em_familia banda_de_garagem");
            Register(Activities, CharacterPose.Kick, "play_plaza esporte_quadra quadra_torneio treino_time partida_oficial");
            Register(Activities, CharacterPose.Look, "rotina_manha rotina_noite checkup_anual pescar museu_oficina_arte");
            Register(Activities, CharacterPose.Look, "teatro_oficina penhor_garimpar conveniencia_essencial aeroporto_mirante album_fotos");
            Register(Activities, CharacterPose.Look, "tempo_no_quarto");
            Register(Activities, CharacterPose.Phone, "pedir_comida chamar_tecnico ouvir_musica");
            Register(Activities, CharacterPose.Phone, "videochamada_parentes ligar_para_avos assistir_partida");
            Register(Activities, CharacterPose.Play, "brincar_com_crianca veterinario jogos_amigos shopping_brinquedoteca praca_xadrez");
            Register(Activities, CharacterPose.Play, "centro_artesanato brinquedos_testar");
            Register(Activities, CharacterPose.Play, "brinquedos_kit_montar bombeiros_visita praia_castelo_de_areia creche_brincar delegacia_visita_escolar");
            Register(Activities, CharacterPose.Play, "pizzaria_jogo_com_amigos montar_maquete montar_quebra_cabeca jogo_cartas_amigos brincar_no_tapete");
            Register(Activities, CharacterPose.Play, "montar_blocos faz_de_conta");
            Register(Activities, CharacterPose.Read, "read ler_na_cama estudar_idioma curso_livre ajudar_licao");
            Register(Activities, CharacterPose.Read, "campus_estudar campus_grupo_estudo biblioteca_ler biblioteca_pesquisar biblioteca_hora_historia");
            Register(Activities, CharacterPose.Read, "cafe_estudar livraria_folhear livraria_clube_leitura forum_jurado bombeiros_primeiros_socorros");
            Register(Activities, CharacterPose.Read, "lavanderia_ler_esperando escola_estudar_biblioteca escola_clube_ciencias creche_hora_historia cowork_sala_silenciosa");
            Register(Activities, CharacterPose.Read, "revisar_assinaturas ouvir_historia_dormir estudar_exame_admissao contar_historias_netos contar_historia_crianca");
            Register(Activities, CharacterPose.Sit, "rest meditar acordar_cama ir_ao_cinema assistir_tv");
            Register(Activities, CharacterPose.Sit, "tomar_sol campus_palestra teatro_peca cinema_infantil cinema_sozinho");
            Register(Activities, CharacterPose.Sit, "academia_sauna spa_massagem posto_palestra_saude forum_assistir_julgamento delegacia_palestra_seguranca");
            Register(Activities, CharacterPose.Sit, "noite_filme_familia massagem_no_sofa lareira_aconchego");
            Register(Activities, CharacterPose.Sleep, "sleep nap sesta_crianca hotel_diaria_descanso");
            Register(Activities, CharacterPose.Stretch, "aquecer_alongar ioga esquiar patinar_no_gelo academia_personal");
            Register(Activities, CharacterPose.Stretch, "clinica_fisioterapia praia_surfar pista_aula_esqui pista_raquetes pista_boneco_de_neve");
            Register(Activities, CharacterPose.Stretch, "rink_hoquei rink_aula_artistica");
            Register(Activities, CharacterPose.Sweep, "varrer_aspirar tirar_po limpar_banheiro limpar_cozinha");
            Register(Activities, CharacterPose.Sweep, "limpar_casa faxina_pesada faxina_casa mutirao_limpeza_bairro tirar_neve_calcada");
            Register(Activities, CharacterPose.Swim, "nadar banho_de_mar piscina_aula_natacao piscina_hidroginastica piscina_dia_em_familia");
            Register(Activities, CharacterPose.Talk, "hangout socialize consulta consulta_publica exames");
            Register(Activities, CharacterPose.Talk, "dentista vacina terapia reuniao_escola visitar_familia");
            Register(Activities, CharacterPose.Talk, "acompanhar_consulta receber_amigos tempo_a_dois visitar_museu encontro_comunitario");
            Register(Activities, CharacterPose.Talk, "bar_perguntas cafe_conversa pizzaria_em_familia cowork_networking centro_convivencia_idosos");
            Register(Activities, CharacterPose.Talk, "petshop_visitar_animais vet_abrigo farmacia_consulta_farmaceutica farmacia_vitaminas posto_curativo");
            Register(Activities, CharacterPose.Talk, "hospital_doar_sangue hospital_visitar_doente clinica_nutricao prefeitura_audiencia concessionaria_negociar");
            Register(Activities, CharacterPose.Talk, "aeroporto_receber_amigo praia_por_do_sol barbearia_conversa escola_recreio cowork_reuniao_planejamento");
            Register(Activities, CharacterPose.Talk, "jogo_tabuleiro_familia ensaiar_entrevista reuniao_condominio negociar_divida reuniao_partido");
            Register(Activities, CharacterPose.Talk, "comicio atender_moradores debate_eleitoral");
            Register(Activities, CharacterPose.Tidy, "help_home arrumar_sala organizar_casa arrumacao_rapida trancar_casa");
            Register(Activities, CharacterPose.Tidy, "brinquedos_escolher");
            Register(Activities, CharacterPose.Tidy, "moveis_escolher_decoracao fazenda_animais colher_temperos cuidar_de_parente");
            Register(Activities, CharacterPose.Tidy, "montar_arvore_decoracao");
            Register(Activities, CharacterPose.Walk, "caminhada_parque passeio_ar_livre levar_escola passear_cachorro passear_shopping");
            Register(Activities, CharacterPose.Walk, "museu_visita_guiada shopping_vitrines passeio_com_carrinho passear_com_idoso");
            Register(Activities, CharacterPose.Walk, "panfletagem porta_a_porta");
            Register(Activities, CharacterPose.Wash, "shower banheiro_manha banho_relaxante arrumar_se");
            Register(Activities, CharacterPose.Wash, "cuidar_unhas cortar_cabelo tratamento_cabelo manicure dia_de_spa");
            Register(Activities, CharacterPose.Wash, "autocuidado_saude spa_limpeza_de_pele barbearia_barba salao_coloracao");
            Register(Activities, CharacterPose.WorkAtDesk, "practice_code work_shift practice_design hora_extra_casa jogar_video");
            Register(Activities, CharacterPose.WorkAtDesk, "lan_jogar_em_rede lan_curso_informatica lan_imprimir cowork_dia_de_trabalho curso_online");
            Register(Activities, CharacterPose.WorkAtDesk, "vender_usados_online projeto_programacao editar_fotos jogar_online_amigos aula_idioma_online");
            Register(Activities, CharacterPose.WorkAtDesk, "comparar_precos_online trabalho_online");
            Register(Activities, CharacterPose.Write, "study_home study_library draw attend_class write");
            Register(Activities, CharacterPose.Write, "planejar_compras checar_casa separar_correspondencia pagar_contas conferir_orcamento");
            Register(Activities, CharacterPose.Write, "resolver_no_banco imposto_anual arquivar_documentos resolver_documentos dia_contas");
            Register(Activities, CharacterPose.Write, "banco_poupanca banco_investimento moveis_planejar_reforma papelaria_cartoes prefeitura_taxas");
            Register(Activities, CharacterPose.Write, "delegacia_registrar penhor_vender_usados forum_consultar_processo conveniencia_pagar_contas pintar_quadro");
            Register(Activities, CharacterPose.Write, "escrever_diario escrever_conto preparar_curriculo guardar_mesada planejar_viagem_a_dois");
            Register(Activities, CharacterPose.Write, "lista_de_gratidao planejar_aposentadoria");
            Register(Activities, CharacterPose.Prune, "cuidar_plantas jardinagem colher_frutas ajudar_na_colheita");
            Register(Activities, CharacterPose.Photograph, "parque_fotografar pier_fotografar_por_do_sol");
            Register(Activities, CharacterPose.Roller, "pintar_parede");
            Register(Activities, CharacterPose.Adjust, "cuidar_do_carro");
            Register(Activities, CharacterPose.Report, "create_content");
            Register(Activities, CharacterPose.Comfort, "banho_no_cachorro");
            Register(Activities, CharacterPose.Brush, "higiene_bucal");
            Register(Activities, CharacterPose.Cradle, "dar_mamadeira ninar_bebe");
            Register(Activities, CharacterPose.Comfort, "brincar_com_pet alimentar_pet vet_adestramento");
            Register(Activities, CharacterPose.Trim, "petshop_banho_e_tosa");
            Register(Activities, CharacterPose.Examine, "vet_vacinar_pet");
            Register(Activities, CharacterPose.Report, "bar_karaoke centro_coral");
            Register(Activities, CharacterPose.Clap, "praca_musica_ao_vivo");
            Job("caixa", CharacterPose.Wave, CharacterPose.Scan, CharacterPose.Stamp, CharacterPose.Carry);
            Job("repositor", CharacterPose.Scan, CharacterPose.Carry, CharacterPose.Tidy, CharacterPose.Carry);
            Job("garcom", CharacterPose.Write, CharacterPose.Serve, CharacterPose.Wave, CharacterPose.Carry);
            Job("entregador", CharacterPose.Phone, CharacterPose.Carry, CharacterPose.Scan, CharacterPose.Carry);
            Job("ambulante", CharacterPose.Wave, CharacterPose.Carry, CharacterPose.Scan, CharacterPose.Carry);
            Job("catador", CharacterPose.Inspect, CharacterPose.Tidy, CharacterPose.Carry, CharacterPose.Carry);
            Job("almoxarife", CharacterPose.Read, CharacterPose.Scan, CharacterPose.Carry, CharacterPose.Carry);
            Job("florista", CharacterPose.Prune, CharacterPose.Fold, CharacterPose.Serve, CharacterPose.Carry);
            Job("medico", CharacterPose.Talk, CharacterPose.Examine, CharacterPose.Write, CharacterPose.Clinic);
            Job("dentista", CharacterPose.Wash, CharacterPose.Examine, CharacterPose.Adjust, CharacterPose.Clinic);
            Job("tecnico_enfermagem", CharacterPose.Read, CharacterPose.Clinic, CharacterPose.Wash, CharacterPose.Clinic);
            Job("enfermeiro", CharacterPose.Wash, CharacterPose.Clinic, CharacterPose.Write, CharacterPose.Clinic);
            Job("farmaceutico", CharacterPose.Read, CharacterPose.Scan, CharacterPose.Clinic, CharacterPose.Clinic);
            Job("agente_saude", CharacterPose.Wave, CharacterPose.Clinic, CharacterPose.Talk, CharacterPose.Clinic);
            Job("veterinario", CharacterPose.Comfort, CharacterPose.Examine, CharacterPose.Comfort, CharacterPose.Clinic);
            Job("fisioterapeuta", CharacterPose.Talk, CharacterPose.Stretch, CharacterPose.Teach, CharacterPose.Clinic);
            Job("paramedico", CharacterPose.Inspect, CharacterPose.Examine, CharacterPose.Carry, CharacterPose.Clinic);
            Job("tecnico_laboratorio", CharacterPose.Wash, CharacterPose.TestTube, CharacterPose.Write, CharacterPose.Clinic);
            Job("cozinheiro", CharacterPose.Reach, CharacterPose.Cook, CharacterPose.Serve, CharacterPose.Cook);
            Job("padeiro", CharacterPose.Measure, CharacterPose.Knead, CharacterPose.Serve, CharacterPose.Cook);
            Job("acougueiro", CharacterPose.Scan, CharacterPose.Fold, CharacterPose.Carry, CharacterPose.Cook);
            Job("barista", CharacterPose.Reach, CharacterPose.Pour, CharacterPose.Serve, CharacterPose.Cook);
            Job("bartender", CharacterPose.Drink, CharacterPose.Pour, CharacterPose.Wave, CharacterPose.Cook);
            Job("motorista", CharacterPose.Inspect, CharacterPose.Drive, CharacterPose.Look, CharacterPose.Drive);
            Job("motorista_app", CharacterPose.Phone, CharacterPose.Drive, CharacterPose.Wave, CharacterPose.Drive);
            Job("operador_empilhadeira", CharacterPose.Scan, CharacterPose.Drive, CharacterPose.Carry, CharacterPose.Drive);
            Job("piloto", CharacterPose.Read, CharacterPose.Drive, CharacterPose.Direct, CharacterPose.Drive);
            Job("personal_trainer", CharacterPose.Stretch, CharacterPose.Exercise, CharacterPose.Clap, CharacterPose.Exercise);
            Job("pedreiro", CharacterPose.Measure, CharacterPose.Fix, CharacterPose.Roller, CharacterPose.Fix);
            Job("eletricista", CharacterPose.Inspect, CharacterPose.Adjust, CharacterPose.Fix, CharacterPose.Fix);
            Job("mecanico", CharacterPose.Inspect, CharacterPose.Adjust, CharacterPose.Wash, CharacterPose.Fix);
            Job("tecnico_informatica", CharacterPose.WorkAtDesk, CharacterPose.Adjust, CharacterPose.WorkAtDesk, CharacterPose.Fix);
            Job("operario", CharacterPose.Carry, CharacterPose.Fix, CharacterPose.Scan, CharacterPose.Fix);
            Job("encanador", CharacterPose.Measure, CharacterPose.Adjust, CharacterPose.Wash, CharacterPose.Fix);
            Job("soldador", CharacterPose.Inspect, CharacterPose.Fix, CharacterPose.Inspect, CharacterPose.Fix);
            Job("marceneiro", CharacterPose.Measure, CharacterPose.Fix, CharacterPose.Fold, CharacterPose.Fix);
            Job("mecanico_aeronaves", CharacterPose.Read, CharacterPose.Adjust, CharacterPose.Direct, CharacterPose.Fix);
            Job("tecnico_redes", CharacterPose.WorkAtDesk, CharacterPose.Adjust, CharacterPose.Phone, CharacterPose.Fix);
            Job("costureira", CharacterPose.Measure, CharacterPose.Fold, CharacterPose.Trim, CharacterPose.Fold);
            Job("musico", CharacterPose.Report, CharacterPose.Guitar, CharacterPose.Wave, CharacterPose.Guitar);
            Job("influenciador", CharacterPose.Wave, CharacterPose.Report, CharacterPose.Phone, CharacterPose.Phone);
            Job("operador_telemarketing", CharacterPose.Phone, CharacterPose.Talk, CharacterPose.WorkAtDesk, CharacterPose.Phone);
            Job("fotografo", CharacterPose.Direct, CharacterPose.Photograph, CharacterPose.Look, CharacterPose.Phone);
            Job("auxiliar_limpeza", CharacterPose.Tidy, CharacterPose.Sweep, CharacterPose.Wash, CharacterPose.Sweep);
            Job("gari", CharacterPose.Walk, CharacterPose.Sweep, CharacterPose.Carry, CharacterPose.Sweep);
            Job("diarista", CharacterPose.Fold, CharacterPose.Sweep, CharacterPose.Tidy, CharacterPose.Sweep);
            Job("vendedor", CharacterPose.Talk, CharacterPose.Scan, CharacterPose.Serve, CharacterPose.Talk);
            Job("corretor", CharacterPose.Wave, CharacterPose.Direct, CharacterPose.Write, CharacterPose.Talk);
            Job("atendente", CharacterPose.Wave, CharacterPose.Talk, CharacterPose.Scan, CharacterPose.Talk);
            Job("recepcionista", CharacterPose.Wave, CharacterPose.WorkAtDesk, CharacterPose.Phone, CharacterPose.Talk);
            Job("agente_viagens", CharacterPose.Read, CharacterPose.Talk, CharacterPose.WorkAtDesk, CharacterPose.Talk);
            Job("concierge", CharacterPose.Wave, CharacterPose.Talk, CharacterPose.Phone, CharacterPose.Talk);
            Job("comissario_bordo", CharacterPose.Direct, CharacterPose.Serve, CharacterPose.Wave, CharacterPose.Talk);
            Job("psicologo", CharacterPose.Talk, CharacterPose.Write, CharacterPose.Talk, CharacterPose.Talk);
            Job("nutricionista", CharacterPose.Read, CharacterPose.Teach, CharacterPose.Write, CharacterPose.Talk);
            Job("professor", CharacterPose.Write, CharacterPose.Teach, CharacterPose.Clap, CharacterPose.Teach);
            Job("auxiliar_classe", CharacterPose.Wave, CharacterPose.Teach, CharacterPose.Read, CharacterPose.Teach);
            Job("professor_infantil", CharacterPose.Play, CharacterPose.Teach, CharacterPose.Clap, CharacterPose.Teach);
            Job("professor_universitario", CharacterPose.Read, CharacterPose.Teach, CharacterPose.Report, CharacterPose.Teach);
            Job("juiz", CharacterPose.Read, CharacterPose.Stamp, CharacterPose.Report, CharacterPose.Teach);
            Job("professor_particular", CharacterPose.Talk, CharacterPose.Teach, CharacterPose.Write, CharacterPose.Teach);
            Job("ator", CharacterPose.Wave, CharacterPose.Report, CharacterPose.Celebrate, CharacterPose.Teach);
            Job("guia_turismo", CharacterPose.Wave, CharacterPose.Direct, CharacterPose.Report, CharacterPose.Teach);
            Job("instrutor_esqui", CharacterPose.Direct, CharacterPose.Exercise, CharacterPose.Teach, CharacterPose.Teach);
            Job("treinador_esportivo", CharacterPose.Direct, CharacterPose.Teach, CharacterPose.Clap, CharacterPose.Teach);
            Job("promotor", CharacterPose.Read, CharacterPose.Report, CharacterPose.Talk, CharacterPose.Teach);
            Job("cabeleireiro", CharacterPose.Wash, CharacterPose.Trim, CharacterPose.Look, CharacterPose.Tidy);
            Job("agricultor", CharacterPose.Inspect, CharacterPose.Prune, CharacterPose.Carry, CharacterPose.Tidy);
            Job("jardineiro", CharacterPose.Carry, CharacterPose.Prune, CharacterPose.Sweep, CharacterPose.Tidy);
            Job("manicure", CharacterPose.Wash, CharacterPose.Trim, CharacterPose.Wash, CharacterPose.Tidy);
            Job("porteiro", CharacterPose.Wave, CharacterPose.Inspect, CharacterPose.Phone, CharacterPose.Walk);
            Job("seguranca", CharacterPose.Walk, CharacterPose.Inspect, CharacterPose.Talk, CharacterPose.Walk);
            Job("policial", CharacterPose.Talk, CharacterPose.Inspect, CharacterPose.Write, CharacterPose.Walk);
            Job("bombeiro", CharacterPose.Inspect, CharacterPose.Carry, CharacterPose.Direct, CharacterPose.Walk);
            Job("salva_vidas", CharacterPose.Inspect, CharacterPose.Direct, CharacterPose.Comfort, CharacterPose.Walk);
            Job("agente_penitenciario", CharacterPose.Read, CharacterPose.Inspect, CharacterPose.Walk, CharacterPose.Walk);
            Job("pescador", CharacterPose.Look, CharacterPose.Reach, CharacterPose.Carry, CharacterPose.Walk);
            Job("programador", CharacterPose.Read, CharacterPose.WorkAtDesk, CharacterPose.Adjust, CharacterPose.WorkAtDesk);
            Job("analista_financeiro", CharacterPose.Read, CharacterPose.WorkAtDesk, CharacterPose.Report, CharacterPose.WorkAtDesk);
            Job("empresario", CharacterPose.Shake, CharacterPose.Talk, CharacterPose.Stamp, CharacterPose.WorkAtDesk);
            Job("assistente_administrativo", CharacterPose.Scan, CharacterPose.WorkAtDesk, CharacterPose.Phone, CharacterPose.WorkAtDesk);
            Job("contador", CharacterPose.Read, CharacterPose.WorkAtDesk, CharacterPose.Stamp, CharacterPose.WorkAtDesk);
            Job("bancario", CharacterPose.Talk, CharacterPose.Scan, CharacterPose.Stamp, CharacterPose.WorkAtDesk);
            Job("analista_sistemas", CharacterPose.Inspect, CharacterPose.WorkAtDesk, CharacterPose.Write, CharacterPose.WorkAtDesk);
            Job("designer", CharacterPose.Measure, CharacterPose.WorkAtDesk, CharacterPose.Photograph, CharacterPose.WorkAtDesk);
            Job("assistente_juridico", CharacterPose.Read, CharacterPose.Write, CharacterPose.Stamp, CharacterPose.WorkAtDesk);
            Job("funcionario_publico", CharacterPose.Talk, CharacterPose.WorkAtDesk, CharacterPose.Stamp, CharacterPose.WorkAtDesk);
            Job("editor_video", CharacterPose.Photograph, CharacterPose.WorkAtDesk, CharacterPose.Look, CharacterPose.WorkAtDesk);
            Job("produtor_cultural", CharacterPose.Phone, CharacterPose.Direct, CharacterPose.Report, CharacterPose.WorkAtDesk);
            Job("supervisor_producao", CharacterPose.Read, CharacterPose.Inspect, CharacterPose.Direct, CharacterPose.WorkAtDesk);
            Job("secretario_executivo", CharacterPose.Phone, CharacterPose.WorkAtDesk, CharacterPose.Write, CharacterPose.WorkAtDesk);
            Job("analista_rh", CharacterPose.Talk, CharacterPose.WorkAtDesk, CharacterPose.Wave, CharacterPose.WorkAtDesk);
            Job("analista_dados", CharacterPose.Read, CharacterPose.WorkAtDesk, CharacterPose.Teach, CharacterPose.WorkAtDesk);
            Job("seguranca_digital", CharacterPose.Inspect, CharacterPose.WorkAtDesk, CharacterPose.Read, CharacterPose.WorkAtDesk);
            Job("desenvolvedor_jogos", CharacterPose.Play, CharacterPose.WorkAtDesk, CharacterPose.Play, CharacterPose.WorkAtDesk);
            Job("tradutor", CharacterPose.Read, CharacterPose.WorkAtDesk, CharacterPose.Talk, CharacterPose.WorkAtDesk);
            Job("advogado", CharacterPose.Read, CharacterPose.Write, CharacterPose.Talk, CharacterPose.Write);
            Job("jornalista", CharacterPose.Photograph, CharacterPose.Report, CharacterPose.Write, CharacterPose.Write);
            Job("joalheiro", CharacterPose.Inspect, CharacterPose.Adjust, CharacterPose.Measure, CharacterPose.Write);
            Job("engenheiro_civil", CharacterPose.Measure, CharacterPose.Write, CharacterPose.Inspect, CharacterPose.Write);
            Job("bibliotecario", CharacterPose.Scan, CharacterPose.Read, CharacterPose.Tidy, CharacterPose.Write);
            Job("auditor", CharacterPose.Read, CharacterPose.Inspect, CharacterPose.Stamp, CharacterPose.Write);
            Job("arquiteto", CharacterPose.Inspect, CharacterPose.Measure, CharacterPose.Write, CharacterPose.Write);
            Job("notario", CharacterPose.Read, CharacterPose.Stamp, CharacterPose.Serve, CharacterPose.Write);
            Job("defensor_publico", CharacterPose.Talk, CharacterPose.Read, CharacterPose.Report, CharacterPose.Write);
            Job("assistente_social", CharacterPose.Talk, CharacterPose.Write, CharacterPose.Comfort, CharacterPose.Write);
            Job("tatuador", CharacterPose.Measure, CharacterPose.Trim, CharacterPose.Wash, CharacterPose.Write);
        }

        public static CharacterPose EventPose(string context,string profession)
        {
            switch(context)
            {
                case "work": return Resolve("work",profession);
                case "manager": return CharacterPose.Read;
                case "coach": return CharacterPose.Direct;
                case "show": return CharacterPose.Sing;
                case "match": return CharacterPose.Ready;
                case "debate": return CharacterPose.Report;
                case "interview": return CharacterPose.Talk;
                case "street": return CharacterPose.Look;
                case "prison": case "arrest": return CharacterPose.SadSlump;
                case "followup": return CharacterPose.Phone;
                case "youth": return CharacterPose.Wave;
                default: return CharacterPose.Talk;
            }
        }

        public static OutfitKind Uniform(CharacterPose pose)
        {
            switch (pose)
            {
                case CharacterPose.Clinic: return OutfitKind.Scrubs;
                case CharacterPose.Cook: return OutfitKind.Kitchen;
                case CharacterPose.Carry: case CharacterPose.Fix: case CharacterPose.Tidy:
                case CharacterPose.Sweep: case CharacterPose.Fold: return OutfitKind.Trade;
                case CharacterPose.Cycle: case CharacterPose.Exercise: case CharacterPose.Stretch: case CharacterPose.Kick:
                case CharacterPose.Volley: case CharacterPose.Bounce: case CharacterPose.Swim:
                    return OutfitKind.Sport;
                default: return OutfitKind.Work;
            }
        }

        public static CharacterPose Instrument(string id)
        {
            switch(id)
            {
                case "violao": return CharacterPose.Guitar;
                case "teclado": return CharacterPose.Piano;
                case "bateria": return CharacterPose.Drums;
                case "canto": return CharacterPose.Sing;
                default: throw new System.ArgumentException("Instrument "+id);
            }
        }

        public static bool IsPerformance(string id) => id=="music_gig" || id=="music_rua" ||
            id=="music_microfone" || id=="music_palco" || id=="music_abertura" || id=="music_festival";

        public static CharacterPose Resolve(string id, string job)
        {
            if(id.StartsWith("practice_") || id.StartsWith("compose_") || id.StartsWith("lesson_"))
                return Instrument(id.Substring(id.IndexOf('_')+1));
            if(IsPerformance(id)) return CharacterPose.Sing;
            if(id=="music_rehearse") return CharacterPose.Guitar;
            if(id=="music_teach") return CharacterPose.Teach;
            if(id.StartsWith("coach_match_") || id.StartsWith("coach_session_")) return CharacterPose.Direct;
            if(id.StartsWith("scout_")) return CharacterPose.Inspect;
            if(id.StartsWith("sign_")) return CharacterPose.Write;
            if(id.StartsWith("apply_")) return CharacterPose.Read;
            if (id == "work" || id == "act:work_shift")
                return Jobs.TryGetValue(job ?? "", out var work) ? work : CharacterPose.WorkAtDesk;
            if (id.StartsWith("act:") && Activities.TryGetValue(id.Substring(4), out var activity)) return activity;
            if (id == "care_child") return CharacterPose.Comfort;
            if (id == "propose") return CharacterPose.Propose;
            if (id == "marry_now") return CharacterPose.Write;
            if (id == "congrats" || id == "thanks") return CharacterPose.Clap;
            if (id == "greet" || id == "meet") return CharacterPose.Shake;
            if (id == "leaflet") return CharacterPose.Petition;
            if (id == "computer" || id.StartsWith("remote_")) return CharacterPose.WorkAtDesk;
            if (id == "apologize" || id == "breakup" || id == "vent") return CharacterPose.SadSlump;
            if (id == "comfort") return CharacterPose.Hug;
            if (id == "travel") return CharacterPose.Drive;
            if (id == "play" || id == "play_child") return CharacterPose.Play;
            if (id == "homework") return CharacterPose.Teach;
            if (id == "breakup") return CharacterPose.SadSlump;
            if (id.StartsWith("gift_")) return CharacterPose.Carry;
            if (id.StartsWith("watch_")) return CharacterPose.Celebrate;
            if (id.StartsWith("train_") || id.StartsWith("tryout_") || id.StartsWith("play_")) return CharacterPose.Kick;
            if (id == "rally" || id == "debate") return CharacterPose.Report;
            if (id == "canvass" || id.StartsWith("sneak:")) return CharacterPose.Walk;
            if (id == "class" || id == "exam") return CharacterPose.Write;
            if (id.StartsWith("buy") || id.StartsWith("parcel")) return CharacterPose.Carry;
            return CharacterPose.Talk;
        }
    }
}
