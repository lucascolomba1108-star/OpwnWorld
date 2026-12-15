using System.Collections.Generic;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>Handle to everything WorldBuilder created: lookups for buildings, interactables and bounds.</summary>
    public class WorldView
    {
        public Transform root;
        /// <summary>Geometry that never moves (baked into combined meshes) plus the collider-only objects of furniture and props.</summary>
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
        /// <summary>What the build created (renderers, triangles...), for the debug overlay and for budgeting.</summary>
        public readonly BuildStats stats = new BuildStats();

        Material glowMaterial, glowSoftMaterial;
        readonly List<GameObject> glowRoots = new List<GameObject>();
        float night = -1f;

        /// <summary>Unlit material shared by this world's night overlays (null when unavailable).</summary>
        public Material GlowMaterial => glowMaterial;
        /// <summary>Same with a soft round falloff, for pools of light on the ground (null when unavailable).</summary>
        public Material GlowSoftMaterial => glowSoftMaterial;
        public void SetGlow(Material material, Material soft) { glowMaterial = material; glowSoftMaterial = soft; }
        public void AddGlow(GameObject root)
        {
            if (root == null) return;
            glowRoots.Add(root);
            root.SetActive(night > 0.02f);
        }

        /// <summary>Current night amount (0 = day, 1 = full night).</summary>
        public float Night => Mathf.Max(0f, night);

        /// <summary>
        /// Turns the lights on: 0 = day (window and lamp overlays hidden, nothing drawn), 1 = full night (overlays
        /// fully visible). Cheap to call every frame: it only acts when the value changed noticeably.
        /// </summary>
        public void SetNight(float amount01)
        {
            amount01 = Mathf.Clamp01(amount01);
            if (Mathf.Abs(amount01 - night) < 0.01f && (amount01 > 0f) == (night > 0f)) return;
            night = amount01;
            if (glowMaterial != null) glowMaterial.color = new Color(glowMaterial.color.r, glowMaterial.color.g, glowMaterial.color.b, amount01 * 0.92f);
            if (glowSoftMaterial != null) glowSoftMaterial.color = new Color(glowSoftMaterial.color.r, glowSoftMaterial.color.g, glowSoftMaterial.color.b, amount01 * 0.42f);
            bool on = amount01 > 0.02f && glowMaterial != null;
            for (int i = 0; i < glowRoots.Count; i++)
                if (glowRoots[i] != null && glowRoots[i].activeSelf != on) glowRoots[i].SetActive(on);
        }

        int groundWidth, groundDepth;
        float[] groundTops;

        /// <summary>Stores the height of the ground surface of every map cell (set by the builder).</summary>
        public void SetGround(int width, int depth, float[] tops)
        {
            groundWidth = width;
            groundDepth = depth;
            groundTops = tops;
        }

        /// <summary>
        /// Height of the walkable surface at a point: 0.02 on roads, 0.03 on yards and dirt, 0.07 on the plaza,
        /// 0.08 on sidewalks, 0 on plain grass. Feet can be placed on it instead of using a fixed offset.
        /// </summary>
        public float GroundHeight(float x, float z)
        {
            int cx = Mathf.FloorToInt(x), cz = Mathf.FloorToInt(z);
            if (groundTops == null || cx < 0 || cz < 0 || cx >= groundWidth || cz >= groundDepth) return 0f;
            return groundTops[cz * groundWidth + cx];
        }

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

        static readonly Vector3[] OcclusionProbes =
        {
            new Vector3(0f, 0.9f, 0f), new Vector3(2.5f, 0.9f, 0f), new Vector3(-2.5f, 0.9f, 0f),
            new Vector3(0f, 0.9f, 2.5f), new Vector3(0f, 0.9f, -2.5f)
        };

        /// <summary>
        /// Makes every tall building that stands between the camera and the focus point (the player and a small area
        /// around it) see-through, and restores the others. Cheap: a few ray/box tests per tall building.
        /// </summary>
        public void UpdateOcclusion(Vector3 focus, Vector3 toCamera)
        {
            for (int i = 0; i < buildingList.Count; i++)
            {
                var b = buildingList[i];
                if (b == null || !b.Tall) continue;
                bool hide = false;
                if (!b.Cutaway)
                    for (int k = 0; k < OcclusionProbes.Length && !hide; k++)
                        hide = b.Occludes(focus + OcclusionProbes[k], toCamera);
                if (b.Ghost != hide) b.SetGhost(hide);
            }
        }
    }
}
