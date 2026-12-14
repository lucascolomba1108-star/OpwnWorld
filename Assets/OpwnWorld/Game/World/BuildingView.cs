using UnityEngine;
using OpwnWorld.Sim;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Visual state of one building. In cutaway mode the walls facing the camera (south and west) drop to a low
    /// ledge and the roof shrinks away, so the interior can be seen and tapped — no transparency involved.
    /// </summary>
    public class BuildingView : MonoBehaviour
    {
        public const float CutawayWallHeight = 0.18f;
        public const float CutawayDuration = 0.25f;

        public string placeId = "";
        public BuildingDef def;
        /// <summary>Footprint in world XZ (x, z, width, depth), in meters.</summary>
        public Rect footprint;
        public float wallHeight = 2.8f;
        public Transform roof;
        /// <summary>Pivots (at ground level) of the wall sections facing the camera; scaled in Y to lower them.</summary>
        public Transform[] southParts = new Transform[0];
        public Transform[] westParts = new Transform[0];
        /// <summary>Windows, lintels, awnings and signs: hidden while the walls are down.</summary>
        public GameObject[] details = new GameObject[0];
        /// <summary>Merged furniture meshes (not their colliders): only shown while the building is open, the roof hides them otherwise.</summary>
        public GameObject interior;
        /// <summary>Set to false to keep interiors rendered under closed roofs (debugging).</summary>
        public static bool CullInterior = true;
        public BoxCollider footprintCollider;
        public Interactable interactable;
        public Vector3 doorOutside, doorInside;

        bool cutaway;
        float t;                 // 0 = closed, 1 = fully cut away
        Vector3 roofScale = Vector3.one;
        Vector3 roofPosition;
        bool initialized;

        public bool Cutaway => cutaway;

        void Awake() { enabled = false; }

        void Init()
        {
            if (initialized) return;
            initialized = true;
            if (roof != null) { roofScale = roof.localScale; roofPosition = roof.localPosition; }
        }

        /// <summary>True when the point is inside the building (inside the wall lines by default).</summary>
        public bool Contains(Vector3 worldPos, float inset = 0.5f)
        {
            return worldPos.x >= footprint.xMin + inset && worldPos.x <= footprint.xMax - inset
                && worldPos.z >= footprint.yMin + inset && worldPos.z <= footprint.yMax - inset;
        }

        public void SetCutaway(bool on) => SetCutaway(on, false);

        public void SetCutaway(bool on, bool instant)
        {
            Init();
            if (footprintCollider != null) footprintCollider.enabled = !on;
            if (on == cutaway && !instant) return;
            cutaway = on;
            if (instant)
            {
                t = on ? 1f : 0f;
                Apply();
                enabled = false;
            }
            else enabled = true;
        }

        void Update()
        {
            float target = cutaway ? 1f : 0f;
            t = Mathf.MoveTowards(t, target, Time.deltaTime / CutawayDuration);
            Apply();
            if (Mathf.Approximately(t, target)) enabled = false;
        }

        void Apply()
        {
            float e = t * t * (3f - 2f * t);
            float wallScale = Mathf.Lerp(1f, CutawayWallHeight / Mathf.Max(0.5f, wallHeight), e);
            for (int i = 0; i < southParts.Length; i++) SetY(southParts[i], wallScale);
            for (int i = 0; i < westParts.Length; i++) SetY(westParts[i], wallScale);
            if (interior != null)
            {
                bool showInterior = !CullInterior || t > 0.001f;
                if (interior.activeSelf != showInterior) interior.SetActive(showInterior);
            }
            bool showDetails = t < 0.35f;
            for (int i = 0; i < details.Length; i++)
                if (details[i] != null && details[i].activeSelf != showDetails) details[i].SetActive(showDetails);
            if (roof != null)
            {
                bool visible = t < 0.999f;
                if (roof.gameObject.activeSelf != visible) roof.gameObject.SetActive(visible);
                if (visible)
                {
                    float s = 1f - e;
                    roof.localScale = new Vector3(roofScale.x * Mathf.Lerp(1f, 0.82f, e), roofScale.y * s, roofScale.z * Mathf.Lerp(1f, 0.82f, e));
                    roof.localPosition = roofPosition + new Vector3(0f, 0.6f * e, 0f);
                }
            }
        }

        static void SetY(Transform tr, float y)
        {
            if (tr == null) return;
            var s = tr.localScale;
            s.y = y;
            tr.localScale = s;
        }
    }
}
