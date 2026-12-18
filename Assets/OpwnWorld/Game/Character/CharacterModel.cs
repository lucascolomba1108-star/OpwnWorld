using UnityEngine;
using UnityEngine.Rendering;
using OpwnWorld.Sim;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Person generated entirely in code: one continuous skinned body (it bends at knees, elbows, waist and neck
    /// instead of hinging), real proportions per life stage, a sculpted head with an expressive face, hair, layered
    /// clothing and accessories, animated procedurally (walk cycle with planted feet, idle, blinking, callable poses).
    /// Used for the player and for every visible NPC. Three renderers per character (body, head, face), one shared
    /// material, meshes shared between look-alike characters.
    /// The model's forward is +Z of its internal visual root; position the component's transform on the ground.
    /// </summary>
    public class CharacterModel : MonoBehaviour
    {
        public static readonly Color[] SkinPalette =
        {
            MaterialCache.Hex("#F6D7BD"), MaterialCache.Hex("#EBC19C"), MaterialCache.Hex("#D3A074"), MaterialCache.Hex("#A9744F"), MaterialCache.Hex("#7A5038"),
            MaterialCache.Hex("#56362B"), MaterialCache.Hex("#BF805E")
        };
        public static readonly Color[] HairPalette =
        {
            MaterialCache.Hex("#2B2320"), MaterialCache.Hex("#5A3A22"), MaterialCache.Hex("#A5682A"), MaterialCache.Hex("#E2C16B"), MaterialCache.Hex("#8A3B2E"),
            MaterialCache.Hex("#17171F"), MaterialCache.Hex("#ACADB4")
        };
        public static readonly Color[] ShirtPalette =
        {
            MaterialCache.Hex("#EF6F6C"), MaterialCache.Hex("#F2A65A"), MaterialCache.Hex("#F7D460"), MaterialCache.Hex("#7CC68D"),
            MaterialCache.Hex("#5BB5C5"), MaterialCache.Hex("#5C8DD6"), MaterialCache.Hex("#9B7EDE"), MaterialCache.Hex("#F29BC1"),
            MaterialCache.Hex("#202430"), MaterialCache.Hex("#EEE9DD"), MaterialCache.Hex("#38544B")
        };
        public static readonly Color[] PantsPalette =
        {
            MaterialCache.Hex("#3F4E6B"), MaterialCache.Hex("#6B7280"), MaterialCache.Hex("#7A5C43"), MaterialCache.Hex("#2F3A3D"),
            MaterialCache.Hex("#A9BDD1"), MaterialCache.Hex("#DAC7A3")
        };

        /// <summary>Rotation that makes emote bubbles face the isometric camera (pitch 50, yaw 45).</summary>
        public static Quaternion BillboardRotation = Quaternion.Euler(50f, 45f, 0f);
        /// <summary>Level of detail given to newly created characters (0 = full, 1 = medium, 2 = cheap).</summary>
        public static int DefaultDetail = 0;

        public const float TurnSpeed = 720f;       // degrees per second
        public const float EmoteSeconds = 2.4f;
        /// <summary>Lifts the feet slightly so they sit on sidewalks and floors (which are a few centimeters thick).</summary>
        public const float GroundOffset = 0.05f;


        /// <summary>After stopping, an idle character turns to roughly face the camera so its face can be seen.</summary>
        public bool faceCameraWhenIdle = true;

        Transform visual, body, hips, spine, head, face, shadow;
        Transform chestJoint;
        HandRig leftHand, rightHand;
        Transform armL, armR, foreL, foreR, thighL, thighR, shinL, shinR, footL, footR;
        SkinnedMeshRenderer skin;
        MeshFilter headFilter, faceFilter;
        long bodyKey, headKey;
        bool bodyHeld, headHeld;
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
        ActivityProps props;
        int detail;
        float bodyScale = 1f, ageStoop;
        int moodLevel = 2;
        bool carrying = true, built;

        bool moving;
        float moveSpeed, gaitSpeed;
        float phase, blend, idleTime, poseTime, seed;
        float targetYaw, yaw;
        bool hasTargetYaw, idleTurn, idleFaceLock;
        float idleFaceDelay;
        CharPoseData shown, from;
        float poseFade = 1f;
        uint rng = 1;
        float blinkTimer = 2f, blinkHold, lookTimer = 1f, lookYaw, lookPitch, lookYawTarget, lookPitchTarget;

        public int Age => age;
        public void SetAppearance(Appearance value)
        {
            look = value;
            Rebuild();
        }

        /// <summary>World height of the top of the head (useful to place labels).</summary>
        public float Height => spec != null ? (spec.body.height + 0.04f) * bodyScale : 1.8f;
        public Transform Visual => visual;
        int kitIndex = -1;
        public OutfitKind Outfit => outfit;
        public CharacterPose Pose => pose;
        public bool Seated { get; set; }
        public Vector3 SeatOffset;
        public int Detail => detail;

        public static CharacterModel Create(Transform parent, Appearance look, Gender gender, int ageYears)
        {
            var go = new GameObject("Character");
            go.transform.SetParent(parent, false);
            var model = go.AddComponent<CharacterModel>();
            model.Build(look ?? new Appearance(), gender, ageYears);
            return model;
        }

        static Transform Joint(Transform parent, string name)
        {
            return Prims.Empty(parent, name, Vector3.zero).transform;
        }

        void Build(Appearance appearance, Gender g, int ageYears)
        {
            look = appearance;
            gender = g;
            age = ageYears;
            detail = Mathf.Clamp(Mathf.Max(DefaultDetail, GraphicsQuality.MinCharacterDetail), 0, 2);
            int h = CharacterSpec.Hash(look, g);
            rng = (uint)(h | 1);
            seed = (h % 628) * 0.01f;
            blinkTimer = 1f + Random01() * 3f;

            shadow = Prims.Disc(transform, "Shadow", new Vector3(0f, 0.09f, 0f), 0.95f, MaterialCache.BlobShadow).transform;
            visual = Prims.Empty(transform, "Visual", new Vector3(0f, GroundOffset, 0f)).transform;
            body = Prims.Empty(visual, "Body", Vector3.zero).transform;
            hips = Joint(body, "Hips");
            thighL = Joint(hips, "ThighL"); thighR = Joint(hips, "ThighR");
            shinL = Joint(thighL, "ShinL"); shinR = Joint(thighR, "ShinR");
            footL = Joint(shinL, "FootL"); footR = Joint(shinR, "FootR");
            spine = Joint(hips, "Spine");
            chestJoint=Joint(spine,"Chest");
            armL = Joint(chestJoint, "ArmL"); armR = Joint(chestJoint, "ArmR");
            foreL = Joint(armL, "ForearmL"); foreR = Joint(armR, "ForearmR");
            head = Joint(chestJoint, "Head");
            headFilter = head.gameObject.AddComponent<MeshFilter>();
            var headRenderer = head.gameObject.AddComponent<MeshRenderer>();
            headRenderer.sharedMaterial = CharPalette.Material;
            headRenderer.receiveShadows = false;

            // The body is one skinned mesh driven by the joints above (order as in CharBody's bone indices).
            var skinGo = Prims.Empty(body, "Skin", Vector3.zero);
            skin = skinGo.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMaterial = CharPalette.Material;
            skin.receiveShadows = false;
            skin.quality = SkinQuality.Bone4;
            skin.updateWhenOffscreen = false;
            var bones = new Transform[CharBody.BoneCount];
            bones[CharBody.Hips] = hips; bones[CharBody.Spine] = spine; bones[CharBody.Head] = head;
            bones[CharBody.ArmL] = armL; bones[CharBody.ArmR] = armR; bones[CharBody.ForeL] = foreL; bones[CharBody.ForeR] = foreR;
            bones[CharBody.ThighL] = thighL; bones[CharBody.ThighR] = thighR; bones[CharBody.ShinL] = shinL; bones[CharBody.ShinR] = shinR;
            bones[CharBody.FootL] = footL; bones[CharBody.FootR] = footR;
            bones[CharBody.Chest]=chestJoint;
            leftHand=new HandRig(bones,-1);
            rightHand=new HandRig(bones,1);
            skin.bones = bones;
            skin.rootBone = hips;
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
            leftHand.SaveTransition();
            rightHand.SaveTransition();
            from = shown;
            Animate(0f);
        }

        // ------------------------------------------------------------------ meshes

        void HoldBody()
        {
            var mesh = CharBody.Build(spec, carrying, out long key);
            bool had = bodyHeld;
            long old = bodyKey;
            skin.sharedMesh = mesh;
            bodyKey = key; bodyHeld = true;
            if (had) CharMeshCache.Release(old);
            // Bounds in the hips' space, generous enough for any pose (sitting, lying, arms raised).
            var b = spec.body;
            skin.localBounds = new Bounds(new Vector3(0f, b.height * 0.5f - b.hipY, 0f), new Vector3(b.height * 1.3f, b.height * 1.5f, b.height * 1.3f));
        }

        void HoldHead()
        {
            var mesh = CharHead.Head(spec, out long key);
            bool had = headHeld;
            long old = headKey;
            headFilter.sharedMesh = mesh;
            headKey = key; headHeld = true;
            if (had) CharMeshCache.Release(old);
        }

        void HoldFace(int index, bool eyesClosed, MouthShape mouth)
        {
            int expression=pose==CharacterPose.Celebrate?4:pose==CharacterPose.SadSlump?0:
                pose==CharacterPose.Hug || pose==CharacterPose.Shake ? Mathf.Max(3,moodLevel):moodLevel;
            var mesh = CharHead.Face(spec, expression, eyesClosed, mouth, out long key);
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
            bool mouths = pose == CharacterPose.Talk || pose == CharacterPose.Eat || pose == CharacterPose.Sing;
            for (int eyes = 0; eyes < 2; eyes++)
            {
                HoldFace(eyes * 3, eyes == 1, MouthShape.Mood);
                if (mouths) { HoldFace(eyes * 3 + 1, eyes == 1, MouthShape.SmallOpen); HoldFace(eyes * 3 + 2, eyes == 1, MouthShape.WideOpen); }
                else { DropFace(eyes * 3 + 1); DropFace(eyes * 3 + 2); }
            }
            shownFace = -1;
            CharPalette.Flush();
        }

        /// <summary>Derives the look again and swaps every mesh (meshes shared with other characters are reused).</summary>
        void Rebuild()
        {
            if (!built) return;
            spec = CharacterSpec.Derive(look, gender, age, outfit, detail, kitIndex);
            dressedForCold = CharacterSpec.ColdWeather;
            var b = spec.body;
            HoldBody();
            HoldHead();
            RebuildFaces();

            // Rest positions of the joints.
            thighL.localPosition = new Vector3(-b.hipHalf, 0f, 0f); thighR.localPosition = new Vector3(b.hipHalf, 0f, 0f);
            shinL.localPosition = shinR.localPosition = new Vector3(0f, -b.thighLen, 0f);
            footL.localPosition = footR.localPosition = new Vector3(0f, -b.shinLen, 0f);
            spine.localPosition = new Vector3(0f, b.waistUp, 0f);
            float pivot=b.shoulderY*.43f;
            chestJoint.localPosition=Vector3.up*pivot;
            armL.localPosition=new Vector3(-b.shoulderHalf,b.shoulderY-pivot,0);
            armR.localPosition=new Vector3(b.shoulderHalf,b.shoulderY-pivot,0);
            leftHand.Fit(b);
            rightHand.Fit(b);
            foreL.localPosition = foreR.localPosition = new Vector3(0f, -b.upperArm, 0f);
            head.localPosition = new Vector3(0f, b.torsoLen + b.neckLen * 0.35f-pivot, 0f);
            ApplyScale();
            CharPalette.Flush();
        }

        void ApplyScale()
        {
            int years = Mathf.Max(age, 6);
            bodyScale = CharacterSpec.HeightAt(years, gender) / spec.body.height;
            bodyScale *= look.stature == 1 ? 0.945f : look.stature == 2 ? 1.055f : 1f;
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
            if (bodyHeld) { CharMeshCache.Release(bodyKey); bodyHeld = false; }
            if (headHeld) { CharMeshCache.Release(headKey); headHeld = false; }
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
        public void SetOutfit(OutfitKind kind, int kit = -1)
        {
            if (kind == outfit && kit == kitIndex) return;
            kitIndex = kit;
            outfit = kind;
            Rebuild();
        }

        /// <summary>Level of detail: 0 = full, 1 = medium (same details on fewer segments), 2 = simplified mesh with articulated fingers.</summary>
        public void SetDetail(int level)
        {
            level = Mathf.Clamp(Mathf.Max(level, GraphicsQuality.MinCharacterDetail), 0, 2);
            if (level == detail) return;
            detail = level;
            Rebuild();
        }

        /// <summary>Switches to a whole-body pose with a short blend. Walking returns the character to standing.</summary>
        public void SetPose(CharacterPose newPose)
        {
            if (newPose == pose) return;
            leftHand.SaveTransition();
            rightHand.SaveTransition();
            from = shown;
            poseFade = 0f;
            poseTime = 0f;
            contactTime = -1;
            pose = newPose;
            props?.Release();
            props = ActivityProps.Create(pose, spec.body, visual, leftHand.Wrist, rightHand.Wrist);
            bool carry = pose == CharacterPose.Stand || pose == CharacterPose.Talk || pose == CharacterPose.SadSlump;
            if (carry != carrying)
            {
                carrying = carry;
                if (spec.backpack || spec.carry != CarryKind.None) { HoldBody(); CharPalette.Flush(); }
            }
            RebuildFaces();
        }

        /// <summary>Starts/stops the walk cycle. <paramref name="speed"/> in meters per second sets the cadence.</summary>
        public void SetMoving(bool isMoving, float speed)
        {
            if (isMoving && !moving)
            {
                if (pose != CharacterPose.Stand && pose != CharacterPose.Carry && pose != CharacterPose.Serve) SetPose(CharacterPose.Stand);
                idleFaceLock = false; idleTurn = false;
            }
            if (!isMoving && moving) idleFaceDelay = 0.6f + Random01() * 1.4f;
            moving = isMoving;
            moveSpeed=isMoving?Mathf.Max(0,speed):0;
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

        float hiddenTime;

        bool dressedForCold;

        internal float AnimationRate = 1;
        internal bool PresentationClock;
        internal CharacterModel Companion;
        Transform contactTarget;
        internal void Track(Transform target) => contactTarget=target;

        void TouchTarget(BodySpec b,float gestureTime)
        {
            if(Companion!=null && (pose==CharacterPose.Shake || pose==CharacterPose.Hug))
            {
                bool hug=pose==CharacterPose.Hug;
                var other=Companion.transform.position;
                float separation=(other-transform.position).magnitude;
                float reach=(Height+Companion.Height)*(hug?.19f:.32f);
                float weight=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(reach,reach+.27f,separation));
                if(weight<=0) return;
                var middle=(other+transform.position)*.5f+Vector3.up*((Height+Companion.Height)*.29f+.035f*Mathf.Sin(poseTime*10));
                for(int side=hug?-1:1;side<=1;side+=2)
                {
                    var hand=side<0?leftHand:rightHand;
                    var aim=hug?other+Vector3.up*(Companion.Height*(side<0?.68f:.76f))+visual.right*(side*Companion.Height*.13f):middle;
                    var direction=(aim-hand.Wrist.position).normalized;
                    var rotation=Quaternion.FromToRotation(hand.Wrist.rotation*Vector3.down,direction)*hand.Wrist.rotation;
                    hand.Reach(aim-direction*(b.hand*bodyScale*.55f),rotation,visual.TransformDirection(new Vector3(side,-1,-.45f)),weight);
                }
                return;
            }
            if(pose==CharacterPose.Pass)
            {
                // One platform for both forearms. Follow the animated lift without
                // aiming the two sets of fingertips through the same ball centre.
                float extension=Mathf.SmoothStep(0,1,.5f-.5f*Mathf.Cos(4*gestureTime));
                float half=b.hand*bodyScale*.335f;
                float span=(b.upperArm+b.foreArm)*bodyScale*Mathf.Lerp(.82f,.994f,extension);
                float inward=b.shoulderHalf*bodyScale-half;
                var tilt=visual.rotation*Quaternion.Euler(Mathf.Lerp(48,30,extension),0,0);
                var centre=(armL.position+armR.position)*.5f+
                    tilt*Vector3.forward*Mathf.Sqrt(Mathf.Max(0,span*span-inward*inward));
                var orientation=tilt*Quaternion.Euler(-90,0,0);
                for(int side=-1;side<=1;side+=2)
                {
                    var hand=side<0?leftHand:rightHand;
                    hand.Reach(centre+visual.right*(side*half),orientation,
                        visual.TransformDirection(new Vector3(side,-1,-.45f)),1);
                }
                return;
            }
            if(contactTarget==null) return;
            bool both=pose==CharacterPose.Shot || pose==CharacterPose.Block;
            if(!both && pose!=CharacterPose.Reach && pose!=CharacterPose.Dive && pose!=CharacterPose.Spike) return;
            for(int side=both?-1:1;side<=1;side+=2)
            {
                var hand=side<0?leftHand:rightHand;
                Vector3 delta=contactTarget.position-hand.Wrist.position;
                float gap=delta.magnitude;
                float amount=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.24f,.62f,gap));
                if(pose==CharacterPose.Spike || pose==CharacterPose.Shot)
                    amount=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.54f,.94f,gap));
                if(amount<=0 || gap<.001f) continue;
                Vector3 palm=both?side*visual.right*.12f:Vector3.zero;
                var goal=contactTarget.position+palm-delta.normalized*(b.hand*bodyScale*.62f);
                if(pose==CharacterPose.Spike)
                    goal=contactTarget.position+visual.right*.074f-Vector3.up*.208f-visual.forward*.058f;
                else if(pose==CharacterPose.Shot)
                    goal=contactTarget.position+palm-Vector3.up*.14f-visual.forward*.13f;
                var towards=contactTarget.position-goal;
                var align=Quaternion.FromToRotation(hand.Wrist.rotation*Vector3.down,towards)*hand.Wrist.rotation;
                hand.Reach(goal,align,visual.TransformDirection(new Vector3(side,-1,-.45f)),amount);
            }
        }

        float contactTime = -1;
        float pitchPhase, pitchRun;
        bool pitchStride;

        internal void CoverGround(float distance,float seconds,int slot)
        {
            if(!pitchStride) pitchPhase=slot*2.4f;
            pitchStride=true;
            if(seconds<=0) return;
            var b=spec.body;
            pitchRun=Mathf.InverseLerp(1.6f,4,distance/seconds);
            pitchPhase=Mathf.Repeat(pitchPhase+distance*2*Mathf.PI/CharPoses.CycleLength(b,pitchRun),2*Mathf.PI);
        }

        internal void Synchronize(CharacterPose motion,float progress,bool setter=false)
        {
            // Align the peak of the wind-up with release or save, even at 12x.
            float hit=motion==CharacterPose.Pass ? .27f : motion==CharacterPose.Dive ? .84f : motion==CharacterPose.Shot && progress<.24f ? .04f :
                      motion==CharacterPose.Shot && setter ? .44f : .64f;
            bool timed=motion==CharacterPose.Pass || motion==CharacterPose.Strike || motion==CharacterPose.Shot || motion==CharacterPose.Spike ||
                       motion==CharacterPose.Block || motion==CharacterPose.Dive;
            float contact=motion==CharacterPose.Strike?.468f:.5f;
            contactTime=timed ? Mathf.Clamp01(contact+(progress-hit)*2.5f)*Mathf.PI*.5f : -1;
        }

        void Update()
        {
            if (!built) return;
            // Whoever arrives in the snow (or leaves it) changes clothes: the player's model outlives the trip.
            if (dressedForCold != CharacterSpec.ColdWeather) Rebuild();
            float dt = (PresentationClock ? Time.unscaledDeltaTime : Time.deltaTime) * AnimationRate;
            // Off screen (and out of the shadow map) nobody sees the pose: keep the walk cycle, turns and blinks going
            // at a few updates per second instead of every frame.
            if (skin != null && !skin.isVisible)
            {
                hiddenTime += dt;
                if (hiddenTime < 0.2f) return;
                dt = hiddenTime;
            }
            hiddenTime = 0f;
            Animate(dt);
        }

        internal bool AtStretcher, OnKnees;
        internal void SettlePose()
        {
            yaw=targetYaw=0;
            visual.localRotation=Quaternion.identity;
            idleFaceLock=true;
            for (int i=0;i<8;i++) Animate(.06f);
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
            blend = Mathf.MoveTowards(blend, moving ? 1f : 0f, dt * (moving ? 6f : 4.5f));
            float walk = blend * blend * (3f - 2f * blend);
            idleTime += dt; poseTime += dt;
            gaitSpeed = Mathf.Lerp(gaitSpeed, moveSpeed, 1f - Mathf.Exp(-dt * 12f));
            float speed = gaitSpeed / Mathf.Max(0.3f, bodyScale);
            float run = Mathf.InverseLerp(2.3f, 4.4f, speed / Mathf.Sqrt(b.height / 1.8f));
            if (blend > 0.001f)
            {
                float cycleLength = CharPoses.CycleLength(b,run)*CharPoses.StepScale(b,speed);
                float hz = Mathf.Clamp(moveSpeed / Mathf.Max(.3f,bodyScale) / Mathf.Max(.2f,cycleLength),0,2.3f);
                phase += dt * hz * Mathf.PI * 2f;
                if (phase > Mathf.PI * 2f) phase -= Mathf.PI * 2f;
            }

            if(SeatOffset.sqrMagnitude>0)
                transform.localPosition=Vector3.MoveTowards(transform.localPosition,Seated?SeatOffset:Vector3.zero,dt*3);
            CharPoseData target;
            if(pitchStride && pose==CharacterPose.Run) CharPoses.Walk(b,pitchPhase,pitchRun,out target);
            else CharPoses.Pose(pose, b, pose == CharacterPose.Stand ? idleTime : contactTime>=0 ? contactTime : poseTime, seed, out target);
            BodyMotion.Apply(pose,ref target,contactTime>=0?contactTime:poseTime,idleTime,seed,b);
            if(Seated && (pose==CharacterPose.Write || pose==CharacterPose.Read || pose==CharacterPose.Wave || pose==CharacterPose.Talk))
            {
                CharPoses.Pose(CharacterPose.Sit,b,poseTime,seed,out var seat);
                target.ground=seat.ground; target.hipsPos=seat.hipsPos;
                target.thighL=seat.thighL; target.thighR=seat.thighR;
                target.shinL=seat.shinL; target.shinR=seat.shinR;
                target.footL=seat.footL; target.footR=seat.footR;
            }
            // Keep the upper-body action when no actual chair is available.
            if (!Seated && (pose == CharacterPose.Eat || pose == CharacterPose.WorkAtDesk || pose == CharacterPose.Sit))
            {
                target.ground = 1;
                target.hipsPos = target.thighL = target.thighR = target.footL = target.footR = Vector3.zero;
                target.shinL = target.shinR = 0;
                if (pose == CharacterPose.Sit)
                {
                    target.armL.x = target.armR.x = -15;
                    target.foreL.x = target.foreR.x = -21;
                    target.head.y = Mathf.Sin(idleTime * 1.9f) * 12;
                }
            }
            if (walk > 0.001f)
            {
                CharPoseData walkPose;
                CharPoses.Walk(b, phase, run, out walkPose,CharPoses.StepScale(b,speed));
                float style=Mathf.Sin(seed)*(1-.6f*run);
                walkPose.spine.x+=style*3;
                walkPose.spine.z+=style*2*Mathf.Cos(phase);
                walkPose.armL.x+=style*5*Mathf.Sin(phase);
                walkPose.armR.x-=style*5*Mathf.Sin(phase);
                CharPoseData mixed;
                CharPoseData.Lerp(ref target, ref walkPose, walk, out mixed);
                if (pose == CharacterPose.Carry || pose == CharacterPose.Serve)
                {
                    mixed.armL = target.armL; mixed.armR = target.armR;
                    mixed.foreL = target.foreL; mixed.foreR = target.foreR;
                }
                target = mixed;
            }
            if (poseFade < 1f)
            {
                poseFade = Mathf.Min(1f, poseFade + dt / (PresentationClock ? .18f : .31f));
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
            float lookWeight = lying ? 0f : (pose >= CharacterPose.Read ? .12f : 1f) * (1f - walk);
            float ease = 1f - Mathf.Exp(-dt * 4f);
            if(Companion!=null && !lying)
            {
                var sight=Quaternion.Inverse(visual.rotation)*(Companion.head.position-head.position);
                lookYawTarget=Mathf.Clamp(Mathf.Atan2(sight.x,Mathf.Max(.05f,sight.z))*Mathf.Rad2Deg,-38,38);
                lookPitchTarget=Mathf.Clamp(-Mathf.Atan2(sight.y,Mathf.Max(.25f,sight.z))*Mathf.Rad2Deg,-23,23);
                lookWeight=1;
                lookTimer=0;
            }
            lookYaw += (lookYawTarget * lookWeight - lookYaw) * ease;
            lookPitch += (lookPitchTarget * lookWeight - lookPitch) * ease;

            CharPoseData p = shown;
            p.head.y += lookYaw; p.head.x += lookPitch;
            if ((OnKnees || AtStretcher) && pose == CharacterPose.Examine)
            {
                // Keep the knees planted while the medic leans toward the patient.
                float pulse=.5f+.5f*Mathf.Sin(poseTime*8);
                p.hipsRot=Vector3.zero;
                p.hipsPos=Vector3.zero;
                if(OnKnees)
                {
                    p.ground=0;
                    p.hipsPos.y=b.thighLen+.075f-b.hipY;
                    p.thighL=p.thighR=Vector3.zero;
                    p.shinL=p.shinR=92;
                    p.footL.x=p.footR.x=-28;
                }
                float lean=(OnKnees?48:31)+6*pulse;
                p.spine=new Vector3(lean,0,0);
                p.head=new Vector3(18,0,0);
                p.armL=new Vector3(-lean-6,0,9);
                p.armR=new Vector3(-lean-5,0,-9);
                p.foreL=p.foreR=new Vector3(-17+8*pulse,0,0);
            }
            CharPoses.ApplyPosture(b, ageStoop, ref p);
            CharPoses.Ground(b,true,ref p);

            body.localPosition = p.rootPos;
            body.localRotation = Quaternion.Euler(p.rootRot);
            hips.localPosition = new Vector3(p.hipsPos.x, b.hipY + p.hipsPos.y, p.hipsPos.z);
            hips.localRotation = Quaternion.Euler(p.hipsRot);
            var lumbar=Quaternion.Euler(p.spine*.56f);
            spine.localRotation=lumbar;
            chestJoint.localRotation=Quaternion.Inverse(lumbar)*Quaternion.Euler(p.spine);
            float chest = 1f + 0.012f * p.breath;
            spine.localScale = new Vector3(1f + 0.006f * p.breath, 1f, chest);
            head.localScale = new Vector3(1f / (1f + 0.006f * p.breath), 1f, 1f / chest);
            head.localRotation = Quaternion.Euler(p.head);
            armL.localRotation = Quaternion.Euler(p.armL); armR.localRotation = Quaternion.Euler(p.armR);
            foreL.localRotation = Quaternion.Euler(p.foreL); foreR.localRotation = Quaternion.Euler(p.foreR);
            thighL.localRotation = Quaternion.Euler(p.thighL); thighR.localRotation = Quaternion.Euler(p.thighR);
            shinL.localRotation = Quaternion.Euler(p.shinL, 0f, b.bowLegs * 1.6f); shinR.localRotation = Quaternion.Euler(p.shinR, 0f, -b.bowLegs * 1.6f);
            footL.localRotation = Quaternion.Euler(p.footL); footR.localRotation = Quaternion.Euler(p.footR);

            props?.Tick(poseTime);
            float gestureTime=contactTime>=0?contactTime:poseTime;
            leftHand.Animate(pose,gestureTime,dt,walk,false);
            rightHand.Animate(pose,gestureTime,dt,walk,carrying && spec.carry!=CarryKind.None);
            props?.Contact(leftHand,rightHand,visual,b,poseTime,Seated);
            TouchTarget(b,gestureTime);
            leftHand.Finish(pose,visual,b,poseTime,poseFade);
            rightHand.Finish(pose,visual,b,poseTime,poseFade);
            props?.AlignEquipment(b,footL,footR,leftHand,rightHand,poseTime);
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
            if (pose == CharacterPose.Talk || pose == CharacterPose.Sing)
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
