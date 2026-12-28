package cn.ios3.vela;
import java.util.ArrayDeque;
import java.util.concurrent.atomic.AtomicBoolean;
/** Build34: single source of truth for connection lifecycle.
 *  Illegal transitions are rejected and logged instead of corrupting state. */
public final class ConnState {
    public static final int IDLE=0, CONNECTING=1, CONNECTED=2, SWITCHING=3, RECOVERING=4, DISCONNECTED=5;
    private static final String[] NAMES={"IDLE","CONNECTING","CONNECTED","SWITCHING","RECOVERING","DISCONNECTED"};
    private static int state=IDLE;
    private static long generation=0;
    private static final ArrayDeque<String> history=new ArrayDeque<>();
    private static final AtomicBoolean SWITCH_LOCK=new AtomicBoolean(false);
    private ConnState(){}
    public static synchronized int get(){return state;}
    public static synchronized long generation(){return generation;}
    public static String name(int s){return s>=0&&s<NAMES.length?NAMES[s]:"?"+s;}
    private static boolean allowed(int from,int to){
        if(from==to)return true;
        switch(from){
            case IDLE: return to==CONNECTING||to==SWITCHING;
            case CONNECTING: return to==CONNECTED||to==DISCONNECTED||to==SWITCHING||to==RECOVERING;
            case CONNECTED: return to==SWITCHING||to==RECOVERING||to==DISCONNECTED;
            case SWITCHING: return to==CONNECTING||to==CONNECTED||to==RECOVERING||to==DISCONNECTED;
            case RECOVERING: return to==CONNECTING||to==CONNECTED||to==DISCONNECTED||to==SWITCHING;
            case DISCONNECTED: return to==IDLE||to==CONNECTING||to==SWITCHING;
            default: return false;
        }
    }
    public static synchronized boolean to(int next,String why){
        if(!allowed(state,next)){log("REJECT "+name(state)+"->"+name(next)+" "+why);return false;}
        log(name(state)+"->"+name(next)+" "+why);state=next;generation++;return true;
    }
    /** Only one protocol switch may run; concurrent attempts lose. */
    public static boolean beginSwitch(){if(!SWITCH_LOCK.compareAndSet(false,true))return false;to(SWITCHING,"beginSwitch");return true;}
    public static void endSwitch(boolean connected){to(connected?CONNECTED:DISCONNECTED,"endSwitch");SWITCH_LOCK.set(false);}
    public static boolean switching(){return SWITCH_LOCK.get();}
    private static void log(String e){
        String s=new java.text.SimpleDateFormat("MM-dd HH:mm:ss").format(new java.util.Date())+" "+e;
        history.addLast(s);while(history.size()>100)history.pollFirst();
        try{Stability.log("state "+e);}catch(Throwable ignored){}
    }
    public static synchronized String dump(){
        StringBuilder b=new StringBuilder("connState=").append(name(state)).append(" gen=").append(generation).append("\n");
        for(String s:history)b.append(s).append("\n");return b.toString();
    }
    // test-only reset (JVM tests; not called by app code paths)
    static synchronized void resetForTest(){state=IDLE;generation=0;history.clear();SWITCH_LOCK.set(false);}
}
