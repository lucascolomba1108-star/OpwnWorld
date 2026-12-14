using System;
using OpwnWorld.Sim;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>The player's avatar: tap-to-move navigation, indoor/outdoor transitions and syncing position back to the save.</summary>
    public class PlayerController : MonoBehaviour
    {
        GameController game;
        PathMover mover;
        BuildingView currentBuilding;
        int shownAge = -1;

        public CharacterModel Model { get; private set; }
        public bool IsMoving => mover.IsMoving;
        public string CurrentPlaceId { get; private set; } = "";

        public void Init(GameController controller)
        {
            game = controller;
            var sim = game.Sim;
            var p = sim.Player;
            Model = CharacterModel.Create(transform, p.appearance, p.gender, sim.PlayerAge);
            mover = gameObject.AddComponent<PathMover>();
            mover.model = Model;
            var meta = sim.state.meta;
            if (meta.hasPos) transform.position = new Vector3(meta.posX, 0f, meta.posZ);
            else transform.position = new Vector3(sim.world.layout.spawnX, 0f, sim.world.layout.spawnZ);
            Refresh();
            UpdateLocation(true);
        }

        /// <summary>Re-reads age, mood and speed from the simulation (after time passes).</summary>
        public void Refresh()
        {
            var sim = game.Sim;
            int age = sim.PlayerAge;
            if (age != shownAge) { Model.SetAge(age); shownAge = age; }
            Model.SetMood(sim.Player.needs.happiness / 100f);
            float baseSpeed = age < 12 ? 2.9f : age < 60 ? 3.6f : 2.8f;
            if (sim.Player.HasItem("bicicleta")) baseSpeed *= 1.25f;
            if (sim.Player.needs.energy < 15) baseSpeed *= 0.75f;
            mover.speed = baseSpeed;
        }

        public bool MoveTo(float x, float z, Action arrived = null) => mover.MoveTo(game.Sim.world, x, z, arrived);

        public void Stop() => mover.Stop();

        public void Teleport(float x, float z)
        {
            mover.Teleport(x, z);
            UpdateLocation(true);
            game.Rig.Snap();
        }

        public void TeleportToPlace(string placeId)
        {
            var e = game.Sim.world.Entry(placeId);
            Teleport(e.x, e.z);
        }

        void LateUpdate()
        {
            if (game == null) return;
            UpdateLocation(false);
        }

        void UpdateLocation(bool force)
        {
            var sim = game.Sim;
            var pos = transform.position;
            var meta = sim.state.meta;
            meta.posX = pos.x; meta.posZ = pos.z; meta.hasPos = true;
            string place = sim.world.PlaceAt(pos.x, pos.z) ?? "";
            if (!force && place == CurrentPlaceId) return;
            CurrentPlaceId = place;
            meta.locationPlaceId = place;
            // Entering a building lowers its camera-facing walls and roof; leaving restores them.
            BuildingView building = null;
            if (place != "" && sim.world.Building(place) != null) game.World.buildings.TryGetValue(place, out building);
            if (building != currentBuilding)
            {
                if (currentBuilding != null) currentBuilding.SetCutaway(false);
                if (building != null) building.SetCutaway(true);
                currentBuilding = building;
                game.Rig.SetIndoor(building != null);
                game.Npcs.OnPlayerBuildingChanged(building != null ? building.placeId : "");
            }
        }
    }
}
