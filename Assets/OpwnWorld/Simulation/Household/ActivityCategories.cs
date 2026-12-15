using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>Display names and order of the areas of life that group activities (ActivityDef.category).</summary>
    public static class ActivityCategories
    {
        public static readonly string[] Order =
        {
            "rotinas", "sono", "higiene", "roupas", "comida", "casa", "lavanderia", "manutencao", "dinheiro", "saude", "estudo",
            "trabalho", "filhos", "idosos", "pets", "social", "parceria", "lazer", "espirito", "transporte", "compras",
            "digital", "sazonal", "fases"
        };

        static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            { "rotinas", "Rotinas completas" }, { "sono", "Sono e descanso" }, { "higiene", "Higiene e aparência" },
            { "roupas", "Roupas" }, { "comida", "Cozinha e refeições" }, { "casa", "Limpeza e arrumação" },
            { "lavanderia", "Lavanderia" }, { "manutencao", "Reparos e jardim" }, { "dinheiro", "Dinheiro e papéis" },
            { "saude", "Saúde e exercício" }, { "estudo", "Estudo" }, { "trabalho", "Trabalho" },
            { "filhos", "Crianças e bebês" }, { "idosos", "Família e idosos" }, { "pets", "Plantas e bichos" },
            { "social", "Vida social" }, { "parceria", "Parceria e carinho" }, { "lazer", "Lazer e hobbies" },
            { "espirito", "Reflexão e comunidade" }, { "transporte", "Transporte e veículo" }, { "compras", "Compras e recados" },
            { "digital", "Vida digital" }, { "sazonal", "Datas e sazonais" }, { "fases", "Fases da vida" }
        };

        public static string Name(string id) => Names.TryGetValue(id ?? "", out var n) ? n : "Outros";
        public static bool Known(string id) => Names.ContainsKey(id ?? "");
    }
}
