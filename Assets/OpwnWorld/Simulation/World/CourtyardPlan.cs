namespace OpwnWorld.Sim
{
    // Rear recess in cell coordinates. The service door opens through the
    // rear wall of the main hall. Wings share their inside edge with the hall.
    public readonly struct CourtyardPlan
    {
        public readonly int left,right,row;
        public int Door=>left+1;
        public bool Active=>right>left;
        CourtyardPlan(int left,int row) { this.left=left;right=left+4;this.row=row; }
        public static CourtyardPlan For(BuildingDef b)
        {
            if(b==null || b.door.side!="S" || b.floors>1) return default;
            int left=b.courtyardLeft;
            if(left>=5 && b.d>=10 && (left+4==b.w || left+9<=b.w)) return new CourtyardPlan(left,b.d-4);
            if(b.placeId=="casa_shows" && b.w==16 && b.d==12) return new CourtyardPlan(6,8);
            if(b.placeId=="g_lago_library_1" && b.w==14 && b.d==11) return new CourtyardPlan(10,7);
            return default;
        }
    }
}
