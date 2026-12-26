package cn.ios3.vela;
/** Process lifetime invariant: never initialize two independent Go runtimes in one process. */
final class NativeEnginePolicy {
    static final int NONE=0,WIRE=1,OLVU=2;
    private int engine;
    synchronized void claim(int family) {
        if(family!=WIRE&&family!=OLVU) throw new IllegalArgumentException("engine");
        if(engine!=NONE&&engine!=family) throw new IllegalStateException("Exit and reopen OLVU before switching WireGuard and VLESS/SS");
        engine=family; // Keep the claim even if native initialization fails: dlclose is not guaranteed.
    }
    synchronized int[] candidates(int selected,int failed) {
        if(selected<0||selected>3)return new int[0];
        if(selected!=0){
            int family=selected==1?WIRE:OLVU;
            return engine==NONE||engine==family?new int[]{selected}:new int[0];
        }
        if(engine==WIRE)return new int[]{1};
        if(engine==OLVU)return failed==2?new int[]{3,2}:new int[]{2,3};
        return failed==2?new int[]{3,2,1}:failed==1?new int[]{2,3,1}:new int[]{2,3,1};
    }
}
