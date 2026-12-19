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
    int period=1, browsePeriod=1, orderPage=1, detailPage=1, tries=0;
    String requestId="", requestChoice="", browseId="";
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
        a.screen("renew");loading(renew,"会员订阅");a.secondary(a.button(renew,"重试加载",this::open));
        a.task(()->{
            JSONObject data=a.request("user?page=1",null);
            a.ui(()->{if(!a.signedIn)return;catalog=data;methods=methods(data);a.updateAccount(data);if("renew".equals(a.page))drawPlans();});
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
    static final int PURPLE=0xff6c4fc4, BLUE_SOFT=0xfff0f4ff, GREEN_SOFT=0xffe5f5ec, AMBER=0xff925816;
    LinearLayout horizontal(LinearLayout parent){
        LinearLayout r=new LinearLayout(a);r.setOrientation(0);r.setGravity(Gravity.CENTER_VERTICAL);
        parent.addView(r,new LinearLayout.LayoutParams(-1,-2));return r;
    }
    TextView text(LinearLayout parent,String s,int size,int color,boolean bold){
        TextView t=a.title(parent,s,size);t.setTextColor(color);t.setTypeface(bold?SEMIBOLD:REGULAR);
        t.setPadding(0,0,0,0);
        if(parent.getOrientation()==LinearLayout.HORIZONTAL)t.setLayoutParams(new LinearLayout.LayoutParams(-2,-2));
        return t;
    }
    TextView flexible(LinearLayout row,String s,int size,int color,boolean bold){
        TextView t=text(row,s,size,color,bold);t.setLayoutParams(new LinearLayout.LayoutParams(0,-2,1));return t;
    }
    void chip(LinearLayout row,String s,int color,int fill){
        TextView t=text(row,s,12,color,true);t.setPadding(a.dp(8),a.dp(5),a.dp(8),a.dp(5));t.setBackground(a.shape(fill,8));
    }
    void space(LinearLayout parent,int height){
        View v=new View(a);parent.addView(v,new LinearLayout.LayoutParams(-1,a.dp(height)));
    }
    LinearLayout surface(LinearLayout parent,int stroke,int fill,int padding){
        LinearLayout c=a.card(parent);c.setBackground(a.outline(fill,18,stroke));
        c.setPadding(a.dp(padding),a.dp(padding),a.dp(padding),a.dp(padding));return c;
    }
    Button action(LinearLayout p,String title,boolean enabled,Runnable run){
        Button b=a.button(p,title,run);b.setMinHeight(a.dp(50));b.setTextSize(16);
        b.setEnabled(enabled);if(!enabled){b.setBackground(a.shape(0xffe8ecf3,13));b.setTextColor(0xff626c79);}return b;
    }
    void link(LinearLayout p,String label,Runnable run){
        Button b=a.button(p,label,run);b.setTextColor(BLUE);b.setTextSize(13);b.setMinHeight(a.dp(42));b.setBackground(a.pressable(10));b.setPadding(a.dp(3),0,a.dp(3),0);
    }
    JSONObject selection(){
        JSONArray plans=array(catalog,"plans");JSONObject first=null;
        for(int i=0;i<plans.length();i++){
            JSONObject p=plans.optJSONObject(i);if(p==null||value(p,"id").isEmpty()||!eligible(p)||p.optLong(priceKey(browsePeriod),-1)<=0)continue;
            if(value(p,"id").equals(browseId))return p;if(first==null)first=p;
        }
        browseId=value(first,"id");return first;
    }
    void drawPlans(){
        heading(renew,"会员订阅");
        JSONObject current=catalog==null?null:catalog.optJSONObject("access");
        if(current!=null&&!value(current,"title").isEmpty()){
            boolean valid=active(value(current,"until"),System.currentTimeMillis());
            LinearLayout summary=surface(renew,LINE,WHITE,13),r=horizontal(summary);
            flexible(r,"当前会员 · "+value(current,"title"),15,INK,true);
            chip(r,valid?"有效":"已到期",valid?STATUS_GREEN:MUTED,valid?GREEN_SOFT:PAPER);
            space(summary,5);text(summary,(valid?a.deviceDate(current,"until")+" 到期":"套餐已到期")+" · "+current.optInt("slots")+" 台设备",12,MUTED,false);
        }
        LinearLayout segments=horizontal(renew);segments.setPadding(a.dp(3),a.dp(3),a.dp(3),a.dp(3));segments.setBackground(a.shape(0xffe8edf5,14));
        LinearLayout.LayoutParams segLp=new LinearLayout.LayoutParams(-1,-2);segLp.setMargins(0,a.dp(10),0,a.dp(6));segments.setLayoutParams(segLp);
        for(int j=0;j<3;j++){
            final int m=months(j);boolean chosen=browsePeriod==m;
            Button b=a.button(segments,period(m),()->{if(!a.busy){browsePeriod=m;drawPlans();}});
            b.setLayoutParams(new LinearLayout.LayoutParams(0,a.dp(44),1));b.setMinHeight(0);b.setMinimumHeight(0);b.setPadding(0,0,0,0);
            b.setBackground(a.shape(chosen?BLUE:0xffe8edf5,11));b.setTextColor(chosen?WHITE:INK);b.setSelected(chosen);b.setContentDescription(period(m)+(chosen?"，已选择":""));
        }
        JSONArray plans=array(catalog,"plans");JSONObject chosen=selection();
        int count=0;
        for(int i=0;i<plans.length();i++){
            JSONObject p=plans.optJSONObject(i);if(p==null||value(p,"id").isEmpty())continue;count++;
            boolean allow=eligible(p);long fen=p.optLong(priceKey(browsePeriod),-1);
            boolean selected=chosen!=null&&value(chosen,"id").equals(value(p,"id"));
            int accent=p.optInt("tier",1)>1?PURPLE:BLUE;
            LinearLayout card=surface(renew,selected?BLUE:LINE,WHITE,14);
            LinearLayout head=horizontal(card);
            flexible(head,value(p,"title"),20,accent,true);
            if(selected)chip(head,"已选",BLUE,BLUE_SOFT);
            else if(!allow)chip(head,"到期后可切换",MUTED,PAPER);
            else if(fen<=0)chip(head,"暂无报价",MUTED,PAPER);
            space(card,5);
            LinearLayout price=horizontal(card);price.setGravity(Gravity.BOTTOM);
            text(price,fen>0?money(fen):"—",30,INK,true);
            TextView unit=text(price," / "+period(browsePeriod).substring(0,1),13,MUTED,false);unit.setPadding(0,0,0,a.dp(5));
            View spacer=new View(a);price.addView(spacer,new LinearLayout.LayoutParams(0,1,1));
            long save=saving(p.optLong("monthly",-1),fen,browsePeriod);
            if(save>0)chip(price,"省 "+money(save),STATUS_GREEN,GREEN_SOFT);
            space(card,7);a.divider(card);space(card,7);
            LinearLayout rights=horizontal(card);
            flexible(rights,"流量  "+p.optLong("gib")+" GiB/月",13,SECONDARY,false);
            text(rights,p.optInt("slots")+" 台设备",13,SECONDARY,false);
            if(allow&&fen>0){
                card.setClickable(true);card.setFocusable(true);card.setContentDescription(value(p,"title")+" "+period(browsePeriod)+" "+money(fen)+(selected?" 已选":""));
                card.setOnClickListener(v->{if(!a.busy){browseId=value(p,"id");drawPlans();}});
            }
        }
        if(count==0)quiet(renew,"当前暂无在售套餐。");
        space(renew,6);
        boolean canPay=chosen!=null&&!methods.isEmpty();
        String label=count==0?"暂无可购套餐":methods.isEmpty()?"支付暂未开放":chosen==null?"暂无可续费套餐":"继续购买 · "+money(chosen.optLong(priceKey(browsePeriod)));
        action(renew,label,canPay,()->{JSONObject p=selection();if(p!=null)choose(p,browsePeriod);});
        if(methods.isEmpty())text(renew,"可浏览套餐，支付通道开通后即可下单。",12,MUTED,false).setGravity(Gravity.CENTER);
        LinearLayout links=horizontal(renew);
        link(links,"刷新",this::open);links.getChildAt(0).setLayoutParams(new LinearLayout.LayoutParams(0,-2,1));
        link(links,"订单记录",()->openOrders(1));links.getChildAt(1).setLayoutParams(new LinearLayout.LayoutParams(0,-2,1));
        link(links,"在线客服",()->a.support.open());links.getChildAt(2).setLayoutParams(new LinearLayout.LayoutParams(0,-2,1));
    }
    void choose(JSONObject p,int m){
        if(a.busy||methods.isEmpty()||!eligible(p)||p.optLong(priceKey(m),-1)<=0)return;
        selectedPlan=p;period=m;selectedMethod=methods.get(0);a.screen("checkout");drawCheckout();
    }
    void drawCheckout(){
        heading(checkout,"确认订单");
        long base=selectedPlan.optLong(priceKey(period),-1);
        LinearLayout info=surface(checkout,LINE,WHITE,14),top=horizontal(info);
        flexible(top,value(selectedPlan,"title"),20,BLUE,true);chip(top,period(period),BLUE,BLUE_SOFT);
        text(info,money(base),30,INK,true);space(info,4);
        text(info,period+" 个月 · "+selectedPlan.optLong("gib")+" GiB/月 · "+selectedPlan.optInt("slots")+" 台设备",13,MUTED,false);
        space(checkout,8);text(checkout,"支付方式",16,INK,true);
        LinearLayout options=surface(checkout,LINE,WHITE,8);
        for(Method m:methods){
            LinearLayout row=horizontal(options);row.setPadding(a.dp(8),a.dp(6),a.dp(4),a.dp(6));row.setMinimumHeight(a.dp(56));
            int color="WECHAT".equals(m.channel)?STATUS_GREEN:"USDT".equals(m.channel)?PURPLE:BLUE;
            chip(row,"WECHAT".equals(m.channel)?"微":"USDT".equals(m.channel)?"U":"支",color,"WECHAT".equals(m.channel)?GREEN_SOFT:BLUE_SOFT);
            TextView label=flexible(row,m.label,16,INK,true);label.setPadding(a.dp(10),0,0,0);
            RadioButton radio=new RadioButton(a);radio.setChecked(m==selectedMethod);radio.setButtonTintList(ColorStateList.valueOf(BLUE));radio.setContentDescription(m.label);
            radio.setOnClickListener(v->{if(!a.busy){selectedMethod=m;drawCheckout();}});
            row.addView(radio,new LinearLayout.LayoutParams(-2,a.dp(44)));row.setOnClickListener(v->{if(!a.busy){selectedMethod=m;drawCheckout();}});
            if(m!=methods.get(methods.size()-1))a.divider(options);
        }
        LinearLayout cost=surface(checkout,LINE,WHITE,9);
        long total;
        try{total=total(base,selectedMethod.bps,selectedMethod.fixed);}catch(Exception ex){quiet(cost,"价格信息异常，请刷新套餐。");return;}
        a.keyValue(cost,"套餐金额",money(base));a.keyValue(cost,"手续费",money(total-base));a.divider(cost);
        a.keyValue(cost,"应付金额",money(total),true);
        action(checkout,"确认下单 · "+money(total),true,()->confirm(total));
        text(checkout,"开通状态以平台支付结果为准。",12,MUTED,false).setGravity(Gravity.CENTER);
        link(checkout,"在线客服",()->a.support.open());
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
    int statusColor(String state){return "PAID".equals(state)?STATUS_GREEN:"PENDING".equals(state)?AMBER:MUTED;}
    int statusFill(String state){return "PAID".equals(state)?GREEN_SOFT:"PENDING".equals(state)?0xfffff1dc:PAPER;}
    void drawOrders(JSONObject d,int p){
        heading(orders,"订单记录");JSONArray rows=array(d,"sales");
        if(rows.length()==0){LinearLayout c=surface(orders,LINE,WHITE,24);text(c,"暂无订单",18,INK,true).setGravity(Gravity.CENTER);space(c,8);link(c,"查看会员套餐",this::open);}
        for(int i=0;i<rows.length();i++){
            JSONObject order=rows.optJSONObject(i);if(order==null)continue;
            String state=value(order,"state");
            LinearLayout c=surface(orders,LINE,WHITE,14),top=horizontal(c);
            flexible(top,value(order,"title"),17,INK,true);chip(top,orderStatus(state),statusColor(state),statusFill(state));
            space(c,5);LinearLayout price=horizontal(c);
            flexible(price,money(order.optLong("totalFen")),24,INK,true);
            text(price,"›",24,MUTED,false);
            text(c,order.optInt("months")+" 个月 · "+a.deviceDate(order,"created"),13,MUTED,false);
            c.setClickable(true);c.setFocusable(true);c.setContentDescription(value(order,"title")+" "+orderStatus(state)+" "+money(order.optLong("totalFen"))+" 查看订单");
            c.setOnClickListener(v->{if(!a.busy)showOrder(order,p);});
        }
        LinearLayout row=horizontal(orders);
        Button prev=a.button(row,"上一页",()->openOrders(p-1)),next=a.button(row,"下一页",()->openOrders(p+1));
        for(Button b:new Button[]{prev,next}){a.secondary(b);LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(0,-2,1);lp.setMargins(a.dp(3),0,a.dp(3),0);b.setLayoutParams(lp);}
        prev.setEnabled(p>1);next.setEnabled(rows.length()==20);
        link(orders,"刷新订单 · 第 "+p+" 页",()->openOrders(p));
        link(orders,"在线客服",()->a.support.open());
    }
    boolean pending(){return visibleOrder!=null&&"PENDING".equals(value(visibleOrder,"state"));}
    void showOrder(JSONObject o,int p){
        if(!a.signedIn)return;
        visibleOrder=o;detailPage=p;tries=0;a.screen("order");drawOrder();schedule(5000);
    }
    void drawOrder(){
        heading(detail,"订单详情");JSONObject o=visibleOrder;if(o==null)return;
        String state=value(o,"state");
        LinearLayout hero=surface(detail,LINE,WHITE,18);
        text(hero,orderStatus(state),18,statusColor(state),true).setGravity(Gravity.CENTER);
        space(hero,8);text(hero,money(o.optLong("totalFen")),32,INK,true).setGravity(Gravity.CENTER);
        if("PAID".equals(state)){space(hero,5);text(hero,"平台已确认收款",13,STATUS_GREEN,false).setGravity(Gravity.CENTER);}
        LinearLayout c=surface(detail,LINE,WHITE,9);
        a.keyValue(c,"套餐",value(o,"title"));
        a.keyValue(c,"周期",o.optInt("months")+" 个月");
        a.keyValue(c,"支付方式",channelLabel(value(o,"channel")));
        a.keyValue(c,"订单编号",value(o,"id"));
        if(!pending()){
            if("PAID".equals(value(o,"state"))){quiet(c,"会员信息以平台刷新结果为准。");a.button(detail,"返回首页",()->a.screen("home"));}
            a.secondary(a.button(detail,"返回订单记录",()->openOrders(detailPage)));link(detail,"在线客服",()->a.support.open());return;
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
        link(detail,"所有订单",()->openOrders(1));link(detail,"在线客服",()->a.support.open());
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
    void reset(){pause();catalog=null;selectedPlan=null;visibleOrder=null;selectedMethod=null;methods=Collections.emptyList();requestId="";requestChoice="";foreground=true;orderPage=1;detailPage=1;browsePeriod=1;browseId="";}
}
