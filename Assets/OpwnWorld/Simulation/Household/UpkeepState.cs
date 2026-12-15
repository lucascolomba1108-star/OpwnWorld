namespace OpwnWorld.Sim
{
    /// <summary>
    /// Upkeep of one home, shared by everyone who lives in it. Every meter runs from 0 (neglected) to 100 (perfect) and
    /// drifts down by itself; chores done by hand, by the autopilot or by the other members push it back up.
    /// Saved in <see cref="GameState.upkeep"/>, keyed by household id.
    /// </summary>
    public class UpkeepState
    {
        public string householdId = "";
        public float cleanliness = 75;   // floors, surfaces, bathroom
        public float laundry = 80;       // clean clothes at hand (100 = full wardrobe, 0 = nothing to wear)
        public float dishes = 85;        // 100 = spotless kitchen, 0 = a mountain of dirty dishes
        public float trash = 85;         // 100 = bins emptied, 0 = overflowing
        public float supplies = 80;      // soap, paper, cleaning products, light bulbs, batteries
        public float paperwork = 85;     // bills opened, forms filed, documents in order
        public float maintenance = 85;   // small repairs up to date
        public float plants = 75;        // plants and pets looked after
        public int pestDays;             // consecutive days with food waste out of hand
        public long lastDay;             // last day this home was updated

        public float Get(string key)
        {
            switch (key)
            {
                case "cleanliness": return cleanliness;
                case "laundry": return laundry;
                case "dishes": return dishes;
                case "trash": return trash;
                case "supplies": return supplies;
                case "paperwork": return paperwork;
                case "maintenance": return maintenance;
                case "plants": return plants;
            }
            return 0;
        }

        public void Set(string key, float v)
        {
            v = MathUtil.Clamp100(v);
            switch (key)
            {
                case "cleanliness": cleanliness = v; break;
                case "laundry": laundry = v; break;
                case "dishes": dishes = v; break;
                case "trash": trash = v; break;
                case "supplies": supplies = v; break;
                case "paperwork": paperwork = v; break;
                case "maintenance": maintenance = v; break;
                case "plants": plants = v; break;
            }
        }

        public void Add(string key, float delta) => Set(key, Get(key) + delta);
    }
}
