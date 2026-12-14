using System.Collections.Generic;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>Handle to everything WorldBuilder created: lookups for buildings, interactables and bounds.</summary>
    public class WorldView
    {
        public Transform root;
        /// <summary>Geometry that never moves (merged into static batches).</summary>
        public Transform staticRoot;
        /// <summary>Geometry that animates (cutaway walls, roofs) and building roots with their colliders.</summary>
        public Transform dynamicRoot;
        public readonly Dictionary<string, BuildingView> buildings = new Dictionary<string, BuildingView>();
        public readonly List<BuildingView> buildingList = new List<BuildingView>();
        /// <summary>Every tappable thing created by the builder.</summary>
        public readonly List<Interactable> interactables = new List<Interactable>();
        public readonly List<Interactable> placeInteractables = new List<Interactable>();
        public readonly List<Interactable> objectInteractables = new List<Interactable>();
        /// <summary>Open-air places (plaza, bus stop...): placeId -> rect in world XZ.</summary>
        public readonly Dictionary<string, Rect> areas = new Dictionary<string, Rect>();
        /// <summary>Playable map bounds: x in [0,width], z in [0,depth].</summary>
        public Bounds bounds;
        public Collider groundCollider;

        /// <summary>Building whose interior contains the point, or null. Inset 0.5 = inside the wall lines.</summary>
        public BuildingView BuildingAt(Vector3 worldPos, float inset = 0.5f)
        {
            for (int i = 0; i < buildingList.Count; i++)
                if (buildingList[i].Contains(worldPos, inset)) return buildingList[i];
            return null;
        }

        /// <summary>Place id of the building footprint or open-air area containing the point, or null.</summary>
        public string PlaceIdAt(Vector3 worldPos)
        {
            var b = BuildingAt(worldPos, 0f);
            if (b != null) return b.placeId;
            var p = new Vector2(worldPos.x, worldPos.z);
            foreach (var kv in areas)
                if (kv.Value.Contains(p)) return kv.Key;
            return null;
        }

        /// <summary>First object interactable of a type in a place (optionally a specific id), or null.</summary>
        public Interactable FindObject(string placeId, string objectType, string objectId = null)
        {
            for (int i = 0; i < objectInteractables.Count; i++)
            {
                var it = objectInteractables[i];
                if (it.placeId != placeId || it.objectType != objectType) continue;
                if (!string.IsNullOrEmpty(objectId) && it.objectId != objectId) continue;
                return it;
            }
            return null;
        }

        public Interactable FindPlace(string placeId)
        {
            for (int i = 0; i < placeInteractables.Count; i++)
                if (placeInteractables[i].placeId == placeId) return placeInteractables[i];
            return null;
        }

        /// <summary>Lowers the walls of the building containing the point and restores all others. Returns that building (or null).</summary>
        public BuildingView UpdateCutaway(Vector3 playerWorldPos)
        {
            var inside = BuildingAt(playerWorldPos);
            for (int i = 0; i < buildingList.Count; i++)
            {
                var b = buildingList[i];
                bool on = b == inside;
                if (b.Cutaway != on) b.SetCutaway(on);
            }
            return inside;
        }
    }
}
