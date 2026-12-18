using UnityEngine;
using UnityEngine.EventSystems;

namespace OpwnWorld.Game
{
    /// <summary>
    /// One-hand controls: tap the ground to walk, tap people/objects/buildings to interact, pinch to zoom.
    /// Drag to steer with a floating stick. Works with touch on devices and with the mouse in the editor.
    /// </summary>
    public class InputRouter : MonoBehaviour
    {
        const float TapMaxSeconds = 0.35f;
        const float TapMaxPixelsFactor = 0.03f;   // share of the screen height a finger may drift and still count as a tap

        GameController game;
        Vector2 pressPos;
        float pressTime;
        bool pressing, pressOverUi, pinching, steering, waitForRelease;
        int activeFinger;
        float lastPinchDistance;
        Vector2 pinchVector;
        int firstFinger, secondFinger;
        static readonly RaycastHit[] Hits = new RaycastHit[16];

        public void Init(GameController controller) { game = controller; }

        void Update()
        {
            if (game == null) return;
            if (game.InputBlocked || game.Player == null || game.PlacementPending) { ResetInput(); return; }

            // Do not let a contact that dismissed a menu start a world gesture.
            if(waitForRelease)
            {
                waitForRelease=Input.touchCount>0 || Input.GetMouseButton(0);
                return;
            }

            if (Input.touchCount >= 2)
            {
                EndSteer();
                var a = Input.GetTouch(0);
                var b = Input.GetTouch(1);
                if(pressOverUi || IsOverUi(a.fingerId) || IsOverUi(b.fingerId)
                    || a.phase==TouchPhase.Canceled || b.phase==TouchPhase.Canceled)
                { ResetInput(); return; }
                Vector2 vector = b.position - a.position;
                float dist = vector.magnitude;
                // Reset both baselines when a third finger replaces either contact.
                if (pinching && firstFinger==a.fingerId && secondFinger==b.fingerId &&
                    Mathf.Min(dist,lastPinchDistance)>28f)
                {
                    float angle=Vector2.SignedAngle(pinchVector,vector);
                    game.Rig.Orbit(-Mathf.Clamp(angle,-20f,20f));
                    float scale=(lastPinchDistance-dist)/lastPinchDistance;
                    game.Rig.ZoomBy(Mathf.Clamp(scale,-.24f,.24f)*game.Rig.Cam.orthographicSize);
                }
                secondFinger=b.fingerId;
                firstFinger = a.fingerId;
                pinchVector = vector;
                lastPinchDistance = dist;
                pinching = true;
                pressing = false;
                return;
            }
            if (pinching) { pinching = Input.touchCount > 0; return; }   // wait until both fingers are up

            if (Input.touchCount == 1)
            {
                var t = Input.GetTouch(0);
                if (t.phase == TouchPhase.Began)
                {
                    activeFinger=t.fingerId;
                    Press(t.position, IsOverUi(t.fingerId));
                }
                else if(t.fingerId!=activeFinger || t.phase==TouchPhase.Canceled) ResetInput();
                else if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary) Drag(t.position);
                else if (t.phase == TouchPhase.Ended)
                {
                    if(IsOverUi(t.fingerId)) ResetInput();
                    else Release(t.position);
                    pressOverUi=false;
                }
                return;
            }

            // Mouse (editor / desktop).
            float turn = (Input.GetKey(KeyCode.E) ? 1 : 0) - (Input.GetKey(KeyCode.Q) ? 1 : 0);
            if (turn != 0) game.Rig.Orbit(turn * 110f * Time.unscaledDeltaTime);
            if (Input.GetKeyDown(KeyCode.R)) game.Rig.ResetOrbit();
            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > 0.01f && !IsOverUi(-1)) game.Rig.ZoomBy(-wheel * 0.9f);
            if (Input.GetMouseButtonDown(0)) Press(Input.mousePosition, IsOverUi(-1));
            else if (Input.GetMouseButtonUp(0))
            {
                if(IsOverUi(-1)) ResetInput();
                else Release(Input.mousePosition);
                pressOverUi=false;
            }
            else if (Input.GetMouseButton(0)) Drag(Input.mousePosition);
            else if (!game.Decor.Active)
            {
                var axis = new Vector2((Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0),
                                       (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0));
                if (axis != Vector2.zero) Steer(axis.normalized);
                else EndSteer();
                if (Input.GetKeyDown(KeyCode.Space)) game.Interaction.ActHere();
            }
        }

        void Drag(Vector2 pos)
        {
            if (!pressing || pressOverUi || game.Decor.Active) return;
            Vector2 offset = pos - pressPos;
            float radius = Mathf.Min(Screen.width, Screen.height) * .12f;
            if (!steering && offset.magnitude < radius * .28f) return;
            var axis = Vector2.ClampMagnitude(offset / radius, 1f);
            // Continuous response through the dead zone for short, precise steps.
            float power=Mathf.InverseLerp(.15f,1,axis.magnitude);
            axis=axis.normalized*(power*(.68f+.32f*power));
            Steer(axis);
            game.UI.Stick(true, pressPos, axis);
        }

        void Steer(Vector2 axis)
        {
            if (!steering) game.Interaction.CancelWalk();
            steering = true;
            game.Player.Steer(axis);
        }

        void EndSteer()
        {
            if (!steering) return;
            steering = false;
            if (game.Player != null) game.Player.Stop();
            game.UI.Stick(false, Vector2.zero, Vector2.zero);
        }

        void ResetInput()
        {
            EndSteer();
            pressing = pinching = pressOverUi = false;
            waitForRelease=Input.touchCount>0 || Input.GetMouseButton(0);
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) ResetInput();
        }

        static bool IsOverUi(int fingerId)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            return fingerId >= 0 ? es.IsPointerOverGameObject(fingerId) : es.IsPointerOverGameObject();
        }

        void Press(Vector2 pos, bool overUi)
        {
            EndSteer();
            pressing = true;
            pressOverUi = overUi;
            pressPos = pos;
            pressTime = Time.unscaledTime;
        }

        void Release(Vector2 pos)
        {
            if (!pressing) return;
            pressing = false;
            if (steering) { EndSteer(); return; }
            if (pressOverUi) return;
            if (Vector2.Distance(pos, pressPos) > Screen.height * TapMaxPixelsFactor) return;
            Tap(pos, Time.unscaledTime - pressTime > TapMaxSeconds);
        }

        void Tap(Vector2 screenPos, bool held)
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
            float playerDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var hit = hits[i];
                if(hit.collider.GetComponentInParent<PlayerController>()==game.Player)
                {
                    playerDist=Mathf.Min(playerDist,hit.distance);
                    continue;
                }
                var it = hit.collider.GetComponentInParent<Interactable>();
                if (it != null)
                {
                    if (it.kind == InteractableKind.Place && it.TryGetComponent<BuildingView>(out var building)
                        && building.Ghost && hit.point.y > building.transform.position.y + building.wallHeight) continue;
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
            if(playerDist<float.MaxValue && playerDist<=groundDist && playerDist<=bestDist)
            {
                game.Interaction.CancelWalk();
                game.UI.OpenCharacter();
                return;
            }
            if(best==null && Input.touchCount>0)
            {
                float radius=Mathf.Clamp(18f*cam.orthographicSize/Mathf.Max(1,Screen.height),.06f,.25f);
                int near=Physics.SphereCastNonAlloc(ray,radius,Hits,Mathf.Min(500f,groundDist+radius));
                for(int i=0;i<near;i++)
                {
                    var hit=Hits[i];
                    var it=hit.collider.GetComponentInParent<Interactable>();
                    if(it==null || (it.kind!=InteractableKind.Npc && it.kind!=InteractableKind.Object) || hit.distance>=bestDist) continue;
                    best=it; bestPoint=hit.point; bestDist=hit.distance;
                }
            }
            if (held && best != null) { game.Interaction.Context(best, bestPoint); return; }
            if (best != null) { game.Interaction.TapInteractable(best, bestPoint); return; }
            if (!groundHit)
            {
                // Fallback: intersect with the ground plane.
                var plane = new Plane(Vector3.up, Vector3.zero);
                if (!plane.Raycast(ray, out float enter)) return;
                groundPoint = ray.GetPoint(enter);
            }
            if (held) game.Interaction.Context(null, groundPoint);
            else game.Interaction.TapGround(groundPoint);
        }
    }
}
