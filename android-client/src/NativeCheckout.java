package cn.ios3.vela;
import android.app.Activity;import android.graphics.*;import android.os.*;import android.util.Base64;import android.view.Gravity;import android.widget.*;
import org.json.JSONObject;import java.io.*;import java.net.*;import java.time.Instant;
public final class NativeCheckout{static String cacheId;static Bitmap cacheBm;
 public static void add(final Activity a,LinearLayout box,final String id,String deadline){
  TextView badge=new TextView(a);badge.setText("⬢ BSC · BEP20 网络 · 仅限此网络");badge.setTextSize(16);badge.setTextColor(0xFF8A4B15);badge.setGravity(Gravity.CENTER);badge.setPadding(0,20,0,4);box.addView(badge);final TextView t=new TextView(a);t.setTextSize(22);t.setTextColor(0xFFB42318);t.setGravity(Gravity.CENTER);t.setPadding(0,24,0,8);box.addView(t);
  final ImageView iv=new ImageView(a);LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(420,420);lp.gravity=Gravity.CENTER;iv.setLayoutParams(lp);box.addView(iv);if(id.equals(cacheId)&&cacheBm!=null)iv.setImageBitmap(cacheBm);
  final long end;try{end=Instant.parse(deadline).toEpochMilli();}catch(Exception e){t.setText("剩余付款时间 --:--");return;}
  final Handler h=new Handler(Looper.getMainLooper());
  h.post(new Runnable(){public void run(){long s=Math.max(0,(end-System.currentTimeMillis()+999)/1000);t.setText("剩余付款时间  "+String.format("%02d:%02d",s/60,s%60));if(s>0&&t.isAttachedToWindow())h.postDelayed(this,1000);}});
  new Thread(()->{try{HttpURLConnection c=(HttpURLConnection)new URL("https://ios3.cn/api/checkout?id="+URLEncoder.encode(id,"UTF-8")).openConnection();c.setConnectTimeout(10000);c.setReadTimeout(15000);BufferedReader r=new BufferedReader(new InputStreamReader(c.getInputStream(),"UTF-8"));StringBuilder sb=new StringBuilder();String l;while((l=r.readLine())!=null)sb.append(l);String qr=new JSONObject(sb.toString()).optString("qr");if(qr.contains(","))qr=qr.substring(qr.indexOf(',')+1);byte[] b=Base64.decode(qr,Base64.DEFAULT);final Bitmap bm=BitmapFactory.decodeByteArray(b,0,b.length);cacheId=id;cacheBm=bm;a.runOnUiThread(()->iv.setImageBitmap(bm));}catch(Exception ignored){}}).start();
 }
 public static void render(final Activity a,LinearLayout box,JSONObject o,final Runnable refresh){
  try{
   TextView sub=new TextView(a);sub.setText("待支付 · 套餐 "+o.optString("title")+" · "+o.optInt("months")+" 个月");sub.setGravity(Gravity.CENTER);sub.setTextColor(0xFF52617A);box.addView(sub);
   TextView lab=new TextView(a);lab.setText("实际应到账");lab.setGravity(Gravity.CENTER);lab.setTextColor(0xFF315ACC);lab.setTextSize(15);lab.setPadding(0,18,0,0);box.addView(lab);
   TextView amt=new TextView(a);amt.setText(o.optString("cryptoAmount")+" USDT");amt.setGravity(Gravity.CENTER);amt.setTextSize(44);amt.setTextColor(0xFF16243F);box.addView(amt);
   TextView pill=new TextView(a);pill.setGravity(Gravity.CENTER);pill.setTextSize(16);box.addView(pill);
   final long end=Instant.parse(o.optString("deadline")).toEpochMilli();final Handler h=new Handler(Looper.getMainLooper());
   h.post(new Runnable(){public void run(){long s=Math.max(0,(end-System.currentTimeMillis()+999)/1000);pill.setText("⬢ BSC · BEP20    ◷ "+String.format("%02d:%02d",s/60,s%60));if(s>0&&pill.isAttachedToWindow())h.postDelayed(this,1000);}});
   final ImageView iv=new ImageView(a);LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(450,450);lp.gravity=Gravity.CENTER;lp.topMargin=24;iv.setLayoutParams(lp);box.addView(iv);
   String id=o.optString("id");if(id.equals(cacheId)&&cacheBm!=null)iv.setImageBitmap(cacheBm);else fetchQr(a,iv,id);
   TextView addr=new TextView(a);addr.setText("收款地址 · 仅限 BEP20 网络\n"+o.optString("payUrl"));addr.setGravity(Gravity.CENTER);addr.setTextSize(12);addr.setPadding(12,14,12,0);box.addView(addr);
   LinearLayout row=new LinearLayout(a);row.setOrientation(LinearLayout.HORIZONTAL);box.addView(row);
   Button b1=new Button(a);b1.setText("复制金额");b1.setOnClickListener(v->copy(a,o.optString("cryptoAmount")));row.addView(b1,new LinearLayout.LayoutParams(0,-2,1));
   Button b2=new Button(a);b2.setText("复制地址");b2.setOnClickListener(v->copy(a,o.optString("payUrl")));row.addView(b2,new LinearLayout.LayoutParams(0,-2,1));
   TextView warn=new TextView(a);warn.setText("手续费另外承担，到账金额须与订单一致");warn.setGravity(Gravity.CENTER);warn.setTextSize(12);warn.setTextColor(0xFF8A6D1F);warn.setPadding(0,12,0,8);box.addView(warn);
   Button q=new Button(a);q.setText("查询支付结果");q.setOnClickListener(v->{if(refresh!=null)refresh.run();});box.addView(q);
  }catch(Exception ignored){}
 }
 static void copy(Activity a,String t){android.content.ClipboardManager c=(android.content.ClipboardManager)a.getSystemService("clipboard");c.setPrimaryClip(android.content.ClipData.newPlainText("付款信息",t));Toast.makeText(a,"已复制",Toast.LENGTH_SHORT).show();}
 static void fetchQr(final Activity a,final ImageView iv,final String id){new Thread(()->{try{HttpURLConnection c=(HttpURLConnection)new URL("https://ios3.cn/api/checkout?id="+URLEncoder.encode(id,"UTF-8")).openConnection();BufferedReader r=new BufferedReader(new InputStreamReader(c.getInputStream(),"UTF-8"));StringBuilder sb=new StringBuilder();String l;while((l=r.readLine())!=null)sb.append(l);String qr=new JSONObject(sb.toString()).optString("qr");if(qr.contains(","))qr=qr.substring(qr.indexOf(',')+1);byte[] b=Base64.decode(qr,Base64.DEFAULT);final Bitmap bm=BitmapFactory.decodeByteArray(b,0,b.length);cacheId=id;cacheBm=bm;a.runOnUiThread(()->iv.setImageBitmap(bm));}catch(Exception ignored){}}).start();}
}
