package cn.ios3.vela;
import android.content.Context;
import android.graphics.*;
import android.util.Base64;
import java.io.*;
import java.util.*;
import java.net.InetAddress;
import java.util.concurrent.TimeUnit;
import java.util.regex.*;
final class Regions {
 final List<String[]> rows=new ArrayList<>();
 final Map<String,Bitmap> cache=new HashMap<>();
 Regions(Context context){
  try(BufferedReader r=new BufferedReader(new InputStreamReader(context.getAssets().open("flags.txt"),"UTF-8"))){
   String row;
   while((row=r.readLine())!=null){
    int cut=row.lastIndexOf(' ');
    rows.add(new String[]{row.substring(0,2),row.substring(3,cut),row.substring(cut+1)});
   }
  }catch(IOException ignored){}
 }
 static String label(String s){return s.replaceFirst("^\\[[A-Z]{2}\\]\\s*","");}
 Bitmap flag(String name){
  String n=name.trim().toUpperCase(Locale.ROOT);
  for(String[] row:rows){
   boolean hit=n.startsWith("["+row[0]+"]");
   if(!n.startsWith("[")){
    hit=n.matches("^"+row[0]+"(?![A-Z]).*");
    for(String alias:row[1].split("\\|"))if(n.contains(alias.toUpperCase(Locale.ROOT)))hit=true;
   }
   if(hit){
    if(!cache.containsKey(row[0])){
     byte[] png=Base64.decode(row[2],Base64.DEFAULT);cache.put(row[0],BitmapFactory.decodeByteArray(png,0,png.length));
    }
    return cache.get(row[0]);
   }
  }
  return null;
 }
 static int ping(String host){
  Process process=null;
  try{
   String ip=InetAddress.getByName(host).getHostAddress();
   if(ip==null||!ip.matches("[0-9.]+"))return -1;
   process=new ProcessBuilder("/system/bin/ping","-c","1","-W","1",ip).start();
   if(!process.waitFor(1500,TimeUnit.MILLISECONDS))return -1;
   try(BufferedReader br=new BufferedReader(new InputStreamReader(process.getInputStream()))){
    String s;while((s=br.readLine())!=null){
     Matcher m=Pattern.compile("time[=<]([0-9.]+)").matcher(s);
     if(m.find())return Math.max(1,Math.round(Float.parseFloat(m.group(1))));
    }
   }
  }catch(Exception ignored){}finally{if(process!=null)process.destroy();}
  return -1;
 }
}
