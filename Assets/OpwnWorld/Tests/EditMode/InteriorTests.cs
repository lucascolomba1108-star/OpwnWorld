using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    public class InteriorTests
    {
        [Test] public void AllInteriorObjectsHaveReachableApproaches()
        {
            var map=TestSupport.NewGame().world;
            var errors=new List<string>();
            int buildings=0,items=0;
            foreach(var district in map.world.districts)
            {
                map.SetDistrict(district.id);
                int width=district.width;
                var seen=new bool[width*district.depth];
                var queue=new Queue<int>();
                void Add(int x,int z)
                {
                    if(!map.grid.Walkable(x,z)) return;
                    int index=z*width+x;
                    if(seen[index]) return;
                    seen[index]=true;
                    queue.Enqueue(index);
                }
                Add((int)district.spawnX,(int)district.spawnZ);
                while(queue.Count>0)
                {
                    int i=queue.Dequeue(),x=i%width,z=i/width;
                    Add(x-1,z);Add(x+1,z);Add(x,z-1);Add(x,z+1);
                }
                foreach(var b in district.buildings)
                {
                    buildings++;
                    var entry=map.Entry(b.placeId);
                    if(!seen[(int)entry.z*width+(int)entry.x]) errors.Add(b.placeId+" blocked door");
                    var taken=new HashSet<int>();
                    foreach(var o in map.ObjectsIn(b.placeId))
                    {
                        items++;
                        string tag=b.placeId+"/"+o.type;
                        if(!seen[(int)o.standZ*width+(int)o.standX]) errors.Add(tag+" unreachable");
                        if(district.props.Exists(p=>p.placeId==b.placeId && p.type==o.type && (int)p.x==o.x && (int)p.z==o.z)) continue;
                        if(FurnitureSystem.WalkOver(o.type)) continue;
                        for(int x=o.x;x<o.x+o.w;x++)
                        for(int z=o.z;z<o.z+o.d;z++)
                        {
                            if(!taken.Add(z*width+x)) errors.Add(tag+" occupied");
                            if(map.PlaceAt(x+.5f,z+.5f)!=b.placeId) errors.Add(tag+" outside");
                        }
                    }
                }
            }
            TestContext.WriteLine($"{buildings} buildings, {items} objects");
            Assert.IsEmpty(errors,string.Join(", ",errors.GetRange(0,System.Math.Min(errors.Count,16))));
        }
    }
}
