package cn.ios3.vela;
import android.content.Context;
import android.util.Log;
import com.wireguard.android.backend.GoBackend;
final class NativeEngineGate {
    private static final NativeEnginePolicy policy=new NativeEnginePolicy();
    private static GoBackend backend;
    static synchronized GoBackend currentWire(){return backend;}
    static synchronized GoBackend wire(Context c){
        policy.claim(NativeEnginePolicy.WIRE);
        if(backend==null){
            Log.i("OLVU","Native engine selected: WireGuard"); 
            backend=new GoBackend(c.getApplicationContext());
        }
        return backend;
    }
    static synchronized void loadOlvu(String name){
        policy.claim(NativeEnginePolicy.OLVU);
        Log.i("OLVU","Native engine selected: VLESS/SS");
        System.loadLibrary(name);
    }
    static int[] candidates(int selected,int failed){return policy.candidates(selected,failed);}
}
