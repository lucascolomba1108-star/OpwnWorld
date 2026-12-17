using UnityEngine;

namespace OpwnWorld.Game
{
    // Wrist space: fingers point down, thumb toward +Z. Mirror flexion at the left hand.
    internal sealed class HandRig
    {
        readonly int side;
        readonly Transform arm,fore;
        readonly Transform[] joints=new Transform[10];
        public readonly Transform Wrist;
        Quaternion relaxed=Quaternion.identity;
        static readonly string[] Names={"Index","Middle","Ring","Little","Thumb"};

        public HandRig(Transform[] bones,int side)
        {
            this.side=side;
            int start=side<0?CharBody.WristL:CharBody.WristR;
            string suffix=side<0?"L":"R";
            arm=bones[side<0?CharBody.ArmL:CharBody.ArmR];
            fore=bones[side<0?CharBody.ForeL:CharBody.ForeR];
            Wrist=bones[start]=Prims.Empty(fore,"Wrist"+suffix,Vector3.zero).transform;
            for(int f=0;f<5;f++)
            {
                int i=f*2;
                joints[i]=bones[start+1+i]=Prims.Empty(Wrist,Names[f]+suffix,Vector3.zero).transform;
                joints[i+1]=bones[start+2+i]=Prims.Empty(joints[i],Names[f]+"End"+suffix,Vector3.zero).transform;
            }
        }

        public void Fit(BodySpec b)
        {
            Wrist.localPosition=Vector3.down*b.foreArm;
            for(int f=0;f<5;f++)
            {
                joints[2*f].localPosition=CharBody.Knuckle(b,side,f);
                joints[2*f+1].localPosition=CharBody.Phalanx(b,side,f);
            }
        }

        public void Animate(CharacterPose pose,float t,float dt,float walk,bool bag)
        {
            float smooth=1-Mathf.Exp(-dt*17);
            float wave=Mathf.Sin(t*4+.35f*side), slow=Mathf.Sin(t*2.1f+side);
            bool right=side>0;
            float grip=.46f+.045f*slow, spread=3, pitch=5*wave, roll=-6+5*slow, twist=5*slow;
            bool point=false, pinch=false, fist=false, handle=false;
            float beat=Mathf.Sin(8*t), reach=.5f-.5f*Mathf.Cos(4*t);
            float thumb=0, cascade=0;
            switch(pose)
            {
                case CharacterPose.Sleep: case CharacterPose.Sit: case CharacterPose.SadSlump:
                    grip=.33f+.03f*slow; roll=-13+2*slow; pitch=2*slow; break;
                case CharacterPose.Run:
                    fist=true; grip=.83f+.055f*wave; spread=0; pitch=4*wave; break;
                case CharacterPose.Kick: case CharacterPose.Exercise: case CharacterPose.Strike:
                    grip=.65f+.05f*wave; pitch=4*wave; break;
                case CharacterPose.Phone:
                    grip=right?.52f:.68f; point=!right; spread=1; break;
                case CharacterPose.WorkAtDesk: grip=.36f; roll=-7; twist=-67; break;
                case CharacterPose.Sing:
                    if(right) { handle=true; grip=.91f; spread=0; } else { grip=.36f+.21f*wave; cascade=.1f; }
                    break;
                case CharacterPose.Piano: grip=.32f; spread=4; break;
                case CharacterPose.Drums: handle=true; grip=.93f+.04f*side*beat; spread=0; break;
                case CharacterPose.Guitar: grip=right?.51f:.72f; pitch=17*wave; break;
                case CharacterPose.Paint: case CharacterPose.Stitch:
                    grip=right?.79f:.44f+.05f*wave; thumb=.64f; spread=1; break;
                case CharacterPose.Refuel: case CharacterPose.Scan: case CharacterPose.Fix: case CharacterPose.Adjust:
                case CharacterPose.Trim: case CharacterPose.Prune: case CharacterPose.Report:
                case CharacterPose.Cook: case CharacterPose.Roller: case CharacterPose.Pour: case CharacterPose.Water:
                case CharacterPose.Sow: case CharacterPose.Feed: case CharacterPose.Curd: case CharacterPose.Reap: case CharacterPose.Bag:
                case CharacterPose.Stamp: case CharacterPose.Eat: case CharacterPose.Brush:
                case CharacterPose.TestTube: case CharacterPose.Examine:
                    if(right) { handle=true; grip=.92f; spread=0; pitch=10*wave; roll=-8; }
                    break;
                case CharacterPose.Fish: case CharacterPose.Ski: case CharacterPose.Hockey:
                case CharacterPose.Sled: case CharacterPose.Ride: case CharacterPose.Snowshoe:
                case CharacterPose.Haul: case CharacterPose.Drive: case CharacterPose.Cycle: case CharacterPose.Sweep:
                    handle=true; grip=.91f; spread=0; roll=-9; break;
                case CharacterPose.Wave:
                    if(right) { grip=.14f+.07f*Mathf.Sin(9*t); spread=7; roll=18*Mathf.Sin(9*t); twist=18*slow; }
                    break;
                case CharacterPose.Celebrate:
                    fist=true; grip=.94f+.055f*Mathf.Sin(6.5f*t); spread=0; roll=12*wave; break;
                case CharacterPose.Dance:
                    grip=.58f+.31f*wave; spread=4-2*wave; roll=18*wave; twist=18*slow; cascade=.08f; break;
                case CharacterPose.FreeThrow: case CharacterPose.Shot:
                    float shotTime=Mathf.Repeat(t*2/Mathf.PI,1);
                    float release=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.36f,.54f,shotTime));
                    grip=.44f-.34f*release+.34f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.66f,1,shotTime));
                    spread=7; pitch=right?30*release*(1-shotTime)*2:8*wave; thumb=.32f; break;
                case CharacterPose.Bounce:
                    if(right) { grip=.22f-.12f*Mathf.Cos(4*t); spread=7; pitch=12*wave; }
                    break;
                case CharacterPose.Volley:
                    grip=.36f-.25f*Mathf.Pow(Mathf.Abs(Mathf.Cos(t*Mathf.PI/1.55f)),8);
                    spread=7; pitch=12*wave; break;
                case CharacterPose.Pass:
                    fist=true; grip=.98f; spread=0; pitch=roll=twist=0; break;
                case CharacterPose.Spike: case CharacterPose.Block: case CharacterPose.Dive:
                    if(right || pose!=CharacterPose.Spike)
                    { grip=.42f-.34f*reach; spread=3+5*reach; pitch=12*wave; }
                    break;
                case CharacterPose.Ready:
                    grip=.43f+.12f*wave; spread=4; break;
                case CharacterPose.Reach:
                    if(right) { grip=.31f-.18f*reach+.76f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.71f,.97f,reach)); spread=1; }
                    break;
                case CharacterPose.Shake:
                    if(right) { grip=.19f+.52f*Mathf.Clamp01(t*3)+.06f*beat; spread=1; roll=-3; thumb=.59f; }
                    break;
                case CharacterPose.Comfort: case CharacterPose.Hug:
                    grip=.34f+.13f*Mathf.Sin(4*t-.5f); spread=3; roll=-4; break;
                case CharacterPose.Cradle:
                    grip=.39f+.04f*wave; spread=2; thumb=.56f; break;
                case CharacterPose.Surf: case CharacterPose.Stretch: case CharacterPose.Swim:
                    grip=.21f+.12f*wave; spread=3; roll=-4; break;
                case CharacterPose.Clap:
                    grip=.09f+.095f*(1+Mathf.Cos(11*t)); spread=1; roll=-4; break;
                case CharacterPose.Knead:
                    grip=.36f-.25f*beat; spread=4+2*beat; roll=-4; break;
                case CharacterPose.Teach: case CharacterPose.Direct: case CharacterPose.Inspect:
                    point=right; grip=right?.91f:.38f+.09f*slow; pitch=14*slow; break;
                case CharacterPose.Drink: case CharacterPose.Tidy: case CharacterPose.Wash: case CharacterPose.Play:
                    if(right) { grip=.73f+.035f*wave; spread=2; thumb=.74f; }
                    break;
                case CharacterPose.Propose: case CharacterPose.Petition:
                    if(right) { pinch=pose==CharacterPose.Petition; grip=pinch?.73f:.47f; thumb=.78f; spread=1; }
                    break;
                case CharacterPose.Carry: case CharacterPose.Serve:
                    grip=(pose==CharacterPose.Carry?.34f:.26f)+.035f*wave; spread=2; thumb=.59f; break;
                case CharacterPose.Fold:
                    grip=.48f+.18f*Mathf.Sin(4*t); pinch=true; spread=1; break;
                case CharacterPose.Read: case CharacterPose.Write: case CharacterPose.Clinic:
                    pinch=right && pose!=CharacterPose.Read;
                    grip=pinch?.76f:.36f+.035f*slow; thumb=.72f; spread=1; break;
                case CharacterPose.Measure: case CharacterPose.Photograph:
                    grip=right?.79f:.56f; thumb=.69f; break;
                case CharacterPose.Stand: case CharacterPose.Walk: case CharacterPose.Look: break;
                case CharacterPose.Talk:
                    grip=right?.41f+.22f*Mathf.Sin(3.1f*t):.37f+.12f*Mathf.Sin(2.3f*t+1);
                    cascade=.09f; twist=18*slow; break;
                default: throw new System.ArgumentOutOfRangeException(nameof(pose));
            }
            if(bag) { handle=true; grip=.92f; cascade=0; spread=0; roll=0; pitch=0; twist=0; }
            else if(walk>0 && pose==CharacterPose.Stand) grip+=walk*.14f;
            relaxed=Quaternion.Slerp(relaxed,Quaternion.Euler(pitch,side*twist,side*roll),smooth);
            Wrist.localRotation=relaxed;
            for(int f=0;f<4;f++)
            {
                float bend=grip*(.80f+.13f*f)+.032f*Mathf.Sin(3*t-f*.64f);
                if(cascade>0) bend+=cascade*Mathf.Sin(4*t-f*.72f);
                if(pinch) bend=grip*(f==0?.68f:f==1?.94f:1.14f)+.045f*Mathf.Sin(8*t-f);
                if(right && pose==CharacterPose.Scan && f==0) bend=.49f+.18f*reach;
                if(f==0 && point) bend=.035f;
                if(pose==CharacterPose.WorkAtDesk || pose==CharacterPose.Piano)
                    bend+=.27f*Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*(9+f)+f*2+side)),4);
                if(pose==CharacterPose.Guitar && !right) bend+=.18f*Mathf.Sin(t*7+f);
                if(pose==CharacterPose.Photograph && right && f==0) bend+=.15f*wave;
                if(pose==CharacterPose.Phone && right) bend=.35f+.045f*f;
                bend=Mathf.Clamp01(bend);
                // A closed fist flexes at the knuckle as well as the fingertip.
                if(handle && !(pose==CharacterPose.Scan && f==0))
                    bend=Mathf.Clamp01(grip+.016f*(f-1)+.012f*wave);
                if(fist) bend=Mathf.Clamp01(grip+.012f*f);
                float knuckle=(fist?86:handle?73:62)*bend;
                Rotate(2*f,Quaternion.Euler((f-1.5f)*spread,0,-side*knuckle),smooth);
                Rotate(2*f+1,Quaternion.Euler(0,0,-side*102*bend),smooth);
            }
            float opposition=pose==CharacterPose.Pass?.48f:pose==CharacterPose.Phone && right?.84f:
                pinch?.76f+.14f*grip:Mathf.Max(thumb,grip);
            Rotate(8,Quaternion.Euler(21*opposition,-side*38*opposition,-side*29*opposition),smooth);
            Rotate(9,Quaternion.Euler(17*opposition,0,-side*28*opposition),smooth);
        }

        void Rotate(int i,Quaternion target,float blend)
        {
            joints[i].localRotation=Quaternion.Slerp(joints[i].localRotation,target,blend);
        }

        public Vector3 IndexTip(BodySpec b) =>
            joints[1].TransformPoint(Vector3.down*(.48f*.44f*b.hand));

        Quaternion previousArm,previousFore,previousWrist;
        bool transition;
        float transitionWeight;
        public void SaveTransition()
        {
            previousArm=arm.localRotation;
            previousFore=fore.localRotation;
            previousWrist=Wrist.localRotation;
            transitionWeight=0;
            transition=true;
        }

        public void Finish(CharacterPose pose,Transform visual,BodySpec b,float t,float fade)
        {
            if(pose==CharacterPose.Clap)
            {
                float gap=.027f+.164f*(.5f+.5f*Mathf.Cos(11*t));
                var point=visual.TransformPoint(new Vector3(side*gap,1.20f+.034f*Mathf.Sin(t*4),.36f)*(b.height/1.8f));
                Reach(point,visual.rotation*Quaternion.Euler(-136,0,0),
                    visual.TransformDirection(new Vector3(side,-1,-.4f)),1);
            }
            if(transition)
            {
                if(fade>=1) { transition=false; return; }
                // Blend from the last displayed frame to keep the same arc when an IK
                // target crosses the 180-degree boundary relative to the original pose.
                float weight=Mathf.SmoothStep(0,1,fade);
                float u=(weight-transitionWeight)/Mathf.Max(.00001f,1-transitionWeight);
                transitionWeight=weight;
                arm.localRotation=Quaternion.Slerp(previousArm,arm.localRotation,u);
                fore.localRotation=Quaternion.Slerp(previousFore,fore.localRotation,u);
                Wrist.localRotation=Quaternion.Slerp(previousWrist,Wrist.localRotation,u);
                previousArm=arm.localRotation;
                previousFore=fore.localRotation;
                previousWrist=Wrist.localRotation;
            }
        }

        // Two-link inverse kinematics. Clamp unreachable targets instead of stretching the bones.
        public void Reach(Vector3 target,Quaternion orientation,Vector3 pole,float amount)
        {
            var shoulder=arm.position;
            float upper=(fore.position-shoulder).magnitude, lower=(Wrist.position-fore.position).magnitude;
            Vector3 line=target-shoulder;
            if(line.sqrMagnitude<.000001f || upper+lower<.01f) return;
            var axis=line.normalized;
            var plane=pole-axis*Vector3.Dot(pole,axis);
            if(plane.sqrMagnitude<.00001f) plane=Vector3.Cross(axis,Mathf.Abs(axis.x)<.9f?Vector3.right:Vector3.up);
            float dist=Mathf.Clamp(line.magnitude,Mathf.Abs(upper-lower)+.002f,upper+lower-.002f);
            float along=(upper*upper-lower*lower+dist*dist)/(2*dist);
            var elbow=axis*along+plane.normalized*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
            var oldArm=arm.localRotation;
            var oldFore=fore.localRotation;
            var oldWrist=Wrist.localRotation;
            // Use a shared hinge axis. A shortest-arc rotation alone flips twist near a folded elbow.
            Vector3 hinge=Vector3.Cross(axis,plane).normalized;
            Vector3 upperUp=-elbow.normalized;
            Vector3 lowerUp=(elbow-axis*dist).normalized;
            arm.rotation=Quaternion.LookRotation(Vector3.Cross(hinge,upperUp),upperUp);
            fore.rotation=Quaternion.LookRotation(Vector3.Cross(hinge,lowerUp),lowerUp);
            Wrist.rotation=orientation;
            arm.localRotation=Quaternion.Slerp(oldArm,arm.localRotation,amount);
            fore.localRotation=Quaternion.Slerp(oldFore,fore.localRotation,amount);
            Wrist.localRotation=Quaternion.Slerp(oldWrist,Wrist.localRotation,amount);
        }
    }
}
