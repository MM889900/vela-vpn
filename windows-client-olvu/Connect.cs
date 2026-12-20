using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace Vela;
public partial class Shell {
 Gateway Best()=>picked==""?plan?.nodes.OrderBy(n=>n.latency<0?int.MaxValue:n.latency).FirstOrDefault():plan?.nodes.FirstOrDefault(n=>n.id==picked);
 void Idle(){if(active||next>0)throw new Exception("请先断开或取消重连。");}
 void Quota(){
 tier.Text=plan==null?"未获取套餐":plan.title+"会员";homeTier.Text=tier.Text;
 remaining.Text=plan==null?"—":(Math.Max(0,long.Parse(plan.quota)-long.Parse(plan.used))/1073741824d).ToString("F2")+" GiB";
 until.Text=plan?.Expires.ToLocalTime().ToString("yyyy-MM-dd")??"—";}
 async Task Load(){
 var p=await api.Call<Plan>("desktop");plan=p;Quota();
 if(!active){
 await Task.WhenAll(p.nodes.Select(n=>n.Probe()));
 if(!p.devices.Any(d=>d.id==device&&!d.paused))device=p.devices.FirstOrDefault(d=>d.name==Environment.MachineName&&!d.paused)?.id??0;
 }}
 void Update(){
 var elapsed=TimeSpan.FromSeconds(Math.Max(0,Tunnel.Stamp()-start));var duration=elapsed.Days>0?elapsed.Days+"天 "+elapsed.ToString(@"hh\:mm\:ss"):elapsed.ToString(@"hh\:mm\:ss");
 state.Text=ready?"已连接 · "+new[]{"","WireGuard","VLESS","Shadowsocks"}[usingProtocol]:active?"正在验证握手":next>0?"等待重连 · "+Math.Max(0,next-Tunnel.Stamp())+" 秒":"未连接";
 state.Foreground=ready?StatusGreen:active||next>0?AccentText:Secondary;
 connectionTime.Text=ready?duration:"";connectionTime.Visibility=ready?Visibility.Visible:Visibility.Collapsed;
 if(!ready)rate.Text=active?"正在建立安全隧道":next>0?"可取消自动重连":"点击按钮连接";else if(sample==0)rate.Text="↓  —  Mbps          ↑  —  Mbps";
 tray.Text=ready?"OLVU · 已连接":active?"OLVU · 等待握手":"OLVU · 未连接";}
 void Routes(){
 StartPage("节点线路");
 var commands=Add(body,new System.Windows.Controls.Primitives.UniformGrid{Columns=2});
 var automatic=Click(commands,"自动选择",()=>{Idle();picked="";Home();},picked=="");automatic.IsEnabled=!active&&next==0;
 var refresh=B(commands,"刷新延迟",async()=>{Idle();await Load();Routes();});refresh.IsEnabled=!active&&next==0;
 Add(body,T("搜索节点名称",12));var search=Add(body,new TextBox{ToolTip="输入节点名称"});var list=Add(body,new StackPanel());
 void Draw(){
 list.Children.Clear();if(plan==null){Add(list,T("尚未获取线路，请刷新。"));return;}
 foreach(var n in plan.nodes.Where(n=>n.name.Contains(search.Text,StringComparison.OrdinalIgnoreCase)).OrderByDescending(n=>Pref("fav"+n.id,false)).ThenBy(n=>n.latency<0?int.MaxValue:n.latency)){
 var card=Card(list,true);var row=Add(card,new DockPanel());var key="fav"+n.id;
 var favorite=Click(row,Pref(key,false)?"★":"☆",()=>{Save(key,!Pref(key,false));Draw();});favorite.Background=Mint;favorite.Width=40;favorite.Padding=new Thickness(6,7,6,7);DockPanel.SetDock(favorite,Dock.Right);
 var choice=Click(row,"",()=>{Idle();picked=n.id;Home();});choice.Background=(active?chosen?.id==n.id:picked==n.id)?Mint:Surface;choice.HorizontalContentAlignment=HorizontalAlignment.Stretch;choice.Padding=new Thickness(7,4,7,4);choice.IsEnabled=!active&&next==0;
 var contents=new StackPanel();choice.Content=contents;var name=Add(contents,T(n.name,16,true));name.Margin=new Thickness(0);var latency=Add(contents,T(n.latency<0?"延迟未测":n.latency+" ms",12));latency.Margin=new Thickness(0,3,0,0);
 }
 if(list.Children.Count==0)Add(list,T("没有可用的匹配线路。"));}
 search.TextChanged+=(_,_)=>Draw();Draw();if(active||next>0)Note("切换线路前请先断开连接。");
 }
 int Protocol=>Math.Clamp(Convert.ToInt32(prefs.GetValue("Protocol",0)),0,3);
 int usingProtocol;
 long lastProbe;
 void Settings(){
 StartPage("软件设置");var c=Card(body,true);Add(c,T("连接与设备",15,true));Add(c,T("本机设备",12));
 var protocols=Card(body,true);Add(protocols,T("连接协议",15,true));
 var protocol=Add(protocols,new ComboBox{ItemsSource=new[]{"自动选择","WireGuard","VLESS Vision","Shadowsocks"},SelectedIndex=Protocol,IsEnabled=!active&&next==0,Padding=new Thickness(8)});
 protocol.SelectionChanged+=(_,_)=>prefs.SetValue("Protocol",protocol.SelectedIndex);
 var combo=Add(c,new ComboBox{Padding=new Thickness(8),Margin=new Thickness(4),IsEnabled=!active&&next==0});
 combo.Items.Add("为本机新建设备");if(plan!=null)foreach(var d in plan.devices.Where(d=>!d.paused&&(d.platform=="WINDOWS"||(string.IsNullOrEmpty(d.platform)&&!d.name.StartsWith("Android-",StringComparison.OrdinalIgnoreCase)))))combo.Items.Add(d);
 combo.SelectedIndex=0;foreach(var d in combo.Items.OfType<Device>())if(d.id==device)combo.SelectedItem=d;
 Add(c,T("只选择属于本机的原有设备，避免与其他设备共用连接授权。",12));
 B(c,"管理已绑定设备",DevicesPage);
 combo.SelectionChanged+=(_,_)=>device=(combo.SelectedItem as Device)?.id??0;
 foreach(var pair in new[]{("AutoUpdate","启动时检查更新"),("Retry","断线后自动重连"),("Tray","最小化到系统托盘")}){
 var check=Add(c,new CheckBox{Content=pair.Item2,IsChecked=Pref(pair.Item1),Margin=new Thickness(6,8,6,8)});
 check.Click+=(_,_)=>Save(pair.Item1,check.IsChecked==true);}
 Add(c,T("智能分流按 IPv4 地址段判断。断开和重连期间可能使用本机网络。",12));
 var appearance=Card(body,true);Add(appearance,T("外观",15,true));var modes=Add(appearance,new System.Windows.Controls.Primitives.UniformGrid{Columns=2});
 foreach(var dark in new[]{false,true})Click(modes,dark?"深色":"浅色",()=>{Save("Dark",dark);ApplyTheme(dark);Settings();},Pref("Dark",false)==dark);
 B(c,"检查更新 · RC2",async()=>{Idle();await CheckUpdates(true);});
 var account=Card(body,true);Add(account,T("账户",15,true));Add(account,T(email==""?"已登录":email,13));
 B(account,"刷新套餐和设备",async()=>{Idle();await Load();Settings();}).IsEnabled=!active&&next==0;
 Click(account,"网页用户中心   ↗",()=>Open(Site+"/account"));
 B(account,"退出登录",async()=>{if(active||next>0)await Stop();try{await api.Call<Result>("auth/logout",new object());}catch{}Portal.Forget();api.Dispose();api=null;device=0;plan=null;picked="";email="";pending="";LoginView();});
 }
 async Task Toggle(){
 attempts=0;if(active||next>0||Tunnel.Leftover()){await Stop();return;}
 await Connect(false);}
 async Task Connect(bool retry){
 if(Protocol==1&&!Tunnel.Installed)throw new Exception("未检测到 WireGuard，请完成官方组件安装。");
 Note("正在核对会员和设备…");
 int old=device;await Load();
 if(plan.Expires<=DateTime.UtcNow||long.Parse(plan.used)>=long.Parse(plan.quota))throw new Denied("套餐已到期或流量已用尽。");
 if(retry&&(old!=device||!plan.devices.Any(d=>d.id==device&&d.revision==revision&&!d.paused)))throw new Denied("设备授权已变更");
 var node=Best()??throw new Exception("当前线路不可用，请重新选线。");
 if(device==0){
 if(plan.devices.Length>=plan.slots){await DevicesPage();throw new Denied("设备名额已满，请管理闲置设备，或在设置中选择本机原有记录。");}
 device=(await api.Call<Result>("device/add",new AddDevice{name=Environment.MachineName})).deviceId;}
 var p=await api.Call<Profile>("desktop/profile",new SelectProfile{deviceId=device,nodeId=node.id});
 if(node.host!=p.host||node.publicKey!=p.publicKey||node.port!=p.port||retry&&revision!=p.revision)throw new Denied("授权或节点已变化，请刷新。");
 chosen=node;revision=p.revision;start=Tunnel.Stamp();Note("正在配置隧道…");
 var mode=Protocol;
 foreach(var candidate in Order.Try(mode,retry?usingProtocol:0)){
    if(candidate==1&&!Tunnel.Installed||candidate==2&&!(p.proxy?.vlessPort>0)||candidate==3&&!(p.proxy?.ssPort>0))continue;
    try{
        Note("正在验证 "+new[]{"","WireGuard","VLESS","Shadowsocks"}[candidate]);
        start=Tunnel.Stamp();
        if(candidate==1){
            await Task.Run(()=>Tunnel.Start(p,smart));
            if(mode==0&&p.proxy!=null){
                bool ok=false;
                for(int i=0;i<12;i++){await Task.Delay(1000);if(await Task.Run(()=>Tunnel.Connected(chosen.publicKey,start))){ok=true;break;}}
                if(!ok)throw new Exception("握手超时");
            }
        }else await ProxyEngine.Start(p,smart,candidate);
        usingProtocol=candidate;active=true;ready=candidate!=1;verified=lastProbe=Tunnel.Stamp();sample=0;next=0;
        if(page=="首页")Home();Note(ready?"已连接":"等待 WireGuard 握手…");return;
    }catch{
        if(candidate==1&&Tunnel.Leftover())await Task.Run(Tunnel.Stop);
        if(candidate!=1)ProxyEngine.Stop();
        if(mode!=0)throw;
    }
 }
 throw new Exception("所选协议不可用或连接超时，请检查节点设置。");}
 async Task Stop(){
 next=0;ready=false;Update();if(ProxyEngine.Running)ProxyEngine.Stop();else await Task.Run(Tunnel.Stop);active=false;
 if(api!=null&&page=="首页"){Home();Note("");}else Note("已断开");Update();}
 void Schedule(){
 if(!active&&Pref("Retry")&&attempts<5){next=Tunnel.Stamp()+(5L<<attempts++);if(page=="首页")Home();Note("网络异常，等待自动恢复。");}}
 async Task Tick(){
 if(checking||busy||closing||api==null)return;
 checking=true;
 try{
 if(!active){
 if(next>0){Update();if(Tunnel.Stamp()>=next){next=0;try{await Connect(true);}catch(Denied){throw;}catch{Schedule();throw;}}}
 else if(pending!=""&&Tunnel.Stamp()>=poll)await CheckOrder();
 return;}
 long now=Tunnel.Stamp();
 if(now-verified>=15){
 try{var fresh=await api.Call<Plan>("desktop");
 if(!fresh.Valid(device,chosen,revision))throw new Denied("当前设备或线路授权已失效");
 plan=fresh;Quota();verified=Tunnel.Stamp();}
 catch(Denied){throw;}catch{if(Tunnel.Stamp()-verified>=60)throw new Denied("无法核实授权，已停止连接。");}}
 bool ok;
 if(usingProtocol==1)ok=await Task.Run(()=>Tunnel.Connected(chosen.publicKey,start));
 else {ok=ProxyEngine.Running;if(now-lastProbe>=20){lastProbe=now;ok=await ProxyEngine.Probe();}}
 if(!ok){if(ready||now-start>45)throw new Exception("线路没有有效握手");return;}
 if(now-start>120)attempts=0; if(!ready){ready=true;attempts=0;if(page=="首页"){Home();Note("");}else Note("已连接 · "+chosen.name);}
 var bytes=usingProtocol==1?await Task.Run(Tunnel.Usage):ProxyEngine.Usage();
 if(bytes!=null){if(sample>0&&now>sample)rate.Text=Tunnel.Rate(bytes[0]-rx,bytes[1]-tx,now-sample);rx=bytes[0];tx=bytes[1];sample=now;}
 Update();
 if(active&&pending!=""&&now>=poll){try{await CheckOrder();}catch{Note("订单查询失败，请稍后刷新。");}}
 }catch(Exception ex){
 if(active){try{await Stop();if(ex is not Denied)Schedule();}catch{Note("未能清理隧道，请再次断开。");return;}}
 Note(ex.Message);
 }finally{checking=false;}}
}
