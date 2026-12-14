namespace MSKF
{
    // Bounded per-map admission. No pending pawn references, no threads.
    // Deferral is not a failed search and must not consume the replan limit.
    public sealed class PathAdmission
    {
        private int lastTick=int.MinValue,windowStart=int.MinValue,used;
        public bool TryAcquire(int tick)
        {
            if(lastTick!=int.MinValue&&tick<lastTick){lastTick=windowStart=int.MinValue;used=0;}
            if(windowStart==int.MinValue||(long)tick-windowStart>=60){windowStart=tick;used=0;}
            if(tick==lastTick||used>=8)return false;
            lastTick=tick;used++;return true;
        }
        public static int Delay(int id)=>15+(int)((uint)id%15u);
    }
}
