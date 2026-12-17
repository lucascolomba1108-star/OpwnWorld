using OpwnWorld.Sim;

namespace OpwnWorld.Game
{
    // Shared by the live screen and the scene tests. A coach decision belongs
    // to a different state machine from a player's on-field decision.
    internal static class MatchRoute
    {
        public static FixtureState Pending(Simulation sim)
        {
            if(!sim.events.HasPending ||
                !sim.content.events.TryGetValue(sim.state.events.pending.eventId,out var ev)) return null;
            var state=sim.state.sports;
            int index=ev.context=="coach" ? state.coaching.match?.fixture ?? -1 :
                      ev.context=="match" ? state.me.match?.fixture ?? -1 : -1;
            if(index<0 || index>=state.fixtures.Count) return null;
            var f=state.fixtures[index];
            return f.played?null:f;
        }

        public static FixtureState Find(Simulation sim,string id)
        {
            if(string.IsNullOrEmpty(id)) return null;
            string team;
            if(id.StartsWith("coach_match_")) team=id.Substring("coach_match_".Length);
            else if(id.StartsWith("play_") || id.StartsWith("watch_")) team=id.Substring(id.IndexOf('_')+1);
            else return null;
            if(sim.sports.Def(team)==null) return null;
            var f=sim.sports.FixtureOn(team,sim.Today);
            return f==null || f.played ? null : f;
        }
    }
}
