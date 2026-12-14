using UnityEngine;
using OpwnWorld.Sim;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Stylized "chibi" person assembled from primitives, with a procedural walk cycle, mood expression,
    /// life-stage scaling and an emote bubble. Used for the player and for every visible NPC.
    /// The model's forward is +Z of its internal visual root; position the component's transform on the ground.
    /// </summary>
    public class CharacterModel : MonoBehaviour
    {
        public static readonly Color[] SkinPalette =
        {
            MaterialCache.Hex("#F6D7BD"), MaterialCache.Hex("#EBC19C"), MaterialCache.Hex("#D3A074"), MaterialCache.Hex("#A9744F"), MaterialCache.Hex("#7A5038")
        };
        public static readonly Color[] HairPalette =
        {
            MaterialCache.Hex("#2B2320"), MaterialCache.Hex("#5A3A22"), MaterialCache.Hex("#A5682A"), MaterialCache.Hex("#E2C16B"), MaterialCache.Hex("#8A3B2E")
        };
        public static readonly Color[] ShirtPalette =
        {
            MaterialCache.Hex("#EF6F6C"), MaterialCache.Hex("#F2A65A"), MaterialCache.Hex("#F7D460"), MaterialCache.Hex("#7CC68D"),
            MaterialCache.Hex("#5BB5C5"), MaterialCache.Hex("#5C8DD6"), MaterialCache.Hex("#9B7EDE"), MaterialCache.Hex("#F29BC1")
        };
        public static readonly Color[] PantsPalette =
        {
            MaterialCache.Hex("#3F4E6B"), MaterialCache.Hex("#6B7280"), MaterialCache.Hex("#7A5C43"), MaterialCache.Hex("#2F3A3D")
        };
        static readonly Color GreyHair = MaterialCache.Hex("#C9C9C9");
        static readonly Color Dark = MaterialCache.Hex("#2A2A2E");
        static readonly Color Shoe = MaterialCache.Hex("#3A3A40");

        /// <summary>Rotation that makes emote bubbles face the isometric camera (pitch 50, yaw 45).</summary>
        public static Quaternion BillboardRotation = Quaternion.Euler(50f, 45f, 0f);

        public const float TurnSpeed = 720f;       // degrees per second
        public const float EmoteSeconds = 2.4f;
        /// <summary>Lifts the feet slightly so they sit on sidewalks and floors (which are a few centimeters thick).</summary>
        public const float GroundOffset = 0.05f;

        Transform visual, upper, head, legL, legR, armL, armR, torso, mouthL, mouthR, eyeL, eyeR, shadow;
        MeshRenderer[] hairRenderers = new MeshRenderer[0];
        CapsuleCollider capsule;
        TextMesh emote;
        float emoteTimer;
        Color emoteColor = new Color(0.16f, 0.17f, 0.2f, 1f);

        Appearance look = new Appearance();
        Gender gender;
        int age = 25;
        float bodyScale = 1f;
        bool moving;
        float moveSpeed = 3f;
        float phase, blend, idleTime;
        float targetYaw, yaw;
        bool hasTargetYaw;

        public int Age => age;
        /// <summary>World height of the top of the head (useful to place labels).</summary>
        public float Height => 1.86f * bodyScale;
        public Transform Visual => visual;

        public static CharacterModel Create(Transform parent, Appearance look, Gender gender, int ageYears)
        {
            var go = new GameObject("Character");
            go.transform.SetParent(parent, false);
            var model = go.AddComponent<CharacterModel>();
            model.Build(look ?? new Appearance(), gender, ageYears);
            return model;
        }

        static Color Pick(Color[] palette, int index) => palette[((index % palette.Length) + palette.Length) % palette.Length];

        void Build(Appearance appearance, Gender g, int ageYears)
        {
            look = appearance;
            gender = g;
            Color skin = Pick(SkinPalette, look.skin), hair = Pick(HairPalette, look.hair);
            Color shirt = Pick(ShirtPalette, look.shirt), pants = Pick(PantsPalette, look.pants);

            shadow = Prims.Disc(transform, "Shadow", new Vector3(0f, 0.09f, 0f), 0.95f, MaterialCache.BlobShadow).transform;

            visual = Prims.Empty(transform, "Visual", new Vector3(0f, GroundOffset, 0f)).transform;

            // Legs pivot at the hips.
            legL = Prims.Empty(visual, "LegL", new Vector3(-0.13f, 0.62f, 0f)).transform;
            legR = Prims.Empty(visual, "LegR", new Vector3(0.13f, 0.62f, 0f)).transform;
            Prims.Cube(legL, "Leg", new Vector3(0f, -0.27f, 0f), new Vector3(0.2f, 0.54f, 0.22f), pants);
            Prims.Cube(legR, "Leg", new Vector3(0f, -0.27f, 0f), new Vector3(0.2f, 0.54f, 0.22f), pants);
            Prims.Cube(legL, "Shoe", new Vector3(0f, -0.575f, 0.04f), new Vector3(0.22f, 0.09f, 0.3f), Shoe);
            Prims.Cube(legR, "Shoe", new Vector3(0f, -0.575f, 0.04f), new Vector3(0.22f, 0.09f, 0.3f), Shoe);

            // Upper body pivots at the waist (used for the elderly stoop and breathing).
            upper = Prims.Empty(visual, "Upper", new Vector3(0f, 0.6f, 0f)).transform;
            torso = Prims.Cube(upper, "Torso", new Vector3(0f, 0.31f, 0f), new Vector3(0.5f, 0.62f, 0.3f), shirt).transform;
            if (g == Gender.Female)
                Prims.Cube(upper, "Skirt", new Vector3(0f, 0.04f, 0f), new Vector3(0.56f, 0.16f, 0.36f), MaterialCache.Shade(shirt, 0.86f));

            armL = Prims.Empty(upper, "ArmL", new Vector3(-0.32f, 0.56f, 0f)).transform;
            armR = Prims.Empty(upper, "ArmR", new Vector3(0.32f, 0.56f, 0f)).transform;
            Prims.Cube(armL, "Sleeve", new Vector3(0f, -0.1f, 0f), new Vector3(0.15f, 0.22f, 0.17f), shirt);
            Prims.Cube(armR, "Sleeve", new Vector3(0f, -0.1f, 0f), new Vector3(0.15f, 0.22f, 0.17f), shirt);
            Prims.Cube(armL, "Arm", new Vector3(0f, -0.36f, 0f), new Vector3(0.13f, 0.32f, 0.15f), skin);
            Prims.Cube(armR, "Arm", new Vector3(0f, -0.36f, 0f), new Vector3(0.13f, 0.32f, 0.15f), skin);

            // Big head.
            head = Prims.Empty(upper, "Head", new Vector3(0f, 0.92f, 0f)).transform;
            Prims.Sphere(head, "Skull", Vector3.zero, new Vector3(0.64f, 0.62f, 0.62f), skin);
            eyeL = Prims.Sphere(head, "EyeL", new Vector3(-0.13f, 0.03f, 0.275f), new Vector3(0.075f, 0.095f, 0.05f), Dark).transform;
            eyeR = Prims.Sphere(head, "EyeR", new Vector3(0.13f, 0.03f, 0.275f), new Vector3(0.075f, 0.095f, 0.05f), Dark).transform;
            mouthL = Prims.Cube(head, "MouthL", new Vector3(-0.045f, -0.13f, 0.285f), new Vector3(0.1f, 0.028f, 0.03f), Dark).transform;
            mouthR = Prims.Cube(head, "MouthR", new Vector3(0.045f, -0.13f, 0.285f), new Vector3(0.1f, 0.028f, 0.03f), Dark).transform;
            Prims.Sphere(head, "CheekL", new Vector3(-0.21f, -0.08f, 0.21f), new Vector3(0.1f, 0.07f, 0.06f), MaterialCache.Hex("#F3A9A0"));
            Prims.Sphere(head, "CheekR", new Vector3(0.21f, -0.08f, 0.21f), new Vector3(0.1f, 0.07f, 0.06f), MaterialCache.Hex("#F3A9A0"));
            BuildHair(hair);

            capsule = gameObject.AddComponent<CapsuleCollider>();
            capsule.direction = 1;

            var allRenderers = visual.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < allRenderers.Length; i++) allRenderers[i].receiveShadows = false;

            SetAge(ageYears);
            SetMood(0.6f);
            yaw = targetYaw = 180f;   // start facing the camera side (south)
            visual.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        void BuildHair(Color hair)
        {
            var hairRoot = Prims.Empty(head, "Hair", Vector3.zero).transform;
            int style = ((look.hairStyle % 3) + 3) % 3;
            // Cap covering the top and back of the head.
            Prims.Sphere(hairRoot, "Cap", new Vector3(0f, 0.09f, -0.03f), new Vector3(0.69f, 0.52f, 0.67f), hair);
            Prims.Cube(hairRoot, "Fringe", new Vector3(0f, 0.22f, 0.2f), new Vector3(0.5f, 0.12f, 0.2f), hair);
            if (style == 1 || (gender == Gender.Female && style == 0))
            {
                // Longer hair falling behind the head.
                float len = style == 1 ? 0.5f : 0.34f;
                Prims.Cube(hairRoot, "Back", new Vector3(0f, -0.02f - len * 0.3f, -0.24f), new Vector3(0.58f, len, 0.2f), hair);
                if (style == 1)
                {
                    Prims.Cube(hairRoot, "SideL", new Vector3(-0.3f, -0.08f, -0.04f), new Vector3(0.09f, 0.36f, 0.3f), hair);
                    Prims.Cube(hairRoot, "SideR", new Vector3(0.3f, -0.08f, -0.04f), new Vector3(0.09f, 0.36f, 0.3f), hair);
                }
            }
            else if (style == 2)
            {
                if (gender == Gender.Female) Prims.Sphere(hairRoot, "Bun", new Vector3(0f, 0.36f, -0.12f), new Vector3(0.28f, 0.26f, 0.28f), hair);
                else Prims.Cube(hairRoot, "Tuft", new Vector3(0f, 0.36f, 0.04f), new Vector3(0.3f, 0.12f, 0.36f), hair);
            }
            hairRenderers = hairRoot.GetComponentsInChildren<MeshRenderer>(true);
        }

        /// <summary>Applies the life stage: children are smaller with bigger heads; elders turn grey and stoop slightly.</summary>
        public void SetAge(int years)
        {
            age = years;
            float t = Mathf.InverseLerp(6f, 18f, years);
            bodyScale = Mathf.Lerp(0.55f, 1f, t);
            float elder = Mathf.InverseLerp(58f, 72f, years);
            bodyScale *= Mathf.Lerp(1f, 0.95f, elder);
            if (visual != null) visual.localScale = Vector3.one * bodyScale;
            if (head != null) head.localScale = Vector3.one * Mathf.Lerp(1.28f, 1f, t);
            if (upper != null) upper.localRotation = Quaternion.Euler(Mathf.Lerp(0f, 11f, elder), 0f, 0f);
            if (shadow != null) shadow.localScale = new Vector3(0.95f * bodyScale, 1f, 0.95f * bodyScale);
            if (capsule != null)
            {
                float h = Height;
                capsule.height = h;
                capsule.radius = 0.36f * bodyScale;
                capsule.center = new Vector3(0f, h * 0.5f, 0f);
            }
            if (hairRenderers.Length > 0)
            {
                var mat = MaterialCache.Get(Color.Lerp(Pick(HairPalette, look.hair), GreyHair, Mathf.Round(elder * 4f) / 4f));
                for (int i = 0; i < hairRenderers.Length; i++) hairRenderers[i].sharedMaterial = mat;
            }
            if (emote != null) emote.transform.localPosition = new Vector3(0f, Height + 0.35f, 0f);
        }

        /// <summary>Starts/stops the walk cycle. <paramref name="speed"/> in meters per second sets the cadence.</summary>
        public void SetMoving(bool isMoving, float speed)
        {
            moving = isMoving;
            if (speed > 0.01f) moveSpeed = speed;
        }

        /// <summary>0 = miserable, 0.5 = neutral, 1 = very happy. Changes mouth and eyes.</summary>
        public void SetMood(float happiness01)
        {
            if (mouthL == null) return;
            float h = Mathf.Clamp01(happiness01);
            float angle = Mathf.Lerp(-24f, 24f, h);          // V for a smile, inverted V for a frown
            float lift = Mathf.Abs(angle) * 0.0009f;
            float sign = angle >= 0f ? 1f : -1f;
            mouthL.localRotation = Quaternion.Euler(0f, 0f, -angle);
            mouthR.localRotation = Quaternion.Euler(0f, 0f, angle);
            mouthL.localPosition = new Vector3(-0.045f, -0.13f + sign * lift, 0.285f);
            mouthR.localPosition = new Vector3(0.045f, -0.13f + sign * lift, 0.285f);
            float eye = h > 0.8f ? 0.07f : h < 0.25f ? 0.075f : 0.095f;
            eyeL.localScale = new Vector3(0.075f, eye, 0.05f);
            eyeR.localScale = new Vector3(0.075f, eye, 0.05f);
        }

        /// <summary>Turns smoothly towards a world-space direction (the Y component is ignored).</summary>
        public void Face(Vector3 worldDirection)
        {
            worldDirection.y = 0f;
            if (worldDirection.sqrMagnitude < 0.0001f) return;
            float parentYaw = transform.eulerAngles.y;
            targetYaw = Mathf.Atan2(worldDirection.x, worldDirection.z) * Mathf.Rad2Deg - parentYaw;
            hasTargetYaw = true;
        }

        /// <summary>Shows a short text bubble above the head that fades out.</summary>
        public void ShowEmote(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (emote == null)
            {
                emote = Prims.Text(transform, "Emote", text, new Vector3(0f, Height + 0.35f, 0f), Quaternion.identity, 0.34f, emoteColor, TextAnchor.LowerCenter, false);
                if (emote == null) return;
            }
            emote.text = text;
            emote.gameObject.SetActive(true);
            emote.transform.rotation = BillboardRotation;
            emoteColor.a = 1f;
            emote.color = emoteColor;
            emoteTimer = EmoteSeconds;
        }

        void Update()
        {
            float dt = Time.deltaTime;

            if (hasTargetYaw)
            {
                yaw = Mathf.MoveTowardsAngle(yaw, targetYaw, TurnSpeed * dt);
                visual.localRotation = Quaternion.Euler(0f, yaw, 0f);
                if (Mathf.Abs(Mathf.DeltaAngle(yaw, targetYaw)) < 0.1f) hasTargetYaw = false;
            }

            blend = Mathf.MoveTowards(blend, moving ? 1f : 0f, dt * 6f);
            idleTime += dt;
            if (blend > 0.001f)
            {
                // Stride cadence grows with speed; shorter legs step faster.
                phase += dt * (5.5f + moveSpeed * 1.6f) / Mathf.Max(0.6f, bodyScale);
                if (phase > 6283.185f) phase -= 6283.185f;
            }
            float swing = Mathf.Sin(phase) * blend;
            legL.localRotation = Quaternion.Euler(swing * 34f, 0f, 0f);
            legR.localRotation = Quaternion.Euler(-swing * 34f, 0f, 0f);
            armL.localRotation = Quaternion.Euler(-swing * 28f, 0f, 3f);
            armR.localRotation = Quaternion.Euler(swing * 28f, 0f, -3f);
            float bob = Mathf.Abs(Mathf.Cos(phase)) * 0.045f * blend;
            float breathe = Mathf.Sin(idleTime * 2.1f) * 0.012f * (1f - blend);
            visual.localPosition = new Vector3(0f, GroundOffset + bob * bodyScale, 0f);
            torso.localScale = new Vector3(0.5f, 0.62f * (1f + breathe), 0.3f);
            head.localPosition = new Vector3(0f, 0.92f + 0.62f * breathe, 0f);

            if (emoteTimer > 0f)
            {
                emoteTimer -= dt;
                emote.transform.rotation = BillboardRotation;
                emoteColor.a = Mathf.Clamp01(emoteTimer / 0.6f);
                emote.color = emoteColor;
                if (emoteTimer <= 0f) emote.gameObject.SetActive(false);
            }
        }
    }
}
