using UnityEngine;
using UnityEngine.Rendering;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Orthographic isometric camera (pitch 50, yaw 45) that follows a target smoothly, with pinch-style zoom
    /// and a closer framing indoors. Also owns the scene lighting: one soft directional light plus ambient.
    /// </summary>
    public class IsoCameraRig : MonoBehaviour
    {
        public const float Pitch = 50f;
        public const float Yaw = 45f;
        public const float MinZoom = 2.65f;
        public const float MaxZoom = 16f;
        public const float DefaultZoom = 9f;
        /// <summary>Distance from the focus point to the camera; kept short so shadows stay within the default shadow range.</summary>
        public const float CameraDistance = 30f;

        public Transform target;
        public float followSmoothTime = 0.16f;
        public float zoomSmoothTime = 0.22f;
        public float indoorZoom = 6f;
        /// <summary>Screen-space vertical bias in world meters (positive moves the target lower on screen).</summary>
        public float verticalBias = 0f;

        Camera cam;
        Light sun;
        float zoom = DefaultZoom;
        float currentSize = DefaultZoom;
        float sizeVelocity;
        Vector3 focus, focusVelocity;
        bool indoor;
        internal System.Func<Vector3,float,float> streetPitch;
        float lift, liftVelocity;
        bool hasBounds;
        Bounds bounds;
        bool snapped;

        public Camera Cam => cam;
        public Light Sun => sun;
        public bool Indoor => indoor;
        /// <summary>Ground point the camera is currently centered on.</summary>
        public Vector3 FocusPoint => focus;

        /// <summary>Desired outdoor orthographic size (half of the vertical view, in meters).</summary>
        public float Zoom
        {
            get => zoom;
            set => zoom = Mathf.Clamp(value, MinZoom, Mathf.Min(MaxZoom, GraphicsQuality.MaxZoom));
        }

        public static IsoCameraRig Create(Transform parent)
        {
            var go = new GameObject("IsoCameraRig");
            go.transform.SetParent(parent, false);
            var rig = go.AddComponent<IsoCameraRig>();
            rig.Build();
            return rig;
        }

        void Build()
        {
            var camGo = new GameObject("IsoCamera");
            camGo.transform.SetParent(transform, false);
            try { camGo.tag = "MainCamera"; } catch { /* tag missing: Camera.main simply stays null */ }
            cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = currentSize;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 140f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.84f, 0.92f, 0.94f, 1f);
            cam.allowHDR = false;
            cam.allowMSAA = true;
            cam.useOcclusionCulling = false;
            camGo.transform.rotation = Quaternion.Euler(Pitch, Yaw, 0f);
            camGo.AddComponent<AudioListener>();

            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(transform, false);
            // Light travels towards +z with a little +x: south faces are bright, west faces a tone darker, shadows fall away from the camera.
            sunGo.transform.rotation = Quaternion.Euler(52f, 22f, 0f);
            sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.96f, 0.88f, 1f);
            sun.intensity = 0.8f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.5f;
            sun.shadowBias = 0.05f;
            sun.shadowNormalBias = 0.4f;

            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            // Sun + ambient add up to about 1.0 on surfaces facing up, so the palette colours show as authored
            // (with the earlier, brighter values grass and sidewalks washed out to near white).
            RenderSettings.ambientSkyColor = new Color(0.64f, 0.69f, 0.76f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.59f, 0.60f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.45f, 0.43f, 0.39f, 1f);
            RenderSettings.fog = false;
            if (QualitySettings.shadowDistance < 60f) QualitySettings.shadowDistance = 60f;

            PlaceCamera();
        }

        /// <summary>Turns off cameras and directional lights that already existed in the scene (e.g. the default ones).</summary>
        public void AdoptScene(Camera[] existingCameras, Light[] existingLights)
        {
            if (existingCameras != null)
                foreach (var c in existingCameras)
                {
                    if (c == null || c == cam) continue;
                    var listener = c.GetComponent<AudioListener>();
                    if (listener != null) listener.enabled = false;
                    c.enabled = false;
                    if (c.gameObject.CompareTag("MainCamera")) c.gameObject.SetActive(false);
                }
            if (existingLights != null)
                foreach (var l in existingLights)
                {
                    if (l == null || l == sun) continue;
                    if (l.type == LightType.Directional) l.enabled = false;
                }
        }

        /// <summary>Limits the focus point to the playable area.</summary>
        public void SetBounds(Bounds worldBounds)
        {
            bounds = worldBounds;
            hasBounds = true;
        }

        public void ClearBounds() => hasBounds = false;

        /// <summary>Zooms in (negative delta) or out (positive delta), in orthographic-size units.</summary>
        float desiredYaw = Yaw, currentYaw = Yaw, angularSpeed;
        public void Orbit(float degrees) => desiredYaw = Mathf.Repeat(desiredYaw + degrees, 360f);
        public void ResetOrbit() => desiredYaw = Yaw;
        float roomSize = 6f;
        public void ZoomBy(float delta)
        {
            if (indoor) roomSize = Mathf.Clamp(roomSize + delta, MinZoom, indoorZoom + 2f);
            else Zoom += delta;
        }

        public void CycleView()
        {
            if (indoor) roomSize = roomSize > MinZoom + .1f ? MinZoom : indoorZoom;
            else Zoom = zoom < 7f ? DefaultZoom : zoom <= DefaultZoom ? GraphicsQuality.MaxZoom : 3.6f;
        }

        /// <summary>Eases to a closer framing while the player is inside a building, and back when leaving.</summary>
        public void SetIndoor(bool isIndoor) => indoor = isIndoor;

        /// <summary>Jumps to the target immediately (use after teleports or on startup).</summary>
        public void Snap()
        {
            focus = DesiredFocus();
            focusVelocity = Vector3.zero;
            currentSize = TargetSize();
            sizeVelocity = 0f;
            PlaceCamera(true);
            snapped = true;
        }

        public Transform ActionFocus, Partner;
        public float? ActionYaw;
        float TargetSize()
        {
            if (ActionFocus == null) return indoor ? roomSize : zoom;
            float separation = Partner == null ? 0 : Vector3.Distance(Partner.position,ActionFocus.position);
            return Mathf.Max(2.45f, (1.32f + .5f*separation)/Mathf.Max(.35f,cam.aspect));
        }

        Vector3 DesiredFocus()
        {
            Vector3 p = target != null ? target.position : focus;
            if (ActionFocus != null)
            {
                p = ActionFocus.position;
                if (Partner != null) p = (p + Partner.position)*.5f;
            }
            p.y += ActionFocus!=null ? .97f : target != null ? 0.55f : 0f;
            if (verticalBias != 0f)
            {
                // Shift along the camera's ground-projected up direction.
                float rad = currentYaw * Mathf.Deg2Rad;
                p += new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad)) * verticalBias;
            }
            if (hasBounds)
            {
                p.x = Mathf.Clamp(p.x, bounds.min.x, bounds.max.x);
                p.z = Mathf.Clamp(p.z, bounds.min.z, bounds.max.z);
            }
            return p;
        }

        void LateUpdate()
        {
            if (cam == null) return;
            if (!snapped && target != null) { Snap(); return; }
            float dt = Time.unscaledDeltaTime;
            currentYaw = Mathf.SmoothDampAngle(currentYaw, ActionYaw ?? desiredYaw, ref angularSpeed, ActionYaw.HasValue ? .34f : .115f, Mathf.Infinity, dt);
            focus = Vector3.SmoothDamp(focus, DesiredFocus(), ref focusVelocity, ActionFocus!=null?.24f:followSmoothTime, Mathf.Infinity, dt);
            currentSize = Mathf.SmoothDamp(currentSize, TargetSize(), ref sizeVelocity, zoomSmoothTime, Mathf.Infinity, dt);
            PlaceCamera();
        }

        void PlaceCamera(bool snap=false)
        {
            var t = cam.transform;
            // Show more of the face at close range. Keep the top-down angle
            // indoors so the near walls do not obscure a seated character.
            float close = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(6f,2.45f,currentSize));
            float pitch=Pitch-close*(indoor?8f:17f);
            float required=0;
            if(!indoor && target!=null && streetPitch!=null)
            {
                var subject=ActionFocus!=null?ActionFocus:target;
                required=streetPitch(subject.position,currentYaw);
                if(ActionFocus!=null && Partner!=null)
                    required=Mathf.Max(required,streetPitch(Partner.position,currentYaw));
            }
            float correction=Mathf.Max(0,required-pitch);
            if(snap) { lift=correction; liftVelocity=0; }
            else lift=Mathf.SmoothDamp(lift,correction,ref liftVelocity,
                correction>lift?.085f:.26f,Mathf.Infinity,Time.unscaledDeltaTime);
            t.rotation=Quaternion.Euler(Mathf.Min(78f,pitch+lift),currentYaw,0f);
            CharacterModel.BillboardRotation = t.rotation;
            t.position = focus - t.forward * CameraDistance;
            cam.orthographicSize = currentSize;
        }

        /// <summary>World point on the ground plane (y = 0) under a screen position.</summary>
        public bool ScreenToGround(Vector2 screenPosition, out Vector3 worldPoint)
        {
            worldPoint = Vector3.zero;
            if (cam == null) return false;
            Ray ray = cam.ScreenPointToRay(screenPosition);
            if (Mathf.Abs(ray.direction.y) < 0.0001f) return false;
            float d = -ray.origin.y / ray.direction.y;
            if (d < 0f) return false;
            worldPoint = ray.origin + ray.direction * d;
            return true;
        }
    }
}
