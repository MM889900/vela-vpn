package cn.ios3.vela;

import static java.nio.charset.StandardCharsets.UTF_8;

import android.app.*;
import android.content.*;
import android.net.VpnService;
import android.os.*;
import android.view.*;
import android.widget.*;
import com.wireguard.android.backend.*;
import com.wireguard.config.Config;
import java.io.*;
import java.net.*;
import java.util.*;
import java.util.concurrent.*;
import org.json.*;

// All portal requests and tunnel transitions are serialized off the main thread.
public final class MainActivity extends Activity implements Tunnel {
  final ScheduledExecutorService io = Executors.newSingleThreadScheduledExecutor();
  final CookieManager cookies = new CookieManager(null, CookiePolicy.ACCEPT_ORIGINAL_SERVER);
  GoBackend backend;
  volatile int protocol, running;
  final LinkHealth health=new LinkHealth();
  volatile boolean waitingRetry,confirming;
  volatile int epoch;
  long verifiedTick;
  TextView buttonTitle;
  ImageView powerGlyph;
  final UpdateClient updater=new UpdateClient(this);
  static final class Lost extends Exception {}


  LinearLayout box, home;
  LoginView login;
  FrameLayout header;
  EditText email, password;
  TextView message, plan;
  Spinner nodes;
  Button power, refresh, logout, submit;
  String origin, deviceName, nodeId, revision, serverKey;
  String bindingKey="";
  TextView deviceInfo;
  int device;
  JSONObject account;
  long started, verified, expires;
  volatile boolean up, closed;
  boolean busy;
  boolean smart;
  volatile boolean ready;
  boolean signedIn;
  static final int BLUE=0xff365ddb, INK=0xff141619, PAPER=0xfff5f7fa, MUTED=0xff626c79, SECONDARY=0xff525d6b, STATUS_GREEN=0xff16865d, PALE=0xffe4eafb, WHITE=0xffffffff, LINE=0xffe1e5ec;
  LinearLayout menu, routes, member, settings, devicePage, deviceCards;
  TextView connection, lineName, quota, memberDetails, homeQuota, menuEmail, menuPlan, memberEmail;
  LinearLayout routeCards;
  MobileShop shop;
  MobileSupport support;
  View halo;TextView diagnostic;
  volatile boolean foreground;
  void interruption(String reason){
    String when=new java.text.SimpleDateFormat("MM-dd HH:mm:ss",Locale.ROOT).format(new Date());
    String entry=when+(foreground?" · 前台":" · 后台")+" · "+reason;
    getSharedPreferences("health",MODE_PRIVATE).edit().putString("last",entry).apply();
    ui(()->{if(diagnostic!=null)diagnostic.setText(entry);});
  }
  Button split,global,toggle,routeButton;
  String page="login";
  ScrollView rootView;
  final ArrayList<String> nodeIds=new ArrayList<>();
  android.graphics.drawable.GradientDrawable shape(int color,int radius){
    android.graphics.drawable.GradientDrawable bg=new android.graphics.drawable.GradientDrawable();
    bg.setColor(color);bg.setCornerRadius(dp(radius));return bg;
  }
  static final android.graphics.Typeface REGULAR=android.graphics.Typeface.create("sans-serif",android.graphics.Typeface.NORMAL);
  static final android.graphics.Typeface MEDIUM=android.graphics.Typeface.create("sans-serif-medium",android.graphics.Typeface.NORMAL);
  static final android.graphics.Typeface SEMIBOLD=android.os.Build.VERSION.SDK_INT>=28?android.graphics.Typeface.create(REGULAR,600,false):MEDIUM;
  void secondary(Button b){
    b.setBackgroundTintList(null);b.setBackground(shape(PALE,13));b.setTextColor(INK);
  }
  LinearLayout card(LinearLayout parent){
    LinearLayout c=add(parent,new LinearLayout(this));c.setOrientation(1);
    c.setBackground(outline(WHITE,16,LINE));c.setPadding(dp(6),dp(6),dp(6),dp(6));
    LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(-1,-2);
    lp.setMargins(0,dp(4),0,dp(5));c.setLayoutParams(lp);return c;
  }
  TextView center(LinearLayout p,String str,int size){
    TextView t=title(p,str,size);t.setGravity(Gravity.CENTER);return t;
  }
  void section(LinearLayout p,String str){
    TextView t=title(p,str,24);t.setTypeface(SEMIBOLD);t.setPadding(dp(3),dp(13),dp(3),dp(12));
  }
  android.graphics.drawable.GradientDrawable outline(int color,int radius,int stroke){
    android.graphics.drawable.GradientDrawable d=shape(color,radius);d.setStroke(dp(1),stroke);return d;
  }
  void divider(LinearLayout p){
    View line=new View(this);line.setBackgroundColor(LINE);
    LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(-1,dp(1));lp.setMargins(dp(10),0,dp(10),0);p.addView(line,lp);
  }
  void keyValue(LinearLayout p,String name,String value){keyValue(p,name,value,false);}
  void keyValue(LinearLayout p,String name,String value,boolean strong){
    LinearLayout row=new LinearLayout(this);row.setGravity(Gravity.CENTER_VERTICAL);row.setOrientation(0);
    row.setPadding(dp(10),dp(7),dp(10),dp(7));p.addView(row,new LinearLayout.LayoutParams(-1,-2));
    TextView key=new TextView(this);key.setText(name);key.setTextSize(strong?15:13);key.setTextColor(strong?INK:MUTED);key.setTypeface(strong?MEDIUM:REGULAR);
    row.addView(key,new LinearLayout.LayoutParams(0,-2,strong?1.2f:0.9f));
    TextView val=new TextView(this);val.setText(value==null||value.isEmpty()?"—":value);val.setGravity(Gravity.END);val.setTextSize(strong?18:14);val.setTextColor(strong?BLUE:INK);val.setTypeface(strong?MEDIUM:REGULAR);val.setPadding(dp(6),0,0,0);
    row.addView(val,new LinearLayout.LayoutParams(0,-2,1.5f));
  }
  android.graphics.drawable.Drawable pressable(int radius){
    return new android.graphics.drawable.RippleDrawable(android.content.res.ColorStateList.valueOf(0x173157ce),null,shape(WHITE,radius));
  }
  void menuRow(LinearLayout p,String icon,String label,Runnable action,boolean separate){
    menuRow(p,icon,label,action,separate,false);
  }
  void menuRow(LinearLayout p,String icon,String label,Runnable action,boolean separate,boolean colorful){
    LinearLayout row=new LinearLayout(this);row.setOrientation(0);row.setGravity(Gravity.CENTER_VERTICAL);
    row.setPadding(dp(11),dp(10),dp(10),dp(10));row.setMinimumHeight(dp(55));
    row.setBackground(pressable(12));row.setClickable(true);row.setFocusable(true);row.setOnClickListener(v->action.run());
    p.addView(row,new LinearLayout.LayoutParams(-1,-2)); row.addView(new MenuIcon(icon,colorful),new LinearLayout.LayoutParams(dp(34),dp(34)));
    TextView text=new TextView(this);text.setText(label);text.setTextSize(16);text.setTextColor(INK);text.setTypeface(MEDIUM);text.setPadding(dp(13),0,0,0);
    row.addView(text,new LinearLayout.LayoutParams(0,-2,1));
    TextView chevron=new TextView(this);chevron.setText("›");chevron.setTextSize(23);chevron.setTextColor(0xff8e99aa);chevron.setGravity(Gravity.CENTER);
    row.addView(chevron,new LinearLayout.LayoutParams(dp(24),-2));
    if(separate)divider(p);
  }
  final class MenuIcon extends View {
    final String type;final boolean colorful;final android.graphics.Paint paint=new android.graphics.Paint(3);
    MenuIcon(String icon){this(icon,false);}
    MenuIcon(String icon,boolean colorful){super(MainActivity.this);type=icon;this.colorful=colorful;setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);}
    void line(android.graphics.Canvas c,float... points){
      android.graphics.Path path=new android.graphics.Path();path.moveTo(points[0],points[1]);for(int i=2;i<points.length;i+=2)path.lineTo(points[i],points[i+1]);c.drawPath(path,paint);
    }
    protected void onDraw(android.graphics.Canvas c){
      super.onDraw(c);c.save();c.scale(getWidth()/34f,getHeight()/34f);
      paint.setColor(MenuPalette.background(type,colorful));paint.setStyle(android.graphics.Paint.Style.FILL);c.drawRoundRect(0,0,34,34,10,10,paint);
      paint.setColor(MenuPalette.foreground(type,colorful));paint.setStyle(android.graphics.Paint.Style.STROKE);paint.setStrokeWidth(1.65f);paint.setStrokeCap(android.graphics.Paint.Cap.ROUND);paint.setStrokeJoin(android.graphics.Paint.Join.ROUND);
      switch(type){
        case "member":c.drawCircle(17,12,4,paint);c.drawRoundRect(9,19,25,26,3,3,paint);break;
        case "routes":c.drawCircle(17,17,9,paint);c.drawOval(13,8,21,26,paint);line(c,8,17,26,17);break;
        case "devices":c.drawRoundRect(6,9,22,21,2,2,paint);line(c,10,25,17,25);line(c,14,21,14,25);c.drawRoundRect(23,14,28,26,1,1,paint);break;
        case "renew":c.drawRoundRect(7,10,27,24,3,3,paint);line(c,7,15,27,15);line(c,11,20,16,20);break;
        case "orders":c.drawRoundRect(10,7,24,27,2,2,paint);line(c,14,13,20,13);line(c,14,17,20,17);line(c,14,21,19,21);break;
        case "support":
          c.drawArc(8,7,26,25,180,180,false,paint);
          c.drawRoundRect(7,16,11.5f,23,1.8f,1.8f,paint);c.drawRoundRect(22.5f,16,27,23,1.8f,1.8f,paint);
          line(c,25,23,25,25,19,27,16,27);break;
        case "settings":line(c,8,10,26,10);line(c,8,17,26,17);line(c,8,24,26,24);c.drawCircle(13,10,2.5f,paint);c.drawCircle(21,17,2.5f,paint);c.drawCircle(15,24,2.5f,paint);break;
        default:line(c,7,16,17,8,27,16);line(c,10,15,10,26,24,26,24,15);break;
      }
      c.restore();
    }
  }
  void screen(String name){
    page=name;
    LinearLayout[] pages={login,home,menu,routes,member,settings,devicePage,shop.renew,shop.checkout,shop.orders,shop.detail,support.page};
    String[] names={"login","home","menu","routes","member","settings","devices","renew","checkout","orders","order","support"};
    for(int i=0;i<pages.length;i++)pages[i].setVisibility(name.equals(names[i])?View.VISIBLE:View.GONE);
    boolean signingIn="login".equals(name);
    header.setVisibility(signingIn?View.GONE:View.VISIBLE);
    rootView.setBackgroundColor(signingIn?WHITE:PAPER);
    getWindow().setStatusBarColor(signingIn?WHITE:PAPER);
    getWindow().setNavigationBarColor(signingIn?WHITE:PAPER);
    if(signingIn){login.clearPassword();login.setNotice("");login.requestFocus();}
    else login.hidePassword();
    rootView.requestApplyInsets();
    toggle.setVisibility(signedIn?View.VISIBLE:View.INVISIBLE);
    toggle.setText(name.equals("home")?"☰":"‹");
    toggle.setContentDescription(name.equals("home")?"打开菜单":"返回");
    if(!busy&&message!=null){message.setText("");message.setVisibility(View.GONE);}
    if(name.equals("home"))render();
    if(name.equals("routes"))drawRoutes();
    shop.onPage();theme();
    rootView.post(()->rootView.scrollTo(0,0));
  }
  void back(){
    if(busy){note("请等待当前操作完成");return;}
    switch(page){
      case "home":screen("menu");break;
      case "menu":screen("home");break;
      case "checkout":screen("renew");break;
      case "order":shop.openOrders(shop.detailPage);break;
      case "renew":case "orders":case "member":case "devices":case "settings":case "support":screen("menu");break;
      default:screen("home");break;
    }
  }
  public void onBackPressed(){
    if(signedIn&&!page.equals("home")){back();return;}
    if(signedIn&&(up||waitingRetry||busy)){moveTaskToBack(true);return;}
    super.onBackPressed();
  }
  @Override protected void onResume(){
    super.onResume();foreground=true;if(shop!=null)shop.resume();
    if(up&&!closed)io.execute(this::check);
  }
  @Override protected void onPause(){foreground=false;if(shop!=null)shop.pause();if(login!=null)login.hidePassword();super.onPause();}
  void webAccount(){
    try {startActivity(new Intent(Intent.ACTION_VIEW,android.net.Uri.parse("https://ios3.cn/account")));}
    catch(Exception ex){note("未找到浏览器，请访问 ios3.cn");}
  }
  JSONObject deviceMeta() throws JSONException {
    String model=(""+Build.MANUFACTURER+" "+Build.MODEL).replaceAll("[\\p{Cntrl}]","").trim();
    if(model.isEmpty())model="Android";
    if(model.length()>100)model=model.substring(0,100);
    return new JSONObject().put("platform","ANDROID").put("model",model).put("clientVersion","3.0.0-rc.4");
  }
  JSONObject deviceInventory() throws Exception {
    if(account!=null&&account.optInt("deviceManagement")==1)return request("device/list",null);
    JSONObject inv=request("user",null).optJSONObject("access");
    return inv==null?new JSONObject():inv;
  }
  void openDevices(){
    if(busy)return;
    screen("devices");
    task(()->{JSONObject inv=deviceInventory();ui(()->drawDevices(inv));note("");});
  }
  String field(JSONObject d,String key){
    String value=d.isNull(key)?"":d.optString(key,"");
    return value.isEmpty()?"—":value;
  }
  String deviceDate(JSONObject d,String key){
    try{return java.time.Instant.parse(d.getString(key)).atZone(java.time.ZoneId.systemDefault()).format(java.time.format.DateTimeFormatter.ofPattern("yyyy-MM-dd HH:mm"));}
    catch(Exception ex){return "—";}
  }
  String displayName(JSONObject d){
    String label=field(d,"label");return "—".equals(label)?d.optString("name","设备"):label;
  }
  String devicePlatform(JSONObject d){
    switch(d.optString("platform","")){
      case "WINDOWS":return "Windows";case "ANDROID":return "Android";case "IOS":return "iOS";case "MACOS":return "macOS";case "LINUX":return "Linux";
      default:return d.optString("name").startsWith("Android-")?"Android（旧记录）":"未上报";
    }
  }
  boolean currentDevice(JSONObject d){
    int id=d.optInt("id");int bound=boundId();
    return id>0&&(id==device||id==bound||(bound==0&&deviceName.equals(d.optString("name"))));
  }
  void drawDevices(JSONObject inv){
    deviceCards.removeAllViews();
    JSONArray rows=inv.optJSONArray("devices");if(rows==null)rows=new JSONArray();
    int limit=inv.optInt("slots");
    LinearLayout summary=card(deviceCards);title(summary,"已绑定设备",12).setTextColor(MUTED);
    title(summary,rows.length()+" / "+limit,28).setTypeface(MEDIUM);
    ProgressBar bar=new ProgressBar(this,null,android.R.attr.progressBarStyleHorizontal);bar.setMax(Math.max(1,limit));bar.setProgress(Math.min(rows.length(),Math.max(1,limit)));bar.setProgressTintList(android.content.res.ColorStateList.valueOf(BLUE));add(summary,bar);
    title(summary,"暂停仍占名额，解绑后释放。",12).setTextColor(MUTED);
    secondary(button(summary,"查看套餐与设备权益",shop::open));
    boolean modern=inv.optInt("deviceManagement")==1;
    if(!modern)title(deviceCards,"平台尚未升级设备资料接口。",12).setTextColor(MUTED);
    if(rows.length()==0)title(deviceCards,"暂无绑定设备，首次连接时自动创建。",14);
    ArrayList<JSONObject> ordered=new ArrayList<>();
    for(int i=0;i<rows.length();i++){JSONObject d=rows.optJSONObject(i);if(d!=null)ordered.add(d);}
    ordered.sort((a,b)->Boolean.compare(currentDevice(b),currentDevice(a)));
    for(JSONObject d:ordered){
      LinearLayout c=card(deviceCards);title(c,displayName(d),18).setTypeface(MEDIUM);
      boolean paused=d.optBoolean("paused"),current=currentDevice(d);
      title(c,paused?"已暂停":current?(ready&&d.optInt("id")==device?"当前连接":"本机记录"):"已授权",12).setTextColor(paused?MUTED:current?BLUE:STATUS_GREEN);
      divider(c);
      keyValue(c,"平台",devicePlatform(d));keyValue(c,"型号",field(d,"model"));keyValue(c,"客户端",field(d,"clientVersion"));
      keyValue(c,"首次绑定",deviceDate(d,"created"));keyValue(c,"最近配置",deviceDate(d,"lastClientAt"));keyValue(c,"节点活动",deviceDate(d,"seen"));
      LinearLayout actions=add(c,new LinearLayout(this));actions.setOrientation(0);actions.setPadding(0,0,0,0);
      Button rename=button(actions,"改名",()->renameDevice(d));secondary(rename);rename.setEnabled(modern);
      Button pause=button(actions,paused?"恢复":"暂停",()->changeDevice(d,false));secondary(pause);
      Button remove=button(actions,"解绑",()->changeDevice(d,true));secondary(remove);
      for(Button b:new Button[]{rename,pause,remove}){LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(0,-2,1f);lp.setMargins(dp(3),0,dp(3),0);b.setLayoutParams(lp);b.setPadding(dp(2),0,dp(2),0);}
    }
  }
  void renameDevice(JSONObject d){
    if(busy)return;
    EditText input=new EditText(this);input.setSingleLine(true);input.setFilters(new android.text.InputFilter[]{new android.text.InputFilter.LengthFilter(40)});input.setText(displayName(d));
    new AlertDialog.Builder(this).setTitle("编辑设备名称").setView(input).setNegativeButton("取消",null).setPositiveButton("保存",(dialog,which)->{
      String label=input.getText().toString().trim();
      if(label.isEmpty()){note("请输入设备名称");return;}
      task(()->{request("device/rename",new JSONObject().put("deviceId",d.getInt("id")).put("label",label));JSONObject inv=deviceInventory();ui(()->drawDevices(inv));note("名称已更新");});
    }).show();
  }
  void changeDevice(JSONObject d,boolean remove){
    if(busy)return;
    boolean paused=d.optBoolean("paused");String action=remove?"解绑":paused?"恢复":"暂停";
    new AlertDialog.Builder(this).setTitle(action+"设备").setMessage(action+"「"+displayName(d)+"」？"+(remove?"解绑会释放名额，原授权将失效。":paused?"设备可以再次连接。":"此设备将停止获得节点授权。")).setNegativeButton("取消",null).setPositiveButton(action,(dialog,which)->task(()->{
      int id=d.getInt("id");
      if((remove||!paused)&&id==device&&up)stop();
      JSONObject req=new JSONObject().put("deviceId",id);
      if(remove){request("device/remove",req);if(id==boundId())bind(0);if(id==device)device=0;}
      else request("device/pause",req.put("paused",!paused));
      JSONObject inv=deviceInventory();ui(()->drawDevices(inv));note(action+"成功");
    })).show();
  }
  Regions regions;
  FrameLayout homeFlag;
  TextView expiryValue,usageValue,brand;
  boolean automatic=true;
  final Map<String,Integer> delay=new HashMap<>();
  final ExecutorService probes=Executors.newFixedThreadPool(3);
  volatile int generation;
  void measure(JSONArray nodesData){
    int gen=++generation;delay.clear();
    for(int i=0;i<nodesData.length();i++){
      JSONObject row=nodesData.optJSONObject(i);if(row==null)continue;
      String id=row.optString("id"),host=row.optString("host");
      if(host.isEmpty())continue;
      probes.execute(()->{
        if(gen!=generation||closed||up)return;
        int ms=Regions.ping(host);
        ui(()->{if(gen!=generation||up||waitingRetry)return;
          delay.put(id,ms);if(automatic&&!busy)pickBest();
          if("routes".equals(page))drawRoutes();
        });
      });
    }
  }
  void pickBest(){
    int best=-1,low=Integer.MAX_VALUE;
    for(int i=0;i<nodeIds.size();i++){int ms=delay.getOrDefault(nodeIds.get(i),-1);if(ms>=0&&ms<low){low=ms;best=i;}}
    if(best>=0)nodes.setSelection(best);
    updateLine();
  }
  FrameLayout flagView(String name){
    FrameLayout f=new FrameLayout(this);setFlag(f,name);return f;
  }
  void setFlag(FrameLayout slot,String name){
    if(name.equals(slot.getTag()))return;
    slot.setTag(name);slot.removeAllViews();
    android.graphics.Bitmap image=regions.flag(name);
    if(image==null){slot.addView(new MenuIcon("routes"),new FrameLayout.LayoutParams(dp(30),dp(30),Gravity.CENTER));return;}
    ImageView im=new ImageView(this);im.setImageBitmap(image);im.setScaleType(ImageView.ScaleType.CENTER_CROP);
    im.setBackground(shape(WHITE,3));im.setClipToOutline(true);
    slot.addView(im,new FrameLayout.LayoutParams(dp(27),dp(19),Gravity.CENTER));
  }
  int appearance;
  boolean dark(){return appearance==2||appearance==0&&(getResources().getConfiguration().uiMode&48)==32;}
  final WeakHashMap<View,Integer> originalText=new WeakHashMap<>(),originalBg=new WeakHashMap<>();
  int themed(int c){
    if(!dark())return c;
    if(c==INK)return 0xfff1f2f5;
    if(c==SECONDARY||c==MUTED)return 0xffaab2c0;
    if(c==PAPER)return 0xff111216;
    if(c==WHITE)return 0xff1c1e24;
    if(c==LINE)return 0xff333742;
    if(c==PALE||c==0xffedf0f5)return 0xff2b354b;
    if(c==BLUE)return 0xff9ebaff;
    if(c==STATUS_GREEN)return 0xff49c99a;
    return c;
  }
  void palette(View v){
    if(v==power||v==halo||v==split||v==global||v==connection||v==login||v==null)return;
    if(v instanceof TextView){
      TextView t=(TextView)v;int color=originalText.computeIfAbsent(t,k->t.getCurrentTextColor());
      if(color!=WHITE)t.setTextColor(themed(color));
    }
    if(v.getBackground() instanceof android.graphics.drawable.GradientDrawable){
      android.graphics.drawable.GradientDrawable bg=(android.graphics.drawable.GradientDrawable)v.getBackground();
      if(bg.getColor()!=null){
        int c=originalBg.computeIfAbsent(v,k->bg.getColor().getDefaultColor());
        if(c!=BLUE){bg.setColor(themed(c));if(c==WHITE)bg.setStroke(0,0);}
      }
    }else if(v.getBackground() instanceof android.graphics.drawable.ColorDrawable){
      android.graphics.drawable.ColorDrawable bg=(android.graphics.drawable.ColorDrawable)v.getBackground();
      int c=originalBg.computeIfAbsent(v,k->bg.getColor());if(c==LINE)bg.setColor(themed(c));
    }
    if(v instanceof ViewGroup){ViewGroup g=(ViewGroup)v;for(int i=0;i<g.getChildCount();i++)palette(g.getChildAt(i));}
  }
  void theme(){
    boolean night=dark()&&Arrays.asList("home","menu","routes","member","settings","devices").contains(page);
    int bg=night?themed(PAPER):"login".equals(page)?WHITE:PAPER;
    rootView.setBackgroundColor(bg);getWindow().setStatusBarColor(bg);getWindow().setNavigationBarColor(bg);
    getWindow().getDecorView().setSystemUiVisibility(night?0:View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR|View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR);
    palette(header);brand.setTextColor(night?themed(INK):INK);toggle.setTextColor(night?themed(INK):INK);palette(home);palette(routes);palette(menu);palette(member);palette(settings);palette(devicePage);
    if(message!=null)message.setTextColor(themed(MUTED));
    paintModes();
  }
  @Override public void onConfigurationChanged(android.content.res.Configuration cfg){
    super.onConfigurationChanged(cfg);if(split!=null){theme();render();}
  }
  TextView metric(LinearLayout parent,String label){
    LinearLayout col=new LinearLayout(this);col.setOrientation(1);parent.addView(col,new LinearLayout.LayoutParams(0,-2,1));
    TextView t=title(col,label,12);t.setTextColor(MUTED);t.setPadding(0,0,0,dp(3));
    TextView v=title(col,"—",14);v.setPadding(0,0,0,0);return v;
  }
  void updateLine(){
    Object item=nodes.getSelectedItem();
    String n=item==null?"":item.toString();
    boolean auto=automatic&&!up;
    lineName.setText(item==null?"暂无可用线路":auto?"自动选择线路":Regions.label(n));
    setFlag(homeFlag,auto?"":n);
  }
  void updateAccount(JSONObject data){
    JSONObject user=data.optJSONObject("user"), access=data.optJSONObject("access");
    if(user!=null){String addr=user.optString("email","");if(!addr.isEmpty()){menuEmail.setText(addr);memberEmail.setText(addr);}}
    if(access==null){expiryValue.setText("—");usageValue.setText("—");}
    if(access!=null)showQuota(access);
    else {plan.setText("尚未订阅");menuPlan.setText("未订阅");usageValue.setText("—");quota.setText("—");memberDetails.setText("尚未订阅");}
  }
  void showQuota(JSONObject a){
    String title=a.optString("title","尚未订阅"),until=a.optString("until","");
    String end;
    try{end=java.time.Instant.parse(until).atZone(java.time.ZoneId.systemDefault()).toLocalDate().toString();}
    catch(Exception ex){end="—";}
    expiryValue.setText(end);usageValue.setText("—");
    boolean valid=MobileCommercePolicy.active(until,System.currentTimeMillis());
    plan.setText(title+(valid?"会员":" · 已到期"));
    menuPlan.setText(title+" · "+(valid?"有效至 "+end:"已到期"));
    try{
      long total=Long.parseLong(a.getString("quota")),used=Long.parseLong(a.getString("used"));
      quota.setText(String.format(java.util.Locale.ROOT,"%.2f GiB",Math.max(0,total-used)/1073741824d));
      usageValue.setText(quota.getText());
      memberDetails.setText(title+"  ·  "+(valid?"有效":"已到期")+"\n到期 "+end+"  ·  "+a.optInt("slots",0)+" 台设备");
    }catch(Exception ex){quota.setText("—");usageValue.setText("—");memberDetails.setText(title+" · "+end);}
  }
  void drawRoutes(){
    if(routeCards==null)return;
    routeCards.removeAllViews();
    int selected=nodes.getSelectedItemPosition();
    if(nodes.getCount()==0){title(routeCards,"暂无可用线路，请刷新。",14).setTextColor(MUTED);return;}
    LinearLayout card=card(routeCards);
    Button choose=button(card,automatic?"自动选择最佳线路   ✓":"自动选择最佳线路",()->{
      if(up||busy||waitingRetry){note("请先断开或取消重连再切换");return;}automatic=true;pickBest();screen("home");
    });secondary(choose);
    for(int i=0;i<nodes.getCount();i++){
      final int index=i;String label=nodes.getItemAtPosition(i).toString();
      LinearLayout row=new LinearLayout(this);row.setOrientation(0);row.setGravity(Gravity.CENTER_VERTICAL);row.setPadding(dp(10),dp(12),dp(10),dp(12));row.setMinimumHeight(dp(58));row.setBackground(pressable(10));
      card.addView(row,new LinearLayout.LayoutParams(-1,-2));row.addView(flagView(label),new LinearLayout.LayoutParams(dp(34),dp(34)));
      TextView t=new TextView(this);t.setText(Regions.label(label));t.setTextSize(15);t.setTypeface(MEDIUM);t.setTextColor(INK);t.setPadding(dp(13),0,0,0);row.addView(t,new LinearLayout.LayoutParams(0,-2,1));
      int ms=i<nodeIds.size()?delay.getOrDefault(nodeIds.get(i),-1):-1;
      boolean chosen=i==selected&&(!automatic||up);
      TextView flag=new TextView(this);flag.setText((ms<0?"—":ms+" ms")+(chosen?"   ✓":""));flag.setTextSize(13);flag.setTextColor(chosen?BLUE:MUTED);row.addView(flag);
      row.setClickable(true);row.setFocusable(true);row.setOnClickListener(v->{if(busy||up||waitingRetry){note("请先断开连接或取消重连再切换线路");return;}automatic=false;nodes.setSelection(index);updateLine();screen("home");});
      if(i<nodes.getCount()-1)divider(card);
    }
    palette(routeCards);
  }
  void mode(boolean choice){
    if(up||busy||waitingRetry){note("请先断开或取消重连再切换");return;}
    smart=choice;
    getSharedPreferences("device",MODE_PRIVATE).edit().putBoolean("smart",smart).apply();
    paintModes();
  }
  void paintModes(){
    for(Button b:new Button[]{split,global}){
      boolean on=(b==split)==smart;
      android.graphics.drawable.GradientDrawable bg=new android.graphics.drawable.GradientDrawable();
      bg.setColor(on?(dark()?BLUE:WHITE):themed(0xffedf0f5));bg.setCornerRadius(dp(11));
      b.setBackgroundTintList(null);b.setBackground(bg);b.setTextColor(on?(dark()?WHITE:BLUE):themed(SECONDARY));
    }
  }
  String allowed(boolean split) throws Exception {
    if(!split)return "0.0.0.0/0, ::/0";
    StringBuilder list=new StringBuilder("::/1, 8000::/1");
    try(BufferedReader r=new BufferedReader(new InputStreamReader(getAssets().open("Smart.txt"),UTF_8))){
      for(String row;(row=r.readLine())!=null;)list.append(", ").append(row);
    }
    return list.toString();
  }
  void design(){
    home.removeView(nodes);home.removeView(refresh);home.removeView(logout);home.removeView(plan);
    home.removeView(power);home.setGravity(Gravity.CENTER_HORIZONTAL);
    home.setPadding(0,dp(12),0,0);
    // Retain the same tunnel controls, but organize the screen around one obvious action.
    int diameter=Math.min(188,Math.max(164,getResources().getConfiguration().screenHeightDp/3));
    FrameLayout rings=new FrameLayout(this);
    LinearLayout.LayoutParams ringLp=new LinearLayout.LayoutParams(dp(diameter),dp(diameter));
    ringLp.setMargins(0,dp(13),0,dp(5));home.addView(rings,ringLp);
    for(int d:new int[]{diameter,diameter-24}){
      View v=d==diameter-24?power:new View(this);
      if(d==diameter)halo=v;v.setBackgroundTintList(null);
      rings.addView(v,new FrameLayout.LayoutParams(dp(d),dp(d),Gravity.CENTER));
    }
    power.setText("");power.setTranslationZ(0);power.setPadding(0,0,0,0);power.setElevation(0);power.setStateListAnimator(null);
    LinearLayout stack=new LinearLayout(this);stack.setOrientation(1);stack.setGravity(Gravity.CENTER);
    stack.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO_HIDE_DESCENDANTS);
    powerGlyph=new ImageView(this);powerGlyph.setImageResource(R.drawable.ic_power);
    stack.addView(powerGlyph,new LinearLayout.LayoutParams(dp(46),dp(46)));
    buttonTitle=new TextView(this);buttonTitle.setTypeface(MEDIUM);buttonTitle.setTextSize(16);
    buttonTitle.setGravity(Gravity.CENTER);buttonTitle.setIncludeFontPadding(false);
    LinearLayout.LayoutParams tl=new LinearLayout.LayoutParams(-2,-2);tl.topMargin=dp(11);
    stack.addView(buttonTitle,tl);
    rings.addView(stack,new FrameLayout.LayoutParams(-2,-2,Gravity.CENTER));
    connection=center(home,"未连接",14);connection.setTypeface(MEDIUM);connection.setPadding(0,dp(5),0,dp(3));
    LinearLayout modes=add(home,new LinearLayout(this));modes.setGravity(Gravity.CENTER);modes.setPadding(dp(3),dp(3),dp(3),dp(3));modes.setBackground(shape(0xffedf0f5,14));
    LinearLayout.LayoutParams modesLp=new LinearLayout.LayoutParams(dp(228),dp(48));modesLp.setMargins(0,dp(13),0,dp(17));modes.setLayoutParams(modesLp);
    split=button(modes,"智能",()->mode(true));global=button(modes,"全局",()->mode(false));
    for(Button b:new Button[]{split,global}){
      LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(0,-1,1f);lp.setMargins(dp(2),0,dp(2),0);b.setLayoutParams(lp);b.setMinHeight(0);b.setPadding(0,0,0,0);b.setTextSize(14);
    }
    mode(getSharedPreferences("device",MODE_PRIVATE).getBoolean("smart",true));
    LinearLayout m=card(home);m.setPadding(dp(14),dp(6),dp(12),dp(15));m.setBackground(shape(WHITE,16));
    LinearLayout route=add(m,new LinearLayout(this));route.setPadding(0,dp(8),0,dp(9));route.setOrientation(0);route.setGravity(Gravity.CENTER_VERTICAL);
    homeFlag=flagView("");route.addView(homeFlag,new LinearLayout.LayoutParams(dp(36),dp(36)));
    LinearLayout detail=new LinearLayout(this);detail.setOrientation(1);detail.setPadding(dp(11),0,0,0);route.addView(detail,new LinearLayout.LayoutParams(0,-2,1));
    TextView label=title(detail,"当前线路",12);label.setTextColor(MUTED);label.setPadding(0,0,0,dp(3));
    lineName=title(detail,"选择线路",15);lineName.setTypeface(MEDIUM);lineName.setPadding(0,0,0,0);
    routeButton=button(route,"›",()->screen("routes"));routeButton.setBackground(pressable(8));routeButton.setTextColor(MUTED);routeButton.setTextSize(24);routeButton.setPadding(0,0,0,0);routeButton.setLayoutParams(new LinearLayout.LayoutParams(dp(44),dp(44)));routeButton.setContentDescription("选择节点线路");
    route.setOnClickListener(v->screen("routes"));
    divider(m);
    LinearLayout top=new LinearLayout(this);top.setGravity(Gravity.CENTER_VERTICAL);top.setOrientation(0);m.addView(top,new LinearLayout.LayoutParams(-1,-2));
    top.addView(plan,new LinearLayout.LayoutParams(0,-2,1));plan.setText("尚未订阅");plan.setTextSize(15);plan.setTypeface(MEDIUM);plan.setPadding(0,0,0,0);
    Button renew=button(top,"续费",()->shop.open());secondary(renew);renew.setTextColor(BLUE);renew.setTextSize(13);renew.setLayoutParams(new LinearLayout.LayoutParams(dp(64),dp(36)));renew.setPadding(0,0,0,0);renew.setMinHeight(0);
    top.setPadding(0,dp(10),0,dp(9));
    LinearLayout metrics=add(m,new LinearLayout(this));metrics.setPadding(0,0,0,0);
    expiryValue=metric(metrics,"到期时间");usageValue=metric(metrics,"剩余流量");
    homeQuota=usageValue;
    menu=add(box,new LinearLayout(this));menu.setOrientation(1);menu.setPadding(0,dp(15),0,0);
    LinearLayout identity=card(menu);identity.setOrientation(0);identity.setGravity(Gravity.CENTER_VERTICAL);identity.setPadding(dp(13),dp(14),dp(10),dp(14));
    identity.addView(new MenuIcon("member",true),new LinearLayout.LayoutParams(dp(44),dp(44)));
    LinearLayout profile=new LinearLayout(this);profile.setOrientation(1);profile.setPadding(dp(11),0,dp(8),0);identity.addView(profile,new LinearLayout.LayoutParams(0,-2,1));
    menuEmail=title(profile,"我的账号",16);menuEmail.setTypeface(MEDIUM);menuEmail.setPadding(0,0,0,dp(6));
    menuPlan=title(profile,"会员信息",12);menuPlan.setTextColor(MUTED);menuPlan.setPadding(0,0,0,0);identity.setOnClickListener(v->screen("member"));
    LinearLayout navCard=card(menu);navCard.setPadding(dp(4),dp(5),dp(4),dp(5));
    menuRow(navCard,"routes","节点线路",()->screen("routes"),true,true);
    menuRow(navCard,"renew","套餐续费",()->shop.open(),true,true);
    menuRow(navCard,"orders","订单记录",()->shop.openOrders(1),true,true);
    menuRow(navCard,"devices","设备管理",this::openDevices,true,true);
    menuRow(navCard,"support","在线客服",()->support.open(),false,true);
    LinearLayout accountCard=card(menu);accountCard.setPadding(dp(4),dp(5),dp(4),dp(5));
    menuRow(accountCard,"member","个人中心",()->screen("member"),true,true);
    menuRow(accountCard,"settings","软件设置",()->screen("settings"),false,true);

    routes=add(box,new LinearLayout(this));routes.setOrientation(1);routes.setPadding(0,0,0,0);section(routes,"节点线路");
    routes.addView(nodes,new LinearLayout.LayoutParams(0,0));nodes.setVisibility(View.GONE);
    routeCards=add(routes,new LinearLayout(this));routeCards.setOrientation(1);routeCards.setPadding(0,0,0,0);
    nodes.setOnItemSelectedListener(new android.widget.AdapterView.OnItemSelectedListener(){
      public void onItemSelected(android.widget.AdapterView<?> a,View v,int pos,long id){updateLine();if("routes".equals(page))drawRoutes();}
      public void onNothingSelected(android.widget.AdapterView<?> a){updateLine();}
    });
    routes.addView(refresh,new LinearLayout.LayoutParams(-1,-2));refresh.setText("刷新线路");secondary(refresh);
    title(routes,"切换线路前请先断开连接。",13).setTextColor(MUTED);

    member=add(box,new LinearLayout(this));member.setOrientation(1);member.setPadding(0,0,0,0);section(member,"个人中心");
    LinearLayout mc=card(member);memberEmail=title(mc,"我的账号",16);memberEmail.setTypeface(MEDIUM);
    memberDetails=title(mc,"尚未获取会员信息",14);memberDetails.setTextColor(SECONDARY);
    title(mc,"剩余流量",12).setTextColor(MUTED);
    quota=title(mc,"—",30);quota.setTypeface(SEMIBOLD);quota.setTextColor(BLUE);
    button(mc,"续费会员",()->shop.open());
    LinearLayout userActions=card(member);menuRow(userActions,"devices","设备管理",this::openDevices,true);menuRow(userActions,"orders","订单记录",()->shop.openOrders(1),false);

    settings=add(box,new LinearLayout(this));settings.setOrientation(1);settings.setPadding(0,0,0,0);section(settings,"软件设置");
    LinearLayout sc=card(settings);title(sc,"本机设备",12).setTextColor(MUTED);deviceInfo=title(sc,deviceName,16);
    menuRow(sc,"devices","绑定已有手机设备",()->{if(up||busy){note("请先断开连接");return;}task(()->{JSONObject a=request("desktop",null);ui(()->chooseMobile(a,false));});},true);
    menuRow(sc,"devices","设备管理",this::openDevices,false);
    menuRow(sc,"settings","外观主题",()->new AlertDialog.Builder(this).setTitle("外观主题").setSingleChoiceItems(new String[]{"跟随系统","浅色","深色"},appearance,(dialog,index)->{
      appearance=index;getSharedPreferences("device",MODE_PRIVATE).edit().putInt("appearance",index).apply();dialog.dismiss();theme();render();
    }).show(),false);
    LinearLayout protocols=card(settings);
    title(protocols,"连接协议",15).setTypeface(MEDIUM);
    String[] names={"自动选择","WireGuard","VLESS Vision","Shadowsocks"};
    SharedPreferences options=getSharedPreferences("transport",MODE_PRIVATE);
    protocol=options.getInt("protocol",0);
    if(protocol<0||protocol>3)protocol=0;
    Button selectProtocol=button(protocols,names[protocol],()->{});
    secondary(selectProtocol);
    selectProtocol.setOnClickListener(v->{
      if(up||busy||waitingRetry){note("切换协议前请先断开或取消重连");return;}
      new AlertDialog.Builder(this).setTitle("连接协议").setSingleChoiceItems(names,protocol,(dialog,index)->{
        protocol=index;options.edit().putInt("protocol",index).apply();selectProtocol.setText(names[index]);dialog.dismiss();
      }).show();
    });
    LinearLayout prefs=card(settings);menuRow(prefs,"routes","刷新套餐和节点",()->{if(up){note("请先断开再刷新");return;}task(this::load);},true);
    menuRow(prefs,"member","网页用户中心",this::webAccount,false);
    title(settings,"智能分流按原有 IPv4 规则判断。切换模式前请先断开。",13).setTextColor(MUTED);
    settings.addView(logout,new LinearLayout.LayoutParams(-1,-2));secondary(logout);
    menuRow(prefs,"settings","检查更新",()->updater.check(true),true);
    CheckBox autoUpdate=add(settings,new CheckBox(this));
    autoUpdate.setText("启动时检查更新");autoUpdate.setChecked(options.getBoolean("updates",true));
    autoUpdate.setOnCheckedChangeListener((v,val)->options.edit().putBoolean("updates",val).apply());
    LinearLayout log=card(settings);title(log,"最近一次连接中断",14).setTypeface(MEDIUM);
    diagnostic=title(log,getSharedPreferences("health",MODE_PRIVATE).getString("last","暂无记录"),13);diagnostic.setTextColor(MUTED);
    center(settings,"OLVU 3.0 · RC4",12).setTextColor(MUTED);
    devicePage=add(box,new LinearLayout(this));devicePage.setOrientation(1);devicePage.setPadding(0,0,0,0);section(devicePage,"设备管理");
    secondary(button(devicePage,"刷新设备",this::openDevices));
    deviceCards=add(devicePage,new LinearLayout(this));deviceCards.setOrientation(1);deviceCards.setPadding(0,0,0,0);
    shop=new MobileShop(this);
    support=new MobileSupport(this);
  }

  int dp(int n) {
    return Math.round(n * getResources().getDisplayMetrics().density);
  }

  <T extends View> T add(LinearLayout parent, T v) {
    parent.addView(v, -1, -2);
    v.setPadding(dp(12), dp(8), dp(12), dp(8));
    return v;
  }

  TextView title(LinearLayout parent, String s, int size) {
    TextView t = add(parent, new TextView(this));
    t.setTextColor(INK);
    t.setTextSize(size);
    t.setTypeface(REGULAR);
    t.setText(s);
    return t;
  }

  Button button(LinearLayout p, String label, Runnable action) {
    Button b = add(p, new Button(this));
    b.setText(label);
    LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(-1,-2);lp.setMargins(0,dp(3),0,dp(3));b.setLayoutParams(lp);
    b.setBackgroundTintList(null);b.setBackground(shape(BLUE,13));
    b.setTextColor(WHITE);b.setTextSize(14);b.setTypeface(MEDIUM);b.setLetterSpacing(0f);b.setAllCaps(false);b.setMinHeight(dp(46));
    b.setOnClickListener(v -> action.run());
    return b;
  }

  void ui(Runnable action) {
    runOnUiThread(
        () -> {
          if (!closed) action.run();
        });
  }

  void note(String s) {
    ui(() -> {
      if("login".equals(page)){login.setNotice(s);message.setVisibility(View.GONE);}
      else {message.setText(s);message.setVisibility(s==null||s.isEmpty()?View.GONE:View.VISIBLE);}
    });
  }

  void render() {
    String title=waitingRetry?"取消重连":busy?"请稍候":up?"断开连接":"一键连接";
    buttonTitle.setText(title);power.setContentDescription(title);
    int ink=up?(dark()?0xffa5bfff:0xff3759b5):WHITE;
    int blue=dark()?0xff4566cb:0xff4766c6;
    android.graphics.drawable.GradientDrawable disk=shape(up?(dark()?0xff1c2539:0xfff8faff):blue,100);
    disk.setShape(android.graphics.drawable.GradientDrawable.OVAL);
    disk.setStroke(dp(2),up?(dark()?0xff87a5fa:0xff6986d9):blue);
    power.setBackground(disk);buttonTitle.setTextColor(ink);powerGlyph.setColorFilter(ink);
    android.graphics.drawable.GradientDrawable outer=shape(dark()?0xff222d46:0xffe8eefb,105);
    outer.setShape(android.graphics.drawable.GradientDrawable.OVAL);halo.setBackground(outer);
    long sec=up?Math.max(0,(System.currentTimeMillis()-started)/1000):0;
    String duration=String.format(Locale.ROOT,"%02d:%02d:%02d",sec/3600,(sec/60)%60,sec%60);
    connection.setText(waitingRetry?"等待重连":confirming&&up?"正在复核网络":ready?"● 已连接    "+duration:up?"正在确认连接":busy?"正在处理":"未连接");
    connection.setTextColor(themed(ready?STATUS_GREEN:up||busy?BLUE:SECONDARY));
    split.setEnabled(!busy&&!up);global.setEnabled(!busy&&!up);updateLine();
    nodes.setEnabled(!busy && !up);
    refresh.setEnabled(!busy && !up);
    power.setEnabled(signedIn && !busy && (up || waitingRetry || nodes.getCount() > 0));
    logout.setEnabled(!busy);
    login.setBusy(busy&&!signedIn&&"login".equals(page));
    if(support!=null)support.setBusy(busy);
  }

  interface Task {
    void run() throws Exception;
  }

  void task(Task t) {
    if (busy) return;
    busy = true;
    render();
    note("正在处理…");
    io.execute(
        () -> {
          try {
            t.run();
          } catch (Exception e) {
            String error=e instanceof Refused ? e.getMessage() : "请求失败，请检查网络、节点和平台地址";
            note(error);
            ui(()->{if("checkout".equals(page)||"renew".equals(page)||"orders".equals(page)||"order".equals(page)||"support".equals(page))Toast.makeText(this,error,Toast.LENGTH_LONG).show();});
          } finally {
            ui(
                () -> {
                  busy = false;
                  render();
                });
          }
        });
  }

  public void onCreate(Bundle b) {
    super.onCreate(b);
    regions=new Regions(this);appearance=getSharedPreferences("device",MODE_PRIVATE).getInt("appearance",0);
    getWindow().addFlags(WindowManager.LayoutParams.FLAG_SECURE);
    backend = new GoBackend(getApplicationContext());
    SharedPreferences prefs = getSharedPreferences("device", MODE_PRIVATE);
    deviceName = prefs.getString("name", "Android-" + UUID.randomUUID().toString().substring(0, 8));
    prefs.edit().putString("name", deviceName).apply();
    ScrollView root = new ScrollView(this);rootView=root;
    box = new LinearLayout(this);
    box.setOrientation(1);
    box.setPadding(dp(20), dp(8), dp(20), dp(16));
    root.setFillViewport(true);
    getWindow().setStatusBarColor(PAPER);getWindow().setNavigationBarColor(PAPER);
    getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR|View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR);
    if(android.os.Build.VERSION.SDK_INT>=35) {
      root.setOnApplyWindowInsetsListener((v,insets)->{
        android.graphics.Insets bars=insets.getInsets(android.view.WindowInsets.Type.systemBars());
        int keyboard="login".equals(page)?insets.getInsets(android.view.WindowInsets.Type.ime()).bottom:0;
        v.setPadding(bars.left,bars.top,bars.right,Math.max(bars.bottom,keyboard));return insets;
      });
    }
    root.addView(box);
    setContentView(root);
    root.setBackgroundColor(PAPER);
    header=add(box,new FrameLayout(this));header.setPadding(0,0,0,0);
    header.setLayoutParams(new LinearLayout.LayoutParams(-1,dp(50)));
    LinearLayout lockup=new LinearLayout(this);lockup.setGravity(Gravity.CENTER);
    ImageView logo=new ImageView(this);logo.setImageResource(R.drawable.olvu_mark);
    lockup.addView(logo,new LinearLayout.LayoutParams(dp(23),dp(23)));
    brand=new TextView(this);brand.setText("OLVU");brand.setPadding(dp(8),0,0,0);brand.setTextColor(INK);brand.setTextSize(22);brand.setTypeface(SEMIBOLD);
    lockup.addView(brand);header.addView(lockup,new FrameLayout.LayoutParams(-2,-2,Gravity.CENTER));
    toggle=new Button(this);toggle.setText("☰");toggle.setTextSize(23);toggle.setBackgroundColor(android.graphics.Color.TRANSPARENT);toggle.setTextColor(INK);
    toggle.setContentDescription("打开菜单或返回首页");
    header.addView(toggle,new FrameLayout.LayoutParams(dp(48),dp(48),Gravity.CENTER_VERTICAL|Gravity.START));
    toggle.setOnClickListener(v->{if(signedIn)back();});
    login=new LoginView(this);box.addView(login,new LinearLayout.LayoutParams(-1,-2));
    email=login.email;password=login.password;submit=login.submit;
    home = add(box, new LinearLayout(this));
    home.setOrientation(1);
    home.setVisibility(View.GONE);
    plan = title(home, "", 18);
    
    nodes = add(home, new Spinner(this));
    power =
        button(
            home,
            "连接",
            () -> {
              if(waitingRetry){cancelRetry();note("");render();return;}
              if (up) {
                cancelRetry();
                task(
                    () -> {
                      stop();
                      note("");
                    });
                return;
              }
              Intent consent = VpnService.prepare(this);
              if (consent != null) startActivityForResult(consent, 7);
              else connect();
            });
    refresh = button(home, "刷新套餐和节点", () -> task(this::load));
    logout =
        button(
            home,
            "退出登录",
            () ->
                task(
                    () -> {
                      stop();
                      try {
                        request("auth/logout", new JSONObject());
                      } catch (Exception ignored) {
                      }
                      cookies.getCookieStore().removeAll();
                      account = null;bindingKey="";device=0;
                      ui(
                          () -> {
                            cancelRetry();generation++;automatic=true;delay.clear();signedIn=false;shop.reset();support.reset();nodeIds.clear();nodes.setAdapter(null);plan.setText("尚未订阅");quota.setText("—");usageValue.setText("—");expiryValue.setText("—");memberDetails.setText("尚未登录");menuEmail.setText("我的账号");memberEmail.setText("我的账号");menuPlan.setText("");screen("login");
                            note("本机已退出");
                          });
                    }));
    design();message = title(box, "首次连接需允许系统 VPN 权限。", 13);
    message.setGravity(Gravity.CENTER);message.setTextColor(MUTED);screen("login");render();
    if(getSharedPreferences("transport",MODE_PRIVATE).getBoolean("updates",true))box.postDelayed(()->{if(!closed)updater.check(false);},3000);
    io.scheduleWithFixedDelay(this::check, 3, 5, TimeUnit.SECONDS);
  }

  protected void onActivityResult(int c, int r, Intent data) {
    super.onActivityResult(c, r, data);
    if(c==7){if(r==RESULT_OK)connect();else note("未授权 VPN");}
  }

  static final class Refused extends Exception {
    Refused(String s) {
      super(s);
    }
  }

  JSONObject request(String path, JSONObject data) throws Exception {
    return new JSONObject(requestText(path,data));
  }
  JSONArray requestArray(String path) throws Exception {
    return new JSONArray(requestText(path,null));
  }
  private String requestText(String path,JSONObject data) throws Exception {
    URI uri = URI.create(origin + "/api/" + path);
    HttpURLConnection c = (HttpURLConnection) uri.toURL().openConnection();
    try {
      c.setInstanceFollowRedirects(false);
      c.setConnectTimeout(8000);
      c.setReadTimeout(10000);
      c.setRequestProperty("Origin", origin);
      // The app only contacts this origin. Include path-scoped refresh cookies for auth calls.
      StringJoiner token = new StringJoiner("; ");
      for (HttpCookie ck : cookies.getCookieStore().getCookies())
        if (!ck.hasExpired()
            && ("vela".equals(ck.getName())
                || ("vela_refresh".equals(ck.getName()) && path.startsWith("auth/"))))
          token.add(ck.getName() + "=" + ck.getValue());
      c.setRequestProperty("Cookie", token.toString());
      if (data != null) {
        c.setRequestMethod("POST");
        c.setDoOutput(true);
        c.setRequestProperty("Content-Type", "application/json");
        try (OutputStream out = c.getOutputStream()) {
          out.write(data.toString().getBytes(UTF_8));
        }
      }
      int status = c.getResponseCode();
      cookies.put(uri, c.getHeaderFields());
      if (status == 401 && !path.startsWith("auth/") && !retrying) {
        retrying = true;
        try {
          request("auth/refresh", new JSONObject());
          return requestText(path, data);
        } finally {
          retrying = false;
        }
      }
      if (LinkHealth.temporary(status) && (path.equals("desktop")||path.equals("desktop/profile")||path.equals("auth/refresh")))throw new IOException("temporary");
      if (status != 200) throw new Refused(MobileDevicePolicy.safeError(path,status,readApiMessage(c)));
      try (InputStream in = c.getInputStream()) {
        ByteArrayOutputStream out = new ByteArrayOutputStream();
        byte[] buffer = new byte[8192];
        int n;
        while ((n = in.read(buffer)) != -1) {
          if (out.size() > 1048576 - n) throw new Refused("平台返回的数据过大");
          out.write(buffer, 0, n);
        }
        return new String(out.toByteArray(), UTF_8);
      }
    } finally {
      c.disconnect();
    }
  }

  // H3 returns {data:{message:...}}. Limit parsing and only display allowlisted messages.
  String readApiMessage(HttpURLConnection c) {
    try(InputStream in=c.getErrorStream()){
      if(in==null)return "";
      ByteArrayOutputStream out=new ByteArrayOutputStream();byte[] buf=new byte[1024];
      for(int n;(n=in.read(buf))!=-1;){
        if(out.size()>8192-n)return "";
        out.write(buf,0,n);
      }
      JSONObject json=new JSONObject(new String(out.toByteArray(),UTF_8));
      JSONObject details=json.optJSONObject("data");
      return details==null?"":details.optString("message","");
    }catch(Exception ignored){return "";}
  }
  int boundId(){
    return bindingKey.isEmpty()?0:getSharedPreferences("device",MODE_PRIVATE).getInt(bindingKey,0);
  }
  void bind(int id){
    if(!bindingKey.isEmpty())getSharedPreferences("device",MODE_PRIVATE).edit().putInt(bindingKey,id).apply();
  }
  List<MobileDevicePolicy.Slot> slots(JSONObject a) throws JSONException {
    JSONArray rows=a.getJSONArray("devices");List<MobileDevicePolicy.Slot> out=new ArrayList<>();
    for(int i=0;i<rows.length();i++){JSONObject x=rows.getJSONObject(i);
      out.add(new MobileDevicePolicy.Slot(x.getInt("id"),x.getString("name"),x.getBoolean("paused")));
    }
    return out;
  }
  void showDevice(JSONObject a){
    try{
      for(MobileDevicePolicy.Slot d:slots(a))
        if(MobileDevicePolicy.mobile(d)&&d.id==boundId()){
          deviceInfo.setText(d.name+(d.paused?" · 已暂停":" · 已绑定"));return;
        }
    }catch(Exception ignored){}
    deviceInfo.setText(deviceName);
  }
  void chooseMobile(JSONObject a,boolean autoConnect){
    if(!signedIn||up||closed)return;
    try{
      List<MobileDevicePolicy.Slot> all=slots(a), phones=MobileDevicePolicy.candidates(all);
      boolean canCreate=all.size()<a.getInt("slots")&&autoConnect;
      if(phones.isEmpty()){
        note("没有可绑定的旧 Android 设备。请到官网设备管理检查名额和暂停状态。");return;
      }
      List<String> labels=new ArrayList<>();
      for(MobileDevicePolicy.Slot d:phones)labels.add(d.name+"  #"+d.id);
      if(canCreate)labels.add("创建新的本机设备");
      new AlertDialog.Builder(this).setTitle("选择本机设备 ("+all.size()+"/"+a.getInt("slots")+")")
        .setItems(labels.toArray(new String[0]),(dlg,idx)->{
          if(!signedIn||up||closed)return;
          if(idx==phones.size()){connect(true);return;}
          MobileDevicePolicy.Slot selected=phones.get(idx);
          new AlertDialog.Builder(this).setTitle("绑定旧手机设备？")
            .setMessage("请确认 "+selected.name+" #"+selected.id+" 是本机之前的设备记录。先断开该记录在其他手机上的连接。绑定不删除设备，不影响电脑名额；不要让两台手机共用同一条设备记录。")
            .setNegativeButton("取消",null)
            .setPositiveButton("确认绑定",(dialog,which)->{
              if(!signedIn||up||closed)return;
              bind(selected.id);deviceInfo.setText(selected.name+" · 已绑定");note("已绑定旧 Android 设备，可重新连接");
              if(autoConnect)connect(false);
            }).show();
        }).setNegativeButton("取消",null).show();
    }catch(Exception e){note("设备列表读取失败，请刷新");}
  }
  boolean retrying;

  void signIn() {
    if(busy||signedIn||!login.validateInput())return;
    String url="https://ios3.cn";
    String user = email.getText().toString().trim(), pass = password.getText().toString();
    login.hideKeyboard();
    login.hidePassword();
    task(
        () -> {
          URI u = URI.create(url);
          if (!"https".equals(u.getScheme())
              || u.getHost() == null
              || u.getUserInfo() != null
              || !u.getPath().isEmpty()
              || u.getQuery() != null
              || u.getFragment() != null) throw new Refused("请使用 HTTPS 站点根地址");
          cookies.getCookieStore().removeAll();
          origin = url;
          request("auth/login", new JSONObject().put("email", user).put("password", pass));
          bindingKey="bind:"+UUID.nameUUIDFromBytes((origin+"\n"+user.toLowerCase(Locale.ROOT)).getBytes(UTF_8));
          ui(
              () -> {
                login.clearPassword();signedIn=true;menuEmail.setText(user);memberEmail.setText(user);screen("home");
              });
          try{load();}
          catch(Refused ex){
            JSONObject data=request("user?page=1",null);
            ui(()->updateAccount(data));
            note("暂不能连接。可在客户端查看套餐与订单。");
          }
        });
  }

  void load() throws Exception {
    account = request("desktop", null);
    JSONArray rows = account.getJSONArray("nodes");
    ArrayList<String> labels = new ArrayList<>();
    ArrayList<String> ids=new ArrayList<>();
    for (int i = 0; i < rows.length(); i++) {
      labels.add(rows.getJSONObject(i).getString("name"));
      ids.add(rows.getJSONObject(i).getString("id"));
    }
    JSONObject loaded=account;
    ui(
        () -> {
          int previous=nodes.getSelectedItemPosition();
          String oldId=previous>=0&&previous<nodeIds.size()?nodeIds.get(previous):"";
          nodeIds.clear();nodeIds.addAll(ids);measure(rows);
          showQuota(loaded);showDevice(loaded);
          nodes.setAdapter(
              new ArrayAdapter<>(this, android.R.layout.simple_spinner_dropdown_item, labels));
          int kept=nodeIds.indexOf(oldId);if(kept>=0)nodes.setSelection(kept);
          updateLine();if("routes".equals(page))drawRoutes();note(labels.isEmpty()?"没有在线节点":"");
        });
  }

  JSONObject find(JSONArray rows, String key, String value) throws Exception {
    for (int i = 0; i < rows.length(); i++) {
      JSONObject x = rows.getJSONObject(i);
      if (value.equals(x.optString(key))) return x;
    }
    return null;
  }

  void connect() {connect(false);}
  void cancelRetry(){epoch++;waitingRetry=false;confirming=false;}
  void connect(boolean allowNew) {cancelRetry();health.reset();connect(allowNew,0);}
  void retry(int failed,int token){
    if(closed||up||!signedIn||token!=epoch)return;
    long delay=health.retry(SystemClock.elapsedRealtime());
    if(delay<0||VpnService.prepare(this)!=null){cancelRetry();render();note("连接已中断，请手动重连");return;}
    waitingRetry=true;render();note("网络暂时不可用，"+delay/1000+" 秒后重试");
    rootView.postDelayed(()->{
      if(closed||token!=epoch||!waitingRetry)return;
      waitingRetry=false;render();
      if(busy||up||!signedIn||VpnService.prepare(this)!=null){note("自动重连已取消");return;}
      connect(false,failed);
    },delay);
  }
  void connect(boolean allowNew,int failed) {
    if(automatic&&failed==0)pickBest();
    boolean splitMode=smart;int index = nodes.getSelectedItemPosition();
    if (index < 0 || index >= nodeIds.size()) {note("当前没有在线节点");return;}
    final String targetNode=nodeIds.get(index);
    if(failed!=0&&!targetNode.equals(nodeId)){note("线路已切换，请重新连接");return;}
    final int token=epoch;
    task(
        () -> {
          try{
          nodeId=targetNode;
          JSONObject fresh = request("desktop", null);
          expires = java.time.Instant.parse(fresh.getString("until")).toEpochMilli();
          JSONObject chosen=find(fresh.getJSONArray("nodes"),"id",nodeId);
          if(chosen==null)throw new Refused("所选线路已不可用，请刷新");
          List<MobileDevicePolicy.Slot> all=slots(fresh);
          int capacity=fresh.getInt("slots");
          MobileDevicePolicy.Decision selection=MobileDevicePolicy.resolve(all,capacity,deviceName,boundId(),allowNew);
          if(failed!=0&&(selection.action!=MobileDevicePolicy.Action.REUSE||selection.id!=device))throw new Refused("设备变化，已停止重连");
          switch(selection.action){
            case PAUSED: throw new Refused("本机设备已暂停，请在设备管理中恢复授权，或在设置中绑定本机旧手机记录");
            case FULL: throw new Refused("设备名额已满（"+all.size()+"/"+capacity+"），请在设备管理中解绑闲置设备；不要删除正在用的电脑设备");
            case CHOOSE:
              note("发现旧 Android 设备，请确认绑定本机记录");
              ui(()->chooseMobile(fresh,true));return;
            case CREATE:
              device=request("device/add",new JSONObject().put("name",deviceName).put("meta",deviceMeta())).getInt("deviceId");break;
            case REUSE: device=selection.id;break;
            default: throw new Refused("无法确认本机设备");
          }
          bind(device);
          ui(()->{if(selection.action==MobileDevicePolicy.Action.CREATE)deviceInfo.setText(deviceName+" · 已绑定");else showDevice(fresh);});
          JSONObject p =
              request(
                  "desktop/profile",
                  new JSONObject().put("deviceId", device).put("nodeId", nodeId).put("meta",deviceMeta()));
          if(failed!=0&&(!p.getString("revision").equals(revision)||!p.getString("publicKey").equals(serverKey)))throw new Refused("授权变化，已停止重连");
          revision = p.getString("revision");
          serverKey = p.getString("publicKey");
          String priv = p.getString("privateKey"),
              host = p.getString("host"),
              ip = p.getString("address");
          int port = p.getInt("port");
          if (!serverKey.equals(chosen.getString("publicKey"))||!host.equals(chosen.getString("host"))||port!=chosen.getInt("port")) throw new Refused("节点配置变化，请刷新线路");
          if (!priv.matches("[A-Za-z0-9+/]{43}=")
              || !serverKey.matches("[A-Za-z0-9+/]{43}=")
              || !host.matches("[A-Za-z0-9.-]{1,190}")
              || !ip.matches("10[.](9[6-9]|10[0-9]|11[01])[.][0-9]{1,3}[.][0-9]{1,3}")
              || port < 1
              || port > 65535) throw new Refused("节点配置无效");
          String text =
              "[Interface]\nPrivateKey="
                  + priv
                  + "\nAddress="
                  + ip
                  + "/32\nDNS=1.1.1.1\nMTU=1380\n[Peer]\nPublicKey="
                  + serverKey
                  + "\nEndpoint="
                  + host
                  + ":"
                  + port
                  + "\nAllowedIPs="+allowed(splitMode)+"\nPersistentKeepalive=25\n";
          Config cfg = Config.parse(new ByteArrayInputStream(text.getBytes(UTF_8)));
          started = verified = System.currentTimeMillis();verifiedTick=SystemClock.elapsedRealtime();confirming=false;
          JSONObject proxy=p.optJSONObject("proxy");
          for(int candidate:ProtocolOrder.candidates(protocol,failed)){
            if(closed)return;
            if(candidate!=1&&(proxy==null||proxy.optInt(candidate==2?"vlessPort":"ssPort")<=0))continue;
            running=candidate;started=System.currentTimeMillis();
            try{
              if(candidate==1){
                backend.setState(this,Tunnel.State.UP,cfg);
                if(protocol==0&&proxy!=null&&(proxy.optInt("ssPort")>0||proxy.optInt("vlessPort")>0)){
                  boolean ok=false;
                  for(int t=0;t<12&&!closed;t++){
                    Thread.sleep(1000);
                    Statistics stat=backend.getStatistics(this);
                    for(com.wireguard.crypto.Key k:stat.peers())if(stat.peer(k).latestHandshakeEpochMillis()>=started-2000)ok=true;
                    if(ok)break;
                  }
                  if(!ok)throw new IOException("timeout");
                }
                note("隧道启动，等待握手…");return;
              }
              note("正在验证连接…");
              OlvuVpn.launch(this,p,candidate,allowed(splitMode));
              up=true;ready=true;verified=System.currentTimeMillis();verifiedTick=SystemClock.elapsedRealtime();health.connected(verifiedTick);ui(this::render);note("");return;
            }catch(Exception failure){
              if(candidate==1){if(up)backend.setState(this,Tunnel.State.DOWN,null);}
              else OlvuVpn.halt();
              up=false;ready=false;
            }
          }
          if(failed!=0)throw new IOException("connect");
          throw new Refused("所选协议不可用或无法验证连接，请检查节点设置");
          }catch(IOException e){
            if(failed==0||up)throw e;
            ui(()->retry(failed,token));
          }
        });
  }

  void check() {
    if (!up || closed) return;
    final int token=epoch;
    long now = System.currentTimeMillis();
    try {
      if (now >= expires) throw new Refused("套餐到期");
      if(running>1&&!OlvuVpn.alive())throw new Refused("系统 VPN 已停止");
      Statistics stats = running==1?backend.getStatistics(this):null;
      long seen = 0;
      if(stats!=null)for (com.wireguard.crypto.Key k : stats.peers())
        seen = Math.max(seen, stats.peer(k).latestHandshakeEpochMillis());
      boolean valid = seen > 0 && seen >= started - 2000 && now - seen < 180000;
      if(stats==null){
        if(health.due(SystemClock.elapsedRealtime())&&!LinkHealth.stale(SystemClock.elapsedRealtime(),verifiedTick)){
          boolean ok=OlvuVpn.probe();
          if(!OlvuVpn.alive())throw new Refused("系统 VPN 已停止");
          if(health.failed(ok,SystemClock.elapsedRealtime()))throw new Lost();
          confirming=health.suspect();
        }
        valid=true;
      }
      ready=valid;ui(this::render);
      if (!valid && now - started > 60000) throw new Lost();
      if (SystemClock.elapsedRealtime()-verifiedTick > 15000) {
        JSONObject a = request("desktop", null);
        expires = java.time.Instant.parse(a.getString("until")).toEpochMilli();
        JSONObject d = find(a.getJSONArray("devices"), "id", String.valueOf(device)),
            n = find(a.getJSONArray("nodes"), "id", nodeId);
        if (d == null
            || d.getBoolean("paused")
            || !revision.equals(d.getString("revision"))
            || n == null
            || !serverKey.equals(n.getString("publicKey"))) throw new Refused("设备或节点已变更");
        verified = System.currentTimeMillis();verifiedTick=SystemClock.elapsedRealtime();
        ui(()->{showQuota(a);if("网络异常，正在复核".contentEquals(message.getText()))note("");});
      }
      if(stats==null)return;
      ui(()->{render();if(ready&&"home".equals(page)&&"隧道启动，等待握手…".contentEquals(message.getText()))note("");});
    } catch (Exception e) {
      if(e instanceof Lost||e instanceof Refused)ready=false;ui(this::render);
      if(e instanceof Lost){
        int failed=running;
        interruption(failed==1?"握手已过期":"连续三次连通检测失败");
        try{stop();}catch(Exception cleanup){note("请先在系统内断开连接");return;}
        ui(()->retry(failed,token));
        return;
      }
      if (e instanceof Refused || LinkHealth.stale(SystemClock.elapsedRealtime(),verifiedTick) || System.currentTimeMillis()>=expires) {
        try {
          interruption(e instanceof Refused?("系统 VPN 已停止".equals(e.getMessage())?"系统 VPN 已停止":"授权或设备状态变化"):"平台验证超时");
          stop();
          note(e instanceof Refused?"已断开："+e.getMessage():"已断开，请检查节点和授权");
        } catch (Exception ignored) {
          note("请在系统 VPN 设置中断开");
        }
      } else note("网络异常，正在复核");
    }
  }

  public String getName() {
    return "VelaMobile";
  }

  public void onStateChange(Tunnel.State s) {
    if(running>1)return;
    if(up&&s==Tunnel.State.DOWN&&!intentional&&!closed)interruption("系统隧道已停止");
    up = s == Tunnel.State.UP;
    ready=false;ui(this::render);
  }

  volatile boolean intentional;
  void stop() throws Exception {
    confirming=false;
    if(running>1){OlvuVpn.halt();up=false;ready=false;running=0;ui(this::render);return;}
    if(up){intentional=true;try{backend.setState(this,Tunnel.State.DOWN,null);}finally{intentional=false;}}
  }

  protected void onDestroy() {
    if(up)interruption("应用页面被关闭");
    cancelRetry();closed = true;
    if(shop!=null)shop.pause();
    io.execute(
        () -> {
          try {
            stop();
          } catch (Exception ignored) {
          }
        });
    io.shutdown();
    probes.shutdownNow();super.onDestroy();
  }
}
