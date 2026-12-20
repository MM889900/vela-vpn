using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
namespace Vela;
public partial class Shell {
 static readonly string[][] areas=ReadRegions();
 static string[][] ReadRegions(){
 using var s=typeof(Shell).Assembly.GetManifestResourceStream("flags.txt");
 using var r=new StreamReader(s);
 return r.ReadToEnd().Split('\n',StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim().Split(' ')).ToArray();
 }
 static string Label(string s)=>Regex.Replace(s??"",@"^\[[A-Z]{2}\]\s*","").Trim();
 static FrameworkElement Region(string name){
 var text=(name??"").Trim();
 foreach(var a in areas){
 if(!(text.StartsWith("["+a[0]+"]")||(!text.StartsWith("[")&&
 (Regex.IsMatch(text,"^"+a[0]+"(?![a-zA-Z])",RegexOptions.IgnoreCase)||string.Join(" ",a[1..^1]).Split('|').Any(x=>text.Contains(x,StringComparison.OrdinalIgnoreCase))))))continue;
 using var data=new MemoryStream(Convert.FromBase64String(a[^1]));
 var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.StreamSource=data;bitmap.EndInit();bitmap.Freeze();
 return new Border{Background=new ImageBrush(bitmap){Stretch=Stretch.UniformToFill},Width=26,Height=18,CornerRadius=new CornerRadius(3),VerticalAlignment=VerticalAlignment.Center,ToolTip=a[0]};
 }
 return Icon("节点线路",AccentText,21);
 }
 bool IsDark()=>Pref("FollowSystem",prefs.GetValue("Dark")==null)?(int)(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1)??1)==0:Pref("Dark",false);
}
