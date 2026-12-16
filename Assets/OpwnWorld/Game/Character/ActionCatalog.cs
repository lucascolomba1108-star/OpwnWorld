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

        static ActionCatalog()
        {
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
            Register(Activities, CharacterPose.Exercise, "exercise treino_academia dia_academia parque_pedalar academia_aula_coletiva");
            Register(Activities, CharacterPose.Exercise, "bombeiros_simulacro treino_em_casa ensinar_bicicleta");
            Register(Activities, CharacterPose.Fix, "home_repairs pintar_parede montar_movel controle_pragas cuidar_do_carro");
            Register(Activities, CharacterPose.Fix, "revisao_carro manutencao_casa eletro_consertar_celular ferragens_oficina_bricolagem ferragens_copiar_chaves");
            Register(Activities, CharacterPose.Fix, "venue_montar_palco compostagem consertar_eletrodomestico marcenaria_aposentado");
            Register(Activities, CharacterPose.Fold, "sew trocar_roupa_cama preparar_amanha passar_roupa trocar_armario");
            Register(Activities, CharacterPose.Fold, "separar_roupa lavar_roupa estender_secar dobrar_guardar roupa_completa");
            Register(Activities, CharacterPose.Fold, "lavanderia_publica roupas_provar roupas_brecho lavanderia_cobertores costurar_peca_nova");
            Register(Activities, CharacterPose.Fold, "tricotar_bordar trocar_fraldas");
            Register(Activities, CharacterPose.Guitar, "practice_music praca_musica_ao_vivo bar_karaoke centro_coral venue_aprender_com_banda");
            Register(Activities, CharacterPose.Guitar, "musica_compor musica_em_familia banda_de_garagem");
            Register(Activities, CharacterPose.Kick, "play_plaza esporte_quadra quadra_torneio treino_time partida_oficial");
            Register(Activities, CharacterPose.Look, "rotina_manha rotina_noite checkup_anual pescar museu_oficina_arte");
            Register(Activities, CharacterPose.Look, "teatro_oficina penhor_garimpar conveniencia_essencial aeroporto_mirante album_fotos");
            Register(Activities, CharacterPose.Look, "tempo_no_quarto");
            Register(Activities, CharacterPose.Phone, "create_content pedir_comida chamar_tecnico ouvir_musica parque_fotografar");
            Register(Activities, CharacterPose.Phone, "pier_fotografar_por_do_sol videochamada_parentes ligar_para_avos assistir_partida");
            Register(Activities, CharacterPose.Play, "brincar_com_crianca veterinario jogos_amigos shopping_brinquedoteca praca_xadrez");
            Register(Activities, CharacterPose.Play, "centro_artesanato petshop_banho_e_tosa vet_vacinar_pet vet_adestramento brinquedos_testar");
            Register(Activities, CharacterPose.Play, "brinquedos_kit_montar bombeiros_visita praia_castelo_de_areia creche_brincar delegacia_visita_escolar");
            Register(Activities, CharacterPose.Play, "pizzaria_jogo_com_amigos montar_maquete montar_quebra_cabeca jogo_cartas_amigos brincar_no_tapete");
            Register(Activities, CharacterPose.Play, "montar_blocos faz_de_conta dar_mamadeira ninar_bebe brincar_com_pet");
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
            Register(Activities, CharacterPose.Tidy, "cuidar_plantas jardinagem colher_frutas ajudar_na_colheita brinquedos_escolher");
            Register(Activities, CharacterPose.Tidy, "moveis_escolher_decoracao fazenda_animais colher_temperos cuidar_de_parente alimentar_pet");
            Register(Activities, CharacterPose.Tidy, "montar_arvore_decoracao");
            Register(Activities, CharacterPose.Walk, "caminhada_parque passeio_ar_livre levar_escola passear_cachorro passear_shopping");
            Register(Activities, CharacterPose.Walk, "museu_visita_guiada shopping_vitrines passeio_com_carrinho passear_com_idoso");
            Register(Activities, CharacterPose.Walk, "panfletagem porta_a_porta");
            Register(Activities, CharacterPose.Wash, "shower banheiro_manha higiene_bucal banho_relaxante arrumar_se");
            Register(Activities, CharacterPose.Wash, "cuidar_unhas cortar_cabelo tratamento_cabelo manicure dia_de_spa");
            Register(Activities, CharacterPose.Wash, "autocuidado_saude spa_limpeza_de_pele barbearia_barba salao_coloracao banho_no_cachorro");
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
            Register(Jobs, CharacterPose.Carry, "caixa repositor garcom entregador ambulante");
            Register(Jobs, CharacterPose.Carry, "catador almoxarife florista");
            Register(Jobs, CharacterPose.Clinic, "medico dentista tecnico_enfermagem enfermeiro farmaceutico");
            Register(Jobs, CharacterPose.Clinic, "agente_saude veterinario fisioterapeuta paramedico tecnico_laboratorio");
            Register(Jobs, CharacterPose.Cook, "cozinheiro padeiro acougueiro barista bartender");
            Register(Jobs, CharacterPose.Drive, "motorista motorista_app operador_empilhadeira piloto");
            Register(Jobs, CharacterPose.Exercise, "personal_trainer");
            Register(Jobs, CharacterPose.Fix, "pedreiro eletricista mecanico tecnico_informatica operario");
            Register(Jobs, CharacterPose.Fix, "encanador soldador marceneiro mecanico_aeronaves tecnico_redes");
            Register(Jobs, CharacterPose.Fold, "costureira");
            Register(Jobs, CharacterPose.Guitar, "musico");
            Register(Jobs, CharacterPose.Phone, "influenciador operador_telemarketing fotografo");
            Register(Jobs, CharacterPose.Sweep, "auxiliar_limpeza gari diarista");
            Register(Jobs, CharacterPose.Talk, "vendedor corretor atendente recepcionista agente_viagens");
            Register(Jobs, CharacterPose.Talk, "concierge comissario_bordo psicologo nutricionista");
            Register(Jobs, CharacterPose.Teach, "professor auxiliar_classe professor_infantil professor_universitario juiz");
            Register(Jobs, CharacterPose.Teach, "professor_particular ator guia_turismo instrutor_esqui");
            Register(Jobs, CharacterPose.Teach, "treinador_esportivo promotor");
            Register(Jobs, CharacterPose.Tidy, "cabeleireiro agricultor jardineiro manicure");
            Register(Jobs, CharacterPose.Walk, "porteiro seguranca policial bombeiro salva_vidas");
            Register(Jobs, CharacterPose.Walk, "agente_penitenciario pescador");
            Register(Jobs, CharacterPose.WorkAtDesk, "programador analista_financeiro empresario assistente_administrativo contador");
            Register(Jobs, CharacterPose.WorkAtDesk, "bancario analista_sistemas designer assistente_juridico funcionario_publico");
            Register(Jobs, CharacterPose.WorkAtDesk, "editor_video produtor_cultural supervisor_producao secretario_executivo analista_rh");
            Register(Jobs, CharacterPose.WorkAtDesk, "analista_dados seguranca_digital desenvolvedor_jogos tradutor");
            Register(Jobs, CharacterPose.Write, "advogado jornalista joalheiro engenheiro_civil bibliotecario");
            Register(Jobs, CharacterPose.Write, "auditor arquiteto notario defensor_publico assistente_social");
            Register(Jobs, CharacterPose.Write, "tatuador");
        }

        public static OutfitKind Uniform(CharacterPose pose)
        {
            switch (pose)
            {
                case CharacterPose.Clinic: return OutfitKind.Scrubs;
                case CharacterPose.Cook: return OutfitKind.Kitchen;
                case CharacterPose.Carry: case CharacterPose.Fix: case CharacterPose.Tidy:
                case CharacterPose.Sweep: case CharacterPose.Fold: return OutfitKind.Trade;
                case CharacterPose.Exercise: case CharacterPose.Stretch: case CharacterPose.Kick:
                case CharacterPose.Volley: case CharacterPose.Bounce: case CharacterPose.Swim:
                    return OutfitKind.Sport;
                default: return OutfitKind.Work;
            }
        }

        public static CharacterPose Resolve(string id, string job)
        {
            if (id == "work" || id == "act:work_shift")
                return Jobs.TryGetValue(job ?? "", out var work) ? work : CharacterPose.WorkAtDesk;
            if (id.StartsWith("act:") && Activities.TryGetValue(id.Substring(4), out var activity)) return activity;
            if (id == "travel") return CharacterPose.Drive;
            if (id == "play" || id == "play_child") return CharacterPose.Play;
            if (id == "homework") return CharacterPose.Teach;
            if (id == "breakup") return CharacterPose.SadSlump;
            if (id.StartsWith("gift_")) return CharacterPose.Carry;
            if (id.StartsWith("watch_")) return CharacterPose.Celebrate;
            if (id.StartsWith("train_") || id.StartsWith("tryout_") || id.StartsWith("play_")) return CharacterPose.Kick;
            if (id == "rally" || id == "debate") return CharacterPose.Teach;
            if (id == "canvass" || id.StartsWith("sneak:")) return CharacterPose.Walk;
            if (id == "class" || id == "exam") return CharacterPose.Write;
            if (id.StartsWith("buy") || id.StartsWith("parcel")) return CharacterPose.Carry;
            return CharacterPose.Talk;
        }
    }
}
