using UnityEngine;
using UnityEngine.EventSystems;

namespace OpwnWorld.Game
{
    /// <summary>
    /// One-hand controls: tap the ground to walk, tap people/objects/buildings to interact, pinch to zoom.
    /// There is no virtual joystick. Works with touch on devices and with the mouse in the editor.
    /// </summary>
    public class InputRouter : MonoBehaviour
    {
        const float TapMaxSeconds = 0.35f;
        const float TapMaxPixelsFactor = 0.03f;   // share of the screen height a finger may drift and still count as a tap

        GameController game;
        Vector2 pressPos;
        float pressTime;
        bool pressing, pressOverUi, pinching;
        float lastPinchDistance;
        static readonly RaycastHit[] Hits = new RaycastHit[16];

        public void Init(GameController controller) { game = controller; }

        void Update()
        {
            if (game == null || game.Sim == null) return;
            if (game.InputBlocked) { pressing = false; pinching = false; return; }

            if (Input.touchCount >= 2)
            {
                var a = Input.GetTouch(0);
                var b = Input.GetTouch(1);
                float dist = Vector2.Distance(a.position, b.position);
                if (pinching && lastPinchDistance > 1f) game.Rig.ZoomBy((lastPinchDistance - dist) / Screen.height * 22f);
                lastPinchDistance = dist;
                pinching = true;
                pressing = false;
                return;
            }
            if (pinching) { pinching = Input.touchCount > 0; return; }   // wait until both fingers are up

            if (Input.touchCount == 1)
            {
                var t = Input.GetTouch(0);
                if (t.phase == TouchPhase.Began) Press(t.position, IsOverUi(t.fingerId));
                else if (t.phase == TouchPhase.Moved && Vector2.Distance(t.position, pressPos) > Screen.height * TapMaxPixelsFactor) pressing = false;
                else if (t.phase == TouchPhase.Ended) Release(t.position);
                else if (t.phase == TouchPhase.Canceled) pressing = false;
                return;
            }

            // Mouse (editor / desktop).
            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > 0.01f && !IsOverUi(-1)) game.Rig.ZoomBy(-wheel * 0.9f);
            if (Input.GetMouseButtonDown(0)) Press(Input.mousePosition, IsOverUi(-1));
            else if (Input.GetMouseButtonUp(0)) Release(Input.mousePosition);
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) { pressing = false; pinching = false; }
        }

        static bool IsOverUi(int fingerId)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            return fingerId >= 0 ? es.IsPointerOverGameObject(fingerId) : es.IsPointerOverGameObject();
        }

        void Press(Vector2 pos, bool overUi)
        {
            pressing = true;
            pressOverUi = overUi;
            pressPos = pos;
            pressTime = Time.unscaledTime;
        }

        void Release(Vector2 pos)
        {
            if (!pressing) return;
            pressing = false;
            if (pressOverUi) return;
            if (Time.unscaledTime - pressTime > TapMaxSeconds) return;
            if (Vector2.Distance(pos, pressPos) > Screen.height * TapMaxPixelsFactor) return;
            Tap(pos);
        }

        void Tap(Vector2 screenPos)
        {
            var cam = game.Rig.Cam;
            if (cam == null) return;
            Ray ray = cam.ScreenPointToRay(screenPos);
            var hits = Hits;
            int n = Physics.RaycastNonAlloc(ray, hits, 500f);
            // A full non-alloc buffer can contain an arbitrary subset, omitting the closest target.
            if (n == hits.Length) { hits = Physics.RaycastAll(ray, 500f); n = hits.Length; }
            Interactable best = null;
            float bestDist = float.MaxValue;
            Vector3 bestPoint = Vector3.zero;
            bool groundHit = false;
            Vector3 groundPoint = Vector3.zero;
            float groundDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var hit = hits[i];
                var it = hit.collider.GetComponentInParent<Interactable>();
                if (it != null)
                {
                    // People are small targets: give them priority over the building or furniture behind them.
                    float d = hit.distance - (it.kind == InteractableKind.Npc || it.kind == InteractableKind.Street ? 3f : it.kind == InteractableKind.Object ? 0.5f : 0f);
                    if (d < bestDist) { bestDist = d; best = it; bestPoint = hit.point; }
                }
                else if (hit.distance < groundDist) { groundDist = hit.distance; groundPoint = hit.point; groundHit = true; }
            }
            if (game.Decor.Active)
            {
                if (best != null && best.kind == InteractableKind.Object) { game.Decor.TapObject(best, bestPoint); return; }
                if (best != null && !groundHit) { groundPoint = bestPoint; groundHit = true; }
                if (!groundHit)
                {
                    var floor = new Plane(Vector3.up, Vector3.zero);
                    if (!floor.Raycast(ray, out float at)) return;
                    groundPoint = ray.GetPoint(at);
                }
                game.Decor.TapGround(groundPoint);
                return;
            }
            if (best != null) { game.Interaction.TapInteractable(best, bestPoint); return; }
            if (!groundHit)
            {
                // Fallback: intersect with the ground plane.
                var plane = new Plane(Vector3.up, Vector3.zero);
                if (!plane.Raycast(ray, out float enter)) return;
                groundPoint = ray.GetPoint(enter);
            }
            game.Interaction.TapGround(groundPoint);
        }
    }
}
