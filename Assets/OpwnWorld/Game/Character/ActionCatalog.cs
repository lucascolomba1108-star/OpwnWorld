using System.Collections.Generic;

namespace OpwnWorld.Game
{
    // Stable simulation IDs. Several activities share a movement, independent of translated labels.
    public static class ActionCatalog
    {
        public static readonly Dictionary<string, CharacterPose> Activities = new Dictionary<string, CharacterPose>();
        public static readonly Dictionary<string, CharacterPose> Jobs = new Dictionary<string, CharacterPose>();

        public static readonly Dictionary<string,CharacterPose> Life = new Dictionary<string,CharacterPose>();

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
            Register(Life, CharacterPose.Read, "contas_atrasadas jovem_aprendiz precos_altos y_boletim_ruim y_bolsa_estudos y_intercambio_oferta");
            Register(Life, CharacterPose.Read, "a_dica_investimento a_seguro_escolha a_aluguel_sobe a_estudar_adulto f_boletim_ruim f_testamento");
            Register(Life, CharacterPose.Read, "m_oferta_credito m_renegociar m_oficina_financas s_patrocinio mc_curso_treinadores ag_clausula_pesada");
            Register(Life, CharacterPose.Read, "ag_seminario_contratos p_partido_chapa p_partido_direcao p_cargo_partido_voto bd_inquerito bd_auditoria");
            Register(Life, CharacterPose.Read, "mc_conta_de_luz mc_importado_caro mc_parcelas_pesadas mc_credito_barato");
            Register(Life, CharacterPose.Write, "prova_surpresa colar_licao concurso_redacao y_autorizacao_passeio y_olimpiada y_cola_esquema");
            Register(Life, CharacterPose.Write, "y_preparar_exame a_fiador_pedido f_planejar_casamento f_separacao_bens m_fiador m_primeira_conta");
            Register(Life, CharacterPose.Write, "mc_aux_prancheta mu_inspiracao_noite p_rua_abaixoassinado");
            Register(Life, CharacterPose.Phone, "convite_festa y_grupo_convite a_golpe_telefone a_proposta_mudar f_boato m_cobranca");
            Register(Life, CharacterPose.Phone, "m_dinheiro_facil mc_sonda_outro_clube ag_polemica_redes mu_video_viraliza mu_dono_oferece_noites mu_convite_escola");
            Register(Life, CharacterPose.Phone, "p_camp_boato p_cargo_emergencia bd_denuncia_anonima mc_febre_das_acoes");
            Register(Life, CharacterPose.Look, "dinheiro_achado cachorro_rua chuva_forte y_desafio_perigoso y_escolher_atividade a_vizinho_barulho");
            Register(Life, CharacterPose.Fish, "a_praia_pesca");
            Register(Life, CharacterPose.Look, "a_praia_tempestade a_neve_nevasca a_neve_inverno a_campo_seca a_talento_tardio");
            Register(Life, CharacterPose.Look, "s_noite_antes p_cargo_protesto mc_gasolina_cara mc_mercado_caro mc_turistas_por_toda_parte");
            Register(Life, CharacterPose.SadSlump, "bullying gripe briga_amigo assalto pai_irritado dor_de_dente");
            Register(Life, CharacterPose.SadSlump, "y_amigo_mudou y_vidraca_quebrada y_castigo y_pais_discutem y_escola_nova_timida a_heranca_parente");
            Register(Life, CharacterPose.SadSlump, "a_arrombamento a_tosse_check a_bebida_demais a_lesao_esporte a_burnout a_queda");
            Register(Life, CharacterPose.SadSlump, "a_amigo_muda_cidade a_crise_meia_idade f_aniversario_esquecido f_crise_casal f_almoco_briga f_segredo_contado");
            Register(Life, CharacterPose.SadSlump, "s_dor_persistente mc_briga_treino ag_cliente_lesionado mu_critica_publica mu_conflito_na_banda mc_amigo_perdeu_na_bolsa");
            Register(Life, CharacterPose.SadSlump, "mc_salario_encolheu");
            Register(Life, CharacterPose.Comfort, "y_defender_colega f_pai_idoso f_adolescente_rebelde");
            Register(Life, CharacterPose.Clap, "festa_aniversario elogio_professora y_recital a_festa_aposentadoria a_padrinho_casamento mu_professor_elogio");
            Register(Life, CharacterPose.Clap, "p_cargo_inauguracao");
            Register(Life, CharacterPose.Wave, "primeira_paixao a_reencontro_turma a_amigo_reaparece f_primeiro_dia_escola s_fa_crianca mc_velho_tecnico");
            Register(Life, CharacterPose.Wave, "mu_fas_esperam bd_ex_colega");
            Register(Life, CharacterPose.Report, "s_imprensa mc_imprensa_critica p_camp_entrevista p_cargo_jornalista bd_jornalista");
            Register(Life, CharacterPose.Petition, "a_eleicao_apoio p_camp_apoio p_camp_voluntarios p_rua_voto");
            Register(Life, CharacterPose.Fix, "conserto_urgente oficina_comunitaria a_vazamento m_vazamento mu_cordas_gastas");
            Register(Life, CharacterPose.Carry, "mae_pede_ajuda vizinho_bico y_voluntariado f_parente_hospede a_campo_colheita");
            Register(Life, CharacterPose.Inspect, "p_cargo_obra bd_oferta_arma");
            Register(Life, CharacterPose.Play, "y_dividir_brinquedo a_noite_jogo");
            Register(Life, CharacterPose.Sing, "show_talentos");
            Register(Life, CharacterPose.Guitar, "mu_jam_de_amigos mu_cancao_parecida");
            Register(Life, CharacterPose.Dance, "y_baile_escola");
            Register(Life, CharacterPose.Ready, "y_selecao_time");
            Register(Life, CharacterPose.Exercise, "a_comecar_exercicio s_treino_extra");
            Register(Life, CharacterPose.Celebrate, "s_jogo_do_seu_time");
            Register(Life, CharacterPose.Teach, "s_escolinha f_estudos_filho");
            Register(Life, CharacterPose.Cradle, "f_bebe_noite");
            Register(Life, CharacterPose.Sweep, "a_neve_calcada");
            Register(Life, CharacterPose.Sit, "a_check_up a_terapia");
            Register(Life, CharacterPose.Talk, "amigo_pede_emprestado y_mesada_aumento y_economizar_ou_gastar y_irmao_empresta y_segredo_amigo y_rival_nasce");
            Register(Life, CharacterPose.Talk, "y_cigarro y_matar_aula y_festa_alcool y_primeira_entrevista y_dizer_verdade a_compra_credito");
            Register(Life, CharacterPose.Talk, "a_amigo_cigarro a_amigo_inveja f_ciume f_tentacao f_tomar_lado m_gerente");
            Register(Life, CharacterPose.Talk, "m_assembleia m_conversa_heranca s_colega_ciume mc_conversa_diretoria mc_craque_reclama mc_aux_ciume");
            Register(Life, CharacterPose.Talk, "ag_cliente_reclama ag_rival_empresario ag_pai_do_garoto ag_jantar_dirigente mu_vizinho_reclama mu_gravadora_pressiona");
            Register(Life, CharacterPose.Talk, "p_partido_disputa p_partido_piano p_partido_favor p_camp_doador p_cargo_morador p_cargo_propina");
            Register(Life, CharacterPose.Talk, "p_cargo_parente p_cargo_aliado bd_colega_parte bd_lojista_ajuda bd_faccao_favor bd_superior_notou");
            Register(Life, CharacterPose.Talk, "bd_colega_duvida");
            Register(Activities, CharacterPose.Cycle, "parque_pedalar ensinar_bicicleta");
            Register(Activities, CharacterPose.Photograph, "junior_photo1");
            Register(Activities, CharacterPose.Write, "junior_photo2");
            Register(Activities, CharacterPose.Report, "junior_photo3");
            Register(Activities, CharacterPose.Read, "junior_science1");
            Register(Activities, CharacterPose.TestTube, "junior_science2");
            Register(Activities, CharacterPose.Report, "junior_science3");
            Register(Activities, CharacterPose.Write, "junior_radio1");
            Register(Activities, CharacterPose.Report, "junior_radio2");
            Register(Activities, CharacterPose.Report, "junior_radio3");
            Register(Activities, CharacterPose.Write, "junior_music1");
            Register(Activities, CharacterPose.Guitar, "junior_music2");
            Register(Activities, CharacterPose.Sing, "junior_music3");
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
            Register(Activities, CharacterPose.Sled, "descer_de_treno");
            Register(Activities, CharacterPose.Ride, "fazenda_cavalo");
            Register(Activities, CharacterPose.Surf, "praia_surfar");
            Register(Activities, CharacterPose.Snowshoe, "pista_raquetes");
            Register(Activities, CharacterPose.Refuel, "abastecer");
            Register(Activities, CharacterPose.Stitch, "sew");
            Register(Activities, CharacterPose.Paint, "pintar_quadro");
            Register(Activities, CharacterPose.FreeThrow, "quadra_arremessos");
            Register(Activities, CharacterPose.Tidy, "lavar_louca");
            Register(Activities, CharacterPose.Eat, "eat_home cafe_da_manha refeicao_fora lanche_na_rua shopping_praca_alimentacao");
            Register(Activities, CharacterPose.Eat, "parque_piquenique bar_petiscos restaurante_jantar_requintado restaurante_almoco_rapido sorveteria_com_criancas");
            Register(Activities, CharacterPose.Eat, "sorveteria_sundae hotel_cafe_da_manha posto_lanche conveniencia_lanche_madrugada sorveteria_de_rua_quente");
            Register(Activities, CharacterPose.Eat, "almoco_de_domingo jantar_romantico ceia_de_fim_de_ano");
            Register(Activities, CharacterPose.Exercise, "exercise treino_academia dia_academia academia_aula_coletiva");
            Register(Activities, CharacterPose.Exercise, "bombeiros_simulacro treino_em_casa");
            Register(Activities, CharacterPose.Fix, "home_repairs montar_movel controle_pragas");
            Register(Activities, CharacterPose.Fix, "revisao_carro manutencao_casa eletro_consertar_celular ferragens_oficina_bricolagem ferragens_copiar_chaves");
            Register(Activities, CharacterPose.Fix, "venue_montar_palco compostagem consertar_eletrodomestico marcenaria_aposentado");
            Register(Activities, CharacterPose.Fold, "trocar_roupa_cama preparar_amanha passar_roupa trocar_armario");
            Register(Activities, CharacterPose.Fold, "separar_roupa lavar_roupa estender_secar dobrar_guardar roupa_completa");
            Register(Activities, CharacterPose.Fold, "lavanderia_publica roupas_provar roupas_brecho lavanderia_cobertores costurar_peca_nova");
            Register(Activities, CharacterPose.Fold, "tricotar_bordar trocar_fraldas");
            Register(Activities, CharacterPose.Guitar, "musica_aula musica_praca musica_ensaio");
            Register(Activities, CharacterPose.Sing, "musica_microfone musica_show");
            Register(Activities, CharacterPose.Teach, "musica_ensinar");
            Register(Activities, CharacterPose.Guitar, "practice_music venue_aprender_com_banda");
            Register(Activities, CharacterPose.Guitar, "musica_compor musica_em_familia banda_de_garagem");
            Register(Activities, CharacterPose.Kick, "play_plaza esporte_quadra quadra_torneio treino_time partida_oficial");
            Register(Activities, CharacterPose.Look, "rotina_manha rotina_noite checkup_anual museu_oficina_arte");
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
            Register(Activities, CharacterPose.Stretch, "aquecer_alongar ioga patinar_no_gelo academia_personal");
            Register(Activities, CharacterPose.Stretch, "clinica_fisioterapia pista_boneco_de_neve");
            Register(Activities, CharacterPose.Stretch, "rink_aula_artistica");
            Register(Activities, CharacterPose.Fish, "pescar");
            Register(Activities, CharacterPose.Ski, "esquiar pista_aula_esqui");
            Register(Activities, CharacterPose.Hockey, "rink_hoquei");
            Register(Activities, CharacterPose.Sweep, "varrer_aspirar tirar_po limpar_banheiro limpar_cozinha");
            Register(Activities, CharacterPose.Sweep, "limpar_casa faxina_pesada faxina_casa mutirao_limpeza_bairro tirar_neve_calcada");
            Register(Activities, CharacterPose.Swim, "nadar banho_de_mar piscina_aula_natacao piscina_hidroginastica piscina_dia_em_familia");
            Register(Activities, CharacterPose.Look, "visitar_museu praia_por_do_sol petshop_visitar_animais vet_abrigo");
            Register(Activities, CharacterPose.Play, "jogo_tabuleiro_familia escola_recreio");
            Register(Activities, CharacterPose.Wave, "aeroporto_receber_amigo receber_amigos");
            Register(Activities, CharacterPose.Report, "comicio debate_eleitoral");
            Register(Activities, CharacterPose.Sit, "dentista vacina exames hospital_doar_sangue posto_curativo");
            Register(Activities, CharacterPose.Talk, "hangout socialize consulta consulta_publica");
            Register(Activities, CharacterPose.Talk, "terapia reuniao_escola visitar_familia");
            Register(Activities, CharacterPose.Talk, "acompanhar_consulta tempo_a_dois encontro_comunitario");
            Register(Activities, CharacterPose.Talk, "bar_perguntas cafe_conversa pizzaria_em_familia cowork_networking centro_convivencia_idosos");
            Register(Activities, CharacterPose.Talk, "farmacia_consulta_farmaceutica farmacia_vitaminas");
            Register(Activities, CharacterPose.Talk, "hospital_visitar_doente clinica_nutricao prefeitura_audiencia concessionaria_negociar");
            Register(Activities, CharacterPose.Talk, "barbearia_conversa cowork_reuniao_planejamento");
            Register(Activities, CharacterPose.Talk, "ensaiar_entrevista reuniao_condominio negociar_divida reuniao_partido");
            Register(Activities, CharacterPose.Talk, "atender_moradores");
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
            Register(Activities, CharacterPose.Write, "delegacia_registrar penhor_vender_usados forum_consultar_processo conveniencia_pagar_contas");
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
            Job("instrutor_esqui", CharacterPose.Direct, CharacterPose.Ski, CharacterPose.Teach, CharacterPose.Teach);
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
            Job("pescador", CharacterPose.Look, CharacterPose.Fish, CharacterPose.Carry, CharacterPose.Walk);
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

        public static CharacterPose EventPose(string context,string profession,string eventId=null)
        {
            if(context=="life" && eventId!=null && Life.TryGetValue(eventId,out var reaction)) return reaction;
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
                case CharacterPose.Sled: case CharacterPose.Ride: case CharacterPose.Surf: case CharacterPose.Snowshoe: case CharacterPose.FreeThrow:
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
            if(id.StartsWith("auto_shop_")) return CharacterPose.Fix;
            if(id=="drive_car") return CharacterPose.Drive;
            if(id.StartsWith("farm_keep_")) return CharacterPose.Bag;
            if(id.StartsWith("farm_field"))
            {
                if(id.Contains("_sow_") || id.EndsWith("_fertilize")) return CharacterPose.Sow;
                if(id.EndsWith("_water")) return CharacterPose.Water;
                if(id.EndsWith("_harvest")) return CharacterPose.Reap;
                if(id.EndsWith("_prune") || id.EndsWith("_clear")) return CharacterPose.Prune;
                if(id.EndsWith("_till")) return CharacterPose.Drive;
                return CharacterPose.Write;
            }
            if(id.StartsWith("farm_fair_") || id.StartsWith("farm_sell_") || id.StartsWith("farm_buy_")) return CharacterPose.Haul;
            switch(id)
            {
                case "farm_seed_corn": case "farm_seed_soy": return CharacterPose.Bag;
                case "farm_sprinkler": case "farm_compost": case "farm_auto": case "farm_manual": case "farm_cold": return CharacterPose.Tidy;
                case "farm_cow": return CharacterPose.Write;
                case "farm_cow_corn": case "farm_cow_meal": return CharacterPose.Feed;
                case "farm_cheese": return CharacterPose.Curd;
                case "farm_milk": return CharacterPose.Adjust;
                case "farm_planter_corn": case "farm_planter_soy": return CharacterPose.Drive;
                case "farm_coop": case "farm_fold": return CharacterPose.Fix;
                case "farm_collect_eggs": return CharacterPose.Carry;
                case "farm_shear": return CharacterPose.Trim;
                case "farm_feed_hens": case "farm_graze": return CharacterPose.Feed;
                case "farm_train": return CharacterPose.Teach;
                case "farm_hire": case "farm_dismiss": case "farm_delegate_feed": case "farm_delegate_harvest": return CharacterPose.Write;
                case "farm_service": return CharacterPose.Fix;
                case "farm_buytractor": case "farm_selltractor": return CharacterPose.Write;
                case "farm_till": return CharacterPose.Drive;
                case "farm_silo": case "farm_mill": case "farm_press": return CharacterPose.Fix;
                case "farm_juice": return CharacterPose.Pour;
                case "farm_grind": return CharacterPose.Cook;
                case "farm_route": return CharacterPose.Drive;
                case "farm_credit": case "farm_lease": case "farm_cashcover": case "farm_insurance": case "farm_forward":
                case "farm_join": return CharacterPose.Write;
                case "farm_tree": case "farm_pick": return CharacterPose.Prune;
                case "farm_harvest": return CharacterPose.Reap;
                case "farm_sow_soy": case "farm_sow_corn": return CharacterPose.Sow;
                case "farm_inspect": case "farm_assist": return CharacterPose.Inspect;
                case "farm_well": case "farm_pivot": case "farm_repair": return CharacterPose.Fix;
                case "farm_pump": return CharacterPose.Adjust;
                case "farm_protect": case "farm_water": return CharacterPose.Water;
                case "farm_clean_pen": return CharacterPose.Sweep;
                case "farm_trough": return CharacterPose.Water;
                case "farm_recycle": return CharacterPose.Bag;
                case "farm_vet": return CharacterPose.Examine;
                case "farm_wean": return CharacterPose.Carry;
                case "farm_breed": return CharacterPose.Write;
                case "farm_mill_meal": return CharacterPose.Cook;
                case "farm_use_meal": case "farm_feed": case "farm_ration": return CharacterPose.Feed;
                case "farm_piglets": return CharacterPose.Carry;
                case "urban_project": return CharacterPose.Read;
                case "local_family": return CharacterPose.Read;
                case "local_club": return CharacterPose.Read;
                case "local_garden": return CharacterPose.Prune;
                case "local_music": return CharacterPose.Sing;
                case "local_photo": return CharacterPose.Photograph;
                case "local_research": return CharacterPose.Write;
                case "local_trip": case "local_return": return CharacterPose.Drive;
                case "local_paint": return CharacterPose.Roller;
            }
            if(id.StartsWith("practice_") || id.StartsWith("compose_") || id.StartsWith("lesson_"))
                return Instrument(id.Substring(id.IndexOf('_')+1));
            if(IsPerformance(id)) return CharacterPose.Sing;
            if(id=="music_rehearse") return CharacterPose.Guitar;
            if(id=="music_teach") return CharacterPose.Teach;
            if(id.StartsWith("coach_match_") || id.StartsWith("coach_session_")) return CharacterPose.Direct;
            if(id.StartsWith("scout_")) return CharacterPose.Inspect;
            if(id.StartsWith("sign_")) return CharacterPose.Write;
            if(id.StartsWith("crime:")) return CharacterPose.Reach;
            if(id.StartsWith("job:") || id=="deliver" || id=="fence" || id=="pickup" || id=="badge_pickup") return CharacterPose.Carry;
            if(id.StartsWith("launder:") || id=="wipe") return CharacterPose.WorkAtDesk;
            if(id=="contact" || id=="new_gear") return CharacterPose.Phone;
            if(id=="lay_low" || id=="surrender") return CharacterPose.SadSlump;
            if(id=="scrap_car" || id=="destroy") return CharacterPose.Fix;
            if(id=="dismiss_cases" || id=="retain_lawyer" || id=="move_in") return CharacterPose.Write;
            if(id=="help") return CharacterPose.Comfort;
            if(id=="date") return CharacterPose.Shake;
            if(id=="hangout") return CharacterPose.Wave;
            if(id.StartsWith("drive:") || id.StartsWith("bus:") || id.StartsWith("coach:") || id.StartsWith("stop:") || id.StartsWith("fly:")) return CharacterPose.Drive;
            if(id.StartsWith("apply:") || id.StartsWith("vest:") || id.StartsWith("enroll:") ||
                id.StartsWith("club_join:") || id.StartsWith("club_leave:") || id=="course" ||
                id=="register" || id=="rent" || id=="buybiz" || id=="quit") return CharacterPose.Write;
            if(id.StartsWith("contribute:") || id=="trade_buy" || id=="trade_sell") return CharacterPose.Carry;
            if(id.StartsWith("apologize_") || id=="ground_apology") return CharacterPose.SadSlump;
            if(id.StartsWith("visit_") || id.StartsWith("meeting_")) return CharacterPose.Shake;
            if(id.StartsWith("fan_")) return CharacterPose.Clap;
            if(id=="badge" || id=="operation") return CharacterPose.Inspect;
            if(id=="record") return CharacterPose.Read;
            if(id=="heist") return CharacterPose.Reach;
            if(id=="launder" || id=="serve") return CharacterPose.WorkAtDesk;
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
