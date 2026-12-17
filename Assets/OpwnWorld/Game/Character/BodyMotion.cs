using UnityEngine;

namespace OpwnWorld.Game
{
    // Lead with the pelvis, then the ribs. Keep the eyes steadier than the shoulders.
    internal static class BodyMotion
    {
        public static void Apply(CharacterPose pose,ref CharPoseData p,float time,float clock,
            float seed,BodySpec b)
        {
            float tempo,shift,twist,lean;
            bool seated=false;
            switch(pose)
            {
                case CharacterPose.Sleep:
                    p.spine.y+=1.3f*p.breath;
                    p.hipsRot.y+=.8f*Mathf.Sin(clock*1.18f+seed);
                    p.foreR.x-=2*p.breath;
                    return;
                case CharacterPose.Stand: case CharacterPose.Look: case CharacterPose.SadSlump:
                    tempo=1.08f; shift=.021f; twist=4; lean=2; break;
                case CharacterPose.Sit: case CharacterPose.Drive: case CharacterPose.WorkAtDesk:
                case CharacterPose.Eat: case CharacterPose.Cycle:
                    seated=true; tempo=pose==CharacterPose.Cycle?4:1.75f; shift=.009f; twist=5; lean=3; break;
                case CharacterPose.Walk: case CharacterPose.Run:
                    tempo=pose==CharacterPose.Run?10:6;
                    shift=.003f; twist=3; lean=1; break;
                case CharacterPose.Talk: case CharacterPose.Wave: case CharacterPose.Teach:
                case CharacterPose.Report: case CharacterPose.Direct: case CharacterPose.Petition:
                case CharacterPose.Shake: case CharacterPose.Clap: case CharacterPose.Hug:
                    tempo=2.6f; shift=.025f; twist=8; lean=4; break;
                case CharacterPose.Propose: case CharacterPose.Comfort: case CharacterPose.Play:
                    tempo=1.95f; shift=.012f; twist=6; lean=5; break;
                case CharacterPose.Read: case CharacterPose.Write: case CharacterPose.Phone:
                case CharacterPose.Photograph: case CharacterPose.Inspect: case CharacterPose.Clinic:
                case CharacterPose.TestTube: case CharacterPose.Examine: case CharacterPose.Trim:
                case CharacterPose.Brush:
                    tempo=1.8f; shift=.015f; twist=4; lean=2; break;
                case CharacterPose.Cook: case CharacterPose.Wash: case CharacterPose.Adjust:
                case CharacterPose.Scan: case CharacterPose.Measure: case CharacterPose.Pour: case CharacterPose.Water:
                case CharacterPose.Sow: case CharacterPose.Feed: case CharacterPose.Curd: case CharacterPose.Reap: case CharacterPose.Bag: case CharacterPose.Haul:
                case CharacterPose.Fold: case CharacterPose.Drink: case CharacterPose.Serve:
                    tempo=4; shift=.017f; twist=6; lean=3; break;
                case CharacterPose.Tidy: case CharacterPose.Reach: case CharacterPose.Sweep:
                case CharacterPose.Fix: case CharacterPose.Roller: case CharacterPose.Prune:
                case CharacterPose.Knead: case CharacterPose.Stamp:
                    tempo=4; shift=.024f; twist=9; lean=5; break;
                case CharacterPose.Cradle: case CharacterPose.Carry:
                    tempo=2; shift=.029f; twist=4; lean=2; break;
                case CharacterPose.Swim:
                    p.hipsRot.z+=9*Mathf.Sin(time*5);
                    p.spine.z-=16*Mathf.Sin(time*5-.4f);
                    p.head.z+=8*Mathf.Sin(time*5-.76f);
                    return;
                case CharacterPose.Piano: tempo=4; shift=.013f; twist=6; lean=3; break;
                case CharacterPose.Drums: tempo=8; shift=.016f; twist=9; lean=4; break;
                case CharacterPose.Sing: case CharacterPose.Guitar: case CharacterPose.Dance: case CharacterPose.Celebrate:
                    tempo=4; shift=.029f; twist=13; lean=5; break;
                case CharacterPose.Fish: case CharacterPose.Ski: case CharacterPose.Hockey:
                case CharacterPose.Sled: case CharacterPose.Ride: case CharacterPose.Surf: case CharacterPose.Snowshoe: case CharacterPose.Refuel: case CharacterPose.Stitch: case CharacterPose.Paint: case CharacterPose.FreeThrow:
                case CharacterPose.Exercise: case CharacterPose.Stretch:
                    tempo=2; shift=.017f; twist=7; lean=4; break;
                case CharacterPose.Bounce: case CharacterPose.Volley: case CharacterPose.Ready:
                case CharacterPose.Pass:
                    tempo=4; shift=.024f; twist=10; lean=6; break;
                case CharacterPose.Strike: case CharacterPose.Kick: case CharacterPose.Dive:
                case CharacterPose.Spike: case CharacterPose.Block: case CharacterPose.Shot:
                    // Follow the contact pose instead of adding an unrelated oscillation in the air.
                    p.hipsRot.y-=.19f*p.spine.y;
                    p.spine.z+=.075f*(p.armL.x-p.armR.x);
                    p.head.z-=.28f*p.spine.z;
                    return;
                default: throw new System.ArgumentOutOfRangeException(nameof(pose));
            }
            float t=time*tempo;
            float effort=Mathf.Sin(t+.42f);
            float balance=.67f*effort+.33f*Mathf.Sin(clock*1.33f+seed);
            float yaw=twist*(.7f*Mathf.Sin(t-.15f)+.3f*Mathf.Sin(clock*1.6f+seed));
            float scale=b.height/1.8f;
            p.hipsPos.x+=scale*shift*balance;
            p.hipsRot.z-=balance*shift*68;
            p.hipsRot.y-=yaw*.44f;
            p.spine.y+=yaw;
            p.spine.x+=lean*(.54f*Mathf.Sin(t-.52f)+.46f*p.breath);
            p.spine.z+=shift*96*balance;
            p.head.y-=.45f*yaw;
            p.head.x-=.41f*lean*Mathf.Sin(t-.76f);
            p.head.z-=shift*30*balance;
            if(!seated && p.ground>.9f && shift>=.015f)
            {
                float flex=shift*98;
                float l=flex*(1+balance),r=flex*(1-balance);
                p.thighL.x-=l; p.shinL+=2*l; p.footL.x-=l;
                p.thighR.x-=r; p.shinR+=2*r; p.footR.x-=r;
            }
        }
    }
}
