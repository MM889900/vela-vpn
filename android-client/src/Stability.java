package cn.ios3.vela;
import android.app.Activity;import android.content.*;import android.os.Build;import android.widget.Toast;
import java.io.*;import java.net.*;import java.util.*;import java.util.concurrent.*;
import javax.net.ssl.*;
/** RC7: multi-target probe, per node/protocol/network cooldown, sanitized diag. */
public final class Stability{
 static final String[][] TARGETS={{"1.1.1.1","one.one.one.one"},{"8.8.8.8","dns.google"},{"9.9.9.9","dns.quad9.net"}};
 static final ConcurrentHashMap<String,Long> coolUntil=new ConcurrentHashMap<>();
 static final ConcurrentHashMap<String,int[]> stats=new ConcurrentHashMap<>(); // ok,fail,streak
 static final ArrayDeque<String> events=new ArrayDeque<>();
 static volatile String lastReason="none";
 static final java.util.concurrent.atomic.AtomicInteger probeGeneration=new java.util.concurrent.atomic.AtomicInteger();
 static final ConcurrentHashMap<Socket,Integer> probeSockets=new ConcurrentHashMap<>();
 public static void cancelProbes(){int g=probeGeneration.incrementAndGet();
  for(Map.Entry<Socket,Integer> e:probeSockets.entrySet()){try{e.getKey().close();}catch(Exception ignored){}}
  probeSockets.clear();log("probes cancelled gen="+g);}
 public static synchronized void log(String e){String s=new java.text.SimpleDateFormat("MM-dd HH:mm:ss").format(new Date())+" "+e;events.addLast(s);while(events.size()>200)events.pollFirst();}
 static String key(String net,String node,String proto){return net+"|"+node+"|"+proto;}
 public static boolean cooling(String net,String node,String proto){Long u=coolUntil.get(key(net,node,proto));return u!=null&&u>System.currentTimeMillis();}
 public static void record(String net,String node,String proto,boolean ok){
  String k=key(net,node,proto);int[] s=stats.computeIfAbsent(k,x->new int[3]);
  synchronized(s){if(ok){s[0]++;s[2]=0;coolUntil.remove(k);}else{s[1]++;s[2]++;long[] cd={60000,180000,600000};coolUntil.put(k,System.currentTimeMillis()+cd[Math.min(s[2]-1,2)]);}}
  log(proto+" "+node+" "+(ok?"ok":"fail streak="+s[2]));if(!ok)lastReason=proto+" probe failed";}
 public static int[] filterAuto(String net,String node,int[] cand,String[] names){
  List<Integer> out=new ArrayList<>();for(int c:cand)if(!cooling(net,node,names[c]))out.add(c);
  int[] r=new int[out.size()];for(int i=0;i<r.length;i++)r[i]=out.get(i);return r;}
 static boolean probeOne(String bind,String ip,String host,int generation){
  Socket s=null;
  try{if(generation!=probeGeneration.get())return false;
   s=new Socket();probeSockets.put(s,generation);
   s.bind(new InetSocketAddress(bind,0));s.connect(new InetSocketAddress(ip,443),5000);
   if(generation!=probeGeneration.get())return false;
   SSLSocket t=(SSLSocket)((SSLSocketFactory)SSLSocketFactory.getDefault()).createSocket(s,host,443,true);
   t.setSoTimeout(5000);SSLParameters p=t.getSSLParameters();p.setEndpointIdentificationAlgorithm("HTTPS");t.setSSLParameters(p);
   t.startHandshake();t.close();return generation==probeGeneration.get();}
  catch(Exception e){return false;}
  finally{if(s!=null){probeSockets.remove(s);try{s.close();}catch(Exception ignored){}}}}
 /** Any target success = healthy. Parallel, first success wins. */
 public static boolean probeFrom(final String bind){
  if(bind==null||bind.isEmpty())return false;
  final int generation=probeGeneration.get();
  ExecutorService ex=Executors.newFixedThreadPool(3);
  try{List<Future<Boolean>> fs=new ArrayList<>();
   for(String[] t:TARGETS)fs.add(ex.submit(()->probeOne(bind,t[0],t[1],generation)));
   long deadline=System.currentTimeMillis()+7000;
   while(generation==probeGeneration.get()&&System.currentTimeMillis()<deadline){boolean pending=false;
    for(Future<Boolean> f:fs){if(f.isDone()){try{if(f.get()){log("probe ok");return true;}}catch(Exception ignored){}}else pending=true;}
    if(!pending)break;Thread.sleep(100);}
   log("probe all targets failed");lastReason="all probe targets failed";return false;
  }catch(Exception e){return false;}finally{ex.shutdownNow();}}
 public static String diag(Activity a){
  StringBuilder b=new StringBuilder();
  b.append("OLVU Android RC7 diag\nversion=3.0.0-rc.7 build=34\n");
  b.append("device=").append(Build.MANUFACTURER).append(" ").append(Build.MODEL).append(" android=").append(Build.VERSION.RELEASE).append("\n");
  b.append(ConnState.dump());
  try{if(Build.VERSION.SDK_INT>=30){android.app.ActivityManager am=(android.app.ActivityManager)a.getSystemService("activity");java.util.List<android.app.ApplicationExitInfo> ex=am.getHistoricalProcessExitReasons(a.getPackageName(),0,5);for(android.app.ApplicationExitInfo e:ex)b.append("exit reason=").append(e.getReason()).append(" status=").append(e.getStatus()).append(" desc=").append(e.getDescription()).append("\n");}}catch(Exception ignored){}
  b.append("time=").append(new Date()).append("\nlastReason=").append(lastReason).append("\n");
  try{String crash=a.getSharedPreferences("health",0).getString("lastCrash","none");
   b.append("lastCrash=").append(crash).append("\n");}catch(Exception ignored){}
  try{File sf=new File(a.getFilesDir(),"olvu-switch.log");
   if(sf.exists()){BufferedReader r=new BufferedReader(new FileReader(sf));String line;
    b.append("switchLog:\n");while((line=r.readLine())!=null)b.append(line).append("\n");r.close();}}
  catch(Exception ignored){}
  try{b.append("dns ios3.cn=").append(InetAddress.getByName("ios3.cn").getHostAddress()).append("\n");}catch(Exception e){b.append("dns ios3.cn=FAIL\n");}
  for(Map.Entry<String,int[]> e:stats.entrySet())b.append("stat ").append(e.getKey()).append(" ok=").append(e.getValue()[0]).append(" fail=").append(e.getValue()[1]).append("\n");
  synchronized(Stability.class){for(String s:events)b.append(s).append("\n");}
  return b.toString();}
 public static final class Diag implements Runnable{final Activity a;public Diag(Activity a){this.a=a;}
  public void run(){new Thread(()->{String d=diag(a);
   a.runOnUiThread(()->{try{File f=new File(a.getExternalFilesDir(null),"olvu-diag.txt");FileWriter w=new FileWriter(f);w.write(d);w.close();
    ClipboardManager c=(ClipboardManager)a.getSystemService("clipboard");c.setPrimaryClip(ClipData.newPlainText("OLVU诊断",d));
    Toast.makeText(a,"诊断已导出并复制："+f.getAbsolutePath(),Toast.LENGTH_LONG).show();}
   catch(Exception e){Toast.makeText(a,"导出失败",Toast.LENGTH_SHORT).show();}});}).start();}}
}
