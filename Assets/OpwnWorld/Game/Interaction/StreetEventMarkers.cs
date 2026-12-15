using System.Collections.Generic;
using OpwnWorld.Sim;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Shows today's street encounters of the current district (see <see cref="StreetEventSystem"/>): something
    /// standing on the pavement with a "!" above it. Tapping it walks the player there and opens the event dialog.
    /// </summary>
    public class StreetEventMarkers
    {
        readonly GameController game;
        Simulation boundSim;
        StreetEventSystem system;
        string builtKey;
        Transform root;

        public StreetEventMarkers(GameController game) { this.game = game; }

        public StreetEventSystem System => system;

        /// <summary>Call after time moves or the world is rebuilt: rebuilds the markers only when something changed.</summary>
        public void Sync()
        {
            if (game.Sim == null || game.World == null || game.World.root == null) return;
            if (boundSim != game.Sim) { boundSim = game.Sim; system = new StreetEventSystem(boundSim); builtKey = null; }
            string key = system.StateKey + "|" + game.World.root.GetInstanceID();
            if (key == builtKey) return;
            builtKey = key;
            if (root != null) Object.Destroy(root.gameObject);
            root = Prims.Empty(game.World.root, "StreetEvents", Vector3.zero).transform;
            foreach (var spot in system.Spots())
            {
                if (!system.IsVisible(spot)) continue;
                float y = game.World.GroundHeight(spot.x, spot.z);
                var it = StreetEventProps.Build(root, spot.def.marker, spot.index, new Vector3(spot.x, y, spot.z));
                it.focusPoint = StandPoint(spot);
                game.World.interactables.Add(it);
            }
        }

        Vector3 StandPoint(StreetSpot spot)
        {
            var grid = game.Sim.world.grid;
            int x = Mathf.FloorToInt(spot.x), z = Mathf.FloorToInt(spot.z);
            // In front of it as the camera sees it (south, then west), otherwise any free side.
            int[] dx = { 0, -1, 1, 0 }, dz = { -1, 0, 0, 1 };
            for (int i = 0; i < 4; i++)
                if (grid.Walkable(x + dx[i], z + dz[i]) && !game.Sim.world.IsIndoors(x + dx[i] + 0.5f, z + dz[i] + 0.5f))
                    return new Vector3(x + dx[i] + 0.5f, 0f, z + dz[i] + 0.5f);
            return new Vector3(spot.x, 0f, spot.z);
        }

        /// <summary>The player reached the encounter.</summary>
        public void Open(int index)
        {
            if (system == null || game.Sim == null) return;
            if (!system.Trigger(index)) { game.UI.Toast("Não há mais nada acontecendo aqui."); Sync(); return; }
            Sync();
            game.UI.ShowEventIfPending();
        }
    }
}
