using System.Threading;
using System.Windows;

namespace Vela;

public partial class App : Application
{
	private Mutex single;

	protected override void OnStartup(StartupEventArgs e)
	{
		//IL_0022: Unknown result type (might be due to invalid IL or missing references)
		base.OnStartup(e);
		single = new Mutex(initiallyOwned: true, "Global\\VelaDesktopSwitchV1", out var createdNew);
		if (!createdNew)
		{
			MessageBox.Show("请先退出托盘中的 OLVU / Vela。");
			Shutdown();
		}
		else
		{
			((Window)new Shell()).Show();
		}
	}
}
