using System;
using System.IO;
using System.Linq;
using OpwnWorld.Game;
using OpwnWorld.Sim;
using UnityEngine;

namespace OpwnWorld.SceneExport
{
    static class RigCheck
    {
        // Project the skinned surfaces onto the shoulder axis. Positive separation
        // guarantees that even the thumb tips cannot cross the other hand.
        internal static float PassGap(SkinnedMeshRenderer skin)
        {
            var mesh=skin.sharedMesh;
            var bones=skin.bones;
            var axis=(bones[CharBody.ArmR].position-bones[CharBody.ArmL].position).normalized;
            var palette=bones.Select((b,i)=>b.localToWorldMatrix*mesh.RawBindposes[i]).ToArray();
            float left=float.NegativeInfinity,right=float.PositiveInfinity;
            var weights=mesh.RawBoneWeights;
            var vertices=mesh.RawVertices;
            for(int i=0;i<weights.Length;i++)
            {
                var w=weights[i];
                int bone=Math.Max(w.boneIndex0,w.boneIndex1);
                if(bone<CharBody.WristL) continue;
                var v=vertices[i];
                var world=palette[w.boneIndex0].MultiplyPoint3x4(v)*w.weight0+
                    palette[w.boneIndex1].MultiplyPoint3x4(v)*w.weight1+
                    palette[w.boneIndex2].MultiplyPoint3x4(v)*w.weight2+
                    palette[w.boneIndex3].MultiplyPoint3x4(v)*w.weight3;
                float x=Vector3.Dot(world,axis);
                if(bone<CharBody.WristR) left=Math.Max(left,x);
                else right=Math.Min(right,x);
            }
            return right-left;
        }

        static void CheckPen()
        {
            Shim.Reset();
            var pen=new GameObject("Pen").AddComponent<PenMotion>();
            pen.Build(3,null);
            var jaws=pen.GetComponentsInChildren<Transform>().Where(t=>t.gameObject.name=="Mandible").ToArray();
            if(jaws.Length!=2) throw new InvalidDataException("Missing pig jaws");
            var open=new float[2];
            var minY=float.PositiveInfinity;
            for(int frame=0;frame<480;frame++)
            {
                pen.Step(1f/60);
                for(int i=0;i<2;i++)
                {
                    var jaw=jaws[i];
                    open[i]=Mathf.Max(open[i],Quaternion.Angle(Quaternion.identity,jaw.localRotation));
                    foreach(var part in jaw.parent.GetComponentsInChildren<MeshFilter>())
                    {
                        var world=part.transform.localToWorldMatrix;
                        foreach(var v in part.sharedMesh.RawVertices)
                            minY=Mathf.Min(minY,world.MultiplyPoint3x4(v).y);
                    }
                }
            }
            Console.WriteLine($"Jaw excursion {open[0]:F2}/{open[1]:F2}, head clearance {minY-.052f:F3} m");
            if(open.Min()<9 || minY<.052f || !float.IsFinite(minY)) throw new InvalidDataException("Pig feeding contact");
            Shim.Reset();
        }

        public static int Run(string folder)
        {
            CheckPen();
            Directory.CreateDirectory(folder);
            using var writer=new StreamWriter(Path.Combine(folder,"Articulacoes.csv"));
            writer.WriteLine("Movimento;Idade;Detalhe;Pelve (graus);Cintura (graus);Peito (graus);Pulso E (graus);Pulso D (graus);Maior passo angular do pulso (graus);Flexão mín E;Flexão máx E;Flexão mín D;Flexão máx D");
            using var reach=new StreamWriter(Path.Combine(folder,"Contato.csv"));
            reach.WriteLine("Movimento;Idade;Detalhe;Amostras;Desvio médio (m);Máximo (m)");
            using var elbow=new StreamWriter(Path.Combine(folder,"Cotovelos.csv"));
            elbow.WriteLine("Movimento;Idade;Detalhe;Mín E;Máx E;Mín D;Máx D;Amplitude E;Amplitude D");
            int checks=0, failures=0;
            for(int detail=0;detail<=2;detail++)
            foreach(int age in new[]{8,16,28,72})
            {
                Shim.Reset();
                var actor=CharacterModel.Create(null,new Appearance(),age%3==1?Gender.Female:Gender.Male,age);
                actor.SetDetail(detail);
                var skin=actor.GetComponentsInChildren<SkinnedMeshRenderer>().Single();
                var bones=skin.bones;
                if(bones.Length!=CharBody.BoneCount || bones.Any(b=>b==null)) throw new Exception("Bone tree");
                var bound=new bool[bones.Length];
                foreach(var v in skin.sharedMesh.RawBoneWeights)
                {
                    if(Math.Abs(v.weight0+v.weight1+v.weight2+v.weight3-1)>.001f) throw new Exception("Weights");
                    if(v.weight0>.01f) bound[v.boneIndex0]=true;
                    if(v.weight1>.01f) bound[v.boneIndex1]=true;
                }
                for(int j=CharBody.Chest;j<bones.Length;j++)
                    if(!bound[j]) throw new Exception("Unweighted "+bones[j].gameObject.name);
                var rest=bones.Select(b=>b.localPosition).ToArray();
                var overall=new float[bones.Length];
                foreach(CharacterPose pose in Enum.GetValues(typeof(CharacterPose)))
                {
                    actor.Seated=pose==CharacterPose.Sit;
                    actor.SetPose(pose);
                    var reference=new Quaternion[bones.Length];
                    var previous=bones.Select(b=>b.localRotation).ToArray();
                    var range=new float[bones.Length];
                    float lowL=180,lowR=180,highL=0,highR=0;
                    float Bend(int arm,int fore,int wrist)
                    {
                        var upper=(bones[fore].position-bones[arm].position).normalized;
                        var lower=(bones[wrist].position-bones[fore].position).normalized;
                        return (float)(Math.Acos(Math.Clamp(Vector3.Dot(upper,lower),-1f,1f))*180/Math.PI);
                    }
                    float jump=0,minGap=100,maxGap=-100;
                    float minL=180,maxL=0,minR=180,maxR=0;
                    float Curl(int wrist)
                    {
                        float sum=0;
                        for(int i=2;i<=8;i+=2)
                            sum+=Quaternion.Angle(Quaternion.identity,bones[wrist+i].localRotation);
                        return sum/4;
                    }
                    int samples=0;
                    float total=0,peak=0;
                    void Measure(float gap) { samples++; total+=gap; peak=Math.Max(peak,gap); }
                    float closest=100;
                    var phone=pose==CharacterPose.Phone?actor.GetComponentsInChildren<Transform>().Single(t=>t.gameObject.name=="Prop_Phone"):null;
                    for(int frame=0;frame<65;frame++)
                    {
                        if(frame==15) ActivityProps.MeasureGrip=Measure;
                        Shim.Tick(1f/30);
                        for(int j=0;j<bones.Length;j++)
                        {
                            var q=bones[j].localRotation;
                            if(!float.IsFinite(q.x+q.y+q.z+q.w)) throw new Exception("Rotation "+pose);
                            if(j>=CharBody.Chest && (bones[j].localPosition-rest[j]).sqrMagnitude>1e-8f)
                                throw new Exception("Stretched joint "+j+" "+pose);
                            if(j==CharBody.WristL || j==CharBody.WristR) jump=Math.Max(jump,Quaternion.Angle(previous[j],q));
                            previous[j]=q;
                            if(frame==12) reference[j]=q;
                            if(frame>12) range[j]=Math.Max(range[j],Quaternion.Angle(q,reference[j]));
                        }
                        if(frame>12)
                        {
                            if(pose==CharacterPose.Pass)
                            {
                                float gap=PassGap(skin);
                                minGap=Math.Min(minGap,gap);
                                maxGap=Math.Max(maxGap,gap);
                            }
                            float el=Bend(CharBody.ArmL,CharBody.ForeL,CharBody.WristL);
                            float er=Bend(CharBody.ArmR,CharBody.ForeR,CharBody.WristR);
                            lowL=Math.Min(lowL,el); highL=Math.Max(highL,el);
                            lowR=Math.Min(lowR,er); highR=Math.Max(highR,er);
                            float left=Curl(CharBody.WristL),right=Curl(CharBody.WristR);
                            minL=Math.Min(minL,left); maxL=Math.Max(maxL,left);
                            minR=Math.Min(minR,right); maxR=Math.Max(maxR,right);
                        }
                        if(frame>12 && phone!=null)
                        {
                            var tip=bones[CharBody.WristL+2];
                            // End of index finger, using the proximal segment's bind length.
                            var local=phone.InverseTransformPoint(tip.TransformPoint(Vector3.down*tip.localPosition.magnitude));
                            if(Math.Abs(local.x)<.04f && Math.Abs(local.y)<.07f)
                                closest=Math.Min(closest,Math.Abs(local.z+.014f));
                        }
                    }
                    // Detect a neutral hand replacing a grip, including the inactive side of a wave.
                    bool weak=maxL<12 || maxR<12;
                    ActivityProps.MeasureGrip=null;
                    if(samples>0)
                    {
                        reach.WriteLine($"{pose};{age};{detail};{samples};{total/samples:F4};{peak:F4}");
                        if(!float.IsFinite(peak) || peak>.01f) throw new Exception($"Grip target {pose} {age}: {peak} m");
                    }
                    switch(pose)
                    {
                        case CharacterPose.Wave: weak |= minL<25 || maxR>30; break;
                        case CharacterPose.Reach: weak |= maxR<65 || minR>28; break;
                        case CharacterPose.Shake: weak |= minR<55 || maxR<65; break;
                        case CharacterPose.Pass:
                            if(!(minGap>=0 && maxGap<.015f))
                                throw new Exception($"Pass surface gap {age} detail {detail}: {minGap} to {maxGap}");
                            weak |= Math.Min(minL,minR)<95; break;
                        case CharacterPose.Run: weak |= Math.Min(minL,minR)<75; break;
                        case CharacterPose.Sing: case CharacterPose.Roller: case CharacterPose.Fix:
                        case CharacterPose.Prune: case CharacterPose.Report: case CharacterPose.Cook:
                        case CharacterPose.Adjust: case CharacterPose.Eat: case CharacterPose.Brush:
                        case CharacterPose.Trim: case CharacterPose.Stamp: case CharacterPose.Examine:
                        case CharacterPose.TestTube: case CharacterPose.Pour: case CharacterPose.Water:
                        case CharacterPose.Sow: case CharacterPose.Feed: case CharacterPose.Curd: case CharacterPose.Reap: case CharacterPose.Bag:
                            weak |= minR<85; break;
                        case CharacterPose.Celebrate:
                            weak |= Math.Min(minL,minR)<85; break;
                        case CharacterPose.Fish: case CharacterPose.Ski: case CharacterPose.Hockey:
                        case CharacterPose.Haul: case CharacterPose.Drums: case CharacterPose.Cycle:
                        case CharacterPose.Drive: case CharacterPose.Sweep:
                            weak |= Math.Min(minL,minR)<85; break;
                        case CharacterPose.Knead: case CharacterPose.Fold:
                            weak |= Math.Min(maxL-minL,maxR-minR)<20; break;
                    }
                    if(pose==CharacterPose.Pass) Console.WriteLine($"Pass gap {age} {detail}: {minGap:F5} {maxGap:F5}");
                    if(weak) { Console.WriteLine($"Grip {pose} {age} {minL:F1}-{maxL:F1} {minR:F1}-{maxR:F1}"); failures++; }
                    if(jump>40f) { Console.WriteLine($"Wrist snap {pose} {age} {jump}"); failures++; }
                    if(phone!=null && closest>.01f) { Console.WriteLine($"Missed {age} {closest}"); failures++; }
                    if(range[CharBody.Spine]<.08f || range[CharBody.Chest]<.08f || range[CharBody.Hips]<.08f)
                        { Console.WriteLine($"Stiff {pose} {range[0]} {range[1]} {range[13]}"); failures++; }
                    for(int j=0;j<overall.Length;j++) overall[j]=Math.Max(overall[j],range[j]);
                    writer.WriteLine($"{pose};{age};{detail};{range[0]:F2};{range[1]:F2};{range[13]:F2};{range[14]:F2};{range[25]:F2};{jump:F2};{minL:F2};{maxL:F2};{minR:F2};{maxR:F2}");
                    // A moving shoulder can mask a locked elbow. Measure the angle between
                    // the final bone segments after blending and inverse kinematics.
                    float lRange=highL-lowL,rRange=highR-lowR;
                    bool stiff=false;
                    switch(pose)
                    {
                        case CharacterPose.Dance: case CharacterPose.Swim: case CharacterPose.Pass:
                        case CharacterPose.Hug: stiff=Math.Min(lRange,rRange)<40; break;
                        case CharacterPose.Teach: case CharacterPose.Roller: case CharacterPose.Prune:
                            stiff=rRange<40; break;
                        case CharacterPose.Walk: case CharacterPose.Bounce: case CharacterPose.Dive:
                            stiff=Math.Min(lRange,rRange)<25; break;
                        case CharacterPose.Exercise: case CharacterPose.Stretch:
                            stiff=Math.Min(lRange,rRange)<15; break;
                    }
                    if(stiff || !float.IsFinite(lRange+rRange))
                        throw new Exception($"Elbow range {pose} age {age}: {lRange} / {rRange}");
                    elbow.WriteLine($"{pose};{age};{detail};{lowL:F1};{highL:F1};{lowR:F1};{highR:F1};{highL-lowL:F1};{highR-lowR:F1}");
                    checks++;
                }
                for(int j=CharBody.WristL;j<bones.Length;j++)
                    if(overall[j]<3) throw new Exception("Frozen "+bones[j].gameObject.name);
                Console.WriteLine($"Checked {age} years, detail {detail}, {checks} pose cases");
            }
            return failures==0?0:1;
        }
    }
}
