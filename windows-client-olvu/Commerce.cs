using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using System.Windows.Controls.Primitives;
using QRCoder;
using J=System.Text.Json.JsonElement;
namespace Vela;
public partial class Shell {
 string pending="";long poll;
 static string V(J data,string key)=>Renewal.Value(data,key);
 static long N(J data,string key)=>long.Parse(V(data,key));
 static string Status(string state)=>state switch{"PENDING"=>"待付款","PAID"=>"已付款","CANCELED"=>"已取消","CANCELLED"=>"已取消","EXPIRED"=>"已过期","REFUNDED"=>"已退款",_=>"待核实"};
 static string Cny(long fen)=>"¥"+(fen/100m).ToString("F2",System.Globalization.CultureInfo.InvariantCulture);
 sealed record PayMethod(string Label,string Channel,string Id,long Bps,long Fee);
 static J[] Items(J d,string key)=>d.ValueKind==System.Text.Json.JsonValueKind.Object&&d.TryGetProperty(key,out var a)&&a.ValueKind==System.Text.Json.JsonValueKind.Array?a.EnumerateArray().ToArray():Array.Empty<J>();
 static string DateLabel(string s)=>DateTimeOffset.TryParse(s,out var t)?t.ToLocalTime().ToString("yyyy-MM-dd HH:mm"):"—";
 static string Cycle(int m)=>m==1?"月付":m==3?"季付":"年付";
 static Brush OrderColor(string state)=>state=="PAID"?StatusGreen:state=="PENDING"?AccentText:Muted;
 static TextBlock ShopText(string s,double size=14,bool bold=false,Brush color=null){
     var t=T(s,size,bold);if(color!=null)t.Foreground=color;t.Margin=new Thickness(0,1,0,3);return t;
 }
 static StackPanel ShopCard(Panel parent,bool selected=false){
     var c=new StackPanel();
     Add(parent,new Border{Child=c,Background=Surface,CornerRadius=new CornerRadius(16),BorderBrush=selected?Green:Line,BorderThickness=new Thickness(selected?1.5:1),Padding=new Thickness(13,9,13,9),Margin=new Thickness(0,4,0,4)});
     return c;
 }
 static void ShopRule(Panel p)=>Add(p,new Border{Height=1,Background=Line,Margin=new Thickness(0,5,0,5)});
 static void ShopLine(Panel p,string left,string right,Brush color=null,double size=13){
     var grid=Add(p,new Grid{Margin=new Thickness(0,2,0,2)});
     grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});grid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
     Add(grid,ShopText(left,size,false,Muted));var value=Add(grid,ShopText(right,size,true,color??Ink));value.Margin=new Thickness(8,1,0,3);Grid.SetColumn(value,1);
 }
 static void ShopChip(Panel p,string s,Brush color){
     var text=ShopText(s,12,true,color);text.Margin=new Thickness(8,4,8,4);
     Add(p,new Border{Child=text,CornerRadius=new CornerRadius(8),Background=Mint,HorizontalAlignment=HorizontalAlignment.Right});
 }
 static Button ShopButton(Panel p,string label,Func<Task> run,bool primary=false){
     var b=B(p,label,run,primary);b.Margin=new Thickness(0,4,0,4);b.Padding=new Thickness(7,10,7,10);b.MinHeight=40;return b;
 }
 static Button ShopLink(Panel p,string label,Func<Task> run){
     var b=ShopButton(p,label,run);b.Background=Brushes.Transparent;b.Foreground=AccentText;b.Padding=new Thickness(2,4,2,4);return b;
 }
 int shopPeriod=1,pendingPage=1;
 string shopPlanId="",visibleOrderId="";
 async Task Shop(string tab){
     if(tab=="订单记录"){await OrderList(1);return;}
     var data=await api.Call<J>("user?page=1");StartPage("会员订阅");
     var plans=Items(data,"plans").Where(x=>V(x,"id")!="").ToArray();
     J current=data.TryGetProperty("access",out var access)?access:default;
     var methods=new List<PayMethod>();
     foreach(var m in Items(data,"methods")){
         string channel=Renewal.Channel(V(m,"kind")),id=V(m,"id");
         long bps=Renewal.Price(m,"bps"),fee=Renewal.Price(m,"fixedFen");
         if((channel!="ALIPAY"&&channel!="WECHAT")||id==""||bps<0||fee<0)continue;
         methods.Add(new PayMethod(V(m,"label")==""?Renewal.ChannelLabel(channel):V(m,"label"),channel,id,bps,fee));
     }
     foreach(var ch in Items(data,"channels")){
         var channel=Renewal.Channel(ch.ToString());if(channel!="")methods.Add(new PayMethod(Renewal.ChannelLabel(channel),channel,"",0,0));
     }
     var content=Add(body,new StackPanel());
     void Draw(){
         content.Children.Clear();
         var now=DateTimeOffset.UtcNow;
         bool currentValid=Renewal.Active(V(current,"until"),now);
         if(V(current,"title")!=""){
             var summary=ShopCard(content);
             ShopLine(summary,"当前会员 · "+V(current,"title"),currentValid?"有效":"已到期",currentValid?StatusGreen:Muted);
             Add(summary,ShopText((currentValid?DateLabel(V(current,"until"))+" 到期":"套餐已到期")+" · "+V(current,"slots")+" 台设备",12));
         }
         var segments=Add(content,new UniformGrid{Columns=3,Margin=new Thickness(0,4,0,1)});
         foreach(int m in Renewal.Months){
             var button=ShopButton(segments,Cycle(m),()=>{shopPeriod=m;Draw();return Task.CompletedTask;},m==shopPeriod);button.Margin=new Thickness(2);
         }
         var available=plans.Where(x=>Renewal.Eligible(current,x,now)&&Renewal.Price(x,Renewal.PriceKey(shopPeriod))>0).ToArray();
         if(!available.Any(x=>V(x,"id")==shopPlanId))shopPlanId=available.Length==0?"":V(available[0],"id");
         foreach(var item in plans){
             bool eligible=Renewal.Eligible(current,item,now);
             long amount=Renewal.Price(item,Renewal.PriceKey(shopPeriod)),save=Renewal.Saving(Renewal.Price(item,"monthly"),amount,shopPeriod);
             bool chosen=V(item,"id")==shopPlanId&&shopPlanId!="";
             var card=ShopCard(content,chosen);
             var header=Add(card,new DockPanel());
             var label=Add(header,new StackPanel());DockPanel.SetDock(label,Dock.Right);
             if(chosen)ShopChip(label,"已选",AccentText);else if(!eligible)ShopChip(label,"到期后可切换",Muted);
             else if(amount<=0)ShopChip(label,"暂无报价",Muted);
             Add(header,ShopText(V(item,"title"),19,true,Renewal.Price(item,"tier")>1?ColorOf(Pref("Dark",false)?"#C8B7FF":"#6C4FC4"):AccentText));
             var pricing=Add(card,new DockPanel());var benefits=Add(pricing,new StackPanel());DockPanel.SetDock(benefits,Dock.Right);
             if(save>0)ShopChip(benefits,"省 "+Cny(save),StatusGreen);
             Add(pricing,ShopText((amount>0?Cny(amount):"—")+" /"+Cycle(shopPeriod).Substring(0,1),26,true,Ink));
             ShopRule(card);ShopLine(card,"流量 "+V(item,"gib")+" GiB/月",V(item,"slots")+" 台设备");
             if(eligible&&amount>0&&!chosen){
                 var pick=ShopLink(card,"选择此套餐",()=>{shopPlanId=V(item,"id");Draw();return Task.CompletedTask;});pick.MinHeight=28;pick.Margin=new Thickness(0);
             }
         }
         if(plans.Length==0)Add(content,ShopText("当前暂无在售套餐。",14));
         var selected=available.FirstOrDefault(x=>V(x,"id")==shopPlanId);
         bool can=selected.ValueKind==System.Text.Json.JsonValueKind.Object&&methods.Count>0;
         string labelText=plans.Length==0?"暂无可购套餐":methods.Count==0?"支付暂未开放":!can?"暂无可续费套餐":"继续购买 · "+Cny(Renewal.Price(selected,Renewal.PriceKey(shopPeriod)));
         ShopButton(content,labelText,()=>{Checkout(selected,shopPeriod,methods);return Task.CompletedTask;},true).IsEnabled=can;
         if(methods.Count==0)Add(content,ShopText("可浏览套餐，支付通道开通后即可下单。",12));
         var links=Add(content,new UniformGrid{Columns=3});ShopLink(links,"刷新",()=>Shop("套餐续费"));ShopLink(links,"订单记录",()=>OrderList(1));ShopLink(links,"在线客服",Tickets);
     }
     Draw();
 }
 void Checkout(J plan,int months,List<PayMethod> methods){
     if(methods.Count==0)return;
     StartPage("确认订单");long amount=Renewal.Price(plan,Renewal.PriceKey(months));
     var info=ShopCard(body);ShopLine(info,V(plan,"title"),Cycle(months),AccentText,16);
     Add(info,ShopText(Cny(amount),30,true,Ink));Add(info,ShopText(months+" 个月 · "+V(plan,"gib")+" GiB/月 · "+V(plan,"slots")+" 台设备",13));
     Add(body,ShopText("支付方式",16,true,Ink));var options=ShopCard(body);
     var radios=new List<RadioButton>();int choice=0;
     var totals=ShopCard(body);var feeText=Add(totals,ShopText("",14));ShopRule(totals);var totalText=Add(totals,ShopText("",22,true,AccentText));
     string requestId="",requestChoice="";long total=0;
     var submit=ShopButton(body,"确认下单",async()=>{
         var m=methods[choice];string key=V(plan,"id")+"|"+months+"|"+m.Channel+"|"+m.Id;
         if(MessageBox.Show(this,V(plan,"title")+" · "+months+" 个月 · "+m.Label+"\n应付 "+Cny(total),"确认创建订单",MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
         if(requestId==""||key!=requestChoice){requestId=Guid.NewGuid().ToString();requestChoice=key;}
         var payload=new Dictionary<string,object>{{"planId",V(plan,"id")},{"months",months},{"channel",m.Channel},{"requestId",requestId}};
         if(m.Id!="")payload.Add("epayId",m.Id);
         var result=await api.Call<J>("order",payload);
         if(V(result,"id")=="")throw new Exception("订单响应不完整，请到订单记录核对。");
         requestId="";requestChoice="";Pay(result,1);
     },true);
     void Price(){
         try{
             var m=methods[choice];total=Renewal.Total(amount,m.Bps,m.Fee);
             feeText.Text="套餐 "+Cny(amount)+"   ·   手续费 "+Cny(total-amount);
             totalText.Text="应付 "+Cny(total);submit.Content="确认下单 · "+Cny(total);submit.IsEnabled=true;
         }catch(Exception){feeText.Text="价格信息异常，请刷新套餐。";totalText.Text="";submit.Content="暂不可下单";submit.IsEnabled=false;}
     }
     for(int i=0;i<methods.Count;i++){
         int index=i;var m=methods[i];
         var radio=Add(options,new RadioButton{Content=m.Label,Foreground=Ink,FontSize=15,GroupName="OlvuPayment",Margin=new Thickness(5,7,5,7),Padding=new Thickness(5),MinHeight=30});
         radio.Checked+=(_,_)=>{choice=index;Price();};radios.Add(radio);
     }
     radios[0].IsChecked=true;Price();
     ShopLink(body,"返回套餐",()=>Shop("套餐续费"));ShopLink(body,"在线客服",Tickets);
 }
 async Task OrderList(int p){
     p=Math.Max(1,p);var data=await api.Call<J>("user?page="+p);StartPage("订单记录");
     var orders=Items(data,"sales");
     if(orders.Length==0){var c=ShopCard(body);Add(c,ShopText("暂无订单",17,true,Ink));ShopLink(c,"查看会员套餐",()=>Shop("套餐续费"));}
     foreach(var order in orders){
         var c=ShopCard(body);string state=V(order,"state");ShopLine(c,V(order,"title"),Status(state),OrderColor(state),16);
         Add(c,ShopText(Cny(N(order,"totalFen")),25,true,Ink));
         Add(c,ShopText(V(order,"months")+" 个月 · "+DateLabel(V(order,"created")),12));
         ShopLink(c,"查看订单 ›",()=>{Pay(order,p);return Task.CompletedTask;});
     }
     var links=Add(body,new UniformGrid{Columns=3});
     ShopLink(links,"上一页",()=>OrderList(p-1)).IsEnabled=p>1;
     ShopLink(links,"刷新",()=>OrderList(p));ShopLink(links,"下一页",()=>OrderList(p+1)).IsEnabled=orders.Length==20;
     ShopLink(body,"在线客服",Tickets);
 }
 static bool Payable(J item)=>V(item,"state")=="PENDING"&&(V(item,"deadline")==""||Renewal.Active(V(item,"deadline"),DateTimeOffset.UtcNow));
 void Pay(J item,int sourcePage=1){
     visibleOrderId=V(item,"id");StartPage("订单详情");var hero=ShopCard(body);string state=V(item,"state");
     var status=Add(hero,ShopText(Status(state),18,true,OrderColor(state)));status.TextAlignment=TextAlignment.Center;
     var value=Add(hero,ShopText(Cny(N(item,"totalFen")),31,true,Ink));value.TextAlignment=TextAlignment.Center;
     if(state=="PAID")Add(hero,ShopText("平台已确认收款",13,false,StatusGreen)).TextAlignment=TextAlignment.Center;
     var c=ShopCard(body);ShopLine(c,"套餐",V(item,"title"));ShopLine(c,"周期",V(item,"months")+" 个月");ShopLine(c,"支付方式",Renewal.ChannelLabel(V(item,"channel")));
     Add(c,ShopText("订单编号",12));Add(c,ShopText(V(item,"id"),12,true,Ink));ShopLink(c,"复制订单编号",()=>{Clipboard.SetText(V(item,"id"));return Task.CompletedTask;});
     if(state=="PENDING"){
         pending=V(item,"id");pendingPage=sourcePage;poll=Tunnel.Stamp()+5;
         string url=V(item,"payUrl"),deadline=V(item,"deadline");
         if(deadline!="")Add(c,ShopText("支付截止 "+DateLabel(deadline),12));
         if(!Payable(item))Add(c,ShopText("订单已超过支付期限，请先查询结果，不要继续付款。",13));
         else if(V(item,"channel")=="USDT"){
             var amount=V(item,"cryptoAmount");
             if(Renewal.CryptoAddress(url)&&Renewal.PositiveAmount(amount)){
                 Add(c,ShopText(amount+" USDT · TRC20",18,true,AccentText));Add(c,ShopText(url,13,true,Ink));
                 ShopLink(c,"复制收款地址",()=>{if(Payable(item))Clipboard.SetText(url);else Note("订单已过期，请查询结果");return Task.CompletedTask;});
                 ShopLink(c,"复制金额",()=>{if(Payable(item))Clipboard.SetText(amount);else Note("订单已过期，请查询结果");return Task.CompletedTask;});
                 PaymentQr(c,url);
             }else Add(c,ShopText("收款信息未生成，请刷新订单。",13));
         }else if(Uri.TryCreate(url,UriKind.Absolute,out var uri)&&uri.Scheme=="https"&&uri.UserInfo==""&&!string.IsNullOrEmpty(uri.Host)){
             Add(c,ShopText("收银台 · "+uri.Host,13));
             ShopButton(c,"前往支付",()=>{if(Payable(item))Open(url);else Note("订单已过期，请查询结果");return Task.CompletedTask;},true);
             PaymentQr(c,url);
         }else Add(c,ShopText("收款链接未生成或不符合 HTTPS 要求。",13));
         ShopButton(body,"查询支付结果",CheckOrder);
     }else if(state=="PAID")ShopButton(body,"返回首页",()=>{Home();return Task.CompletedTask;},true);
     ShopLink(body,"返回订单记录",()=>OrderList(sourcePage));ShopLink(body,"在线客服",Tickets);
 }
 static void PaymentQr(Panel c,string url){
     try{
         using var qr=QRCodeGenerator.GenerateQrCode(url,QRCodeGenerator.ECCLevel.M);
         using var png=new PngByteQRCode(qr);using var stream=new MemoryStream(png.GetGraphic(6));
         var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();
         Add(c,new Image{Source=bitmap,Height=180,Margin=new Thickness(0,8,0,3)});
     }catch(ArgumentException){Add(c,ShopText("二维码无法生成，请使用上方付款入口。",12));}
 }
 async Task CheckOrder(){
     if(pending==""){Note("请从订单记录打开待支付订单。");return;}
     poll=Tunnel.Stamp()+5;var data=await api.Call<J>("user?page="+pendingPage);
     var item=Items(data,"sales").FirstOrDefault(x=>V(x,"id")==pending);
     if(item.ValueKind!=System.Text.Json.JsonValueKind.Object&&pendingPage!=1){
         data=await api.Call<J>("user?page=1");item=Items(data,"sales").FirstOrDefault(x=>V(x,"id")==pending);pendingPage=1;
     }
     if(item.ValueKind!=System.Text.Json.JsonValueKind.Object){pending="";Note("订单位置已变化，请从订单记录重新打开。");return;}
     string state=V(item,"state");if(state=="PENDING"){Note("等待平台确认支付…");return;}
     pending="";if(page=="订单详情"&&visibleOrderId==V(item,"id"))Pay(item,pendingPage);
     if(state=="PAID")await Load();
     Note("订单状态："+Status(state));
 }
 async Task Tickets(){
 var items=await api.Call<J>("tickets/mine?page=1");StartPage("在线客服");var c=Card(body);
 Add(c,T("描述遇到的问题，请勿提交密码、密钥或订阅链接。",13));
 var draft=Add(c,new TextBox{AcceptsReturn=true,Height=100,TextWrapping=TextWrapping.Wrap,MaxLength=1500});
 var row=Row(c);B(row,"提交工单",async()=>{
 var text=draft.Text.Trim();if(text.Length==0)return;
 await api.Call<J>("tickets/create",new{text});draft.Clear();Note("工单已提交");await Tickets();},true);
 B(row,"刷新回复",Tickets);
 foreach(var item in items.EnumerateArray()){
 var card=Card(body);Add(card,T(V(item,"text"),15,true));var reply=V(item,"reply");Add(card,T(reply==""?"等待客服回复":reply));}}
}

