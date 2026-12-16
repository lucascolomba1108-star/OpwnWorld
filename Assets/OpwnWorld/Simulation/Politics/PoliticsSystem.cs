using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    public class PoliticsState
    {
    }

    public partial class PoliticsSystem : IInteractionProvider
    {
        readonly Simulation sim;
        public PoliticsSystem(Simulation sim) { this.sim = sim; }

        public bool Check(ConditionDef c) => false;
        public void ApplyEffect(EffectDef e, float v, string npcId) { }
        public void Collect(InteractionTarget target, List<InteractionOption> into) { }
    }
}
