package cn.ios3.vela;
/** Times are elapsedRealtime milliseconds. Do not treat transport loss as a permission grant. */
final class LinkHealth {
 private int misses, retries;
 private long probeDue,window;
 static boolean temporary(int code){return code==408||code==429||code>=500&&code<=599;}
 static boolean stale(long now,long last){return now-last>=65000;}
 void connected(long now){misses=0;probeDue=now+20000;}
 boolean due(long now){return now>=probeDue;}
 boolean suspect(){return misses>0;}
 boolean failed(boolean ok,long now){
   if(ok){connected(now);return false;}
   probeDue=now+5000;
   return ++misses>=3;
 }
 void reset(){retries=0;window=0;}
 long retry(long now){
   if(now-window>=300000){window=now;retries=0;}
   if(retries>=3)return -1;
   if(retries==0)window=now;
   return 2000L<<(retries++);
 }
}
