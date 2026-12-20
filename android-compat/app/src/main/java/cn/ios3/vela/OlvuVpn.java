package cn.ios3.vela;

import android.app.*;
import android.content.*;
import android.net.VpnService;
import android.os.*;
import java.net.*;
import java.io.*;
import java.util.concurrent.*;
import javax.net.ssl.*;
import org.json.*;

public final class OlvuVpn extends VpnService {
    private static native int startCore(String cfg,int fd);
    private static native void stopCore();
    private static volatile OlvuVpn instance;
    private static volatile CompletableFuture<OlvuVpn> waiting;
    private static final String LOCAL="172.29.252.1";
    private boolean started;
    public int onStartCommand(Intent i,int flags,int id){
        NotificationManager nm=getSystemService(NotificationManager.class);
        nm.createNotificationChannel(new NotificationChannel("olvu-vpn","VPN 连接",NotificationManager.IMPORTANCE_LOW));
        Intent open=new Intent(this,MainActivity.class).addFlags(Intent.FLAG_ACTIVITY_SINGLE_TOP);
        startForeground(31,new Notification.Builder(this,"olvu-vpn").setSmallIcon(R.drawable.olvu_mark)
          .setContentTitle("OLVU").setContentText("VPN 服务运行中").setOngoing(true)
          .setContentIntent(PendingIntent.getActivity(this,0,open,PendingIntent.FLAG_IMMUTABLE)).build());
        instance=this;
        CompletableFuture<OlvuVpn> future=waiting;
        if(future!=null)future.complete(this);else stopSelf();
        return START_NOT_STICKY;
    }
    public void onRevoke(){shutdown();stopSelf();}
    public void onDestroy(){shutdown();super.onDestroy();}
    private synchronized void shutdown(){
        if(started){stopCore();started=false;}
        if(instance==this)instance=null;
        stopForeground(STOP_FOREGROUND_REMOVE);
    }
    static void halt(){
        OlvuVpn v=instance;
        if(v!=null){v.shutdown();v.stopSelf();}
    }
    static void launch(Context ctx,JSONObject profile,int mode,String routes) throws Exception{
        try{System.loadLibrary("olvu");}catch(LinkageError e){throw new IOException("ABI",e);}
        CompletableFuture<OlvuVpn> f=new CompletableFuture<>();waiting=f;
        try{
            ctx.startForegroundService(new Intent(ctx,OlvuVpn.class));
            f.get(8,TimeUnit.SECONDS).begin(profile,mode,routes);
            if(!probe()&&!probe())throw new IOException("probe");
        }catch(Exception e){halt();throw e;}finally{waiting=null;}
    }
    // Split only the prefix containing the gateway to avoid routing the outer socket into itself.
    private void add(Builder b,long base,int mask,long remote)throws Exception{
        long span=1L<<(32-mask);
        if(remote<base||remote>=base+span){
            b.addRoute(InetAddress.getByAddress(new byte[]{(byte)(base>>24),(byte)(base>>16),(byte)(base>>8),(byte)base}),mask);return;
        }
        if(mask==32)return;
        add(b,base,mask+1,remote);add(b,base+span/2,mask+1,remote);
    }
    private static long ip(InetAddress addr){long n=0;for(byte x:addr.getAddress())n=(n<<8)|(x&255);return n;}
    private synchronized void begin(JSONObject p,int mode,String routes)throws Exception{
        JSONObject x=p.getJSONObject("proxy");
        InetAddress endpoint=null;
        for(InetAddress addr:InetAddress.getAllByName(p.getString("host")))if(addr instanceof Inet4Address){endpoint=addr;break;}
        if(endpoint==null)throw new IOException("IPv4");
        Builder b=new Builder().setSession("OLVU").setMtu(1380).addAddress(LOCAL,30)
          .addAddress("fdfe:ab12::1",126).addDnsServer("1.1.1.1");
        for(String prefix:routes.split(", ")){
            String[] pair=prefix.split("/");int mask=Integer.parseInt(pair[1]);
            if(pair[0].contains(":"))b.addRoute(pair[0],mask);
            else add(b,ip(InetAddress.getByName(pair[0])),mask,ip(endpoint));
        }
        JSONObject outbound=new JSONObject().put("server",endpoint.getHostAddress()).put("tag","remote")
          .put("server_port",x.getInt(mode==2?"vlessPort":"ssPort"));
        if(mode==2){
            JSONObject reality=new JSONObject().put("enabled",true).put("public_key",x.getString("realityKey")).put("short_id",x.getString("shortId"));
            JSONObject tls=new JSONObject().put("enabled",true).put("server_name",x.getString("serverName"))
                .put("utls",new JSONObject().put("enabled",true).put("fingerprint","chrome")).put("reality",reality);
            outbound.put("type","vless").put("uuid",x.getString("uuid")).put("flow","xtls-rprx-vision").put("tls",tls);
        }else outbound.put("type","shadowsocks").put("method","2022-blake3-aes-256-gcm")
            .put("password",x.getString("serverPassword")+":"+x.getString("password"));
        JSONObject tun=new JSONObject().put("type","tun").put("interface_name","olvu").put("mtu",1380)
            .put("address",new JSONArray().put(LOCAL+"/30").put("fdfe:ab12::1/126")).put("stack","gvisor").put("auto_route",false);
        JSONObject cfg=new JSONObject().put("log",new JSONObject().put("disabled",true))
            .put("inbounds",new JSONArray().put(tun)).put("outbounds",new JSONArray().put(outbound))
            .put("route",new JSONObject().put("rules",new JSONArray().put(new JSONObject().put("port",53).put("action","hijack-dns"))))
            .put("dns",new JSONObject().put("servers",new JSONArray().put(new JSONObject().put("type","tcp").put("server","1.1.1.1").put("detour","remote"))));
        try(ParcelFileDescriptor tunFd=b.establish()){
            if(tunFd==null)throw new IOException("VPN");
            int result=startCore(cfg.toString(),tunFd.detachFd());
            if(result!=0)throw new IOException("core "+result);
            started=true;
        }
    }
    static boolean alive(){return instance!=null;}
    static boolean probe(){
        if(instance==null)return false;
        try(Socket tcp=new Socket()){
            tcp.bind(new InetSocketAddress(LOCAL,0));tcp.connect(new InetSocketAddress("1.1.1.1",443),6000);
            try(SSLSocket tls=(SSLSocket)((SSLSocketFactory)SSLSocketFactory.getDefault()).createSocket(tcp,"one.one.one.one",443,true)){
                tls.setSoTimeout(6000);SSLParameters params=tls.getSSLParameters();params.setEndpointIdentificationAlgorithm("HTTPS");tls.setSSLParameters(params);tls.startHandshake();return true;
            }
        }catch(Exception e){return false;}
    }
}
