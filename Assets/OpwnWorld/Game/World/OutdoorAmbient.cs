using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// One manager for all the cheap ambient motion outdoors: canopies and bushes swaying, fountain water shimmering,
    /// swings and cloth moving a little. Only pivots near the camera focus are animated, and nothing allocates per frame.
    /// Pivots live under each prop's "Dynamic" child, so everything under "Static" can still be batched.
    /// Feed the focus with <see cref="SetFocus"/> (or assign <see cref="FocusTransform"/>); without one everything animates.
    /// </summary>
    public class OutdoorAmbient : MonoBehaviour
    {
        /// <summary>Master switch (e.g. for a low-quality setting).</summary>
        public static bool Enabled = true;
        /// <summary>Only pivots within this distance (metres, on the ground plane) of the focus move.</summary>
        public static float Radius = 17f;
        /// <summary>Overall strength multiplier (wind).</summary>
        public static float Strength = 1f;
        /// <summary>Optional transform to follow (e.g. the player); <see cref="SetFocus"/> overrides it for one refresh.</summary>
        public static Transform FocusTransform;

        struct Item
        {
            public Transform pivot;
            public Vector3 basePosition;
            public Quaternion baseRotation;
            public OutdoorMotion motion;
            public float amount, phase, x, z;
            public bool moved;
        }

        static Item[] items = new Item[128];
        static int count;
        static int[] active = new int[128];
        static int activeCount;
        static Vector3 focusPoint;
        static bool hasFocusPoint;
        static OutdoorAmbient instance;
        float refreshTimer;

        /// <summary>Number of registered pivots (diagnostics).</summary>
        public static int Count => count;

        /// <summary>Ground point the camera is centered on; call whenever it changes (cheap).</summary>
        public static void SetFocus(Vector3 worldPoint)
        {
            focusPoint = worldPoint;
            hasFocusPoint = true;
        }

        /// <summary>Registers a pivot (already parented and placed). Called by <see cref="OutdoorModel.Spawn(Transform, Color[], float, float, float)"/>.</summary>
        public static void Register(Transform pivot, OutdoorMotion motion, float amount, float phase)
        {
            if (pivot == null || motion == OutdoorMotion.None) return;
            if (instance == null)
            {
                var go = new GameObject("OutdoorAmbient");
                instance = go.AddComponent<OutdoorAmbient>();
            }
            if (count == items.Length)
            {
                var bigger = new Item[count * 2];
                for (int i = 0; i < count; i++) bigger[i] = items[i];
                items = bigger;
                active = new int[bigger.Length];
                activeCount = 0;
            }
            Vector3 world = pivot.position;
            items[count++] = new Item
            {
                pivot = pivot, basePosition = pivot.localPosition, baseRotation = pivot.localRotation,
                motion = motion, amount = amount, phase = phase + world.x * 0.37f + world.z * 0.23f, x = world.x, z = world.z
            };
            if (instance != null) instance.refreshTimer = 0f;
        }

        /// <summary>Forgets every pivot (call when the world is torn down).</summary>
        public static void Clear()
        {
            for (int i = 0; i < count; i++) items[i] = default(Item);
            count = 0;
            activeCount = 0;
            hasFocusPoint = false;
        }

        void Refresh()
        {
            Vector3 focus = focusPoint;
            bool hasFocus = hasFocusPoint;
            if (!hasFocus && FocusTransform != null) { focus = FocusTransform.position; hasFocus = true; }
            float r2 = Radius * Radius;
            activeCount = 0;
            for (int i = 0; i < count; i++)
            {
                if (items[i].pivot == null)
                {
                    // Destroyed with its world: drop it (swap with the last one).
                    items[i] = items[--count];
                    items[count] = default(Item);
                    i--;
                    continue;
                }
                float dx = items[i].x - focus.x, dz = items[i].z - focus.z;
                bool near = Enabled && (!hasFocus || dx * dx + dz * dz <= r2);
                if (near) active[activeCount++] = i;
                else if (items[i].moved)
                {
                    items[i].pivot.localPosition = items[i].basePosition;
                    items[i].pivot.localRotation = items[i].baseRotation;
                    items[i].moved = false;
                }
            }
        }

        void Update()
        {
            refreshTimer -= Time.deltaTime;
            if (refreshTimer <= 0f)
            {
                refreshTimer = 0.4f;
                Refresh();
            }
            float t = Time.time, k = Strength;
            for (int a = 0; a < activeCount; a++)
            {
                int i = active[a];
                var pivot = items[i].pivot;
                if (pivot == null) { refreshTimer = 0f; continue; }
                float amount = items[i].amount * k, phase = items[i].phase;
                switch (items[i].motion)
                {
                    case OutdoorMotion.Sway:
                        pivot.localRotation = items[i].baseRotation * Quaternion.Euler(
                            amount * (Mathf.Sin(t * 0.9f + phase) + 0.35f * Mathf.Sin(t * 2.3f + phase * 1.7f)), 0f,
                            amount * (Mathf.Cos(t * 0.7f + phase * 1.3f) + 0.35f * Mathf.Sin(t * 1.9f + phase)));
                        break;
                    case OutdoorMotion.Rustle:
                        pivot.localRotation = items[i].baseRotation * Quaternion.Euler(
                            amount * Mathf.Sin(t * 1.7f + phase), 0f, amount * Mathf.Cos(t * 1.3f + phase * 1.6f));
                        break;
                    case OutdoorMotion.CircularWater:
                        // Only a centered circular basin can spin without crossing its rim.
                        pivot.localRotation = items[i].baseRotation * Quaternion.Euler(0f, t * 14f + phase * 40f, 0f);
                        goto case OutdoorMotion.Water;
                    case OutdoorMotion.Water:
                        pivot.localPosition = items[i].basePosition + new Vector3(0f, amount * Mathf.Sin(t * 1.8f + phase), 0f);
                        break;
                    case OutdoorMotion.Swing:
                        pivot.localRotation = items[i].baseRotation * Quaternion.Euler(amount * Mathf.Sin(t * 1.5f + phase), 0f, 0f);
                        break;
                    case OutdoorMotion.Flame:
                        pivot.localRotation=items[i].baseRotation*Quaternion.Euler(
                            amount*Mathf.Sin(t*8+phase),0,amount*Mathf.Cos(t*11+phase));
                        pivot.localPosition=items[i].basePosition+Vector3.up*(.005f*amount*Mathf.Sin(t*14+phase));
                        break;
                    case OutdoorMotion.Flutter:
                        pivot.localRotation = items[i].baseRotation * Quaternion.Euler(
                            amount * Mathf.Sin(t * 2.6f + phase), 0f, amount * 0.4f * Mathf.Sin(t * 3.7f + phase * 2.1f));
                        break;
                }
                items[i].moved = true;
            }
        }
    }
}
