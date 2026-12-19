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
 static readonly Brush Green=ColorOf("#3157CE"),Ink=ColorOf("#141619"),Muted=ColorOf("#626C79"),Paper=ColorOf("#F5F7FA"),Mint=ColorOf("#E4EAFB"),Line=ColorOf("#E1E5EC");
 readonly Forms.NotifyIcon tray=new(){Text="OLVU",Icon=System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!)??System.Drawing.SystemIcons.Application};
 readonly RegistryKey prefs=Registry.CurrentUser.CreateSubKey(@"Software\Vela3");
 bool Pref(string key,bool fallback=true)=>Convert.ToInt32(prefs.GetValue(key,fallback?1:0))==1;
 void Save(string key,bool bit)=>prefs.SetValue(key,bit?1:0);
 readonly Grid drawer=new(){Visibility=Visibility.Collapsed,Background=ColorOf("#66141619")};
 readonly Button nav=new(){Content="☰",FontSize=21,Background=Brushes.Transparent,Padding=new Thickness(10)};
 readonly DockPanel shell=new();
 readonly StackPanel side=new(),body=new();
 readonly TextBlock msg=T("",13),tier=T("尚未订阅",14),homeTier=T("尚未订阅",15,true),info=T("",13),state=T("",19,true),rate=T("",14),remaining=T("",17,true),until=T("",17,true);
 readonly DispatcherTimer clock=new(){Interval=TimeSpan.FromSeconds(1)};
 readonly ScrollViewer scroll=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
 Portal api; Plan plan; Gateway chosen; string picked="",page="",email="";
 bool busy,checking,closing,active,ready,smart;
 long start,verified,sample,rx,tx,next; int attempts,device;
 string revision;
 static TextBlock T(string s,double size=15,bool bold=false)=>new(){Text=s,FontSize=size,Foreground=bold?Ink:Muted,TextWrapping=TextWrapping.Wrap,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Margin=new Thickness(5,5,5,6)};
 static A Add<A>(Panel p,A a) where A:UIElement{if(a is FrameworkElement fe && fe.Parent is Panel old)old.Children.Remove(a);p.Children.Add(a);return a;}
 static StackPanel Row(Panel p)=>Add(p,new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center});
 static Button B(Panel p,string s,Func<Task> act,bool primary=false){
 var b=Add(p,new Button{Content=s,Background=primary?Green:Mint,Foreground=primary?Brushes.White:Ink,HorizontalContentAlignment=HorizontalAlignment.Center});
 b.Click+=async (_,_)=>await ((Shell)Application.Current.MainWindow).Run(act);return b;}
 static Button Click(Panel p,string s,Action act,bool primary=false)=>B(p,s,()=>{act();return Task.CompletedTask;},primary);
 static StackPanel Card(Panel p,bool compact=false){
 var c=new StackPanel();Add(p,new Border{Background=Brushes.White,CornerRadius=new CornerRadius(16),BorderBrush=Line,BorderThickness=new Thickness(1),Padding=new Thickness(compact?12:17,compact?8:17,compact?12:17,compact?8:17),Margin=new Thickness(2,compact?4:6,2,compact?4:6),Child=c});return c;}
 static void Open(string url){
 if(!Uri.TryCreate(url,UriKind.Absolute,out var u)||u.Scheme!="https"||u.UserInfo!="")throw new Exception("仅支持 HTTPS 网页");
 Process.Start(new ProcessStartInfo(u.AbsoluteUri){UseShellExecute=true});}
 public Shell(){
 Title="OLVU · UI Preview 2";Width=450;Height=Math.Min(700,SystemParameters.WorkArea.Height-14);MinWidth=375;MinHeight=540;
 WindowStartupLocation=WindowStartupLocation.CenterScreen;Background=Paper;FontFamily=new FontFamily("Microsoft YaHei UI");FontSize=15;
 var root=new Grid();Content=root;root.Children.Add(shell);root.Children.Add(drawer);
 var panel=new ScrollViewer{Content=side,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
 var bar=Add(drawer,new Border{Width=250,HorizontalAlignment=HorizontalAlignment.Left,Background=Brushes.White,Child=panel,Padding=new Thickness(13,20,13,10)});
 drawer.MouseLeftButtonDown+=(_,e)=>{if(e.OriginalSource==drawer)drawer.Visibility=Visibility.Collapsed;};
 PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape)drawer.Visibility=Visibility.Collapsed;};
 var header=new Grid{Margin=new Thickness(15,8,15,6)};DockPanel.SetDock(header,Dock.Top);shell.Children.Add(header);
 nav.HorizontalAlignment=HorizontalAlignment.Left;header.Children.Add(nav);
 nav.Click+=(_,_)=>{if(page!="首页")Home();else drawer.Visibility=Visibility.Visible;};
 var logo=Row(header);logo.VerticalAlignment=VerticalAlignment.Center;
 Add(logo,BrandMark(28,Green));Add(logo,T("OLVU",25,true));
 msg.TextAlignment=TextAlignment.Center;
 msg.Margin=new Thickness(22,4,22,8);msg.Visibility=Visibility.Collapsed;DockPanel.SetDock(msg,Dock.Bottom);shell.Children.Add(msg);
 scroll.Content=body;body.Margin=new Thickness(18,5,18,5);shell.Children.Add(scroll);
 smart=Pref("Smart");
 var menu=new Forms.ContextMenuStrip();menu.Items.Add("显示 OLVU",null,(_,_)=>Restore());
 menu.Items.Add("连接 / 断开",null,async (_,_)=>{Restore();if(api!=null)await Run(Toggle);});
 menu.Items.Add("退出",null,(_,_)=>Close());tray.ContextMenuStrip=menu;tray.DoubleClick+=(_,_)=>Restore();tray.Visible=true;
 StateChanged+=(_,_)=>{if(WindowState==WindowState.Minimized&&Pref("Tray"))Hide();};
 Closing+=async (_,e)=>{if(closing)return;e.Cancel=true;if(busy||checking){Note("正在处理请求，请稍后再退出。");return;}
 await Run(async()=>{if(active||Tunnel.Leftover())await Stop();closing=true;clock.Stop();tray.Dispose();api?.Dispose();prefs.Dispose();_ = Dispatcher.BeginInvoke(new Action(Close));});};
 clock.Tick+=async(_,_)=>await Tick();
 Loaded+=async(_,_)=>{LoginView();await Run(async()=>{
 if(Tunnel.Leftover())await Stop();
 var saved=Portal.Resume(out _);if(saved==null)return;
 try{await saved.Call<Result>("auth/refresh",new object(),false);}catch{saved.Dispose();throw;}
 api=saved;await Enter();});clock.Start();};
 }
 void Restore(){Show();WindowState=WindowState.Normal;Activate();}
 void Note(string s){msg.Text=s;msg.Visibility=string.IsNullOrWhiteSpace(s)?Visibility.Collapsed:Visibility.Visible;}
 async Task Run(Func<Task> action){
 if(busy||checking){Note("请求处理中，请稍候。");return;}
 busy=true;shell.IsEnabled=false;
 try{await action();}catch(Exception ex){Note(ex.Message);}
 finally{busy=false;shell.IsEnabled=true;}}
 void StartPage(string title){
 drawer.Visibility=Visibility.Collapsed;nav.Visibility=api==null?Visibility.Hidden:Visibility.Visible;nav.Content=title=="首页"?"☰":"←";
 Note("");page=title;body.Children.Clear();scroll.ScrollToTop();side.Children.Clear();
 var brand=Add(side,T("我的 OLVU",23,true));brand.Foreground=Green;brand.Margin=new Thickness(13,6,0,24);
 if(api!=null){
 var acct=Click(side,"个人中心     ›",Account);acct.Background=Paper;
 tier.Margin=new Thickness(16,12,0,22);Add(side,tier);
 foreach(var name in new[]{"首页","节点线路","套餐续费","订单记录","在线客服","软件设置"}){
 var b=B(side,name,()=>{drawer.Visibility=Visibility.Collapsed;return Go(name);});b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Background=name==title?Mint:Brushes.White;b.Foreground=name==title?Green:Ink;}
 }
 Add(side,T("OLVU · UI Preview 2",12));
 if(title!="首页")Add(body,T(title,25,true));}
 Task Go(string name){
 switch(name){case "套餐续费":case "订单记录":return Shop(name);case "在线客服":return Tickets();case "软件设置":Settings();break;case "节点线路":Routes();break;default:Home();break;}return Task.CompletedTask;}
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
 B(body,"续费会员",()=>Shop("套餐续费"),true);Click(body,"设备与设置",Settings);
 B(body,"订单记录",()=>Shop("订单记录"));B(body,"在线客服",Tickets);}
 static System.Windows.Shapes.Path BrandMark(double size,Brush fill)=>new(){
 Data=Geometry.Parse("M2,54 C2,24 25,4 50,4 C70,4 86,14 96,27 L78,45 C70,35 60,28 49,28 C29,28 14,43 2,54 Z M98,46 C98,76 75,96 50,96 C30,96 14,86 4,73 L22,55 C30,65 40,72 51,72 C71,72 86,57 98,46 Z"),
 Width=size,Height=size,Stretch=Stretch.Uniform,Fill=fill,VerticalAlignment=VerticalAlignment.Center};
 void Home(){
 StartPage("首页");
 var wrap=new Grid{Margin=new Thickness(0,10,0,2),Width=216,Height=216,HorizontalAlignment=HorizontalAlignment.Center};Add(body,wrap);
 var halo=Add(wrap,new Border{CornerRadius=new CornerRadius(108),Background=ready?ColorOf("#D8E2FC"):ColorOf("#E8EDFA")});
 if(active&&!ready)halo.BeginAnimation(OpacityProperty,new DoubleAnimation(.40,1,TimeSpan.FromSeconds(.7)){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever});
 Add(wrap,new Border{Margin=new Thickness(15),CornerRadius=new CornerRadius(93),Background=ColorOf("#DDE5F9")});
 var disc=new Border{Width=166,Height=166,CornerRadius=new CornerRadius(83),Background=ready?Ink:Green,Cursor=System.Windows.Input.Cursors.Hand};
 var inside=new StackPanel{VerticalAlignment=VerticalAlignment.Center};disc.Child=inside;
 Add(inside,new System.Windows.Shapes.Path{Data=Geometry.Parse("M 50,5 L 50,49 M 24,20 A 41,41 0 1 0 76,20"),Stroke=Brushes.White,StrokeThickness=8,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,HorizontalAlignment=HorizontalAlignment.Center,Width=70,Height=72,Stretch=Stretch.Uniform});
 var caption=Add(inside,T(active?"断开连接":next>0?"取消重连":"一键连接",18,true));caption.Foreground=Brushes.White;caption.TextAlignment=TextAlignment.Center;
 var hit=Add(wrap,new Button{Content=disc,Padding=new Thickness(0),Margin=new Thickness(0),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Background=Brushes.Transparent,BorderThickness=new Thickness(0),ToolTip=caption.Text});
 System.Windows.Automation.AutomationProperties.SetName(hit,caption.Text);
 hit.Click+=async(_,_)=>await Run(Toggle);
 state.TextAlignment=TextAlignment.Center;state.FontSize=16;state.Foreground=Ink;state.FontWeight=FontWeights.SemiBold;state.Margin=new Thickness(0,3,0,2);Add(body,state);Update();
 rate.TextAlignment=TextAlignment.Center;rate.FontSize=13;rate.Margin=new Thickness(0,2,0,2);Add(body,rate);
 var modes=Row(body);modes.Margin=new Thickness(0,6,0,8);
 foreach(bool split in new[]{true,false}){
 var mode=Click(modes,split?"智能":"全局",()=>{Idle();Save("Smart",split);smart=split;Home();Note("");},smart==split);
 mode.Width=106;mode.Padding=new Thickness(12,8,12,8);mode.IsEnabled=!active&&next==0;mode.ToolTip="连接中请先断开再切换模式";ToolTipService.SetShowOnDisabled(mode,true);
 }
 var route=Card(body,true);
 var routeRow=Add(route,new DockPanel());
 var select=Click(routeRow,"›",Routes);DockPanel.SetDock(select,Dock.Right);select.Background=Paper;select.Width=38;select.Padding=new Thickness(8,6,8,6);select.VerticalAlignment=VerticalAlignment.Center;
 var detail=Add(routeRow,new StackPanel());var routeLabel=Add(detail,T("当前线路",12));routeLabel.Margin=new Thickness(2,0,2,2);
 var routeName=Add(detail,T(active?chosen?.name??"正在连接":picked==""?"自动选择低延迟线路":Best()?.name??"重新选择线路",15,true));routeName.Margin=new Thickness(2,0,2,0);
 Quota();
 var member=Card(body,true);var footer=Add(member,new DockPanel());
 var renew=B(footer,"续费",()=>Shop("套餐续费"));DockPanel.SetDock(renew,Dock.Right);renew.VerticalAlignment=VerticalAlignment.Center;renew.Padding=new Thickness(12,7,12,7);
 homeTier.Margin=new Thickness(2,0,2,0);homeTier.VerticalAlignment=VerticalAlignment.Center;Add(footer,homeTier);
 var metrics=Add(member,new Grid{Margin=new Thickness(2,5,2,0)});metrics.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});metrics.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
 var expiry=Add(metrics,new StackPanel());var a=Add(expiry,T("到期时间",11));a.Margin=new Thickness(0,0,0,1);Add(expiry,until);until.FontSize=13;until.Margin=new Thickness(0);until.Foreground=Ink;
 var quota=Add(metrics,new StackPanel());Grid.SetColumn(quota,1);var b=Add(quota,T("剩余流量",11));b.Margin=new Thickness(0,0,0,1);Add(quota,remaining);remaining.FontSize=13;remaining.Margin=new Thickness(0);
 }
}
