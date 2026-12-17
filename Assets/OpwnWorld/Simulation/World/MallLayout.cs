namespace OpwnWorld.Sim
{
    public static class MallLayout
    {
        public const int ServiceOffset=11;
        public const int ServiceWidth=2;
        public static bool ServiceDoor(BuildingDef building)=>building?.placeId=="shopping" &&
            building.style=="mall" && building.w==26 && building.d==16;

        public static string Department(BuildingDef building,InteractionTarget target)
        {
            if(building?.style!="mall" || target.kind!=TargetKind.Object) return "";
            int x=target.objectX-building.x,z=target.objectZ-building.z;
            foreach(var unit in building.units)
                if(x>=unit.x && z>=unit.z && x<unit.x+unit.w && z<unit.z+unit.d) return unit.name;
            return "";
        }

        public static bool Stocks(string unit,string category)
        {
            switch(unit)
            {
                case "Urban Thread": return category=="roupas";
                case "Volt": return category=="eletronicos" || category=="instrumentos";
                case "Kiddo": return category=="brinquedos" || category=="presentes";
                case "Food Court":return category=="comida" || category=="refeicao";
                case "Chapter One":return category=="papelaria" || category=="livros";
                case "Glow":return category=="presentes" || category=="casa";
                default: return true;
            }
        }
    }
}
