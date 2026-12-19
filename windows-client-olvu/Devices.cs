using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace Vela;

public partial class Shell {
 static string DeviceDate(string value) => DateTimeOffset.TryParse(value,out var stamp)?stamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm"):"—";
 static string DevicePlatform(Device d) => d.platform switch {
   "WINDOWS"=>"Windows","ANDROID"=>"Android","IOS"=>"iOS","MACOS"=>"macOS","LINUX"=>"Linux",
   _=>d.name?.StartsWith("Android-",StringComparison.OrdinalIgnoreCase)==true?"Android（旧记录）":"未上报"};
 static void DeviceField(Panel card,string field,string value){
   var row=Add(card,new Grid{Margin=new Thickness(5,1,5,1)});
   row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(100)});
   row.ColumnDefinitions.Add(new ColumnDefinition());
   var label=Add(row,T(field,12));label.Margin=new Thickness(0,3,5,3);
   var text=Add(row,T(string.IsNullOrWhiteSpace(value)?"—":value,13));text.Foreground=Ink;text.Margin=new Thickness(0,3,0,3);Grid.SetColumn(text,1);
 }
 async Task<DeviceInventory> Inventory(){
   if(plan?.deviceManagement==1)return await api.Call<DeviceInventory>("device/list");
   // The RC1 endpoint doesn't advertise the new capability. Only read fields needed for this view.
   return (await api.Call<DeviceAccess>("user")).access??new DeviceInventory{devices=Array.Empty<Device>()};
 }
 async Task DevicesPage(){
   StartPage("设备管理");
   var inv=await Inventory();var rows=inv.devices??Array.Empty<Device>();
   var summary=Card(body,true);
   Add(summary,T("已绑定设备",12));
   Add(summary,T(rows.Length+" / "+inv.slots,27,true));
   var bar=Add(summary,new ProgressBar{Minimum=0,Maximum=Math.Max(1,inv.slots),Value=Math.Min(rows.Length,Math.Max(1,inv.slots)),Height=5,Margin=new Thickness(5,4,5,6),Foreground=Green,Background=Mint});
   Add(summary,T("暂停设备仍占名额，解绑后才释放。",12));
   var actions=Add(summary,new System.Windows.Controls.Primitives.UniformGrid{Columns=2});
   B(actions,"刷新",DevicesPage);B(actions,"升级设备数",()=>Shop("套餐续费"));
   if(inv.deviceManagement!=1)Add(body,T("平台尚未升级设备资料接口，可查看、暂停或解绑设备。",12));
   if(rows.Length==0)Add(body,T("暂无绑定设备。首次连接时自动创建。"));
   foreach(var d in rows.OrderByDescending(d=>d.id==device).ThenBy(d=>d.id)){
     var c=Card(body,true);
     var label=Add(c,T(d.DisplayName,17,true));
     bool current=d.id==device;
     var status=Add(c,T(d.paused?"已暂停":current?(ready?"当前连接":"本机选定记录"):"已授权",12));
     status.Foreground=d.paused?Muted:current?AccentText:StatusGreen;
     DeviceField(c,"平台",DevicePlatform(d));
     DeviceField(c,"设备型号",d.model);
     DeviceField(c,"客户端版本",d.clientVersion);
     DeviceField(c,"首次绑定",DeviceDate(d.created));
     DeviceField(c,"最近配置请求",DeviceDate(d.lastClientAt));
     DeviceField(c,"最近节点活动",DeviceDate(d.seen));
     var row=Add(c,new System.Windows.Controls.Primitives.UniformGrid{Columns=3});
     B(row,"改名",()=>RenameDevice(d)).IsEnabled=inv.deviceManagement==1;
     B(row,d.paused?"恢复":"暂停",()=>ChangeDevice(d,false));
     B(row,"解绑",()=>ChangeDevice(d,true));
   }
   B(body,"选择本机设备",async()=>{Idle();await Load();Settings();}).IsEnabled=!active&&next==0;
 }
 async Task RenameDevice(Device d){
   var dialog=new Window{Title="编辑设备名称",Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,SizeToContent=SizeToContent.Height,Width=340,ResizeMode=ResizeMode.NoResize,Background=Paper,FontFamily=FontFamily};
   var panel=new StackPanel{Margin=new Thickness(18)};dialog.Content=panel;
   Add(panel,T("设备名称",14,true));
   var input=Add(panel,new TextBox{Text=d.DisplayName,MaxLength=40,Margin=new Thickness(4,4,4,10),Padding=new Thickness(8)});
   var ok=Add(panel,new Button{Content="保存",IsDefault=true,Background=Green,Foreground=Brushes.White});
   ok.Click+=(_,_)=>{if(!string.IsNullOrWhiteSpace(input.Text))dialog.DialogResult=true;};
   Add(panel,new Button{Content="取消",IsCancel=true});
   if(dialog.ShowDialog()!=true)return;
   await api.Call<Result>("device/rename",new{deviceId=d.id,label=input.Text.Trim()});
   await DevicesPage();Note("名称已更新");
 }
 async Task ChangeDevice(Device d,bool remove){
   var action=remove?"解绑":d.paused?"恢复":"暂停";
   if(MessageBox.Show(this,action+"「"+d.DisplayName+"」？"+(remove?"解绑会释放名额并使原授权失效。":d.paused?"设备可以再次连接。":"此设备将停止获得节点授权。"),"设备管理",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
   if((remove||!d.paused)&&d.id==device&&(active||next>0))await Stop();
   if(remove){
     await api.Call<Result>("device/remove",new{deviceId=d.id});
     if(d.id==device)device=0;
   }else await api.Call<Result>("device/pause",new{deviceId=d.id,paused=!d.paused});
   await DevicesPage();Note(action+"成功");
 }
}