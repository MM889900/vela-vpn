using System;
using System.Threading;
using System.Windows;
namespace Vela;
public partial class App:Application {
 Mutex single;
 protected override void OnStartup(StartupEventArgs e){
  base.OnStartup(e);
  single=new Mutex(true,@"Global\VelaDesktopSwitchV1",out bool first);
  if(!first){MessageBox.Show("请先退出托盘中的 OLVU / Vela。");Shutdown();return;}
  new Shell().Show();
 }
}
