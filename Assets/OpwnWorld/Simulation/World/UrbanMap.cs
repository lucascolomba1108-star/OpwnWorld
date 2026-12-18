using System;

namespace OpwnWorld.Sim
{
    public partial class WorldMap
    {
        internal void ApplyDevelopment(DevelopmentState state)
        {
            var city=District("cidade");
            if(city==null) return;
            city.buildings.RemoveAll(b=>b.placeId.StartsWith("urban_",StringComparison.Ordinal));
            city.areas.RemoveAll(a=>a.placeId.StartsWith("urban_",StringComparison.Ordinal));
            city.props.RemoveAll(p=>p.id!=null && p.id.StartsWith("urban_decor_",StringComparison.Ordinal));
            foreach(var l in state.lots)
            {
                int i=l.site, x=Development.X[i], z=Development.Z[i];
                districtOfPlace[l.Id]=city.id;
                if(l.Started && !l.Ready)
                    city.props.Add(new PropDef{id="urban_decor_crane_"+i,type="site_crane",x=x+.5f,z=z+.5f,solid=true});
                if(!l.Started || l.progress==0)
                {
                    city.areas.Add(new AreaDef{placeId=l.Id,x=x,z=z,w=8,d=7});
                    for(int j=0;j<4;j++)
                        city.props.Add(new PropDef{id="urban_decor_"+i+"_"+j,type=l.Started?(j==1?"pipe_stack":"crate_stack"):"bush",
                            x=x+1+(j%2)*6,z=z+1+(j/2)*5,solid=false});
                    continue;
                }
                var b=new BuildingDef{placeId=l.Id,x=x,z=z,w=8,d=7,floors=Math.Min(l.progress,l.floors),
                    style=l.design==0?"apartment":l.design==1?"office":"mall",roofType="flat",
                    roof="#586166",wall=l.Ready?Development.Walls[l.color]:"#B8B2A7",
                    floor=l.design==0?"#CFA27F":"#DFDAD0",sign=l.Ready?Development.Uses[l.design]:l.Stage,
                    door=new DoorDef{offset=3,width=l.accessible?3:2}};
                if(l.plan==1) b.walls.Add(new WallDef{x=3,z=3,w=1,d=2});
                for(int n=0;n<l.furniture.Count;n++)
                    b.objects.Add(new ObjectDef{id=l.Id+"_"+n,type=l.furniture[n],x=n%2==0?1:5,z=1+n/2*2,
                        w=l.furniture[n]=="bed"||l.furniture[n]=="sofa"?2:1});
                city.buildings.Add(b);
            }
            if(layout==city) Reload();
        }
    }
}
