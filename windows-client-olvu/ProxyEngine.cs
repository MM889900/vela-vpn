using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Vela;
internal static class ProxyEngine {
 static Process worker;
 public static bool Running => worker!=null;
 static NetworkInterface Nic()=>NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n=>n.Name=="OLVU-RC"&&n.OperationalStatus==OperationalStatus.Up);
 public static long[] Usage(){
    var data=Nic()?.GetIPStatistics();
    return data==null?null:new[]{data.BytesSent,data.BytesReceived};
 }
 public static void Stop(){
    if(worker==null)return;
    if(!worker.HasExited){worker.Kill(true);if(!worker.WaitForExit(5000))throw new IOException("无法停止代理");}
    worker.Dispose();worker=null;
 }
 public static async Task Start(Profile p,bool smart,int protocol){
    var proxy=p.proxy??throw new IOException("节点尚未启用此协议");
    int port=protocol==2?proxy.vlessPort:proxy.ssPort;
    if(port<1||port>65535||!Profile.Host(p.host))throw new IOException("协议不可用");
    var ip=(await Dns.GetHostAddressesAsync(p.host)).First(x=>x.AddressFamily==AddressFamily.InterNetwork).ToString();
    object outbound;
    if(protocol==2)outbound=new {type="vless",server=ip,server_port=port,uuid=Guid.Parse(proxy.uuid).ToString(),flow="xtls-rprx-vision",
       tls=new {enabled=true,server_name=proxy.serverName,utls=new {enabled=true,fingerprint="chrome"},reality=new {enabled=true,public_key=proxy.realityKey,short_id=proxy.shortId}}};
    else outbound=new {type="shadowsocks",server=ip,server_port=port,method="2022-blake3-aes-256-gcm",password=proxy.serverPassword+":"+proxy.password};
    var routes=smart?Profile.SplitRoutes().Replace("\r\nAllowedIPs = ",", ").Split(", "):new[]{"0.0.0.0/0","::/0"};
    var cfg=new {log=new {disabled=true},inbounds=new[]{new {type="tun",interface_name="OLVU-RC",address=new[]{"172.29.252.1/30","fdfe:ab12::1/126"},mtu=1380,stack="gvisor",auto_route=true,strict_route=true,route_address=routes,route_exclude_address=new[]{ip+"/32"}}},
      outbounds=new[]{outbound},route=new {auto_detect_interface=true,rules=new[]{new {port=53,action="hijack-dns"}}},
      dns=new {servers=new[]{new {type="tcp",server="1.1.1.1",detour="remote"}}}};
    var node=System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(cfg));
    node["outbounds"][0]["tag"]="remote";
    if(worker!=null||Nic()!=null)throw new IOException("已有代理接口");
    var path=Path.Combine(AppContext.BaseDirectory,"olvu-core.exe");
    var info=new ProcessStartInfo(path,"run -c stdin"){UseShellExecute=false,RedirectStandardInput=true,CreateNoWindow=true,WorkingDirectory=AppContext.BaseDirectory};
    worker=Process.Start(info);
    try{
       await worker.StandardInput.WriteAsync(node.ToJsonString());worker.StandardInput.Close();
       for(int i=0;i<30&&!worker.HasExited&&Nic()==null;i++)await Task.Delay(250);
       if(!await Probe())throw new IOException("代理通道验证失败");
    }catch{Stop();throw;}
 }
 public static async Task<bool> Probe(){
    if(worker==null||worker.HasExited||Nic()==null)return false;
    try{
       using var timeout=new CancellationTokenSource(8000);
       using var client=new TcpClient(new IPEndPoint(IPAddress.Parse("172.29.252.1"),0));
       await client.ConnectAsync(IPAddress.Parse("1.1.1.1"),443,timeout.Token);
       using var ssl=new System.Net.Security.SslStream(client.GetStream());
       await ssl.AuthenticateAsClientAsync(new System.Net.Security.SslClientAuthenticationOptions{TargetHost="one.one.one.one"},timeout.Token);
       return ssl.IsAuthenticated;
    }catch{return false;}
 }
}
