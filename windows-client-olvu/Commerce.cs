using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using QRCoder;
using J=System.Text.Json.JsonElement;
namespace Vela;
public partial class Shell {
 string pending="";long poll;
 static string V(J data,string key)=>data.TryGetProperty(key,out var v)?v.ToString():"";
 static long N(J data,string key)=>long.Parse(V(data,key));
 static string Status(string state)=>state switch{"PENDING"=>"待付款","PAID"=>"已付款","CANCELED"=>"已取消","CANCELLED"=>"已取消","EXPIRED"=>"已过期","REFUNDED"=>"已退款",_=>state};
 static string Cny(long fen)=>"¥"+(fen/100m).ToString("F2");
 static ComboBox Select(Panel c,string label,string[] values){
 Add(c,T(label,13));return Add(c,new ComboBox{ItemsSource=values,SelectedIndex=values.Length>0?0:-1,Padding=new Thickness(9),Margin=new Thickness(3,4,3,10)});}
 async Task Shop(string tab){
 var data=await api.Call<J>("user?page=1");StartPage(tab);Note("金额和订单状态以平台记录为准。");
 if(tab=="订单记录"){
 B(body,"刷新订单",()=>Shop(tab));
 var orders=data.GetProperty("sales").EnumerateArray().ToArray();
 if(orders.Length==0)Add(body,T("暂无订单"));
 foreach(var sale in orders){
 var box=Card(body);Add(box,T(V(sale,"title")+"   ·   "+Cny(N(sale,"totalFen"))+"    "+Status(V(sale,"state")),16,true));
 Add(box,T(V(sale,"id"),12));if(V(sale,"state")=="PENDING")Click(box,"查看付款信息",()=>Pay(sale));}
 return;}
 var plans=data.GetProperty("plans").EnumerateArray().ToArray();
 var methods=new List<(string label,string channel,string id,long bps,long fee)>();
 foreach(var m in data.GetProperty("methods").EnumerateArray()){
 string kind=V(m,"kind");if(kind!="alipay"&&kind!="wxpay"&&kind!="wechat")continue;
 methods.Add((V(m,"label"),kind=="alipay"?"ALIPAY":"WECHAT",V(m,"id"),N(m,"bps"),N(m,"fixedFen")));}
 foreach(var ch in data.GetProperty("channels").EnumerateArray())methods.Add((ch.ToString(),ch.ToString(),null,0,0));
 var availability=Renewal.Resolve(plans.Length,methods.Count);
 if(availability!=RenewalState.Checkout){
   // Plan visibility is independent of the merchant's ability to accept orders.
   bool empty=availability==RenewalState.NoPlans;
   Add(body,T(empty?"当前暂无上架套餐。":"暂未开放支付，仍可查看套餐价格。",14));
   var actions=Row(body);
   B(actions,"刷新套餐和支付",()=>Shop(tab),true);
   B(actions,"联系客服",Tickets);
   foreach(var item in plans){
      var card=Card(body);
      Add(card,T(V(item,"title"),18,true));
      Add(card,T(V(item,"gib")+" GiB   ·   "+V(item,"slots")+" 台设备",14));
      var table=Add(card,new System.Windows.Controls.Primitives.UniformGrid{Columns=3});
      var prices=Renewal.Prices(item);
      for(int i=0;i<3;i++){
         var cell=Add(table,new StackPanel());
         Add(cell,T(new[]{"月付","季付","年付"}[i],13));
         Add(cell,T(prices[i],16,true));
      }
   }
   Note("");return;
 }
 var c=Card(body);
 var p=Select(c,"会员套餐",plans.Select(x=>V(x,"title")+"    "+V(x,"gib")+" GiB   /   "+V(x,"slots")+" 台设备").ToArray());
 int period=0;
 var grid=Add(c,new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Margin=new Thickness(0,6,0,12)});
 var tiles=new Button[3];
 for(int i=0;i<3;i++){int j=i;tiles[i]=new Button{Padding=new Thickness(2,15,2,15)};grid.Children.Add(tiles[i]);}
 var channel=Select(c,"支付方式",methods.Select(x=>x.label).ToArray());
 var total=Add(c,T("",18,true));string request="";
 void Price(){
 for(int i=0;i<3;i++){
 var amount=N(plans[p.SelectedIndex],new[]{"monthly","quarterly","yearly"}[i]);
 tiles[i].Content=new TextBlock{Text=new[]{"月付","季付","年付"}[i]+"\n"+Cny(amount),TextAlignment=TextAlignment.Center,LineHeight=26};
 tiles[i].Foreground=i==period?System.Windows.Media.Brushes.White:Ink;tiles[i].Background=i==period?Green:Mint;
 }
 var m=methods[channel.SelectedIndex];var price=N(plans[p.SelectedIndex],new[]{"monthly","quarterly","yearly"}[period]);
 long fee=checked((price*m.bps+5000)/10000+m.fee);
 total.Text="合计   "+Cny(price+fee)+"    含手续费 "+Cny(fee);request=Guid.NewGuid().ToString();}
 Price();p.SelectionChanged+=(_,_)=>Price();foreach(var tile in tiles)tile.Click+=(_,_)=>{period=Array.IndexOf(tiles,tile);Price();};channel.SelectionChanged+=(_,_)=>Price();
 B(c,"确认下单",async()=>{
 var m=methods[channel.SelectedIndex];var item=plans[p.SelectedIndex];
 var months=new[]{1,3,12}[period];
 if(MessageBox.Show(this,V(item,"title")+" · "+months+" 个月 · "+m.label+"\n"+total.Text,"确认创建真实订单",MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
 var payload=new Dictionary<string,object>{{"planId",V(item,"id")},{"months",months},{"channel",m.channel},{"requestId",request}};
 if(m.id!=null)payload.Add("epayId",m.id);
 Pay(await api.Call<J>("order",payload));},true);}
 void Pay(J item){
 StartPage("订单详情");var c=Card(body);Add(c,T(V(item,"title")+"   "+Cny(N(item,"totalFen")),22,true));
 Add(c,T(V(item,"id")+"   "+Status(V(item,"state")),13));
 if(V(item,"state")!="PENDING")return;
 pending=V(item,"id");poll=Tunnel.Stamp()+5;string url=V(item,"payUrl");
 if(url==""){Add(c,T("未返回支付信息，请刷新订单或联系客服。"));return;}
 if(V(item,"channel")=="USDT"){
 Add(c,T(V(item,"cryptoAmount")+" USDT · TRC20",16,true));
 Add(c,T(url,13));Click(c,"复制收款地址",()=>Clipboard.SetText(url));}
 else{
 if(!Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.UserInfo!="")throw new Exception("收银台链接不符合 HTTPS 要求。");
 Add(c,T("收银台域名   "+uri.Host));Click(c,"在浏览器中打开收银台",()=>Open(url),true);}
 using var qr=QRCodeGenerator.GenerateQrCode(url,QRCodeGenerator.ECCLevel.M);
 using var png=new PngByteQRCode(qr);using var stream=new MemoryStream(png.GetGraphic(6));
 var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();
 Add(c,new Image{Source=bitmap,Height=228});B(c,"检查付款结果",CheckOrder);
 Note("请核对收款方和金额，付款状态由服务器确认。");}
 async Task CheckOrder(){
 poll=Tunnel.Stamp()+5;var data=await api.Call<J>("user?page=1");
 foreach(var o in data.GetProperty("sales").EnumerateArray()){
 if(V(o,"id")!=pending)continue;
 var result=V(o,"state");if(result=="PENDING"){Note("等待支付确认…");return;}
 pending="";Note("订单状态："+Status(result));if(page=="订单详情")Pay(o);
 if(result=="PAID")await Load();return;}
 pending="";Note("请在网页订单中心核对历史订单。");}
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

