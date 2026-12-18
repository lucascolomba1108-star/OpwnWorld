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
        public int MetresLeft => mover.MetresLeft;
        public string CurrentPlaceId { get; private set; } = "";

        public void Init(GameController controller)
        {
            game = controller;
            var sim = game.Sim;
            var p = sim.Player;
            Model = CharacterModel.Create(transform, p.appearance, p.gender, sim.PlayerAge);
            mover = gameObject.AddComponent<PathMover>();
            mover.model = Model;
            mover.Interrupted=() => {
                game.Interaction?.CancelWalk();
                game.UI.Toast("Caminho ocupado. Tente outro acesso.");
            };
            mover.Blocked = (a,b) => (game.Traffic != null && game.Traffic.BlocksWalk(a,b))
                || (game.Npcs != null && game.Npcs.BlocksWalk(mover,a,b));
            var meta = sim.state.meta;
            // The saved position belongs to the saved district; anything unusable falls back to the district's spawn.
            int cx = Mathf.FloorToInt(meta.posX), cz = Mathf.FloorToInt(meta.posZ);
            if (meta.hasPos && sim.world.grid.CanStand(meta.posX, meta.posZ)) transform.position = new Vector3(meta.posX, 0f, meta.posZ);
            else
            {
                if(!meta.hasPos) { cx=(int)sim.world.layout.spawnX; cz=(int)sim.world.layout.spawnZ; }
                if(!sim.world.grid.NearestWalkable(ref cx,ref cz))
                { cx=(int)sim.world.layout.spawnX; cz=(int)sim.world.layout.spawnZ; sim.world.grid.NearestWalkable(ref cx,ref cz); }
                transform.position=new Vector3(cx+.5f,0,cz+.5f);
            }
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
            if (sim.state.emergency.recoveryUntil > sim.Today) baseSpeed *= .65f;
            if (sim.Player.mobilityLoss) baseSpeed *= .85f;
            mover.speed = baseSpeed;
        }

        public bool MoveTo(float x, float z, Action arrived = null) => mover.MoveTo(game.Sim.world, x, z, arrived);

        public void Steer(Vector2 axis)
        {
            var cam = game.Rig.Cam.transform;
            var forward = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            mover.Steer(game.Sim.world.grid, cam.right * axis.x + forward * axis.y);
        }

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

        /// <summary>The 3D world was replaced by another district: forget the building (and cutaway) of the old one.</summary>
        public void OnWorldRebuilt()
        {
            mover.Stop();
            currentBuilding = null;
            CurrentPlaceId = "";
            game.Rig.SetIndoor(false);
            game.Npcs.OnPlayerBuildingChanged("");
        }

        /// <summary>
        /// The building the player may be standing in was built again (furniture changed): open the new one at once and
        /// step aside when a piece now stands where the player was.
        /// </summary>
        public void OnBuildingRebuilt(string placeId)
        {
            if (CurrentPlaceId != placeId) return;
            var sim = game.Sim;
            var pos = transform.position;
            if (!sim.world.grid.Walkable(Mathf.FloorToInt(pos.x), Mathf.FloorToInt(pos.z)))
            {
                int x = Mathf.FloorToInt(pos.x), z = Mathf.FloorToInt(pos.z);
                if (sim.world.grid.NearestWalkable(ref x, ref z, 4)) mover.Teleport(x + 0.5f, z + 0.5f);
            }
            else mover.Stop();
            currentBuilding = null;
            if (game.World.TryGetBuilding(placeId, out var building))
            {
                building.SetCutaway(true, true);
                currentBuilding = building;
            }
        }

        void LateUpdate()
        {
            if (game == null) return;
            UpdateLocation(false);
        }

        void UpdateLocation(bool force)
        {
            // While the simulation has moved the player and the world has not been swapped yet, its position is the truth.
            if (!force && game.PlacementPending) return;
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
            if (place != "" && sim.world.Building(place) != null) game.World.TryGetBuilding(place, out building);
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
