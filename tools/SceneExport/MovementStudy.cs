using System.Collections.Generic;
using OpwnWorld.Game;
using OpwnWorld.Sim;
using UnityEngine;

namespace OpwnWorld.SceneExport
{
    static class MovementStudy
    {
        public static int Run(Exporter exporter)
        {
            Shim.Reset();
            var root=new GameObject("Studio");
            var actor=CharacterModel.Create(root.transform,new Appearance {skin=2,hairStyle=1,shirt=4},Gender.Male,25);
            actor.SetDetail(1);
            actor.faceCameraWhenIdle=false;
            actor.Face(new Vector3(1,0,-.43f));
            actor.SetOutfit(OutfitKind.Sport,5);
            Prims.Cube(root.transform,"Ground",new Vector3(0,-.05f,0),new Vector3(20,.1f,20),MaterialCache.Hex("#D5E2DF"));
            for(int i=-24;i<168;i++)
            {
                if(i==-24) actor.SetPose(CharacterPose.Run);
                if(i==48) actor.SetPose(CharacterPose.Strike);
                if(i>=48 && i<84) actor.Synchronize(CharacterPose.Strike,.64f+(i-65)/72f);
                if(i==84) { actor.SetPose(CharacterPose.Ready); actor.Synchronize(CharacterPose.Ready,0); }
                if(i==96) { actor.SetOutfit(OutfitKind.Work); actor.Face(new Vector3(.54f,0,-1));actor.SetPose(CharacterPose.Scan); }
                if(i==144) actor.SetPose(CharacterPose.Stamp);
                Shim.Tick(1f/24);
                if(i>=0) exporter.Export("Study"+i,new[]{root},new Dictionary<string,object>{
                    ["focus"]=new[]{0f,1f,0f},["zoom"]=1.22f,["fps"]=24 });
            }
            return 0;
        }
    }
}
