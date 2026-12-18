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
        // The catalogue is shot at pitch 38, yaw 0, with 10 projected metres per tile.
        // Include roof furniture, towers and signage instead of guessing height from floor count.
        static void FitFacade(Transform cell,Vector3 position)
        {
            float cosine=Mathf.Cos(38*Mathf.Deg2Rad),sine=Mathf.Sin(38*Mathf.Deg2Rad);
            float left=float.MaxValue,right=float.MinValue,bottom=float.MaxValue,top=float.MinValue;
            foreach(var filter in cell.GetComponentsInChildren<MeshFilter>(false))
            {
                var mesh=filter.sharedMesh;
                if(mesh==null) continue;
                var matrix=filter.transform.localToWorldMatrix;
                foreach(var vertex in mesh.RawVertices)
                {
                    var p=matrix.MultiplyPoint3x4(vertex);
                    float y=p.y*cosine+p.z*sine;
                    left=Mathf.Min(left,p.x);
                    right=Mathf.Max(right,p.x);
                    bottom=Mathf.Min(bottom,y);
                    top=Mathf.Max(top,y);
                }
            }
            if(right<=left || top<=bottom) throw new InvalidDataException("Empty facade "+cell.name);
            float scale=8.7f/Mathf.Max(right-left,top-bottom);
            cell.localScale=Vector3.one*scale;
            cell.localPosition=position+new Vector3(-(left+right)*scale*.5f,2-(top+bottom)*scale*.5f/cosine,0);
        }

        internal static int ReviewObjects(Exporter exporter,string directory)
        {
            using var index=new StreamWriter(Path.Combine(directory,"objects.csv"));
            index.WriteLine("sheet;row;column;type;id");
            int page=0;
            foreach(bool indoor in new[]{false,true})
            {
                var ids=indoor?FurnitureBuilder.Types:PropBuilder.Types;
                for(int start=0;start<ids.Length;start+=30)
                {
                    Shim.Reset();
                    string name="objects"+page++;
                    var stage=new GameObject(name);
                    for(int i=0;i<30 && start+i<ids.Length;i++)
                    {
                        string id=ids[start+i];
                        var cell=Prims.Empty(stage.transform,id,Vector3.zero).transform;
                        if(indoor)
                        {
                            var size=FurnitureBuilder.DefaultSize(id);
                            FurnitureBuilder.Build(cell,id,size.x,size.y,"",MaterialCache.Hex("#65998B"),3,7);
                        }
                        else PropBuilder.BuildWithDetail(cell,id,3,7,0,GraphicsQuality.PropDetail);
                        cell.localRotation=Quaternion.Euler(0,(indoor?154:148)+(Environment.GetEnvironmentVariable("OBJECTS_REVERSE")=="1"?180:0),0);
                        FitFacade(cell,new Vector3((i%6-2.5f)*10,0,(2-i/6)*16.24f));
                        index.WriteLine($"{name};{i/6+1};{i%6+1};{(indoor?"interior":"exterior")};{id}");
                    }
                    exporter.Export(name,new[]{stage},new Dictionary<string,object>{
                        ["focus"]=new[]{0f,2f,0f},["zoom"]=25f});
                }
            }
            return 0;
        }

        internal static int ReviewBuildings(ContentDatabase content,Exporter exporter,string directory,string tier)
        {
            // Keep original sheet numbers for partial recaptures. Preserve the complete index.
            string region=Environment.GetEnvironmentVariable("BUILDING_MAP");
            bool partialReview=!string.IsNullOrWhiteSpace(region);
            using var csv=new StreamWriter(Path.Combine(directory,"buildings_"+tier+(partialReview?"_partial":"")+".csv"));
            csv.WriteLine("sheet;row;column;district;id;x;z;width;depth;floors;roof;style;variant");
            bool interiors=Environment.GetEnvironmentVariable("INTERIORS")=="1";
            int page=0,total=0;
            foreach(var district in content.world.districts)
            for(int offset=0;offset<district.buildings.Count;offset+=30)
            {
                Shim.Reset();
                string name="buildings_"+tier+"_"+(++page).ToString("00");
                if(partialReview && district.id!=region) continue;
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
                    float turn=b.door.side=="N"?180:b.door.side=="E"?90:b.door.side=="W"?-90:0;
                    cell.localRotation=Quaternion.Euler(0,interiors?0:turn+22,0);
                    var position=new Vector3((i%6-2.5f)*10,0,(2-i/6)*(interiors?10.4f:16.24f));
                    if(interiors)
                    {
                        cell.localScale=Vector3.one*(8.8f/Math.Max(b.w,b.d));
                        cell.localPosition=position;
                    }
                    else FitFacade(cell,position);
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
            if(partialReview && total==0) throw new InvalidDataException("Unknown BUILDING_MAP "+region);
            Console.WriteLine(total+" buildings");
            return 0;
        }
    }
}
