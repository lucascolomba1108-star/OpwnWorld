using UnityEngine;
using UnityEngine.Rendering;
using OpwnWorld.Sim;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Stylised person generated entirely in code: a jointed body with real proportions per life stage, a sculpted head
    /// with an expressive face, hair, layered clothing and accessories, animated procedurally (walk cycle with planted
    /// feet, idle, blinking, callable poses). Used for the player and for every visible NPC.
    /// One renderer per moving joint, one shared material, meshes shared between look-alike characters.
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

        /// <summary>Rotation that makes emote bubbles face the isometric camera (pitch 50, yaw 45).</summary>
        public static Quaternion BillboardRotation = Quaternion.Euler(50f, 45f, 0f);
        /// <summary>Level of detail given to newly created characters (0 = full, 1 = cheap).</summary>
        public static int DefaultDetail = 0;

        public const float TurnSpeed = 720f;       // degrees per second
        public const float EmoteSeconds = 2.4f;
        /// <summary>Lifts the feet slightly so they sit on sidewalks and floors (which are a few centimeters thick).</summary>
        public const float GroundOffset = 0.05f;

        const int SlotPelvis = 0, SlotTorso = 1, SlotHead = 2, SlotArmL = 3, SlotArmR = 4, SlotForeL = 5, SlotForeR = 6,
            SlotThighL = 7, SlotThighR = 8, SlotShinL = 9, SlotShinR = 10, SlotFootL = 11, SlotFootR = 12, SlotCount = 13;

        /// <summary>After stopping, an idle character turns to roughly face the camera so its face can be seen.</summary>
        public bool faceCameraWhenIdle = true;

        Transform visual, body, hips, spine, head, face, shadow;
        Transform armL, armR, foreL, foreR, thighL, thighR, shinL, shinR, footL, footR;
        readonly MeshFilter[] filters = new MeshFilter[SlotCount];
        readonly MeshRenderer[] renderers = new MeshRenderer[SlotCount];
        readonly long[] keys = new long[SlotCount];
        readonly bool[] held = new bool[SlotCount];
        MeshFilter faceFilter;
        // Face variants ready to be swapped without building anything: [eyes open/closed, mouth shape].
        readonly Mesh[] faceMeshes = new Mesh[6];
        readonly long[] faceKeys = new long[6];
        readonly bool[] faceHeld = new bool[6];
        int shownFace = -1;

        CapsuleCollider capsule;
        TextMesh emote;
        float emoteTimer;
        Color emoteColor = new Color(0.16f, 0.17f, 0.2f, 1f);

        Appearance look = new Appearance();
        Gender gender;
        int age = 25;
        CharacterSpec spec;
        OutfitKind outfit = OutfitKind.Casual;
        CharacterPose pose = CharacterPose.Stand;
        int detail;
        float bodyScale = 1f, ageStoop;
        int moodLevel = 2;
        bool carrying = true, built;

        bool moving;
        float moveSpeed = 3f;
        float phase, blend, idleTime, poseTime, seed;
        float targetYaw, yaw;
        bool hasTargetYaw, idleTurn, idleFaceLock;
        float idleFaceDelay;
        CharPoseData shown, from;
        float poseFade = 1f;
        uint rng = 1;
        float blinkTimer = 2f, blinkHold, lookTimer = 1f, lookYaw, lookPitch, lookYawTarget, lookPitchTarget;

        public int Age => age;
        /// <summary>World height of the top of the head (useful to place labels).</summary>
        public float Height => spec != null ? (spec.body.height + 0.04f) * bodyScale : 1.8f;
        public Transform Visual => visual;
        public OutfitKind Outfit => outfit;
        public CharacterPose Pose => pose;
        public int Detail => detail;

        public static CharacterModel Create(Transform parent, Appearance look, Gender gender, int ageYears)
        {
            var go = new GameObject("Character");
            go.transform.SetParent(parent, false);
            var model = go.AddComponent<CharacterModel>();
            model.Build(look ?? new Appearance(), gender, ageYears);
            return model;
        }

        Transform Joint(Transform parent, string name, int slot)
        {
            var go = Prims.Empty(parent, name, Vector3.zero);
            if (slot >= 0)
            {
                filters[slot] = go.AddComponent<MeshFilter>();
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = CharPalette.Material;
                r.receiveShadows = false;
                renderers[slot] = r;
            }
            return go.transform;
        }

        void Build(Appearance appearance, Gender g, int ageYears)
        {
            look = appearance;
            gender = g;
            age = ageYears;
            detail = DefaultDetail;
            int h = CharacterSpec.Hash(look, g);
            rng = (uint)(h | 1);
            seed = (h % 628) * 0.01f;
            blinkTimer = 1f + Random01() * 3f;

            shadow = Prims.Disc(transform, "Shadow", new Vector3(0f, 0.09f, 0f), 0.95f, MaterialCache.BlobShadow).transform;
            visual = Prims.Empty(transform, "Visual", new Vector3(0f, GroundOffset, 0f)).transform;
            body = Prims.Empty(visual, "Body", Vector3.zero).transform;
            hips = Joint(body, "Hips", SlotPelvis);
            thighL = Joint(hips, "ThighL", SlotThighL); thighR = Joint(hips, "ThighR", SlotThighR);
            shinL = Joint(thighL, "ShinL", SlotShinL); shinR = Joint(thighR, "ShinR", SlotShinR);
            footL = Joint(shinL, "FootL", SlotFootL); footR = Joint(shinR, "FootR", SlotFootR);
            spine = Joint(hips, "Spine", SlotTorso);
            armL = Joint(spine, "ArmL", SlotArmL); armR = Joint(spine, "ArmR", SlotArmR);
            foreL = Joint(armL, "ForearmL", SlotForeL); foreR = Joint(armR, "ForearmR", SlotForeR);
            head = Joint(spine, "Head", SlotHead);
            var faceGo = Prims.Empty(head, "Face", Vector3.zero);
            face = faceGo.transform;
            faceFilter = faceGo.AddComponent<MeshFilter>();
            var faceRenderer = faceGo.AddComponent<MeshRenderer>();
            faceRenderer.sharedMaterial = CharPalette.Material;
            faceRenderer.receiveShadows = false;
            faceRenderer.shadowCastingMode = ShadowCastingMode.Off;

            capsule = gameObject.AddComponent<CapsuleCollider>();
            capsule.direction = 1;

            built = true;
            Rebuild();
            yaw = targetYaw = 225f;   // start facing the isometric camera (camera yaw 45 + 180)
            visual.localRotation = Quaternion.Euler(0f, yaw, 0f);
            CharPoses.Idle(spec.body, 0f, seed, out shown);
            from = shown;
            Animate(0f);
        }

        // ------------------------------------------------------------------ meshes

        void Hold(int slot, Mesh mesh, long key)
        {
            bool had = held[slot];
            long old = keys[slot];
            filters[slot].sharedMesh = mesh;
            keys[slot] = key; held[slot] = true;
            if (had) CharMeshCache.Release(old);
        }

        void HoldFace(int index, bool eyesClosed, MouthShape mouth)
        {
            var mesh = CharHeadMeshes.Face(spec, moodLevel, eyesClosed, mouth, out long key);
            bool had = faceHeld[index];
            long old = faceKeys[index];
            faceMeshes[index] = mesh; faceKeys[index] = key; faceHeld[index] = true;
            if (had) CharMeshCache.Release(old);
        }

        void DropFace(int index)
        {
            if (faceHeld[index]) CharMeshCache.Release(faceKeys[index]);
            faceHeld[index] = false; faceMeshes[index] = null;
        }

        /// <summary>Expression of the current pose: some poses override the mood.</summary>
        void RebuildFaces()
        {
            bool mouths = pose == CharacterPose.Talk || pose == CharacterPose.Eat;
            for (int eyes = 0; eyes < 2; eyes++)
            {
                HoldFace(eyes * 3, eyes == 1, MouthShape.Mood);
                if (mouths) { HoldFace(eyes * 3 + 1, eyes == 1, MouthShape.SmallOpen); HoldFace(eyes * 3 + 2, eyes == 1, MouthShape.WideOpen); }
                else { DropFace(eyes * 3 + 1); DropFace(eyes * 3 + 2); }
            }
            shownFace = -1;
            CharPalette.Flush();
        }

        void RebuildCarried()
        {
            Hold(SlotTorso, CharBodyMeshes.Torso(spec, carrying, out long k), k);
            Hold(SlotForeR, CharBodyMeshes.Forearm(spec, 1, carrying, out k), k);
        }

        /// <summary>Derives the look again and swaps every mesh (meshes shared with other characters are reused).</summary>
        void Rebuild()
        {
            if (!built) return;
            spec = CharacterSpec.Derive(look, gender, age, outfit, detail);
            var b = spec.body;
            long k;
            Hold(SlotPelvis, CharBodyMeshes.Pelvis(spec, out k), k);
            RebuildCarried();
            Hold(SlotHead, CharHeadMeshes.Head(spec, out k), k);
            var upper = CharBodyMeshes.UpperArm(spec, out k);
            Hold(SlotArmL, upper, k);
            Hold(SlotArmR, CharBodyMeshes.UpperArm(spec, out k), k);
            Hold(SlotForeL, CharBodyMeshes.Forearm(spec, -1, false, out k), k);
            Hold(SlotThighL, CharBodyMeshes.Thigh(spec, -1, out k), k);
            Hold(SlotThighR, CharBodyMeshes.Thigh(spec, 1, out k), k);
            Hold(SlotShinL, CharBodyMeshes.Shin(spec, out k), k);
            Hold(SlotShinR, CharBodyMeshes.Shin(spec, out k), k);
            bool ankles = spec.lod.fine;
            if (ankles)
            {
                Hold(SlotFootL, CharBodyMeshes.Foot(spec, out k), k);
                Hold(SlotFootR, CharBodyMeshes.Foot(spec, out k), k);
            }
            else
            {
                for (int s = SlotFootL; s <= SlotFootR; s++)
                {
                    if (held[s]) { CharMeshCache.Release(keys[s]); held[s] = false; }
                    filters[s].sharedMesh = null;
                }
            }
            renderers[SlotFootL].enabled = ankles;
            renderers[SlotFootR].enabled = ankles;
            RebuildFaces();

            // Rest positions of the joints.
            thighL.localPosition = new Vector3(-b.hipHalf, 0f, 0f); thighR.localPosition = new Vector3(b.hipHalf, 0f, 0f);
            shinL.localPosition = shinR.localPosition = new Vector3(0f, -b.thighLen, 0f);
            footL.localPosition = footR.localPosition = new Vector3(0f, -b.shinLen, 0f);
            spine.localPosition = new Vector3(0f, b.waistUp, 0f);
            armL.localPosition = new Vector3(-b.shoulderHalf, b.shoulderY, 0f); armR.localPosition = new Vector3(b.shoulderHalf, b.shoulderY, 0f);
            foreL.localPosition = foreR.localPosition = new Vector3(0f, -b.upperArm, 0f);
            head.localPosition = new Vector3(0f, b.torsoLen + b.neckLen * 0.35f, 0f);
            ApplyScale();
            CharPalette.Flush();
        }

        void ApplyScale()
        {
            int years = Mathf.Max(age, 6);
            bodyScale = CharacterSpec.HeightAt(years, gender) / spec.body.height;
            ageStoop = Mathf.Lerp(0f, 13f, Mathf.InverseLerp(58f, 80f, age));
            visual.localScale = Vector3.one * bodyScale;
            float h = Height;
            shadow.localScale = new Vector3(0.52f * h, 1f, 0.52f * h);
            capsule.height = h;
            capsule.radius = Mathf.Max(0.2f, 0.2f * h);
            capsule.center = new Vector3(0f, h * 0.5f, 0f);
            if (emote != null) emote.transform.localPosition = new Vector3(0f, h + 0.35f, 0f);
        }

        void OnDestroy()
        {
            for (int i = 0; i < SlotCount; i++) if (held[i]) { CharMeshCache.Release(keys[i]); held[i] = false; }
            for (int i = 0; i < faceHeld.Length; i++) DropFace(i);
        }

        // ------------------------------------------------------------------ public controls

        /// <summary>Applies the life stage: proportions change per stage, children grow every year, elders grey and stoop.</summary>
        public void SetAge(int years)
        {
            bool reshape = spec == null || CharacterSpec.StageOf(years) != spec.stage || CharacterSpec.GreyLevel(years) != spec.greyLevel;
            age = years;
            if (!built) return;
            if (reshape) Rebuild(); else ApplyScale();
        }

        /// <summary>Dresses the character for a context (casual, school uniform, work, scrubs, sleepwear).</summary>
        public void SetOutfit(OutfitKind kind)
        {
            if (kind == outfit) return;
            outfit = kind;
            Rebuild();
        }

        /// <summary>Level of detail: 0 = full (ankle joints, fine details), 1 = cheap (about a quarter of the triangles).</summary>
        public void SetDetail(int level)
        {
            level = Mathf.Clamp(level, 0, 1);
            if (level == detail) return;
            detail = level;
            Rebuild();
        }

        /// <summary>Switches to a whole-body pose with a short blend. Walking returns the character to standing.</summary>
        public void SetPose(CharacterPose newPose)
        {
            if (newPose == pose) return;
            from = shown;
            poseFade = 0f;
            poseTime = 0f;
            pose = newPose;
            bool carry = pose == CharacterPose.Stand || pose == CharacterPose.Talk || pose == CharacterPose.Wave || pose == CharacterPose.SadSlump;
            if (carry != carrying)
            {
                carrying = carry;
                if (spec.backpack || spec.carry != CarryKind.None) { RebuildCarried(); CharPalette.Flush(); }
            }
            RebuildFaces();
        }

        /// <summary>Starts/stops the walk cycle. <paramref name="speed"/> in meters per second sets the cadence.</summary>
        public void SetMoving(bool isMoving, float speed)
        {
            if (isMoving && !moving)
            {
                if (pose != CharacterPose.Stand) SetPose(CharacterPose.Stand);
                idleFaceLock = false; idleTurn = false;
            }
            if (!isMoving && moving) idleFaceDelay = 0.6f + Random01() * 1.4f;
            moving = isMoving;
            if (speed > 0.01f) moveSpeed = speed;
        }

        /// <summary>0 = miserable, 0.5 = neutral, 1 = very happy. Changes brows, eyelids, mouth and cheeks.</summary>
        public void SetMood(float happiness01)
        {
            float h = Mathf.Clamp01(happiness01);
            int level = h < 0.15f ? 0 : h < 0.38f ? 1 : h < 0.62f ? 2 : h < 0.85f ? 3 : 4;
            if (level == moodLevel) return;
            moodLevel = level;
            if (built) RebuildFaces();
        }

        /// <summary>Turns smoothly towards a world-space direction (the Y component is ignored).</summary>
        public void Face(Vector3 worldDirection)
        {
            worldDirection.y = 0f;
            if (worldDirection.sqrMagnitude < 0.0001f) return;
            float parentYaw = transform.eulerAngles.y;
            targetYaw = Mathf.Atan2(worldDirection.x, worldDirection.z) * Mathf.Rad2Deg - parentYaw;
            hasTargetYaw = true;
            idleTurn = false;
            if (!moving) { idleFaceLock = true; idleFaceDelay = 0f; }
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

        // ------------------------------------------------------------------ animation

        float Random01()
        {
            rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
            return (rng & 0xFFFFFF) / (float)0x1000000;
        }

        void Update()
        {
            if (!built) return;
            Animate(Time.deltaTime);
        }

        void Animate(float dt)
        {
            var b = spec.body;

            // Idle characters turn to show their face to the camera, unless someone asked them to look elsewhere.
            if (!moving && faceCameraWhenIdle && !idleFaceLock && pose == CharacterPose.Stand && idleFaceDelay > 0f)
            {
                idleFaceDelay -= dt;
                if (idleFaceDelay <= 0f)
                {
                    targetYaw = BillboardRotation.eulerAngles.y + 180f - transform.eulerAngles.y + (Random01() * 2f - 1f) * 36f;
                    hasTargetYaw = true; idleTurn = true;
                }
            }
            if (hasTargetYaw)
            {
                float delta = Mathf.Abs(Mathf.DeltaAngle(yaw, targetYaw));
                float rate = Mathf.Min(TurnSpeed, 150f + delta * 9f) * (idleTurn ? 0.4f : 1f);
                yaw = Mathf.MoveTowardsAngle(yaw, targetYaw, rate * dt);
                visual.localRotation = Quaternion.Euler(0f, yaw, 0f);
                if (delta < 0.1f) hasTargetYaw = false;
            }

            // Walk cycle: cadence follows the speed so the feet keep up with the ground.
            blend = Mathf.MoveTowards(blend, moving ? 1f : 0f, dt * 5f);
            float walk = blend * blend * (3f - 2f * blend);
            idleTime += dt; poseTime += dt;
            float speed = moveSpeed / Mathf.Max(0.3f, bodyScale);
            float run = Mathf.InverseLerp(2.3f, 4.4f, speed / Mathf.Sqrt(b.height / 1.8f));
            if (blend > 0.001f)
            {
                float amp = Mathf.Lerp(21f, 33f, run) * b.stride * Mathf.Deg2Rad;
                float cycleLength = 4f * b.LegLen * Mathf.Sin(amp) * (1f + 0.7f * run);
                float hz = Mathf.Clamp(speed / Mathf.Max(0.2f, cycleLength), 0.8f, 2.3f);
                phase += dt * hz * Mathf.PI * 2f;
                if (phase > Mathf.PI * 2f) phase -= Mathf.PI * 2f;
            }

            CharPoseData target;
            CharPoses.Pose(pose, b, pose == CharacterPose.Stand ? idleTime : poseTime, seed, out target);
            if (walk > 0.001f)
            {
                CharPoseData walkPose;
                CharPoses.Walk(b, phase, run, out walkPose);
                CharPoseData mixed;
                CharPoseData.Lerp(ref target, ref walkPose, walk, out mixed);
                target = mixed;
            }
            if (poseFade < 1f)
            {
                poseFade = Mathf.Min(1f, poseFade + dt / 0.35f);
                float e = poseFade * poseFade * (3f - 2f * poseFade);
                CharPoseData.Lerp(ref from, ref target, e, out shown);
            }
            else shown = target;

            // Looking around while idle.
            bool lying = pose == CharacterPose.Sleep;
            lookTimer -= dt;
            if (lookTimer <= 0f)
            {
                lookTimer = 2.5f + Random01() * 4.5f;
                bool rest = Random01() < 0.4f;
                lookYawTarget = rest ? 0f : (Random01() * 2f - 1f) * 34f;
                lookPitchTarget = rest ? 0f : (Random01() * 2f - 1f) * 7f;
            }
            float lookWeight = lying ? 0f : 1f - walk;
            float ease = 1f - Mathf.Exp(-dt * 4f);
            lookYaw += (lookYawTarget * lookWeight - lookYaw) * ease;
            lookPitch += (lookPitchTarget * lookWeight - lookPitch) * ease;

            CharPoseData p = shown;
            p.head.y += lookYaw; p.head.x += lookPitch;
            CharPoses.ApplyPosture(b, ageStoop, ref p);
            bool ankles = spec.lod.fine;
            CharPoses.Ground(b, ankles, ref p);

            body.localPosition = p.rootPos;
            body.localRotation = Quaternion.Euler(p.rootRot);
            hips.localPosition = new Vector3(p.hipsPos.x, b.hipY + p.hipsPos.y, p.hipsPos.z);
            hips.localRotation = Quaternion.Euler(p.hipsRot);
            spine.localRotation = Quaternion.Euler(p.spine);
            float chest = 1f + 0.012f * p.breath;
            spine.localScale = new Vector3(1f + 0.006f * p.breath, 1f, chest);
            head.localScale = new Vector3(1f / (1f + 0.006f * p.breath), 1f, 1f / chest);
            head.localRotation = Quaternion.Euler(p.head);
            armL.localRotation = Quaternion.Euler(p.armL); armR.localRotation = Quaternion.Euler(p.armR);
            foreL.localRotation = Quaternion.Euler(p.foreL); foreR.localRotation = Quaternion.Euler(p.foreR);
            thighL.localRotation = Quaternion.Euler(p.thighL); thighR.localRotation = Quaternion.Euler(p.thighR);
            shinL.localRotation = Quaternion.Euler(p.shinL, 0f, b.bowLegs * 1.6f); shinR.localRotation = Quaternion.Euler(p.shinR, 0f, -b.bowLegs * 1.6f);
            if (ankles) { footL.localRotation = Quaternion.Euler(p.footL); footR.localRotation = Quaternion.Euler(p.footR); }

            // Blinking and mouth movement swap pre-built face meshes.
            bool eyesClosed = lying;
            if (!lying)
            {
                if (blinkHold > 0f) { blinkHold -= dt; eyesClosed = true; }
                else
                {
                    blinkTimer -= dt;
                    if (blinkTimer <= 0f) { blinkHold = 0.12f; blinkTimer = Random01() < 0.15f ? 0.3f : 2.2f + Random01() * 3.6f; eyesClosed = true; }
                }
            }
            int mouth = 0;
            if (pose == CharacterPose.Talk)
            {
                float m = Mathf.Sin(poseTime * 17f) + Mathf.Sin(poseTime * 7.3f + seed);
                mouth = m > 0.9f ? 2 : m > -0.2f ? 1 : 0;
            }
            else if (pose == CharacterPose.Eat)
            {
                float hand = Mathf.Sin(poseTime * 2.1f);
                mouth = hand > 0.75f ? 2 : hand < 0f && Mathf.Sin(poseTime * 13f) > 0f ? 1 : 0;
            }
            int faceIndex = (eyesClosed ? 3 : 0) + mouth;
            if (faceMeshes[faceIndex] == null) faceIndex = eyesClosed ? 3 : 0;
            if (faceIndex != shownFace) { faceFilter.sharedMesh = faceMeshes[faceIndex]; shownFace = faceIndex; }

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
