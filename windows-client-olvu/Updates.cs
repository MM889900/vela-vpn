using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
namespace Vela;
public partial class Shell {
 const int Build=15;
 bool updating;
 async Task CheckUpdates(bool manual){
 if(updating||closing)return;
 updating=true;
 try{
 using var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromMinutes(4),MaxResponseContentBufferSize=262144};
 client.DefaultRequestHeaders.UserAgent.ParseAdd("OLVU/3.0-RC3");
 using var doc=JsonDocument.Parse(await client.GetByteArrayAsync(Site+"/downloads/olvu-update.json"));
 var meta=doc.RootElement;
 int version=meta.GetProperty("build").GetInt32();
 if(version<=Build){if(manual)Note("当前已是最新版本");return;}
 string file="OLVU-Windows-"+version+".exe";
 string expected=meta.GetProperty("windows").GetString();
 using var release=JsonDocument.Parse(await client.GetByteArrayAsync("https://api.github.com/repos/MM889900/vela-vpn/releases/tags/olvu-build-"+version));
 var asset=release.RootElement.GetProperty("assets").EnumerateArray().Single(a=>a.GetProperty("name").GetString()==file);
 if(asset.GetProperty("digest").GetString()!="sha256:"+expected)throw new InvalidDataException();
 if(closing||active||next>0||(!manual&&(busy||checking)))return;
 if(MessageBox.Show(this,"发现版本 "+version+"，下载并安装？安装器将请求管理员权限，当前为未签名测试版。","OLVU 更新",MessageBoxButton.YesNo,MessageBoxImage.Information)!=MessageBoxResult.Yes)return;
 var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"OlvuRC1");
 if(!string.Equals(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory),folder,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
 string path=Path.Combine(folder,"upgrade-"+Guid.NewGuid().ToString("N")+".exe");
 Note("正在下载更新…");
 using var timeout=new System.Threading.CancellationTokenSource(TimeSpan.FromMinutes(5));
 using var response=await client.GetAsync(Site+"/downloads/"+file,HttpCompletionOption.ResponseHeadersRead,timeout.Token);
 response.EnsureSuccessStatusCode();
 long size=asset.GetProperty("size").GetInt64();
 if(size<1||size>200000000||response.Content.Headers.ContentLength!=size)throw new InvalidDataException();
 using(var fs=new FileStream(path,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
 await using var input=await response.Content.ReadAsStreamAsync();
 byte[] buf=new byte[65536];int n;
 while((n=await input.ReadAsync(buf,timeout.Token))>0){if(fs.Length+n>size)throw new InvalidDataException();await fs.WriteAsync(buf.AsMemory(0,n),timeout.Token);}
 fs.Position=0;
 if(fs.Length!=size||Convert.ToHexStringLower(await SHA256.HashDataAsync(fs))!=expected)throw new InvalidDataException();
 }
 if(closing||active||next>0||(!manual&&(busy||checking))){File.Delete(path);Note("连接状态变化，请断开后重新检查");return;}
 Process.Start(new ProcessStartInfo(path){UseShellExecute=true,WorkingDirectory=folder});
 closing=true;clock.Stop();tray.Dispose();api?.Dispose();prefs.Dispose();Application.Current.Shutdown();
 }catch{if(manual&&!closing)Note("未能验证更新，请检查网络或稍后重试");}
 finally{updating=false;}
 }
}
