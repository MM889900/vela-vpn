using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
using J=System.Text.Json.JsonElement;
namespace Vela;
public partial class Shell:Window {
 const string Site="https://ios3.cn";
 static SolidColorBrush ColorOf(string s)=>(SolidColorBrush)new BrushConverter().ConvertFrom(s);
 static readonly SolidColorBrush Green=ColorOf("#3157CE"),Ink=ColorOf("#191B22"),Muted=ColorOf("#626C79"),Secondary=ColorOf("#525D6B"),StatusGreen=ColorOf("#16865D"),Paper=ColorOf("#F5F7FA"),Mint=ColorOf("#E4EAFB"),Line=ColorOf("#E1E5EC"),Surface=ColorOf("#FFFFFF"),AccentText=ColorOf("#3157CE"),Halo=ColorOf("#E7EBF1"),Orbit=ColorOf("#D6DFEA");
 void ApplyTheme(bool dark){
   Green.Color=ColorOf(dark?"#3D66E4":"#365DDB").Color;
   Ink.Color=ColorOf(dark?"#F4F6FA":"#191B22").Color;
   Muted.Color=ColorOf(dark?"#AEB8C9":"#626C79").Color;
   Secondary.Color=ColorOf(dark?"#C8D1DE":"#525D6B").Color;
   StatusGreen.Color=ColorOf(dark?"#66D6A2":"#16865D").Color;
   Paper.Color=ColorOf(dark?"#111216":"#F6F7F9").Color;
   Surface.Color=ColorOf(dark?"#1C1E24":"#FFFFFF").Color;
   Mint.Color=ColorOf(dark?"#2D3548":"#E4EAFB").Color;
   Line.Color=ColorOf(dark?"#363D49":"#E1E5EC").Color;
   AccentText.Color=ColorOf(dark?"#A8BDFF":"#3157CE").Color;
   Halo.Color=ColorOf(dark?"#232932":"#E7EBF1").Color;
   Orbit.Color=ColorOf(dark?"#3C4C67":"#D6DFEA").Color;
   foreach(var pair in new[]{("OlvuSurface",Surface),("OlvuInk",Ink),("OlvuLine",Line),("OlvuPaper",Paper),("OlvuMint",Mint)}) Application.Current.Resources[pair.Item1]=pair.Item2.Clone();
 }
 static System.Windows.Shapes.Path Icon(string name,Brush stroke,double size=19){
   string path=name switch{
    "首页"=>"M3,11 L12,3 21,11 M5,10 L5,21 10,21 10,15 14,15 14,21 19,21 19,10",
    "节点线路"=>"M12,2 A10,10 0 1 0 12,22 A10,10 0 1 0 12,2 M2,12 L22,12 M12,2 C5,7 5,17 12,22 M12,2 C19,7 19,17 12,22",
    "套餐续费"=>"M3,6 L21,6 21,18 3,18Z M3,10 L21,10 M7,15 L11,15",
    "设备管理"=>"M2,4 L16,4 16,15 2,15Z M7,15 L7,19 M4,19 L10,19 M18,9 L22,9 22,21 16,21 16,16",
    "订单记录"=>"M6,3 L18,3 18,21 6,21Z M9,8 L15,8 M9,12 L15,12 M9,16 L13,16",
    "在线客服"=>"M3,13 L3,11 A9,9 0 0 1 21,11 L21,17 17,21 12,21 M3,12 L7,12 7,18 3,18Z M17,12 L21,12 21,18 17,18Z",
    "软件设置"=>"M4,6 L20,6 M4,12 L20,12 M4,18 L20,18 M8,3 L8,9 M16,9 L16,15 M10,15 L10,21",
    "个人中心"=>"M12,3 A4,4 0 1 0 12,11 A4,4 0 1 0 12,3 M4,21 L4,18 C4,11 20,11 20,18 L20,21",
    "back"=>"M15,4 L7,12 15,20 M7,12 L22,12",
    "close"=>"M5,5 L19,19 M19,5 L5,19",
    "next"=>"M9,5 L16,12 9,19",
    _=>"M4,6 L20,6 M4,12 L20,12 M4,18 L20,18"};
   return new(){Data=Geometry.Parse(path),Stroke=stroke,StrokeThickness=1.65,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,Width=size,Height=size,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center};
 }
 static void MenuContent(Button b,string label,Brush color){
   var row=new StackPanel{Orientation=Orientation.Horizontal};
   Add(row,Icon(label,color));Add(row,new TextBlock{Text=label,Foreground=color,Margin=new Thickness(12,0,0,0),VerticalAlignment=VerticalAlignment.Center});
   b.Content=row;
 }
 readonly Forms.NotifyIcon tray=new(){Text="OLVU",Icon=System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!)??System.Drawing.SystemIcons.Application};
 readonly RegistryKey prefs=Registry.CurrentUser.CreateSubKey(@"Software\Vela3");
 bool Pref(string key,bool fallback=true)=>Convert.ToInt32(prefs.GetValue(key,fallback?1:0))==1;
 void Save(string key,bool bit)=>prefs.SetValue(key,bit?1:0);
 readonly Grid drawer=new(){Visibility=Visibility.Collapsed,Background=ColorOf("#66141619")};
 readonly Button nav=new(){Content="☰",FontSize=21,Background=Brushes.Transparent,Padding=new Thickness(10)};
 readonly DockPanel shell=new();
 readonly StackPanel side=new(),body=new();
 readonly TextBlock msg=T("",13),tier=T("尚未订阅",14),homeTier=T("尚未订阅",15,true),info=T("",13),state=T("",15,true),connectionTime=T("",15),remaining=T("",14),until=T("",14);
 readonly DispatcherTimer clock=new(){Interval=TimeSpan.FromSeconds(1)};
 readonly ScrollViewer scroll=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
 Portal api; Plan plan; Gateway chosen; string picked="",page="",email="";
 bool busy,checking,closing,active,ready,smart;
 long start,verified,next; int attempts,device;
 string revision;
 static TextBlock T(string s,double size=15,bool bold=false)=>new(){Text=s,FontSize=size,Foreground=bold?Ink:Muted,TextWrapping=TextWrapping.Wrap,FontWeight=bold?FontWeights.Medium:FontWeights.Normal,Margin=new Thickness(5,5,5,6)};
 static A Add<A>(Panel p,A a) where A:UIElement{if(a is FrameworkElement fe && fe.Parent is Panel old)old.Children.Remove(a);p.Children.Add(a);return a;}
 static StackPanel Row(Panel p)=>Add(p,new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center});
 static Button B(Panel p,string s,Func<Task> act,bool primary=false){
 var b=Add(p,new Button{Content=s,Background=primary?Green:Mint,Foreground=primary?Brushes.White:Ink,HorizontalContentAlignment=HorizontalAlignment.Center});
 b.Click+=async (_,_)=>await ((Shell)Application.Current.MainWindow).Run(act);return b;}
 static Button Click(Panel p,string s,Action act,bool primary=false)=>B(p,s,()=>{act();return Task.CompletedTask;},primary);
 static StackPanel Card(Panel p,bool compact=false){
 var c=new StackPanel();Add(p,new Border{Background=Surface,CornerRadius=new CornerRadius(14),BorderBrush=Line,BorderThickness=new Thickness(1),Padding=new Thickness(compact?12:17,compact?8:17,compact?12:17,compact?8:17),Margin=new Thickness(2,compact?4:6,2,compact?4:6),Child=c});return c;}
 static void Open(string url){
 if(!Uri.TryCreate(url,UriKind.Absolute,out var u)||u.Scheme!="https"||u.UserInfo!="")throw new Exception("仅支持 HTTPS 网页");
 Process.Start(new ProcessStartInfo(u.AbsoluteUri){UseShellExecute=true});}
 public Shell(){
 Title="OLVU";Width=420;Height=Math.Min(620,SystemParameters.WorkArea.Height-12);MinWidth=375;MinHeight=525;ApplyTheme(IsDark());
 WindowStartupLocation=WindowStartupLocation.CenterScreen;Background=Paper;FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI");FontSize=14;UseLayoutRounding=true;TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
 var root=new Grid();Content=root;root.Children.Add(shell);root.Children.Add(drawer);
 var panel=new ScrollViewer{Content=side,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
 var bar=Add(drawer,new Border{Width=250,HorizontalAlignment=HorizontalAlignment.Left,Background=Surface,Child=panel,Padding=new Thickness(12,12,12,10)});
 drawer.MouseLeftButtonDown+=(_,e)=>{if(e.OriginalSource==drawer)drawer.Visibility=Visibility.Collapsed;};
 PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape)drawer.Visibility=Visibility.Collapsed;};
 var header=new Grid{Margin=new Thickness(13,6,13,2),Height=48};DockPanel.SetDock(header,Dock.Top);shell.Children.Add(header);
 nav.HorizontalAlignment=HorizontalAlignment.Left;header.Children.Add(nav);
 nav.Click+=(_,_)=>{if(page!="首页")Home();else drawer.Visibility=Visibility.Visible;};
 var logo=Row(header);logo.VerticalAlignment=VerticalAlignment.Center;
 Add(logo,BrandMark(22,AccentText));var wordmark=Add(logo,T("OLVU",21,true));wordmark.FontWeight=FontWeights.SemiBold;
 msg.TextAlignment=TextAlignment.Center;
 msg.Margin=new Thickness(22,4,22,8);msg.Visibility=Visibility.Collapsed;DockPanel.SetDock(msg,Dock.Bottom);shell.Children.Add(msg);
 scroll.Content=body;body.Margin=new Thickness(18,2,18,8);shell.Children.Add(scroll);
 smart=Pref("Smart");
 var menu=new Forms.ContextMenuStrip();menu.Items.Add("显示 OLVU",null,(_,_)=>Restore());
 menu.Items.Add("连接 / 断开",null,async (_,_)=>{Restore();if(api!=null)await Run(Toggle);});
 menu.Items.Add("退出",null,(_,_)=>Close());tray.ContextMenuStrip=menu;tray.DoubleClick+=(_,_)=>Restore();tray.Visible=true;
 StateChanged+=(_,_)=>{if(WindowState==WindowState.Minimized&&Pref("Tray"))Hide();};
 Closing+=async (_,e)=>{if(closing)return;e.Cancel=true;if(busy||checking){Note("正在处理请求，请稍后再退出。");return;}
 await Run(async()=>{if(active||Tunnel.Leftover())await Stop();closing=true;clock.Stop();tray.Dispose();api?.Dispose();prefs.Dispose();_ = Dispatcher.BeginInvoke(new Action(Close));});};
 Activated+=(_,_)=>ApplyTheme(IsDark());clock.Tick+=async(_,_)=>await Tick();
 Loaded+=async(_,_)=>{LoginView();await Run(async()=>{
 if(Tunnel.Leftover())await Stop();
 var saved=Portal.Resume(out _);if(saved==null)return;
 try{await saved.Call<Result>("auth/refresh",new object(),false);}catch{saved.Dispose();throw;}
 api=saved;await Enter();});clock.Start();if(Pref("AutoUpdate"))_ = CheckUpdates(false);};
 }
 void Restore(){Show();WindowState=WindowState.Normal;Activate();}
 void Note(string s){msg.Text=s;msg.Visibility=string.IsNullOrWhiteSpace(s)?Visibility.Collapsed:Visibility.Visible;}
 async Task Run(Func<Task> action){
 if(busy||checking){Note("请求处理中，请稍候。");return;}
 busy=true;shell.IsEnabled=false;
 try{await action();}catch(Exception ex){Note(ex.Message);}
 finally{busy=false;shell.IsEnabled=true;}}
 void StartPage(string title){
 drawer.Visibility=Visibility.Collapsed;nav.Visibility=api==null?Visibility.Hidden:Visibility.Visible;nav.Content=Icon(title=="首页"?"menu":"back",Ink,21);System.Windows.Automation.AutomationProperties.SetName(nav,title=="首页"?"打开菜单":"返回首页");
 Note("");page=title;body.Children.Clear();scroll.ScrollToTop();side.Children.Clear();
 var head=Add(side,new DockPanel());var dismiss=Click(head,"",()=>drawer.Visibility=Visibility.Collapsed);dismiss.Content=Icon("close",Muted,17);dismiss.Background=Brushes.Transparent;DockPanel.SetDock(dismiss,Dock.Right);
 var brandRow=Add(head,new StackPanel{Orientation=Orientation.Horizontal});Add(brandRow,BrandMark(23,AccentText));var sideMark=Add(brandRow,T("OLVU",24,true));sideMark.FontWeight=FontWeights.SemiBold;
 if(api!=null){
 var account=Card(side,true);var acct=Click(account,"个人中心",Account);acct.Background=Brushes.Transparent;acct.HorizontalContentAlignment=HorizontalAlignment.Left;MenuContent(acct,"个人中心",Ink);
 tier.Margin=new Thickness(10,1,0,4);Add(account,tier);
 foreach(var name in new[]{"首页","节点线路","设备管理","套餐续费","订单记录","在线客服","软件设置"}){
 var b=B(side,name,()=>{drawer.Visibility=Visibility.Collapsed;return Go(name);});b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Background=name==title?Mint:Brushes.Transparent;b.Foreground=name==title?AccentText:Ink;MenuContent(b,name,b.Foreground);b.Padding=new Thickness(13,12,13,12);}
 }
 var version=Add(side,T("OLVU 3.0 · RC3",12));version.Margin=new Thickness(13,18,0,0);
 if(title!="首页")Add(body,T(title,23,true));}
 Task Go(string name){
 switch(name){case "套餐续费":case "订单记录":return Shop(name);case "在线客服":return Tickets();case "设备管理":return DevicesPage();case "软件设置":Settings();break;case "节点线路":Routes();break;default:Home();break;}return Task.CompletedTask;}
 void LoginView(){
 StartPage("欢迎回来");Add(body,T("使用现有账号登录 OLVU",14));
 var c=Card(body);Add(c,T("邮箱"));var mail=Add(c,new TextBox{Text=email});
 Add(c,T("密码"));var pass=Add(c,new PasswordBox{Padding=new Thickness(10),Margin=new Thickness(3,7,3,15)});
 var keep=Add(c,new CheckBox{Content="记住登录 · 仅限私人电脑",Margin=new Thickness(6,8,6,20)});
 B(c,"登录",async()=>{
 var a=new Portal(Site){Remember=keep.IsChecked==true};email=mail.Text.Trim();
 try{Portal.Forget();await a.Call<Result>("auth/login",new Login{email=email,password=pass.Password});}
 catch{a.Dispose();throw;}finally{pass.Clear();}
 api=a;await Enter();},true).IsDefault=true;
 Click(c,"注册账号 / 找回密码    ↗",()=>Open(Site+"/auth"));
 Note("使用原有平台账号登录");}
 async Task Enter(){Home();Note("正在读取会员信息…");await Load();Home();Note("");}
 void Account(){
 StartPage("个人中心");Quota();var c=Card(body);Add(c,T(email==""?"已登录":email,18,true));Add(c,T(tier.Text));
 Add(c,T("剩余流量    "+remaining.Text));Add(c,T("到期时间    "+until.Text));
 B(body,"续费会员",()=>Shop("套餐续费"),true);B(body,"设备管理　›",DevicesPage);Click(body,"软件设置　›",Settings);
 B(body,"订单记录",()=>Shop("订单记录"));B(body,"在线客服",Tickets);}
 static System.Windows.Shapes.Path BrandMark(double size,Brush fill)=>new(){
 Data=Geometry.Parse("M2,54 C2,24 25,4 50,4 C70,4 86,14 96,27 L78,45 C70,35 60,28 49,28 C29,28 14,43 2,54 Z M98,46 C98,76 75,96 50,96 C30,96 14,86 4,73 L22,55 C30,65 40,72 51,72 C71,72 86,57 98,46 Z"),
 Width=size,Height=size,Stretch=Stretch.Uniform,Fill=fill,VerticalAlignment=VerticalAlignment.Center};
 void Home(){
 StartPage("首页");
 var wrap=new Grid{Margin=new Thickness(0,7,0,2),Width=190,Height=190,HorizontalAlignment=HorizontalAlignment.Center};Add(body,wrap);
 var halo=Add(wrap,new Border{CornerRadius=new CornerRadius(103),Background=ready?Mint:Halo});
 if(active&&!ready)halo.BeginAnimation(OpacityProperty,new DoubleAnimation(.40,1,TimeSpan.FromSeconds(.7)){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever});
 var disc=new Border{Width=166,Height=166,CornerRadius=new CornerRadius(87),Background=Green,BorderBrush=Green,BorderThickness=new Thickness(1)};
 var inside=new StackPanel{VerticalAlignment=VerticalAlignment.Center};disc.Child=inside;
 Brush control=Brushes.White;
 Add(inside,new System.Windows.Shapes.Path{Data=Geometry.Parse("M 50,5 L 50,49 M 24,20 A 41,41 0 1 0 76,20"),Stroke=control,StrokeThickness=5,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,HorizontalAlignment=HorizontalAlignment.Center,Width=51,Height=53,Stretch=Stretch.Uniform});
 var caption=Add(inside,T(active?"断开连接":next>0?"取消重连":"一键连接",16,true));caption.Foreground=Brushes.White;caption.TextAlignment=TextAlignment.Center;caption.Margin=new Thickness(0,10,0,0);
 var hit=Add(wrap,new Button{Content=disc,Padding=new Thickness(0),Margin=new Thickness(0),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Background=Brushes.Transparent,BorderThickness=new Thickness(0),ToolTip=caption.Text});
 System.Windows.Automation.AutomationProperties.SetName(hit,caption.Text);
 hit.Click+=async(_,_)=>await Run(Toggle);
 var statusRow=Row(body);statusRow.Margin=new Thickness(0,10,0,0);
 Add(statusRow,new System.Windows.Shapes.Ellipse{Width=7,Height=7,Fill=ready?StatusGreen:active||next>0?AccentText:Muted,Margin=new Thickness(0,0,7,0),VerticalAlignment=VerticalAlignment.Center});
 state.TextAlignment=TextAlignment.Center;state.FontSize=13;state.FontWeight=FontWeights.Medium;state.Margin=new Thickness(0);Add(statusRow,state);
 connectionTime.FontSize=13;connectionTime.Foreground=Secondary;connectionTime.FontWeight=FontWeights.Normal;connectionTime.Margin=new Thickness(12,0,0,0);Add(statusRow,connectionTime);Update();
 var modes=new StackPanel{Orientation=Orientation.Horizontal};Add(body,new Border{Child=modes,Background=Line,CornerRadius=new CornerRadius(12),HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,15,0,16)});
 foreach(bool split in new[]{true,false}){
 var mode=Click(modes,split?"智能":"全局",()=>{Idle();Save("Smart",split);smart=split;Home();Note("");},smart==split);
 mode.Width=103;mode.FontSize=13;mode.Height=31;mode.Margin=new Thickness(1);mode.Background=smart==split?(IsDark()?Green:Surface):Brushes.Transparent;mode.Foreground=smart==split?(IsDark()?Brushes.White:AccentText):Secondary;mode.Tag="Mode";mode.Padding=new Thickness(12,4,12,4);mode.IsEnabled=!active&&next==0;mode.ToolTip=mode.IsEnabled?(split?"按 IPv4 地址段智能分流":"全部流量通过隧道"):"连接中请先断开再切换模式";ToolTipService.SetShowOnDisabled(mode,true);
 }
 var route=new StackPanel();Add(body,new Border{Child=route,Background=Surface,CornerRadius=new CornerRadius(15),Padding=new Thickness(17,12,17,14),Margin=new Thickness(2,0,2,0)});var select=Click(route,"",Routes);select.Background=Brushes.Transparent;select.Padding=new Thickness(0);select.Margin=new Thickness(0);select.HorizontalContentAlignment=HorizontalAlignment.Stretch;
 var routeRow=new DockPanel();select.Content=routeRow;
 var arrow=Icon("next",Muted,16);DockPanel.SetDock(arrow,Dock.Right);Add(routeRow,arrow);
 var globe=Region(active?chosen?.name:picked==""?null:Best()?.name);globe.Margin=new Thickness(3,0,12,0);DockPanel.SetDock(globe,Dock.Left);Add(routeRow,globe);
 var detail=Add(routeRow,new StackPanel());var routeLabel=Add(detail,T("当前线路",11));routeLabel.Margin=new Thickness(0,0,0,2);
 var routeName=Add(detail,T(Label(active?chosen?.name??"正在连接":picked==""?"自动选择线路":Best()?.name??"重新选择线路"),14,true));routeName.Margin=new Thickness(0);routeName.TextWrapping=TextWrapping.NoWrap;routeName.TextTrimming=TextTrimming.CharacterEllipsis;
 Quota();
 var member=route;Add(member,new Border{Height=1,Margin=new Thickness(0,12,0,8),Background=Line});homeTier.FontSize=14;var footer=Add(member,new DockPanel());
 var renew=B(footer,"续费",()=>Shop("套餐续费"));DockPanel.SetDock(renew,Dock.Right);renew.VerticalAlignment=VerticalAlignment.Center;renew.Padding=new Thickness(12,7,12,7);renew.FontSize=12;renew.Foreground=AccentText;
 homeTier.Margin=new Thickness(2,0,2,0);homeTier.VerticalAlignment=VerticalAlignment.Center;Add(footer,homeTier);
 var metrics=Add(member,new Grid{Margin=new Thickness(2,5,2,0)});metrics.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});metrics.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
 var expiry=Add(metrics,new StackPanel());var a=Add(expiry,T("到期时间",11));a.Margin=new Thickness(0,0,0,1);Add(expiry,until);until.FontSize=13;until.FontWeight=FontWeights.Normal;until.Margin=new Thickness(0);until.Foreground=Ink;
 var quota=Add(metrics,new StackPanel());Grid.SetColumn(quota,1);var b=Add(quota,T("剩余流量",11));b.Margin=new Thickness(0,0,0,1);Add(quota,remaining);remaining.FontSize=13;remaining.FontWeight=FontWeights.Normal;remaining.Foreground=Ink;remaining.Margin=new Thickness(0);
 }
}
