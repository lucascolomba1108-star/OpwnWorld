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
        public static int Run(string folder)
        {
            Directory.CreateDirectory(folder);
            using var writer=new StreamWriter(Path.Combine(folder,"Articulacoes.csv"));
            writer.WriteLine("Movimento;Idade;Detalhe;Pelve (graus);Cintura (graus);Peito (graus);Pulso E (graus);Pulso D (graus);Maior passo angular do pulso (graus)");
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
                    float jump=0;
                    float closest=100;
                    var phone=pose==CharacterPose.Phone?actor.GetComponentsInChildren<Transform>().Single(t=>t.gameObject.name=="Prop_Phone"):null;
                    for(int frame=0;frame<65;frame++)
                    {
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
                        if(frame>12 && phone!=null)
                        {
                            var tip=bones[CharBody.WristL+2];
                            // End of index finger, using the proximal segment's bind length.
                            var local=phone.InverseTransformPoint(tip.TransformPoint(Vector3.down*tip.localPosition.magnitude));
                            if(Math.Abs(local.x)<.04f && Math.Abs(local.y)<.07f)
                                closest=Math.Min(closest,Math.Abs(local.z+.014f));
                        }
                    }
                    if(jump>40f) { Console.WriteLine($"Wrist snap {pose} {age} {jump}"); failures++; }
                    if(phone!=null && closest>.01f) { Console.WriteLine($"Missed {age} {closest}"); failures++; }
                    if(range[CharBody.Spine]<.08f || range[CharBody.Chest]<.08f || range[CharBody.Hips]<.08f)
                        { Console.WriteLine($"Stiff {pose} {range[0]} {range[1]} {range[13]}"); failures++; }
                    for(int j=0;j<overall.Length;j++) overall[j]=Math.Max(overall[j],range[j]);
                    writer.WriteLine($"{pose};{age};{detail};{range[0]:F2};{range[1]:F2};{range[13]:F2};{range[14]:F2};{range[25]:F2};{jump:F2}");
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
