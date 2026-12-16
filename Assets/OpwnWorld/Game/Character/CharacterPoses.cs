using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Joint angles of a character at one instant (Unity Euler degrees, local to each joint). A value type, so poses are
    /// computed, blended and applied every frame without allocating.
    /// Conventions: limbs hang along -y; a negative x angle swings a limb forwards; z raises it sideways (positive on
    /// the right side, negative on the left); shin values are knee flexion (positive bends the knee).
    /// </summary>
    public struct CharPoseData
    {
        public Vector3 rootPos, rootRot;     // whole body, used to lie down
        public Vector3 hipsPos, hipsRot;     // hipsPos is an offset from the standing hip position, in body metres
        public Vector3 spine, head;
        public Vector3 armL, armR, foreL, foreR;
        public Vector3 thighL, thighR, footL, footR;
        public float shinL, shinR;
        /// <summary>1 = the hip height is solved so the lowest foot rests on the floor; 0 = hipsPos.y is used as given.</summary>
        public float ground;
        /// <summary>Extra height added after grounding (jumps).</summary>
        public float lift;
        /// <summary>Chest expansion, -1..1.</summary>
        public float breath;

        public static void Lerp(ref CharPoseData a, ref CharPoseData b, float t, out CharPoseData r)
        {
            r.rootPos = Vector3.LerpUnclamped(a.rootPos, b.rootPos, t);
            r.rootRot = Vector3.LerpUnclamped(a.rootRot, b.rootRot, t);
            r.hipsPos = Vector3.LerpUnclamped(a.hipsPos, b.hipsPos, t);
            r.hipsRot = Vector3.LerpUnclamped(a.hipsRot, b.hipsRot, t);
            r.spine = Vector3.LerpUnclamped(a.spine, b.spine, t);
            r.head = Vector3.LerpUnclamped(a.head, b.head, t);
            r.armL = Vector3.LerpUnclamped(a.armL, b.armL, t);
            r.armR = Vector3.LerpUnclamped(a.armR, b.armR, t);
            r.foreL = Vector3.LerpUnclamped(a.foreL, b.foreL, t);
            r.foreR = Vector3.LerpUnclamped(a.foreR, b.foreR, t);
            r.thighL = Vector3.LerpUnclamped(a.thighL, b.thighL, t);
            r.thighR = Vector3.LerpUnclamped(a.thighR, b.thighR, t);
            r.footL = Vector3.LerpUnclamped(a.footL, b.footL, t);
            r.footR = Vector3.LerpUnclamped(a.footR, b.footR, t);
            r.shinL = a.shinL + (b.shinL - a.shinL) * t;
            r.shinR = a.shinR + (b.shinR - a.shinR) * t;
            r.ground = a.ground + (b.ground - a.ground) * t;
            r.lift = a.lift + (b.lift - a.lift) * t;
            r.breath = a.breath + (b.breath - a.breath) * t;
        }
    }

    /// <summary>Procedural animation: every pose is a pure function of the body's proportions and time.</summary>
    public static class CharPoses
    {
        static float Sq(float v) => v * v;

        /// <summary>Standing still: breathing, slow weight shifts with one relaxed knee, arms hanging loose.</summary>
        public static void Idle(BodySpec b, float t, float seed, out CharPoseData p)
        {
            p = default(CharPoseData);
            p.ground = 1f;
            float sc = b.height / 1.8f;
            float sway = Mathf.Sin(t * 0.43f + seed) * 0.62f + Mathf.Sin(t * 0.19f + seed * 2.3f) * 0.38f;
            float br = Mathf.Sin(t * 1.9f + seed);
            p.breath = br;
            p.hipsPos.x = sway * 0.017f * sc;
            p.hipsRot.z = sway * 1.7f;
            p.spine.z = -sway * 2.1f;
            p.spine.x = -0.5f * br;
            p.head.z = sway * 0.6f;
            float kl = Mathf.Clamp01(sway), kr = Mathf.Clamp01(-sway);     // the leg away from the weight relaxes
            p.thighL.x = -5f * kl; p.shinL = 10f * kl; p.footL.x = -5f * kl;
            p.thighR.x = -5f * kr; p.shinR = 10f * kr; p.footR.x = -5f * kr;
            p.armL = new Vector3(2f + 1.5f * Mathf.Sin(t * 0.7f + seed), 0f, -(6f + 0.8f * br));
            p.armR = new Vector3(2f + 1.5f * Mathf.Sin(t * 0.6f + seed + 2f), 0f, 6f + 0.8f * br);
            p.foreL.x = -11f - br;
            p.foreR.x = -11f - br;
        }

        /// <summary>
        /// Walk / jog cycle. <paramref name="phase"/> is the left leg's phase in radians (a full turn is two steps) and
        /// <paramref name="run"/> blends from a stroll (0) to a jog (1): longer stride, deeper knees, bent elbows, forward lean.
        /// </summary>
        public static void Walk(BodySpec b, float phase, float run, out CharPoseData p)
        {
            p = default(CharPoseData);
            p.ground = 1f;
            float sc = b.height / 1.8f;
            float s = Mathf.Sin(phase), c = Mathf.Cos(phase);
            float amp = Mathf.Lerp(21f, 33f, run) * b.stride;
            float bias = 3f + 5f * run;

            // Hips swing the thighs; the knee folds while the leg travels forwards (swing phase).
            p.thighL.x = -(amp * s + bias);
            p.thighR.x = -(-amp * s + bias);
            float knee = Mathf.Lerp(46f, 78f, run) * Mathf.Lerp(b.stride, 1f, 0.5f);
            p.shinL = 6f + knee * Sq(0.5f + 0.5f * Mathf.Cos(phase + 0.6f));
            p.shinR = 6f + knee * Sq(0.5f - 0.5f * Mathf.Cos(phase + 0.6f));
            // Foot roll: toes up at heel strike, flat through the stance, heel peeling off before the swing.
            float pushL = 0.5f + 0.5f * Mathf.Cos(phase + 0.9f), pushR = 0.5f - 0.5f * Mathf.Cos(phase + 0.9f);
            float footWorldL = -12f * s + 30f * pushL * pushL * pushL;
            float footWorldR = 12f * s + 30f * pushR * pushR * pushR;
            p.footL.x = footWorldL - p.thighL.x - p.shinL;
            p.footR.x = footWorldR - p.thighR.x - p.shinR;

            // Pelvis follows the leading leg, drops on the swing side and shifts over the stance foot.
            p.hipsRot.y = 7f * s * b.stride;
            p.hipsRot.z = 2.6f * c;
            p.hipsPos.x = 0.02f * sc * c;
            // The chest counter-rotates, stays level and leans into the stride.
            p.spine.y = -13f * s * b.stride;
            p.spine.z = -3f * c;
            p.spine.x = 3f + 7f * run;
            p.head.y = 5f * s * b.stride;
            p.head.x = -(2f + 4f * run);

            // Arms swing against the legs; the elbow closes on the forward swing and stays bent when jogging.
            float arm = Mathf.Lerp(21f, 36f, run) * b.armSwing;
            float elbow = Mathf.Lerp(14f, 78f, run), elbowSwing = Mathf.Lerp(13f, 16f, run);
            p.armL = new Vector3(arm * s + 2f, 0f, -6f);
            p.armR = new Vector3(-arm * s + 2f, 0f, 6f);
            p.foreL.x = -(elbow + elbowSwing * (0.5f - 0.5f * s));
            p.foreR.x = -(elbow + elbowSwing * (0.5f + 0.5f * s));
            p.breath = 0.3f * Mathf.Sin(phase * 2f);
        }

        static void Seat(BodySpec b, float t, float seed, ref CharPoseData p)
        {
            p.ground = 0f;
            p.hipsPos = new Vector3(0f, b.shinLen + b.ankleH + b.thighR * 0.1f - b.hipY, -b.thighLen * 0.3f);
            p.thighL = new Vector3(-86f, 0f, -4f); p.thighR = new Vector3(-86f, 0f, 4f);
            p.shinL = 84f; p.shinR = 84f;
            p.footL.x = 2f; p.footR.x = 2f;
            p.breath = Mathf.Sin(t * 1.8f + seed);
            p.spine.x = 2f - 0.5f * p.breath;
        }

        /// <summary>One of the callable poses. <paramref name="t"/> is the time since the pose started, in seconds.</summary>
        public static void Pose(CharacterPose kind, BodySpec b, float t, float seed, out CharPoseData p)
        {
            float sc = b.height / 1.8f;
            switch (kind)
            {
                case CharacterPose.Sit:
                    p = default(CharPoseData);
                    Seat(b, t, seed, ref p);
                    // Hands resting on the thighs.
                    p.armL = new Vector3(-30f, 0f, -7f); p.armR = new Vector3(-30f, 0f, 7f);
                    p.foreL = new Vector3(-56f, 0f, 0f); p.foreR = new Vector3(-56f, 0f, 0f);
                    p.head.x = -2f;
                    break;

                case CharacterPose.Sleep:
                    p = default(CharPoseData);
                    p.ground = 0f;
                    // Lying on the back, centred on the character's position, feet towards its facing direction.
                    p.rootRot = new Vector3(-90f, 0f, 0f);
                    p.rootPos = new Vector3(0f, b.chestRz + 0.035f, b.height * 0.5f);
                    p.breath = Mathf.Sin(t * 1.15f + seed);
                    p.thighL.z = -3f; p.thighR.z = 3f;
                    p.footL.x = 28f; p.footR.x = 28f;
                    p.armL = new Vector3(4f, 0f, -11f); p.armR = new Vector3(4f, 0f, 11f);
                    p.foreL.x = -8f; p.foreR.x = -8f;
                    p.head = new Vector3(-4f, 0f, 5f);
                    break;

                case CharacterPose.Talk:
                {
                    Idle(b, t, seed, out p);
                    float g1 = Mathf.Sin(t * 3.1f + seed), g2 = Mathf.Sin(t * 2.3f + 1f + seed), g3 = Mathf.Sin(t * 1.1f);
                    // The right hand does most of the talking, the left one joins in.
                    p.armR = new Vector3(-30f - 10f * g1, -12f, 12f + 4f * g2);
                    p.foreR = new Vector3(-78f - 18f * g2, 0f, -8f * g1);
                    p.armL = new Vector3(-12f - 7f * g2 * Mathf.Clamp01(g3 + 0.4f), 0f, -8f);
                    p.foreL = new Vector3(-46f - 22f * Mathf.Clamp01(g3 + 0.4f) - 8f * g1, 0f, 0f);
                    p.head.x += 3f * Mathf.Sin(t * 2.6f);
                    p.head.y += 4f * Mathf.Sin(t * 1.3f);
                    p.spine.y += 3f * g3;
                    break;
                }

                case CharacterPose.Wave:
                {
                    Idle(b, t, seed, out p);
                    float w = Mathf.Sin(t * 9f);
                    p.armR = new Vector3(-10f, 0f, 148f + 6f * w);
                    p.foreR = new Vector3(-14f, 0f, -34f + 26f * w);
                    p.head.z -= 5f;
                    p.spine.z -= 3f;
                    break;
                }

                case CharacterPose.Eat:
                {
                    p = default(CharPoseData);
                    Seat(b, t, seed, ref p);
                    float c = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(0.5f + 0.9f * Mathf.Sin(t * 2.1f)));   // 1 = hand at the mouth
                    p.spine.x = 5f + 3f * c;
                    p.head.x = 4f + 7f * c;
                    p.armR = new Vector3(Mathf.Lerp(-34f, -58f, c), Mathf.Lerp(0f, -26f, c), Mathf.Lerp(8f, 18f, c));
                    p.foreR = new Vector3(Mathf.Lerp(-66f, -128f, c), 0f, 0f);
                    p.armL = new Vector3(-36f, 0f, -8f);
                    p.foreL = new Vector3(-62f, 0f, 0f);
                    break;
                }

                case CharacterPose.WorkAtDesk:
                {
                    p = default(CharPoseData);
                    Seat(b, t, seed, ref p);
                    p.spine.x = 8f;
                    p.head.x = 7f + 2f * Mathf.Sin(t * 0.6f);
                    p.head.y = 5f * Mathf.Sin(t * 0.37f + seed);
                    // Typing: forearms level over the desk, hands tapping out of phase.
                    p.armL = new Vector3(-36f, 0f, -6f); p.armR = new Vector3(-36f, 0f, 6f);
                    p.foreL = new Vector3(-60f + 4f * Mathf.Sin(t * 11f), 0f, 0f);
                    p.foreR = new Vector3(-60f + 4f * Mathf.Sin(t * 13f + 1.3f), 0f, 0f);
                    break;
                }

                case CharacterPose.Celebrate:
                {
                    p = default(CharPoseData);
                    p.ground = 1f;
                    float beat = Mathf.Sin(t * 6.5f);
                    float air = Mathf.Max(0f, beat), crouch = Mathf.Max(0f, -beat);
                    p.lift = 0.13f * sc * b.bounce * air;
                    p.thighL.x = -22f * crouch; p.thighR.x = -22f * crouch;
                    p.shinL = 44f * crouch; p.shinR = 44f * crouch;
                    p.footL.x = -22f * crouch + 26f * air; p.footR.x = -22f * crouch + 26f * air;
                    p.spine.x = -5f + 9f * crouch;
                    p.head.x = -9f;
                    float wave = Mathf.Sin(t * 6.5f + 0.8f);
                    p.armL = new Vector3(-8f, 0f, -(152f + 9f * wave)); p.armR = new Vector3(-8f, 0f, 152f + 9f * wave);
                    p.foreL = new Vector3(-12f, 0f, 16f + 8f * wave); p.foreR = new Vector3(-12f, 0f, -16f - 8f * wave);
                    p.breath = beat;
                    break;
                }

                case CharacterPose.SadSlump:
                {
                    Idle(b, t * 0.6f, seed, out p);
                    float sigh = Mathf.Sin(t * 1.0f + seed);
                    p.breath = sigh;
                    p.spine.x = 19f + 1.5f * sigh;
                    p.head.x = 22f;
                    p.head.z = 3f;
                    // Arms hang straight down from the stooped shoulders.
                    p.armL = new Vector3(-17f, 0f, -3f); p.armR = new Vector3(-17f, 0f, 3f);
                    p.foreL.x = -5f; p.foreR.x = -5f;
                    p.thighL.x -= 6f; p.thighR.x -= 6f;
                    p.shinL += 12f; p.shinR += 12f;
                    p.footL.x -= 6f; p.footR.x -= 6f;
                    break;
                }

                default:
                    Idle(b, t, seed, out p);
                    if (kind >= CharacterPose.Read) Activity(kind, b, t, seed, ref p);
                    break;
            }
        }

        // Joint targets in body space. Time is measured from the start of the current action.
        static void Activity(CharacterPose kind, BodySpec b, float t, float seed, ref CharPoseData p)
        {
            float s = Mathf.Sin(t * 4), c = Mathf.Cos(t * 4), beat = Mathf.Sin(t * 8);
            float reach = .5f - .5f * c;
            p.head.x = 12;
            p.armL = new Vector3(-27, 12, -6);
            p.armR = new Vector3(-27, -12, 6);
            p.foreL.x = p.foreR.x = -64;
            switch (kind)
            {
                case CharacterPose.Cycle:
                    p.ground=0;
                    p.hipsPos.y=-.08f;
                    p.thighL.x=-51+25*s; p.thighR.x=-51-25*s;
                    p.shinL=83-41*s+12*c; p.shinR=83+41*s-12*c;
                    p.spine.x=23; p.head.x=-17;
                    p.armL.x=p.armR.x=-41; p.foreL.x=p.foreR.x=-21;
                    p.spine.z=3*c;
                    break;
                case CharacterPose.Run:
                    Walk(b,t*10,1,out p);
                    break;
                case CharacterPose.Ready:
                    p.thighL.x=p.thighR.x=-32+6*s; p.shinL=p.shinR=58-12*s; p.spine.x=18; p.armR.z=33; p.armL.z=-33;
                    break;
                case CharacterPose.Strike:
                    p.thighR.x=-28+66*c; p.shinR=35+32*c; p.armL.z=-68; p.armR.z=48; p.spine.y=32*s;
                    break;
                case CharacterPose.Dive:
                    p.rootRot.z=65*reach; p.lift=.33f*reach; p.armR.x=p.armL.x=-162; p.foreR.x=p.foreL.x=-6;
                    break;
                case CharacterPose.Spike:
                    p.armR.x=-88-74*reach; p.foreR.x=-35-30*c; p.spine.y=22*c; p.lift=.63f*reach;
                    break;
                case CharacterPose.Block:
                    p.armL.x=p.armR.x=-172; p.foreL.x=p.foreR.x=-5; p.lift=.56f*reach;
                    break;
                case CharacterPose.Pass:
                    p.spine.x=23+8*s; p.armL.x=p.armR.x=-62+20*c; p.foreL.x=p.foreR.x=-3; p.shinL=p.shinR=38;
                    break;
                case CharacterPose.Shot:
                    p.armL.x=p.armR.x=-100-53*reach; p.foreL.x=p.foreR.x=-80+76*reach; p.lift=.37f*reach;
                    break;
                case CharacterPose.Scan:
                    p.armR.x=-52; p.armR.y=32*s; p.foreR.x=-34; p.head.y=18*s;
                    break;
                case CharacterPose.Photograph:
                    p.armR.x=-47-9*reach; p.armL.x=-57; p.foreR.x=p.foreL.x=-107; p.spine.y=24*Mathf.Sin(t*1.5f);
                    break;
                case CharacterPose.Prune:
                    p.spine.x=34+18*s; p.armR.x=-31-12*beat; p.armR.y=26*c; p.foreR.x=-18;
                    break;
                case CharacterPose.Roller:
                    p.armR.x=-83+58*s; p.foreR.x=-22; p.head.x=17*s;
                    break;
                case CharacterPose.Trim:
                    p.armR.x=-75+8*s; p.armR.y=18*c; p.foreR.x=-47+9*beat; p.armL.x=-68;
                    break;
                case CharacterPose.Pour:
                    p.armR.x=-56; p.foreR.x=-32; p.foreR.z=76*reach; p.armR.y=-24; p.armL.x=-26;
                    break;
                case CharacterPose.Report:
                    p.armR.x=-29; p.foreR.x=-121; p.armL.x=-35+22*s; p.head.y=17*c;
                    break;
                case CharacterPose.Examine:
                    p.spine.x=19+6*c; p.armR.x=-52+12*s; p.foreR.x=-15; p.armL.x=-38; p.head.y=12*s;
                    break;
                case CharacterPose.Adjust:
                    p.armR.x=-58; p.foreR.x=-26; p.foreR.y=60*s; p.armL.x=-63; p.foreL.x=-28;
                    break;
                case CharacterPose.Measure:
                    p.spine.x=17; p.armR.z=14+36*reach; p.armL.z=-14-36*reach; p.head.y=27*s;
                    break;
                case CharacterPose.Direct:
                    p.armR.z=84; p.foreR.x=-17-55*reach; p.armL.z=-30; p.head.y=43*s;
                    break;
                case CharacterPose.Inspect:
                    p.head.y=48*s; p.head.x=8*c; p.armR.x=-62; p.foreR.x=-97; p.armL.x=8; p.foreL.x=-8;
                    break;
                case CharacterPose.Knead:
                    p.spine.x=14+6*beat; p.armR.x=p.armL.x=-32; p.foreR.x=p.foreL.x=-29+23*beat;
                    break;
                case CharacterPose.Stamp:
                    p.armR.x=-47; p.foreR.x=-48+35*beat; p.spine.x=13+4*beat;
                    break;
                case CharacterPose.TestTube:
                    p.armR.x=-48; p.foreR.x=-91+8*s; p.foreR.z=26*beat; p.head.y=13;
                    break;
                case CharacterPose.Brush:
                    p.armR.x=-26; p.foreR.x=-127; p.armR.y=-17+15*beat; p.head.x=6*s;
                    break;
                case CharacterPose.Cradle:
                    p.armL.x=p.armR.x=-23;
                    p.foreL.x=p.foreR.x=-91;
                    p.armL.y=30; p.armR.y=-30;
                    p.head.x=25; p.spine.z=7*s; p.hipsPos.x=.045f*s;
                    break;
                case CharacterPose.Propose:
                    p.thighL.x=-85; p.shinL=92; p.shinR=108;
                    p.armR.x=-39; p.foreR.x=-77+11*s; p.head.x=-18;
                    break;
                case CharacterPose.Shake:
                    p.armL.x=3; p.foreL.x=-12;
                    p.armR.x=-44; p.foreR.x=-49+10*beat;
                    p.spine.x=9+2*beat;
                    break;
                case CharacterPose.Petition:
                    p.armR.x=-80+15*s; p.foreR.x=-14;
                    p.armR.y=20*c; p.armL.x=-34; p.head.y=22*c;
                    break;
                case CharacterPose.Hug:
                    p.armL.x=p.armR.x=-72; p.armL.z=-34+17*s; p.armR.z=34-17*s; p.foreR.x=p.foreL.x=-21; p.head.z=15;
                    break;
                case CharacterPose.Clap:
                    p.armR.x=p.armL.x=-47; p.armR.y=-18+15*beat; p.armL.y=18-15*beat; p.foreL.x=p.foreR.x=-58;
                    break;
                case CharacterPose.Comfort:
                    p.spine.x=28+6*c; p.thighL.x=-73; p.shinL=74; p.shinR=108; p.armR.x=-23+14*s; p.foreR.x=-22;
                    break;
                case CharacterPose.Walk:
                    Walk(b, t * 6, 0, out p);
                    break;
                case CharacterPose.Read:
                    p.armL.x = -40;
                    p.head.x = 19;
                    p.head.y = 8 * Mathf.Sin(t * 2);
                    p.armR.y = -24 - 16 * s;
                    p.foreR.x = -80 - 12 * c;
                    break;
                case CharacterPose.Write:
                    p.spine.x = 8;
                    p.head.x = 17;
                    p.armR.y = -20 + 8 * s;
                    p.foreR.x = -68 + 6 * Mathf.Sin(19 * t);
                    break;
                case CharacterPose.Phone:
                    p.armR.x = -48;
                    p.foreR.x = -91 + 4 * s;
                    p.armL.y = 25 + 7 * s;
                    p.foreL.x = -95 + 10 * beat;
                    p.head.x = 18;
                    break;
                case CharacterPose.Reach:
                    p.armR.x = -25 - 65 * reach;
                    p.foreR.x = -50 + 47 * reach;
                    p.spine.y = -14 * reach;
                    p.spine.x = 12 * reach;
                    break;
                case CharacterPose.Cook:
                    p.spine.x = 9;
                    p.armR.x = -47 + 9 * s;
                    p.armR.y = -16 + 14 * c;
                    p.foreR.x = -43 + 10 * s;
                    p.armL.x = -38;
                    p.foreL.x = -37;
                    break;
                case CharacterPose.Serve:
                    p.spine.x = 8 * reach;
                    p.armL.x = p.armR.x = -30 - 35 * reach;
                    p.foreL.x = p.foreR.x = -60 + 35 * reach;
                    break;
                case CharacterPose.Sweep:
                    p.spine.y = 28 * s;
                    p.spine.x = 10;
                    p.hipsPos.x = .065f * s;
                    p.armR.x = -32 + 19 * c;
                    p.foreR.x = -38;
                    p.armL.y = 32;
                    p.foreL.x = -82 + 13 * s;
                    break;
                case CharacterPose.Tidy:
                case CharacterPose.Play:
                    float bend = kind == CharacterPose.Play ? 58 : 28;
                    p.thighL.x = p.thighR.x = -bend * reach;
                    p.shinL = p.shinR = 1.8f * bend * reach;
                    p.spine.x = 12 + reach * 30;
                    p.spine.y = 23 * s;
                    p.foreR.x = -65 + 54 * reach;
                    p.foreL.x = -44 + 32 * reach;
                    break;
                case CharacterPose.Wash:
                    p.armL.x = -88 + 18 * s;
                    p.armR.x = -88 - 18 * s;
                    p.foreL.x = p.foreR.x = -118;
                    p.head.z = 9 * c;
                    break;
                case CharacterPose.Fold:
                    p.armL.y = 12 + 21 * s;
                    p.armR.y = -12 - 21 * s;
                    p.foreR.x = p.foreL.x = -62 + 19 * c;
                    break;
                case CharacterPose.Carry:
                    p.head.x = 5;
                    p.spine.y = 9 * s;
                    p.foreR.x = p.foreL.x = -68 + 5 * c;
                    break;
                case CharacterPose.Fix:
                    p.spine.x = 16;
                    p.foreR.x = -56 + 34 * beat;
                    p.armR.x = -38 + 14 * beat;
                    break;
                case CharacterPose.Clinic:
                    p.head.y = 18 * s;
                    p.armR.x = -58 + 12 * c;
                    p.foreR.x = -44 + 28 * s;
                    break;
                case CharacterPose.Look:
                    p.spine.y = 28 * Mathf.Sin(t * 2);
                    p.head.y = p.spine.y;
                    p.armR.x = -77;
                    p.foreR.x = -113;
                    p.head.x = -6;
                    break;
                case CharacterPose.Drink:
                    p.armR.x = -35 - 29 * reach;
                    p.foreR.x = -61 - 60 * reach;
                    p.head.x = 6 - 15 * reach;
                    break;
                case CharacterPose.Guitar:
                    p.armL.z = -37;
                    p.foreL.x = -91 + 8 * s;
                    p.armR.y = -32;
                    p.foreR.x = -51 + 15 * Mathf.Sin(t * 15);
                    p.head.x = 10 + 7 * beat;
                    break;
                case CharacterPose.Dance:
                    p.hipsPos.x = .1f * s;
                    p.hipsRot.y = 19 * c;
                    p.spine.z = 10 * s;
                    p.armL.z = -77 + 51 * s;
                    p.armR.z = 77 + 51 * s;
                    p.thighL.x = -30 * Mathf.Max(0,s);
                    p.thighR.x = -30 * Mathf.Max(0,-s);
                    p.shinL = -1.4f * p.thighL.x;
                    p.shinR = -1.4f * p.thighR.x;
                    break;
                case CharacterPose.Kick:
                    float swing = Mathf.Sin(3.141593f * t);
                    p.thighR.x = -50 * swing;
                    p.shinR = 42 * Mathf.Max(0, -swing);
                    p.spine.y = -22 * swing;
                    p.armL.z = -42;
                    p.armR.z = 36;
                    p.hipsPos.x = -.07f;
                    break;
                case CharacterPose.Volley:
                    float hit = Mathf.Pow(Mathf.Abs(Mathf.Cos(t * Mathf.PI / 1.55f)), 8);
                    p.armL.x = p.armR.x = -72 - 75 * hit;
                    p.foreL.x = p.foreR.x = -20;
                    p.head.x = -35;
                    p.lift = .13f * hit;
                    break;
                case CharacterPose.Bounce:
                    p.spine.x = 13;
                    p.armR.z = 19;
                    p.armR.y = 0;
                    p.foreR.x = -36 + 22 * c;
                    p.armR.x = -23 + 16 * c;
                    p.hipsPos.x = .046f * s;
                    break;
                case CharacterPose.Swim:
                    p.ground = 0;
                    p.rootRot.x = 90;
                    p.rootPos = new Vector3(0, .19f, -b.height * .5f);
                    p.armL.x = t * 260;
                    p.armR.x = p.armL.x + 180;
                    p.foreL.x = p.foreR.x = -16;
                    p.head.x = -48;
                    p.thighL.x = 13 * beat;
                    p.thighR.x = -13 * beat;
                    break;
                case CharacterPose.Stretch:
                    p.spine.z = 33 * Mathf.Sin(2*t);
                    p.armL.z = -148;
                    p.armR.z = 148;
                    p.foreL.x = p.foreR.x = -8;
                    break;
                case CharacterPose.Exercise:
                    p.armL.z = -15 - 142 * reach;
                    p.armR.z = -p.armL.z;
                    p.foreL.x = p.foreR.x = -9;
                    p.thighL.z = -23 * reach;
                    p.thighR.z = 23 * reach;
                    p.lift = .11f * Mathf.Abs(s);
                    break;
                case CharacterPose.Drive:
                    Seat(b,t,seed,ref p);
                    p.armL.x = -55 + 12 * s;
                    p.armR.x = -55 - 12 * s;
                    p.foreL.x = p.foreR.x = -38;
                    p.head.y = 18 * s;
                    break;
                case CharacterPose.Teach:
                    p.armR.x = -82 + 24 * s;
                    p.armR.z = 29 + 16 * c;
                    p.foreR.x = -29;
                    p.spine.y = 24 * s;
                    p.head.x = -5;
                    break;
            }
        }

        /// <summary>Posture of old age layered on any pose: a stooped back with the head lifted, soft knees.</summary>
        public static void ApplyPosture(BodySpec b, float stoop, ref CharPoseData p)
        {
            float upright = p.rootRot.x < -45f ? 0f : 1f;       // not while lying down
            float st = (b.stoop + stoop) * upright;
            p.spine.x += st;
            p.head.x -= st * 0.6f;
            p.armL.x -= st * 0.8f; p.armR.x -= st * 0.8f;
            float kb = b.kneeBend * upright * p.ground;
            p.thighL.x -= kb; p.thighR.x -= kb;
            p.shinL += kb * 2f; p.shinR += kb * 2f;
            p.footL.x -= kb; p.footR.x -= kb;
            p.thighL.z -= b.bowLegs * upright; p.thighR.z += b.bowLegs * upright;
        }

        static float Lowest(BodySpec b, float thighX, float shin, float footX, float roll, float jointY)
        {
            float t = thighX * Mathf.Deg2Rad, s = (thighX + shin) * Mathf.Deg2Rad, f = (thighX + shin + footX) * Mathf.Deg2Rad;
            float c = Mathf.Cos(roll * Mathf.Deg2Rad);
            float ankle = -(b.thighLen * Mathf.Cos(t) + b.shinLen * Mathf.Cos(s)) * c;
            float sole = -b.ankleH * Mathf.Cos(f);
            float heel = sole + 0.27f * b.footLen * Mathf.Sin(f), toe = sole - 0.68f * b.footLen * Mathf.Sin(f);
            return jointY + ankle + Mathf.Min(heel, toe);
        }

        /// <summary>
        /// Plants the feet: tilts the legs so the feet stay under the body when the hips shift or roll, and solves the hip
        /// height that puts the lowest heel or toe exactly on the floor (this is what makes the body rise and fall while
        /// walking). <paramref name="ankles"/> is false when the shoe is rigid with the shin (cheap level of detail).
        /// </summary>
        public static void Ground(BodySpec b, bool ankles, ref CharPoseData p)
        {
            if (p.ground <= 0.001f) { p.hipsPos.y += p.lift; return; }
            float roll = p.hipsRot.z;
            float legRoll = -Mathf.Asin(Mathf.Clamp(p.hipsPos.x / b.LegLen, -0.3f, 0.3f)) * Mathf.Rad2Deg;
            float comp = (legRoll - roll) * p.ground;
            p.thighL.z += comp; p.thighR.z += comp;
            p.footL.z -= legRoll * p.ground; p.footR.z -= legRoll * p.ground;
            float drop = b.hipHalf * Mathf.Sin(roll * Mathf.Deg2Rad);
            float lowL = Lowest(b, p.thighL.x + p.hipsRot.x, p.shinL, ankles ? p.footL.x : 0f, legRoll, -drop);
            float lowR = Lowest(b, p.thighR.x + p.hipsRot.x, p.shinR, ankles ? p.footR.x : 0f, legRoll, drop);
            float planted = -Mathf.Min(lowL, lowR) - b.hipY;
            p.hipsPos.y = Mathf.Lerp(p.hipsPos.y, planted, p.ground) + p.lift;
        }
    }
}
