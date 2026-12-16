using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// The city does not keep everybody for ever. People who died long ago and were nobody to the player leave the
    /// record once a year, with the homes and accounts nobody uses any more, so that a save of the hundredth year is not
    /// several times the size of a save of the tenth.
    /// </summary>
    public partial class NpcSystem
    {
        /// <summary>Years the dead stay on record before they can be let go.</summary>
        public const int KeepDeadYears = 8;

        /// <summary>Everybody the family tree can reach from the player, three steps of kinship away.</summary>
        HashSet<string> Lineage()
        {
            var keep = new HashSet<string>();
            var frontier = new List<CharacterState> { sim.Player };
            keep.Add(sim.Player.id);
            for (int step = 0; step < 3; step++)
            {
                var next = new List<CharacterState>();
                foreach (var c in frontier)
                    foreach (var r in c.relationships)
                    {
                        if (!RelationshipSystem.IsFamily(r.kind) && r.kind != RelationKind.Spouse) continue;
                        var o = sim.GetCharacter(r.otherId);
                        if (o != null && keep.Add(o.id)) next.Add(o);
                    }
                frontier = next;
            }
            return keep;
        }

        /// <summary>Lets go of the long dead and of what they left unused. Returns how many people left the record.</summary>
        public int Archive(long day)
        {
            var p = sim.Player;
            if (p == null) return 0;
            long limit = day - (long)KeepDeadYears * GameCalendar.DaysPerYear;
            HashSet<string> lineage = null;
            var gone = new HashSet<string>();
            foreach (var c in sim.state.characters)
            {
                if (c.alive || c == p || c.deathDay > limit) continue;
                if (p.GetRelationship(c.id) != null) continue;      // the player's own dead stay: they are part of the story
                if (lineage == null) lineage = Lineage();
                if (lineage.Contains(c.id)) continue;               // and so do those of the family tree
                gone.Add(c.id);
            }
            if (gone.Count == 0) return 0;

            // Nobody alive keeps a tie to somebody who is no longer on record.
            foreach (var c in sim.state.characters)
            {
                if (gone.Contains(c.id)) continue;
                c.relationships.RemoveAll(r => gone.Contains(r.otherId));
                if (c.partnerId != "" && gone.Contains(c.partnerId)) c.partnerId = "";
            }
            foreach (var b in sim.state.businesses)
            {
                b.employeeIds.RemoveAll(gone.Contains);
                if (gone.Contains(b.ownerId)) b.ownerId = "corp";
            }
            foreach (var id in gone)
                if (sim.state.dialogue.npcs.ContainsKey(id)) MathUtil.Drop(ref sim.state.dialogue.npcs, id);

            // Homes where nobody is left, and the accounts that only the departed used.
            var emptied = new HashSet<string>();
            foreach (var h in sim.state.households)
            {
                h.memberIds.RemoveAll(gone.Contains);
                if (h.memberIds.Count == 0 && h.id != p.householdId) emptied.Add(h.id);
            }
            var orphaned = new HashSet<string>();
            foreach (var c in sim.state.characters) if (gone.Contains(c.id) && !string.IsNullOrEmpty(c.accountId)) orphaned.Add(c.accountId);
            foreach (var h in sim.state.households) if (emptied.Contains(h.id) && !string.IsNullOrEmpty(h.accountId)) orphaned.Add(h.accountId);
            foreach (var c in sim.state.characters) if (!gone.Contains(c.id)) orphaned.Remove(c.accountId);
            foreach (var h in sim.state.households) if (!emptied.Contains(h.id)) orphaned.Remove(h.accountId);
            foreach (var b in sim.state.businesses) orphaned.Remove(b.accountId);
            var eco = sim.state.economy;
            orphaned.Remove(eco.worldAccountId);
            orphaned.Remove(eco.treasuryAccountId);
            foreach (var id in orphaned)
            {
                var acc = sim.GetAccount(id);
                if (acc == null || acc.ownerKind == "business" || acc.ownerKind == "treasury" || acc.ownerKind == "world") continue;
                // Whatever was left in it belongs to nobody: it goes to the public purse (or is covered by it).
                var treasury = sim.GetAccount(eco.treasuryAccountId);
                double left = acc.balance + acc.savings;
                treasury.balance += left;
                acc.balance = 0;
                acc.savings = 0;
            }
            sim.state.accounts.RemoveAll(a => orphaned.Contains(a.id) && a.ownerKind != "business" && a.ownerKind != "treasury" && a.ownerKind != "world");
            sim.state.upkeep.RemoveAll(u => emptied.Contains(u.householdId));
            sim.state.households.RemoveAll(h => emptied.Contains(h.id));
            sim.state.characters.RemoveAll(c => gone.Contains(c.id));
            sim.Reindex();
            return gone.Count;
        }
    }
}
