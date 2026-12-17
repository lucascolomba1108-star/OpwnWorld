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
        public const float CutawayDuration = 0.36f;

        public string placeId = "";
        /// <summary>The building's static root (shell, details baked in place, interior); this component sits on the dynamic one.</summary>
        public Transform staticRoot;
        public BuildingDef def;
        /// <summary>Footprint in world XZ (x, z, width, depth), in meters.</summary>
        public Rect footprint;
        internal Rect[] wings;
        internal BoxCollider[] wingColliders;
        public float wallHeight = 2.8f;
        public Transform roof, north, east;
        float northDrop, eastDrop;
        public void FaceCamera(Vector3 toCamera)
        {
            if (!cutaway) return;
            northDrop = Mathf.Clamp01(toCamera.z * 8f);
            eastDrop = Mathf.Clamp01(toCamera.x * 8f);
            ApplyBack();
        }

        void ApplyBack()
        {
            float scaled = (1f - CutawayWallHeight / Mathf.Max(.5f, wallHeight)) * t * t * (3f - 2f * t);
            if (north != null) SetY(north, 1f - scaled * northDrop);
            if (east != null) SetY(east, 1f - scaled * eastDrop);
        }
        /// <summary>Pivots (at ground level) of the wall sections facing the camera; scaled in Y to lower them.</summary>
        public Transform[] southParts = new Transform[0];
        public Transform[] westParts = new Transform[0];
        /// <summary>Windows, lintels, awnings and signs: hidden while the walls are down.</summary>
        public GameObject[] details = new GameObject[0];
        /// <summary>Merged furniture meshes (not their colliders): only shown while the building is open, the roof hides them otherwise.</summary>
        public GameObject interior;
        /// <summary>
        /// Builds the interior (room side of the back walls, furniture, dressing) and returns its merged meshes, or null.
        /// Run once, the first time the building opens; null afterwards.
        /// </summary>
        public System.Func<GameObject> interiorBuilder;
        public bool InteriorBuilt => interiorBuilder == null;
        /// <summary>Set to false to keep interiors rendered under closed roofs (debugging).</summary>
        public static bool CullInterior = true;
        public BoxCollider footprintCollider;
        public Interactable interactable;
        public Vector3 doorOutside, doorInside;
        /// <summary>Height of the highest point of the building (roof included), in meters.</summary>
        public float topHeight;

        /// <summary>True for buildings with storeys above the ground floor: they can hide the street behind them.</summary>
        public bool Tall => roof != null && topHeight > wallHeight + 2.5f;
        public bool Ghost => ghost;

        bool ghost;
        Renderer[] ghostRenderers;
        Material[][] ghostOriginal, ghostTint;
        UnityEngine.Rendering.ShadowCastingMode[] ghostShadows;
        bool[] ghostIsText;
        static readonly Color GhostColor = new Color(0.72f, 0.82f, 0.92f, 0.10f);

        /// <summary>
        /// Draws everything above the ground floor as a faint see-through silhouette (or restores it). Used while the
        /// building stands between the camera and the player, so the street behind a tower stays visible and tappable.
        /// </summary>
        public void SetGhost(bool on)
        {
            if (on == ghost || roof == null) return;
            ghost = on;
            if (ghostRenderers == null)
            {
                ghostRenderers = roof.GetComponentsInChildren<Renderer>(true);
                ghostOriginal = new Material[ghostRenderers.Length][];
                ghostTint = new Material[ghostRenderers.Length][];
                ghostShadows = new UnityEngine.Rendering.ShadowCastingMode[ghostRenderers.Length];
                ghostIsText = new bool[ghostRenderers.Length];
                for (int i = 0; i < ghostRenderers.Length; i++)
                {
                    ghostOriginal[i] = ghostRenderers[i].sharedMaterials;
                    ghostShadows[i] = ghostRenderers[i].shadowCastingMode;
                    ghostIsText[i] = ghostRenderers[i].GetComponent<TextMesh>() != null;
                }
            }
            var mat = MaterialCache.GetTransparent(GhostColor);
            for (int i = 0; i < ghostRenderers.Length; i++)
            {
                var r = ghostRenderers[i];
                if (r == null) continue;
                if (ghostIsText[i]) { r.enabled = !on; continue; }   // font materials cannot be swapped: just hide the text
                if (on)
                {
                    var mats = ghostTint[i];
                    if (mats == null)
                    {
                        ghostTint[i] = mats = new Material[ghostOriginal[i].Length];
                        for (int k = 0; k < mats.Length; k++) mats[k] = mat;
                    }
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                else
                {
                    r.sharedMaterials = ghostOriginal[i];
                    r.shadowCastingMode = ghostShadows[i];
                }
            }
        }

        /// <summary>
        /// True when the part of the building above the ground floor crosses the line of sight from a ground point to the
        /// camera. <paramref name="toCamera"/> points from the scene towards the camera.
        /// </summary>
        public bool Occludes(Vector3 point, Vector3 toCamera)
        {
            if (roof == null) return false;
            if(wings==null) return OccludesPart(footprint,point,toCamera);
            foreach(var part in wings) if(OccludesPart(part,point,toCamera)) return true;
            return false;
        }

        bool OccludesPart(Rect footprint,Vector3 point,Vector3 toCamera)
        {
            float tMin = 0f, tMax = 400f;
            if (!Slab(point.x, toCamera.x, footprint.xMin, footprint.xMax, ref tMin, ref tMax)) return false;
            if (!Slab(point.y - transform.position.y, toCamera.y, wallHeight, topHeight, ref tMin, ref tMax)) return false;
            if (!Slab(point.z, toCamera.z, footprint.yMin, footprint.yMax, ref tMin, ref tMax)) return false;
            return tMax > tMin;
        }

        // The upper storeys can turn transparent, but a solid street-level wall
        // still blocks a character standing behind it. Direction is unit XZ.
        public float WallSlope(Vector3 torso,Vector3 direction)
        {
            if(cutaway) return 0;
            float rise=transform.position.y+wallHeight+.15f-torso.y;
            if(rise<=0) return 0;
            if(wings==null) return Slope(footprint,torso,direction,rise);
            float steepest=0;
            foreach(var part in wings) steepest=Mathf.Max(steepest,Slope(part,torso,direction,rise));
            return steepest;
        }

        static float Slope(Rect footprint,Vector3 torso,Vector3 direction,float rise)
        {
            float near=0,far=rise*1.6f; // farther walls clear even at the closest outdoor pitch
            if(!Slab(torso.x,direction.x,footprint.xMin,footprint.xMax,ref near,ref far) ||
               !Slab(torso.z,direction.z,footprint.yMin,footprint.yMax,ref near,ref far) ||
               far<=near || near<=0) return 0;
            return rise/Mathf.Max(.1f,near);
        }

        static bool Slab(float origin, float dir, float min, float max, ref float tMin, ref float tMax)
        {
            if (Mathf.Abs(dir) < 1e-5f) return origin >= min && origin <= max;
            float a = (min - origin) / dir, b = (max - origin) / dir;
            if (a > b) { float tmp = a; a = b; b = tmp; }
            if (a > tMin) tMin = a;
            if (b < tMax) tMax = b;
            return tMax >= tMin;
        }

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
            if(wings!=null)
            {
                var plan=CourtyardPlan.For(def);
                if(worldPos.z>=def.z+plan.row-inset && worldPos.x>=def.x+plan.left-inset &&
                    worldPos.x<=def.x+plan.right+inset) return false;
            }
            return worldPos.x >= footprint.xMin + inset && worldPos.x <= footprint.xMax - inset
                && worldPos.z >= footprint.yMin + inset && worldPos.z <= footprint.yMax - inset;
        }

        public void SetCutaway(bool on) => SetCutaway(on, false);

        /// <summary>Builds the interior now if it has not been built yet (it is built on the first opening otherwise).</summary>
        public void EnsureInterior()
        {
            if (interiorBuilder == null) return;
            var build = interiorBuilder;
            interiorBuilder = null;
            interior = build();
            if (interior != null) interior.SetActive(!CullInterior || t > 0.001f || cutaway);
        }

        public void SetCutaway(bool on, bool instant)
        {
            Init();
            if (on) EnsureInterior();
            if(wingColliders!=null)
            {
                foreach(var part in wingColliders) part.enabled=!on;
            }
            else if (footprintCollider != null) footprintCollider.enabled = !on;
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
            ApplyBack();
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
