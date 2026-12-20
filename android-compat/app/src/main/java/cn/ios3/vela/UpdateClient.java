package cn.ios3.vela;
import android.app.AlertDialog;
import android.content.Intent;
import android.content.pm.PackageInfo;
import android.content.pm.PackageManager;
import android.net.Uri;
import android.provider.Settings;
import android.widget.Toast;
import androidx.core.content.FileProvider;
import java.io.*;
import java.net.*;
import java.security.MessageDigest;
import java.util.*;
import java.util.concurrent.atomic.AtomicBoolean;
import org.json.JSONObject;
final class UpdateClient {
 static final String ROOT="https://ios3.cn/downloads/";
 final MainActivity a;
 final AtomicBoolean busy=new AtomicBoolean();
 UpdateClient(MainActivity a){this.a=a;}
 void say(String s){a.ui(()->Toast.makeText(a,s,Toast.LENGTH_LONG).show());}
 void fetch(String name,OutputStream out,int max)throws Exception{
  HttpURLConnection c=(HttpURLConnection)new URL(ROOT+name).openConnection();
  c.setInstanceFollowRedirects(false);c.setUseCaches(false);c.setConnectTimeout(12000);c.setReadTimeout(30000);
  try {
   if(c.getResponseCode()!=200)throw new IOException();
   try(InputStream in=c.getInputStream()){
    byte[] buf=new byte[32768];int n;
    while((n=in.read(buf))!=-1){max-=n;if(max<0)throw new IOException();out.write(buf,0,n);}
   }
  }finally{c.disconnect();}
 }
 void check(boolean manual){
  if(!busy.compareAndSet(false,true))return;
  new Thread(()->{
   try{
    ByteArrayOutputStream out=new ByteArrayOutputStream();
    fetch("olvu-update.json",out,16384);
    JSONObject j=new JSONObject(out.toString("UTF-8"));
    int build=Math.max(j.getInt("build"),j.optInt("androidBuild",0));
    String hash=build>j.getInt("build")?j.getString("androidHash"):j.getString("android");
    if(build<=a.getPackageManager().getPackageInfo(a.getPackageName(),0).versionCode){if(manual)say("当前已是最新版本");return;}
    a.ui(()->{
     if(a.up||a.waitingRetry||a.busy||a.isFinishing()||!a.hasWindowFocus()){if(manual)say("请断开连接后再更新");return;}
     new AlertDialog.Builder(a).setTitle("发现 OLVU 更新").setMessage("下载版本 "+build+" 并打开系统安装器？").setNegativeButton("稍后",null)
      .setPositiveButton("更新",(d,w)->install(build,hash)).show();
    });
   }catch(Exception e){if(manual)say("暂时无法检查更新");}
   finally{busy.set(false);}
  },"olvu-check").start();
 }
 void install(int version,String expected){
  if(!a.getPackageManager().canRequestPackageInstalls()){
   say("如需更新，请允许 OLVU 安装应用后再点检查更新");
   try{a.startActivity(new Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES,Uri.parse("package:"+a.getPackageName())));}catch(Exception ignored){}
   return;
  }
  if(!busy.compareAndSet(false,true))return;
  say("正在下载并验证安装包");
  new Thread(()->{
   File dir=new File(a.getCacheDir(),"updates");dir.mkdirs();
   File f=new File(dir,"release.apk");
   try{
    MessageDigest sha=MessageDigest.getInstance("SHA-256");
    try(OutputStream os=new java.security.DigestOutputStream(new FileOutputStream(f),sha)){
     fetch("OLVU-Android-"+version+".apk",os,150000000);
    }
    StringBuilder h=new StringBuilder();for(byte b:sha.digest())h.append(String.format(Locale.ROOT,"%02x",b&255));
    if(!expected.equals(h.toString()))throw new IOException();
    PackageManager pm=a.getPackageManager();
    PackageInfo me=pm.getPackageInfo(a.getPackageName(),PackageManager.GET_SIGNATURES);
    PackageInfo next=pm.getPackageArchiveInfo(f.getPath(),PackageManager.GET_SIGNATURES);
    if(next==null||!me.packageName.equals(next.packageName)||next.versionCode!=version||version<=me.versionCode||me.signatures==null||me.signatures.length==0||!Arrays.equals(me.signatures,next.signatures))throw new IOException();
    a.ui(()->{
     if(a.up||a.waitingRetry||a.busy){say("请断开连接后再更新");return;}
     try{a.startActivity(new Intent(Intent.ACTION_VIEW).setDataAndType(FileProvider.getUriForFile(a,a.getPackageName()+".update",f),"application/vnd.android.package-archive").addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION));}
     catch(Exception e){say("无法打开系统安装器");}
    });
   }catch(Exception e){f.delete();say("下载或签名验证失败，已取消更新");}finally{busy.set(false);}
  },"olvu-update").start();
 }
}
