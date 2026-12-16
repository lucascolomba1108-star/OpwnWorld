using System;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// What is written in nominal money for the player and readjusted by hand or once a year: the price lists of the
    /// businesses the player runs, the player's pay (see CareerSystem) and the rent of the player's home. NPC pay and
    /// rent follow the indexes continuously, as they always did.
    /// </summary>
    public partial class EconomySystem
    {
        /// <summary>Same rounding as <see cref="Price"/>, at the price index of a given day.</summary>
        double PriceAt(double basePrice, double index)
        {
            double v = basePrice * index;
            return v >= 20 ? Math.Round(v) : MathUtil.Round2(v);
        }

        /// <summary>True when the rent of this household is nominal (written at an index) instead of following the price index.</summary>
        public bool RentIsNominal(HouseholdState h) => h != null && h.rentIndex > 0 && h.rent > 0 && Math.Abs(h.rentBase - h.rent) < 1e-9;

        /// <summary>The rent of a household this season: the player's contract stays where it was written, everybody else's follows the price index.</summary>
        public double RentOf(HouseholdState h) => RentIsNominal(h) ? PriceAt(h.rent, h.rentIndex) : Price(h.rent);

        /// <summary>Writes the rent of the player's home at today's price index (a new contract).</summary>
        public void WriteRent(HouseholdState h)
        {
            if (h == null || h.accountId != sim.Player.accountId || h.rent <= 0) { if (h != null) h.rentIndex = 0; return; }
            h.rentIndex = Eco.priceIndex;
            h.rentBase = h.rent;
            h.rentDay = sim.Today;
        }

        /// <summary>Start of every season, before the sales and the pay: price lists, and at the first season of the year the pay and the rent.</summary>
        public void Readjust(long day)
        {
            sim.business.PricingSeason(day);
            if (GameCalendar.SeasonOf(day) != 1) return;
            sim.career.ReadjustPay(day);
            ReadjustRent(day);
        }

        void ReadjustRent(long day)
        {
            var p = sim.Player;
            if (p == null || !p.alive) return;
            var h = sim.HouseholdOf(p);
            if (h == null || h.accountId != p.accountId || h.rent <= 0) return;
            if (!RentIsNominal(h)) { WriteRent(h); return; }   // an old save, or a rent somebody else changed: written today, without a notice
            if (day - h.rentDay < CareerSystem.ReadjustMinDays) return;
            double before = RentOf(h), inflation = Eco.priceIndex / h.rentIndex - 1.0;
            h.rentIndex = Eco.priceIndex;
            h.rentDay = day;
            double after = RentOf(h);
            string text = "Reajuste anual do aluguel: " + CareerSystem.Pct1(inflation) + ", a inflação do período. O aluguel passou de " + GameCalendar.Money(before) + " para " + GameCalendar.Money(after) + " por semana.";
            sim.Log(LogKind.Money, text, true);
            sim.phone.notices.Add("aluguel", "Reajuste anual do aluguel", text);
        }
    }
}
