using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using OpwnWorld.Sim;
using OpwnWorld.SceneExport;

namespace OpwnWorld.Game
{
    // Build the real facades with their original city coordinates and neighbours.
    // The outer transform is applied only once the geometry has been evaluated.
    public static partial class WorldBuilder
    {
        internal static int ReviewBuildings(ContentDatabase content,Exporter exporter,string directory,string tier)
        {
            using var csv=new StreamWriter(Path.Combine(directory,"buildings_"+tier+".csv"));
            csv.WriteLine("sheet;row;column;district;id;x;z;width;depth;floors;roof;style;variant");
            bool interiors=Environment.GetEnvironmentVariable("INTERIORS")=="1";
            int page=0,total=0;
            foreach(var district in content.world.districts)
            for(int offset=0;offset<district.buildings.Count;offset+=30)
            {
                Shim.Reset();
                string name="buildings_"+tier+"_"+(++page).ToString("00");
                var view=Begin(district,content,null);
                var atlas=view.root.GetComponent<WorldResources>().atlas;
                var stage=new GameObject("Gallery");
                var combine=new MeshCombiner(atlas,view.stats);
                for(int i=0;i<30 && offset+i<district.buildings.Count;i++)
                {
                    var b=district.buildings[offset+i];
                    var cell=Prims.Empty(stage.transform,b.placeId,Vector3.zero).transform;
                    var shell=Prims.Empty(cell,"Static",Vector3.zero).transform;
                    var details=Prims.Empty(cell,"Dynamic",Vector3.zero).transform;
                    BuildBuilding(view,b,content,shell,details,combine);
                    if(interiors)
                    {
                        foreach(var obj in b.objects)
                            if(!FurnitureBuilder.IsKnown(obj.type))
                                throw new InvalidDataException(b.placeId+" unknown model "+obj.type);
                        view.buildings[b.placeId].SetCutaway(true,true);
                    }
                    shell.localPosition=details.localPosition=new Vector3(-b.x-b.w*.5f,0,-b.z-b.d*.5f);
                    float height=b.height+(b.floors-1)*Math.Max(3,b.floorHeight)+2;
                    float scale=8f/Math.Max(Math.Max(b.w,b.d)*1.23f,height*.87f+.72f*Math.Max(b.w,b.d));
                    if(interiors) scale=8.8f/Math.Max(b.w,b.d);
                    cell.localScale=Vector3.one*scale;
                    float turn=b.door.side=="N"?180:b.door.side=="E"?90:b.door.side=="W"?-90:0;
                    cell.localRotation=Quaternion.Euler(0,interiors?0:turn+22,0);
                    cell.localPosition=new Vector3((i%6-2.5f)*10,0,(2-i/6)*(interiors?10.4f:16.24f));
                    csv.WriteLine($"{name};{i/6+1};{i%6+1};{district.id};{b.placeId};{b.x};{b.z};{b.w};{b.d};{b.floors};{b.roofType};{b.style};{(view.roofVariants.TryGetValue(b,out int variant)?variant:-1)}");
                    total++;
                }
                if(interiors && Environment.GetEnvironmentVariable("AUDIT_ONLY")=="1")
                {
                    Console.WriteLine(total+" interiors");
                    atlas.Destroy();
                    continue;
                }
                atlas.Apply();
                var stats=exporter.Export(name,new[]{stage},new Dictionary<string,object>{
                    ["focus"]=new[]{0f,2f,0f},["zoom"]=25f});
                Console.WriteLine(name+" "+stats["triangles"]+" triangles");
                atlas.Destroy();
            }
            Console.WriteLine(total+" buildings");
            return 0;
        }
    }
}
