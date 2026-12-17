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

        // Thigh, knee flexion and shoe pitch in world space. The support period is
        // shorter in a run, leaving a flight interval before the opposite foot lands.
        static readonly Vector3[] steps = {
            new Vector3(-25,9,-12), new Vector3(-20,20,0), new Vector3(-6,12,0),
            new Vector3(7,7,3), new Vector3(14,17,22), new Vector3(-4,49,37),
            new Vector3(-29,59,13), new Vector3(-33,33,-5)
        };
        static readonly Vector3[] strides = {
            new Vector3(-35,29,-6), new Vector3(-22,46,1), new Vector3(6,28,17),
            new Vector3(21,39,53), new Vector3(3,88,71), new Vector3(-40,112,40),
            new Vector3(-63,87,7), new Vector3(-52,39,-10)
        };

        static Vector3 Sample(Vector3[] keys,float u)
        {
            int i=Mathf.FloorToInt(u);
            float f=u-i;
            Vector3 a=keys[(i+7)&7], b=keys[i&7], c=keys[(i+1)&7], d=keys[(i+2)&7];
            return b+.5f*f*((c-a)+f*((2*a-5*b+4*c-d)+f*(3*(b-c)+d-a)));
        }

        static void Leg(float u, float run,float stride, out float thigh,out float knee,out float ankle)
        {
            var v=Vector3.Lerp(Sample(steps,u),Sample(strides,u),run);
            thigh=v.x*stride;
            knee=v.y*Mathf.Lerp(1,stride,.5f);
            ankle=v.z-thigh-knee;
        }

        public static float CycleLength(BodySpec b,float run) =>
            b.LegLen*b.stride*Mathf.Lerp(1.49f,3.18f,run);

        public static float StepScale(BodySpec body,float speed) =>
            Mathf.Clamp(speed/(CycleLength(body,0)*.87f),.34f,1f);

        public static void Walk(BodySpec b, float phase, float run, out CharPoseData p,float reach=1)
        {
            p=default;
            p.ground=1;
            float u=phase*(4f/Mathf.PI);
            Leg(u,run,b.stride*reach,out p.thighL.x,out p.shinL,out p.footL.x);
            Leg(u+4,run,b.stride*reach,out p.thighR.x,out p.shinR,out p.footR.x);
            float lead=Mathf.Cos(phase+.18f), support=Mathf.Sin(phase+.16f);
            float scale=b.height/1.8f;
            float loading=Mathf.Sin(2*phase);
            p.lift=.085f*scale*run*Sq(Mathf.Max(0,-loading));
            p.hipsRot.y=lead*(7+4*run)*b.stride;
            p.hipsRot.z=-2.3f*support;
            p.hipsPos.x=-scale*(.031f-.013f*run)*support;
            p.spine.y=-(14+10*run)*Mathf.Cos(phase-.1f)*b.stride;
            p.spine.z=3.8f*support;
            p.spine.x=4+10*run+2*loading;
            p.head.y=(7+4*run)*Mathf.Cos(phase-.21f);
            p.head.x=-3-8*run-1.6f*Mathf.Sin(2*phase-.45f);
            p.head.z=-1.3f*support;

            float swing=Mathf.Cos(phase-.14f);
            float arm=Mathf.Lerp(23,43,run)*b.armSwing*swing;
            float elbow=Mathf.Lerp(26,84,run), lag=Mathf.Cos(phase-.53f);
            float back=3+6*run;
            p.armL=new Vector3(back+arm,run*9,-7-run*(6+5*swing));
            p.armR=new Vector3(back-arm,-run*9,7+run*(6-5*swing));
            p.foreL.x=-elbow+(17+4*run)*lag;
            p.foreR.x=-elbow-(17+4*run)*lag;
            if(reach<1)
            {
                p.hipsRot*=reach;
                p.hipsPos.x*=reach;
                p.spine.y*=reach; p.spine.z*=reach;
                p.head.y*=reach; p.head.z*=reach;
                p.armL.x*=reach; p.armR.x*=reach;
                p.foreL.x*=reach; p.foreR.x*=reach;
                p.shinL*=reach; p.shinR*=reach;
                p.footL.x*=reach; p.footR.x*=reach;
            }
            p.breath=.35f*loading;
        }

        static float Rise(float t,float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));

        // Compression, swing, contact and follow-through have different timing.
        static void Strike(float u, ref CharPoseData p)
        {
            float load=Rise(u,0,.31f)-Rise(u,.32f,.52f);
            float whip=Rise(u,.32f,.59f)-Rise(u,.63f,1);
            float fold=Rise(u,.04f,.35f)-Rise(u,.37f,.525f);
            float recover=Rise(u,.61f,.76f)-Rise(u,.76f,1);
            float brace=Rise(u,0,.31f)-Rise(u,.52f,.94f);
            p.thighL.x=-6-14*brace;
            p.shinL=12+28*brace;
            p.footL.x=-p.thighL.x-p.shinL;
            p.thighR.x=-8+27*load-61*whip;
            p.shinR=16+76*fold-11*whip+29*recover;
            p.footR.x=12+17*fold+28*whip;
            p.hipsPos.x=-.094f*brace;
            p.hipsRot.y=21*load-26*whip;
            p.spine.y=-38*load+41*whip;
            p.spine.x=10+12*load-7*whip;
            p.spine.z=12*brace;
            p.head=new Vector3(13-18*whip,15*load-11*whip,-8*brace);
            p.armL=new Vector3(-13-31*load+48*whip,8,-17-47*brace);
            p.armR=new Vector3(12+41*load-48*whip,-10,16+22*whip);
            p.foreL.x=-23-17*load;
            p.foreR.x=-26-20*whip;
        }

        static void Jump(CharacterPose kind,float u,ref CharPoseData p)
        {
            bool shot=kind==CharacterPose.Shot, spike=kind==CharacterPose.Spike;
            float crouch=Rise(u,0,.2f)-Rise(u,.2f,.38f);
            float land=Rise(u,.66f,.81f)-Rise(u,.81f,1);
            float bend=crouch+.79f*land;
            float flight=Mathf.Clamp01((u-.305f)/.41f);
            float air=4*flight*(1-flight);
            float up=Rise(u,.16f,.49f)-Rise(u,.64f,1);
            float swing=Rise(u,.36f,.57f)-Rise(u,.61f,.9f);
            p.lift=(spike?.62f:shot?.31f:.5f)*air;
            p.thighL.x=-9-42*bend+6*air;
            p.thighR.x=p.thighL.x-6*air;
            p.shinL=18+80*bend+16*air;
            p.shinR=p.shinL+(spike?26:6)*air;
            p.footL.x=-(p.thighL.x+p.shinL)+22*air;
            p.footR.x=-(p.thighR.x+p.shinR)+28*air;
            p.spine.x=9+28*bend-12*up+(spike?19*swing:0);
            p.spine.y=spike?36*up-60*swing:6*bend;
            p.head.x=-18-18*bend+9*land;
            p.armL.x=-38+(shot?0:64)*crouch-(shot?93:131)*up+(spike?112*swing:0);
            p.armR.x=-39+(shot?0:58)*crouch-132*up+(spike?60*swing:shot?22*swing:0);
            p.armL.z=-12; p.armR.z=11;
            p.foreL.x=-9-(shot?88:31)*(1-up);
            p.foreR.x=-8-(shot?94:spike?86:26)*(1-Rise(u,.34f,.5f));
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
                    p.armR = new Vector3(-17f, 0f, 82f + 6f * w);
                    p.foreR = new Vector3(-12f, 0f, 84f + 20f * w);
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
            if (UsesWeightShift(kind)) ShiftWeight(kind,b,t,seed,ref p);
        }

        static bool UsesWeightShift(CharacterPose kind)
        {
            switch(kind)
            {
                case CharacterPose.Scan: case CharacterPose.Photograph: case CharacterPose.Prune:
                case CharacterPose.Roller: case CharacterPose.Trim: case CharacterPose.Pour: case CharacterPose.Water:
                case CharacterPose.Sow: case CharacterPose.Feed: case CharacterPose.Curd: case CharacterPose.Reap: case CharacterPose.Bag: case CharacterPose.Haul:
                case CharacterPose.Report: case CharacterPose.Examine: case CharacterPose.Adjust:
                case CharacterPose.Measure: case CharacterPose.Direct: case CharacterPose.Inspect:
                case CharacterPose.Knead: case CharacterPose.Stamp: case CharacterPose.TestTube:
                case CharacterPose.Brush: case CharacterPose.Cook: case CharacterPose.Sweep:
                case CharacterPose.Tidy: case CharacterPose.Wash: case CharacterPose.Fold:
                case CharacterPose.Fix: case CharacterPose.Reach: case CharacterPose.Teach:
                case CharacterPose.Clinic: case CharacterPose.Talk: case CharacterPose.Wave:
                case CharacterPose.Shake: case CharacterPose.Petition: case CharacterPose.Clap:
                case CharacterPose.Phone: case CharacterPose.Serve: return true;
                default: return false;
            }
        }

        static void ShiftWeight(CharacterPose kind,BodySpec b,float t,float seed,ref CharPoseData p)
        {
            bool force=kind==CharacterPose.Fix || kind==CharacterPose.Knead || kind==CharacterPose.Stamp;
            bool fine=kind==CharacterPose.Photograph || kind==CharacterPose.TestTube ||
                      kind==CharacterPose.Brush || kind==CharacterPose.Phone;
            float amount=fine?.36f:force?1.2f:1;
            float angle=t*(force?8:4);
            float lean=.62f*Mathf.Sin(2*t+seed)+.38f*Mathf.Sin(angle+.48f);
            float effort=.5f+.5f*Mathf.Sin(angle-.25f);
            float twist=amount*Mathf.Sin(angle+.35f);
            p.hipsPos.x+=.056f*amount*lean*b.height/1.8f;
            p.hipsRot.y+=5*twist;
            p.hipsRot.z-=2*amount*lean;
            p.spine.y+=7*amount*Mathf.Sin(angle-.08f);
            p.spine.z+=5*amount*lean;
            p.spine.x+=amount*(force?10:5)*effort;
            p.head.y-=7*amount*Mathf.Sin(angle-.45f);
            p.head.z-=2*amount*lean;
            p.head.x-=3*amount*Mathf.Sin(angle-.62f);
            float bend=amount*(4+(force?12:6)*effort);
            float left=bend*(1+.66f*lean),right=bend*(1-.66f*lean);
            p.thighL.x-=left; p.shinL+=2*left; p.footL.x-=left;
            p.thighR.x-=right; p.shinR+=2*right; p.footR.x-=right;
            p.armL.x+=8*amount*Mathf.Sin(angle-.46f);
            p.foreL.x-=11*amount*Mathf.Sin(angle-.76f);
            p.armR.z+=3*twist;
            p.foreR.z+=4*amount*Mathf.Sin(angle-.5f);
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
                    float weight=Mathf.Sin(t*4.4f+seed);
                    p.hipsPos.x=.074f*weight;
                    p.thighL.x=-31+9*weight; p.thighR.x=-31-9*weight;
                    p.shinL=-2*p.thighL.x; p.shinR=-2*p.thighR.x;
                    p.footL.x=p.thighL.x; p.footR.x=p.thighR.x;
                    p.thighL.z=-9; p.thighR.z=9;
                    p.spine.x=21+4*c; p.spine.y=12*weight; p.head.x=-16;
                    p.armR.z=24+8*s; p.armL.z=-24+8*s;
                    p.foreR.x=-45+13*c; p.foreL.x=-45-13*c;
                    break;
                case CharacterPose.Strike:
                    Strike(Mathf.Repeat(t*2/Mathf.PI,1),ref p);
                    break;
                case CharacterPose.Dive:
                    p.rootRot.z=65*reach; p.lift=.33f*reach; p.armR.x=p.armL.x=-132-30*reach; p.foreR.x=p.foreL.x=-49+43*reach;
                    break;
                case CharacterPose.Spike:
                case CharacterPose.Block:
                case CharacterPose.Shot:
                    Jump(kind,Mathf.Repeat(t*2/Mathf.PI,1),ref p);
                    break;
                case CharacterPose.Pass:
                    float dip=.5f+.5f*Mathf.Cos(4*t);
                    p.thighL.x=p.thighR.x=-19-24*dip;
                    p.shinL=p.shinR=38+48*dip;
                    p.footL.x=p.footR.x=-19-24*dip;
                    p.thighL.z=-12; p.thighR.z=12;
                    p.spine.x=14+11*dip; p.head.x=-22;
                    // Bring the forearms together before impact, then fold back to ready.
                    float platform=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.92f,1-dip));
                    p.armL.x=p.armR.x=-36-62*platform;
                    p.armL.z=-6+19*platform; p.armR.z=-p.armL.z;
                    p.foreL.x=p.foreR.x=-63+57*platform;
                    break;
                case CharacterPose.Scan:
                    p.armR.x=-42-18*reach;
                    p.armR.y=25*s-12;
                    p.foreR.x=-59+31*reach;
                    p.armL.x=-30-11*s;
                    p.foreL.x=-47+9*c;
                    p.head.y=19*Mathf.Sin(4*t+.5f);
                    break;
                case CharacterPose.Photograph:
                    p.armR.x=-47-9*reach; p.armL.x=-57; p.foreR.x=p.foreL.x=-107; p.spine.y=24*Mathf.Sin(t*1.5f);
                    break;
                case CharacterPose.Prune:
                    p.spine.x=34+18*s; p.armR.x=-26-18*beat; p.armR.y=26*c; p.foreR.x=-40+26*Mathf.Sin(8*t-.35f);
                    break;
                case CharacterPose.Roller:
                    p.armR.x=-67+50*s; p.foreR.x=-44-27*Mathf.Sin(4*t-.46f); p.head.x=17*s;
                    break;
                case CharacterPose.Trim:
                    p.armR.x=-75+8*s; p.armR.y=18*c; p.foreR.x=-47+9*beat; p.armL.x=-68;
                    break;
                case CharacterPose.Sow: case CharacterPose.Feed: case CharacterPose.Curd:
                case CharacterPose.Reap: case CharacterPose.Bag: case CharacterPose.Haul:
                    float work=.5f-.5f*Mathf.Cos(3.2f*t);
                    bool cutting=kind==CharacterPose.Reap, lifting=kind==CharacterPose.Haul;
                    p.spine.x=(cutting?23:9)+(cutting?19:lifting?14:8)*work;
                    p.spine.y=(cutting?19:lifting?5:11)*Mathf.Sin(3.2f*t);
                    p.head.x=12+6*work;
                    p.armR.x=-32-15*work; p.foreR.x=-63+20*work;
                    p.armL.x=lifting?p.armR.x:-20+9*work;
                    p.foreL.x=lifting?p.foreR.x:-42-16*work;
                    break;
                case CharacterPose.Water:
                    float pourBend=.5f-.5f*Mathf.Cos(2.6f*t);
                    p.spine.x=10+12*pourBend; p.head.x=17; p.head.y=9*s;
                    p.armR.x=-35-12*pourBend; p.foreR.x=-36+8*pourBend;
                    p.armL.x=12+9*pourBend; p.foreL.x=-24-8*pourBend;
                    break;
                case CharacterPose.Pour:
                    p.armR.x=-56; p.foreR.x=-32; p.foreR.z=76*reach; p.armR.y=-24; p.armL.x=-26;
                    break;
                case CharacterPose.Report:
                    p.armR.x=-29+5*s; p.foreR.x=-119-8*s; p.armL.x=-35+22*s; p.foreL.x=-55-29*Mathf.Sin(4*t-.5f); p.head.y=17*c;
                    break;
                case CharacterPose.Examine:
                    p.spine.x=19+6*c; p.armR.x=-43+18*s; p.foreR.x=-32-21*Mathf.Sin(4*t-.4f); p.armL.x=-38; p.head.y=12*s;
                    break;
                case CharacterPose.Adjust:
                    p.armR.x=-53+9*c; p.foreR.x=-36-16*c; p.foreR.y=60*s; p.armL.x=-63; p.foreL.x=-28;
                    break;
                case CharacterPose.Measure:
                    p.spine.x=17; p.armR.z=14+36*reach; p.armL.z=-14-36*reach; p.foreR.x=p.foreL.x=-80+46*reach; p.head.y=27*s;
                    break;
                case CharacterPose.Direct:
                    p.armR.z=84; p.foreR.x=-17-55*reach; p.armL.z=-30; p.head.y=43*s;
                    break;
                case CharacterPose.Inspect:
                    p.head.y=48*s; p.head.x=8*c; p.armR.x=-52+7*c; p.foreR.x=-96-14*c; p.armL.x=8; p.foreL.x=-16-7*s;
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
                    p.armR.x=-26+4*s; p.foreR.x=-124-8*s; p.armR.y=-17+15*beat; p.head.x=6*s;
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
                    p.armR.x=-59+22*s; p.foreR.x=-42-30*Mathf.Sin(4*t-.45f);
                    p.armR.y=20*c; p.armL.x=-34; p.head.y=22*c;
                    break;
                case CharacterPose.Hug:
                    p.armL.x=p.armR.x=-72; p.armL.z=-34+17*s; p.armR.z=34-17*s; p.foreR.x=p.foreL.x=-44-28*s; p.head.z=15;
                    break;
                case CharacterPose.Clap:
                    p.armR.x=p.armL.x=-47; p.armR.y=-18+15*beat; p.armL.y=18-15*beat; p.foreL.x=p.foreR.x=-58;
                    break;
                case CharacterPose.Comfort:
                    p.spine.x=28+6*c; p.thighL.x=-73; p.shinL=74; p.shinR=108; p.armR.x=-22+10*s; p.foreR.x=-43-19*s; p.foreL.x=-64+9*c;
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
                    p.foreL.x = -111-16*s; p.foreR.x = -111+16*s;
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
                    p.armR.x = -71+8*s;
                    p.foreR.x = -105-17*s; p.foreL.x=-24+9*c;
                    p.head.x = -6;
                    break;
                case CharacterPose.Drink:
                    p.armR.x = -35 - 29 * reach;
                    p.foreR.x = -61 - 60 * reach;
                    p.head.x = 6 - 15 * reach;
                    break;
                case CharacterPose.Sing:
                    p.armR.x=-61; p.foreR.x=-103;
                    p.armL.x=-29-16*c; p.armL.z=-24-14*s; p.foreL.x=-45+22*c;
                    p.head.x=-5+4*s; p.hipsPos.x=.042f*c; p.spine.y=7*s;
                    break;
                case CharacterPose.Piano:
                    p.armL.x=p.armR.x=-33; p.foreL.x=p.foreR.x=-47;
                    p.head.x=19+3*beat; p.head.y=10*s; p.spine.x=7+2*c;
                    break;
                case CharacterPose.Drums:
                    p.armL.x=-36+9*beat; p.armR.x=-36-9*beat;
                    p.foreL.x=-48+20*beat; p.foreR.x=-48-20*beat;
                    p.head.x=13+6*beat; p.spine.y=6*s; p.footR.x=9*beat;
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
                    float groove=Mathf.Sin(4*t-.58f);
                    p.foreL.x=-64-38*groove; p.foreR.x=-64+38*groove;
                    p.armL.x=-17+13*groove; p.armR.x=-17-13*groove;
                    p.thighL.x = -30 * Mathf.Max(0,s);
                    p.thighR.x = -30 * Mathf.Max(0,-s);
                    p.shinL = -1.4f * p.thighL.x;
                    p.shinR = -1.4f * p.thighR.x;
                    break;
                case CharacterPose.Kick:
                    Strike(Mathf.Repeat(t*.5f,1),ref p);
                    break;
                case CharacterPose.Volley:
                    float hit = Mathf.Pow(Mathf.Abs(Mathf.Cos(t * Mathf.PI / 1.55f)), 8);
                    p.armL.x = p.armR.x = -72 - 75 * hit;
                    p.foreL.x = p.foreR.x = -59+43*hit;
                    p.head.x = -35;
                    p.lift = .13f * hit;
                    break;
                case CharacterPose.Bounce:
                    p.spine.x = 13;
                    p.armR.z = 19;
                    p.armR.y = 0;
                    p.foreR.x = -36 + 22 * c;
                    p.armR.x = -23 + 16 * c;
                    p.armL.z=-35-13*s; p.foreL.x=-52-17*Mathf.Sin(4*t-.52f);
                    p.hipsPos.x = .046f * s;
                    break;
                case CharacterPose.Swim:
                    p.ground = 0;
                    p.rootRot.x = 90;
                    p.rootPos = new Vector3(0, .19f, -b.height * .5f);
                    p.armL.x = t * 260;
                    p.armR.x = p.armL.x + 180;
                    float pull=Mathf.Sin(p.armL.x*Mathf.Deg2Rad-.6f);
                    p.foreL.x=-12-66*Mathf.Max(0,pull);
                    p.foreR.x=-12-66*Mathf.Max(0,-pull);
                    p.head.x = -48;
                    p.thighL.x = 13 * beat;
                    p.thighR.x = -13 * beat;
                    break;
                case CharacterPose.Fish:
                    p.spine.x=7+4*Mathf.Sin(t*2);
                    p.head.x=-6+7*Mathf.Cos(t*2);
                    p.thighL.z=-8; p.thighR.z=8;
                    break;
                case CharacterPose.Ski: case CharacterPose.Hockey:
                    bool ski=kind==CharacterPose.Ski;
                    float flex=17+5*Mathf.Cos(4*t);
                    p.thighL.x=p.thighR.x=-flex;
                    p.shinL=p.shinR=2*flex;
                    p.footL.x=p.footR.x=-flex;
                    p.thighL.z=ski?-4:-15; p.thighR.z=-p.thighL.z;
                    p.spine.x=flex+(ski?0:8);
                    p.spine.y=(ski?7:16)*Mathf.Sin(4*t);
                    p.head.x=-flex*.65f;
                    break;
                case CharacterPose.Sled:
                    Seat(b,t,seed,ref p);
                    p.hipsPos.y=.333f*b.height/1.8f-b.hipY;
                    p.thighL.x=p.thighR.x=-109+4*c;
                    p.shinL=p.shinR=81+6*c;
                    p.spine.x=12+7*c; p.spine.z=9*s; p.head.y=11*s;
                    break;
                case CharacterPose.Ride:
                    p.ground=0;
                    p.hipsPos.y=b.height*(.772f+.017f*beat)-b.hipY;
                    p.thighL=new Vector3(-42+5*c,0,-30); p.thighR=new Vector3(-42+5*c,0,30);
                    p.shinL=p.shinR=69+7*s; p.footL.x=p.footR.x=-22;
                    p.spine.x=13+6*beat; p.head.x=-6+3*s;
                    break;
                case CharacterPose.Surf:
                    p.thighL=new Vector3(-34-6*s,-14,-13);
                    p.thighR=new Vector3(-34-6*s,14,13);
                    p.shinL=p.shinR=68+12*s;
                    p.footL.x=p.footR.x=-34-6*s;
                    p.lift=.081f*b.height/1.8f;
                    p.spine.z=13*s; p.spine.y=32+13*c;p.head.y=-39;
                    p.armL.z=-84+22*c;p.armR.z=83+18*s;
                    p.foreL.x=-39+22*s;p.foreR.x=-32+22*c;
                    break;
                case CharacterPose.Snowshoe:
                    Walk(b,t*4.8f,.68f,out p); p.lift+=.05f*b.height/1.8f;
                    p.spine.x+=10; p.thighL.z-=6;p.thighR.z+=6;
                    break;
                case CharacterPose.Refuel: case CharacterPose.Paint: case CharacterPose.Stitch:
                    p.spine.x=kind==CharacterPose.Stitch?18+4*s:8+6*c;
                    p.head.x=kind==CharacterPose.Paint?3:21;
                    p.spine.y=8*s; p.foreL.x=-43+18*c;
                    p.armR.x=-38+14*s; p.foreR.x=-59-17*c;
                    break;
                case CharacterPose.FreeThrow:
                    Jump(CharacterPose.Shot,Mathf.Repeat(t*2/Mathf.PI,1),ref p);
                    break;
                case CharacterPose.Stretch:
                    p.spine.z = 33 * Mathf.Sin(2*t);
                    p.armL.z = -148;
                    p.armR.z = 148;
                    p.foreL.x=-17+12*Mathf.Sin(2*t); p.foreR.x=-17-12*Mathf.Sin(2*t);
                    break;
                case CharacterPose.Exercise:
                    p.armL.z = -15 - 142 * reach;
                    p.armR.z = -p.armL.z;
                    p.foreL.x = p.foreR.x = -8-22*s*s;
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
                    p.armR.x = -61 + 30 * s;
                    p.armR.z = 29 + 16 * c;
                    p.foreR.x = -46-34*Mathf.Sin(4*t-.5f);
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
        /// walking). All current mesh detail levels bind the shoe to its own joint.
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
