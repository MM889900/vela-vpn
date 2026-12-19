package cn.ios3.vela;

import android.app.AlertDialog;
import android.content.ClipData;
import android.content.ClipboardManager;
import android.content.Context;
import android.content.Intent;
import android.content.res.ColorStateList;
import android.net.Uri;
import android.os.Handler;
import android.os.Looper;
import android.view.Gravity;
import android.view.View;
import android.widget.*;
import org.json.*;
import java.util.*;
import static cn.ios3.vela.MainActivity.*;
import static cn.ios3.vela.MobileCommercePolicy.*;

/** All account data and order writes use MainActivity's serialized, authenticated API. */
final class MobileShop {
    final MainActivity a;
    final LinearLayout renew, checkout, orders, detail;
    final Handler handler=new Handler(Looper.getMainLooper());
    JSONObject catalog, selectedPlan, visibleOrder;
    List<Method> methods=Collections.emptyList();
    Method selectedMethod;
    int period=1, orderPage=1, detailPage=1, tries=0;
    String requestId="", requestChoice="";
    boolean foreground;
    final Runnable poll=this::pollTick;
    private void pollTick(){
        if(foreground && a.signedIn && "order".equals(a.page) && pending() && tries<18){
            if(a.busy){schedule(3000);return;}
            tries++;refreshOrder();
        }
    }
    private static final class Method {
        final String label, channel, id;final long bps,fixed;
        Method(String label,String channel,String id,long bps,long fixed){this.label=label;this.channel=channel;this.id=id;this.bps=bps;this.fixed=fixed;}
    }
    MobileShop(MainActivity a){
        this.a=a;
        renew=page(); checkout=page(); orders=page(); detail=page();
    }
    LinearLayout page(){
        LinearLayout p=a.add(a.box,new LinearLayout(a));p.setOrientation(1);p.setPadding(0,0,0,0);return p;
    }
    static String value(JSONObject o,String k){
        return o==null||o.isNull(k)?"":o.optString(k,"");
    }
    static JSONArray array(JSONObject o,String k){
        JSONArray arr=o==null?null:o.optJSONArray(k);return arr==null?new JSONArray():arr;
    }
    void heading(LinearLayout p,String text){p.removeAllViews();a.section(p,text);}
    void quiet(LinearLayout p,String s){a.title(p,s,13).setTextColor(MUTED);}
    void loading(LinearLayout p,String title){heading(p,title);quiet(p,"正在获取平台数据…");}
    void open(){
        if(!a.signedIn||a.busy)return;
        a.screen("renew");loading(renew,"套餐续费");a.secondary(a.button(renew,"重试加载",this::open));
        a.task(()->{
            JSONObject data=a.request("user?page=1",null);
            a.ui(()->{if(!a.signedIn)return;catalog=data;methods=methods(data);a.updateAccount(data);drawPlans();});
            a.note("");
        });
    }
    static List<Method> methods(JSONObject data){
        List<Method> out=new ArrayList<>();JSONArray list=array(data,"methods");
        for(int i=0;i<list.length();i++){
            JSONObject m=list.optJSONObject(i);if(m==null)continue;
            String c=channel(value(m,"kind")),id=value(m,"id");
            long bps=m.optLong("bps",-1),fee=m.optLong("fixedFen",-1);
            if(!("ALIPAY".equals(c)||"WECHAT".equals(c))||id.isEmpty()||bps<0||fee<0)continue;
            String label=value(m,"label");out.add(new Method(label.isEmpty()?channelLabel(c):label,c,id,bps,fee));
        }
        JSONArray channels=array(data,"channels");
        for(int i=0;i<channels.length();i++){
            String c=channel(channels.optString(i));if(!c.isEmpty())out.add(new Method(channelLabel(c),c,"",0,0));
        }
        return out;
    }
    boolean eligible(JSONObject p){
        JSONObject current=catalog==null?null:catalog.optJSONObject("access");
        return allowedPlan(value(current,"until"),value(current,"title"),current==null?-1:current.optInt("tier",-1),current==null?-1:current.optInt("slots",-1),value(p,"title"),p.optInt("tier",-2),p.optInt("slots",-2),System.currentTimeMillis());
    }
    void drawPlans(){
        heading(renew,"套餐续费");
        JSONObject current=catalog==null?null:catalog.optJSONObject("access");
        if(current!=null){
            LinearLayout c=a.card(renew);a.title(c,"当前会员",12).setTextColor(MUTED);
            a.title(c,value(current,"title"),18).setTypeface(MEDIUM);
            quiet(c,active(value(current,"until"),System.currentTimeMillis())?"到期 "+a.deviceDate(current,"until")+" · "+current.optInt("slots")+" 台设备":"套餐已到期");
        }
        if(methods.isEmpty()){
            LinearLayout c=a.card(renew);a.title(c,"暂未开放支付",16).setTypeface(MEDIUM);
            quiet(c,"可查看所有在售套餐；支付通道开通后即可下单。");
        }
        JSONArray plans=array(catalog,"plans");
        if(plans.length()==0)quiet(renew,"当前暂无在售套餐。");
        for(int i=0;i<plans.length();i++){
            JSONObject p=plans.optJSONObject(i);if(p==null||value(p,"id").isEmpty())continue;
            LinearLayout card=a.card(renew);
            a.title(card,value(p,"title"),19).setTypeface(SEMIBOLD);
            quiet(card,p.optLong("gib")+" GiB/月  ·  "+p.optInt("slots")+" 台设备");
            boolean allow=eligible(p);
            LinearLayout row=a.add(card,new LinearLayout(a));row.setPadding(a.dp(4),a.dp(6),a.dp(4),a.dp(4));row.setOrientation(0);
            for(int j=0;j<3;j++){
                final int m=months(j);long fen=p.optLong(priceKey(m),-1);
                LinearLayout tile=new LinearLayout(a);tile.setOrientation(1);tile.setGravity(Gravity.CENTER);tile.setPadding(a.dp(3),a.dp(12),a.dp(3),a.dp(12));
                LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(0,-2,1);lp.setMargins(a.dp(3),0,a.dp(3),0);row.addView(tile,lp);
                boolean selectable=fen>0&&allow&&!methods.isEmpty();
                tile.setBackground(a.outline(selectable?0xfff2f5ff:PAPER,12,selectable?0xffdce4fb:LINE));
                TextView label=a.center(tile,period(m),12);label.setTextColor(MUTED);label.setPadding(0,0,0,a.dp(5));
                TextView price=a.center(tile,fen>0?money(fen):"—",17);price.setTypeface(MEDIUM);price.setTextColor(selectable?BLUE:INK);price.setPadding(0,0,0,0);
                tile.setContentDescription(period(m)+" "+(fen>0?money(fen):"不可用"));
                if(selectable){tile.setClickable(true);tile.setFocusable(true);tile.setOnClickListener(v->choose(p,m));}
            }
            if(!allow)quiet(card,"当前权益仍有效，到期后可切换此套餐。");
        }
        a.secondary(a.button(renew,"刷新套餐与支付方式",this::open));
        a.menuRow(a.card(renew),"orders","订单记录",()->openOrders(1),false);
    }
    void choose(JSONObject p,int m){
        if(a.busy||methods.isEmpty()||!eligible(p)||p.optLong(priceKey(m),-1)<=0)return;
        selectedPlan=p;period=m;selectedMethod=methods.get(0);a.screen("checkout");drawCheckout();
    }
    void drawCheckout(){
        heading(checkout,"确认订单");
        long base=selectedPlan.optLong(priceKey(period),-1);
        LinearLayout info=a.card(checkout);a.title(info,value(selectedPlan,"title"),21).setTypeface(SEMIBOLD);
        quiet(info,period(period)+" · "+period+" 个月 · "+selectedPlan.optLong("gib")+" GiB/月 · "+selectedPlan.optInt("slots")+" 台设备");
        a.title(info,money(base),26).setTypeface(MEDIUM);
        LinearLayout options=a.card(checkout);a.title(options,"支付方式",15).setTypeface(MEDIUM);
        for(Method m:methods){
            LinearLayout row=new LinearLayout(a);row.setOrientation(0);row.setGravity(Gravity.CENTER_VERTICAL);row.setPadding(a.dp(10),a.dp(8),a.dp(6),a.dp(8));
            options.addView(row,new LinearLayout.LayoutParams(-1,-2));
            TextView label=new TextView(a);label.setText(m.label);label.setTextSize(15);label.setTextColor(INK);label.setTypeface(MEDIUM);row.addView(label,new LinearLayout.LayoutParams(0,-2,1));
            RadioButton radio=new RadioButton(a);radio.setChecked(m==selectedMethod);radio.setButtonTintList(ColorStateList.valueOf(BLUE));radio.setOnClickListener(v->{selectedMethod=m;drawCheckout();});
            row.addView(radio,new LinearLayout.LayoutParams(-2,a.dp(42)));row.setOnClickListener(v->{selectedMethod=m;drawCheckout();});
            if(m!=methods.get(methods.size()-1))a.divider(options);
        }
        LinearLayout cost=a.card(checkout);
        long total;
        try{total=total(base,selectedMethod.bps,selectedMethod.fixed);}catch(Exception ex){quiet(cost,"价格信息异常，请刷新套餐。");return;}
        a.keyValue(cost,"套餐金额",money(base));a.keyValue(cost,"手续费",money(total-base));a.divider(cost);
        a.keyValue(cost,"应付金额",money(total),true);
        Button confirm=a.button(checkout,"确认下单 · "+money(total),()->confirm(total));confirm.setTextSize(16);
        quiet(checkout,"下单后请核对收银台金额，开通状态以平台支付结果为准。");
    }
    void confirm(long total){
        if(a.busy||!a.signedIn||selectedPlan==null||selectedMethod==null)return;
        JSONObject plan=selectedPlan;Method m=selectedMethod;int months=period;
        String choice=value(plan,"id")+"|"+months+"|"+m.channel+"|"+m.id;
        // Reuse the exact idempotency key if the result of a previous request is unknown.
        if(!choice.equals(requestChoice)||requestId.isEmpty()){requestChoice=choice;requestId=UUID.randomUUID().toString();}
        String id=requestId;
        new AlertDialog.Builder(a).setTitle("确认下单")
          .setMessage(value(plan,"title")+" · "+months+" 个月\n"+m.label+"\n应付 "+money(total))
          .setNegativeButton("取消",null).setPositiveButton("创建订单",(dialog,which)->{
            if(a.busy||!a.signedIn)return;
            a.task(()->{
                JSONObject payload=new JSONObject().put("planId",value(plan,"id")).put("months",months).put("channel",m.channel).put("requestId",id);
                if(!m.id.isEmpty())payload.put("epayId",m.id);
                JSONObject result=a.request("order",payload);
                if(value(result,"id").isEmpty())throw new MainActivity.Refused("订单响应不完整，请到订单记录核对");
                a.ui(()->{if(!a.signedIn)return;requestId="";requestChoice="";showOrder(result,1);});
                a.note("");
            });
          }).show();
    }
    void openOrders(int p){
        if(!a.signedIn||a.busy)return;
        orderPage=Math.max(1,p);int target=orderPage;
        a.screen("orders");loading(orders,"订单记录");a.secondary(a.button(orders,"重试加载",()->openOrders(target)));
        a.task(()->{JSONObject d=a.request("user?page="+target,null);a.ui(()->{if(a.signedIn&&"orders".equals(a.page)){a.updateAccount(d);drawOrders(d,target);}});a.note("");});
    }
    void drawOrders(JSONObject d,int p){
        heading(orders,"订单记录");JSONArray rows=array(d,"sales");
        if(rows.length()==0)quiet(orders,"暂无订单。");
        for(int i=0;i<rows.length();i++){
            JSONObject order=rows.optJSONObject(i);if(order==null)continue;
            LinearLayout c=a.card(orders);a.keyValue(c,value(order,"title"),money(order.optLong("totalFen")),true);
            quiet(c,order.optInt("months")+" 个月 · "+orderStatus(value(order,"state"))+" · "+a.deviceDate(order,"created"));
            a.menuRow(c,"orders","查看订单",()->showOrder(order,p),false);
        }
        LinearLayout row=a.add(orders,new LinearLayout(a));row.setGravity(Gravity.CENTER);row.setPadding(0,0,0,0);
        Button prev=a.button(row,"上一页",()->openOrders(p-1)),next=a.button(row,"下一页",()->openOrders(p+1));
        for(Button b:new Button[]{prev,next}){a.secondary(b);LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(0,-2,1);lp.setMargins(a.dp(3),0,a.dp(3),0);b.setLayoutParams(lp);}
        prev.setEnabled(p>1);next.setEnabled(rows.length()==20);
        a.secondary(a.button(orders,"刷新订单",()->openOrders(p)));
    }
    boolean pending(){return visibleOrder!=null&&"PENDING".equals(value(visibleOrder,"state"));}
    void showOrder(JSONObject o,int p){
        if(!a.signedIn)return;
        visibleOrder=o;detailPage=p;tries=0;a.screen("order");drawOrder();schedule(5000);
    }
    void drawOrder(){
        heading(detail,"订单详情");JSONObject o=visibleOrder;if(o==null)return;
        LinearLayout c=a.card(detail);
        TextView status=a.title(c,orderStatus(value(o,"state")),16);status.setTextColor("PAID".equals(value(o,"state"))?STATUS_GREEN:BLUE);status.setTypeface(MEDIUM);
        a.title(c,money(o.optLong("totalFen")),32).setTypeface(SEMIBOLD);
        a.keyValue(c,"套餐",value(o,"title"));
        a.keyValue(c,"周期",o.optInt("months")+" 个月");
        a.keyValue(c,"支付方式",channelLabel(value(o,"channel")));
        a.keyValue(c,"订单编号",value(o,"id"));
        if(!pending()){
            if("PAID".equals(value(o,"state"))){quiet(c,"平台已确认收款。会员信息已更新或将在刷新后更新。");a.button(detail,"返回首页",()->a.screen("home"));}
            a.secondary(a.button(detail,"返回订单记录",()->openOrders(1)));return;
        }
        String deadline=value(o,"deadline");
        if(!deadline.isEmpty())quiet(c,"支付截止 "+a.deviceDate(o,"deadline"));
        boolean expired=!deadline.isEmpty()&&!active(deadline,System.currentTimeMillis());
        String url=value(o,"payUrl");
        if(expired){quiet(c,"订单已超过支付期限，请先查询结果，不要继续付款。");}
        else if("USDT".equals(value(o,"channel"))){
            String amount=value(o,"cryptoAmount");
            if(cryptoAddress(url)&&positiveAmount(amount)){
                a.title(c,amount+" USDT",22).setTypeface(MEDIUM);quiet(c,"网络：TRC20 · 收款地址");
                a.title(c,url,13).setTextIsSelectable(true);
                a.secondary(a.button(c,"复制收款地址",()->copy(url)));a.secondary(a.button(c,"复制金额",()->copy(amount)));
            }else quiet(c,"收款信息未生成，请刷新订单。");
        }else if(!host(url).isEmpty()){
            quiet(c,"收银台 · "+host(url));
            a.button(c,"前往支付",()->openCashier(o));
        }else quiet(c,"收款链接尚未生成或不符合 HTTPS 要求，请刷新订单。");
        a.secondary(a.button(detail,"查询支付结果",()->{tries=0;refreshOrder();}));
        a.menuRow(a.card(detail),"orders","所有订单",()->openOrders(1),false);
    }
    void openCashier(JSONObject o){
        if(a.busy||!a.signedIn||!pending()||o!=visibleOrder)return;
        String url=value(o,"payUrl"),deadline=value(o,"deadline");
        if(host(url).isEmpty()||(!deadline.isEmpty()&&!active(deadline,System.currentTimeMillis()))){a.note("支付链接无效或订单已过期，请查询结果");return;}
        // No embedded WebView, no cookie forwarding. Only the explicitly chosen hosted checkout.
        try{a.startActivity(new Intent(Intent.ACTION_VIEW,Uri.parse(url)));}
        catch(Exception ex){a.note("未找到可打开收银台的应用");}
    }
    void copy(String s){((ClipboardManager)a.getSystemService(Context.CLIPBOARD_SERVICE)).setPrimaryClip(ClipData.newPlainText("付款信息",s));a.note("已复制");}
    void refreshOrder(){
        if(a.busy||!a.signedIn||visibleOrder==null)return;
        String id=value(visibleOrder,"id");int p=detailPage;
        a.task(()->{
            JSONObject data;
            try {data=a.request("user?page="+p,null);}
            catch(Exception e){a.ui(()->{if(visibleOrder!=null&&id.equals(value(visibleOrder,"id")))schedule(8000);});throw e;}
            JSONObject found=find(data,id);if(found==null&&p!=1){data=a.request("user?page=1",null);found=find(data,id);}
            JSONObject result=found, latest=data;
            a.ui(()->{
                if(!a.signedIn)return;
                a.updateAccount(latest);
                if(!"order".equals(a.page)||visibleOrder==null||!id.equals(value(visibleOrder,"id")))return;
                if(result==null){a.note("订单位置已变化，请从订单记录重新打开");tries=18;return;}
                visibleOrder=result;drawOrder();
                a.note(pending()?"等待平台确认支付":"订单状态："+orderStatus(value(result,"state")));
                if(pending())schedule(5000);
            });
        });
    }
    static JSONObject find(JSONObject d,String id){
        JSONArray rows=array(d,"sales");
        for(int i=0;i<rows.length();i++){JSONObject o=rows.optJSONObject(i);if(o!=null&&id.equals(value(o,"id")))return o;}return null;
    }
    void schedule(long delay){
        handler.removeCallbacks(poll);
        if(foreground&&a.signedIn&&"order".equals(a.page)&&pending()&&tries<18)handler.postDelayed(poll,delay);
    }
    void onPage(){handler.removeCallbacks(poll);if("order".equals(a.page))schedule(5000);}
    void resume(){foreground=true;if("order".equals(a.page)&&pending()){tries=0;schedule(1200);}}
    void pause(){foreground=false;handler.removeCallbacks(poll);}
    void reset(){pause();catalog=null;selectedPlan=null;visibleOrder=null;selectedMethod=null;methods=Collections.emptyList();requestId="";requestChoice="";foreground=true;orderPage=1;detailPage=1;}
}