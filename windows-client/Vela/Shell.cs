using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Panel = System.Windows.Controls.Panel;
using Button = System.Windows.Controls.Button;
using Brush = System.Windows.Media.Brush;
using Path = System.Windows.Shapes.Path;
using Color = System.Windows.Media.Color;
using Image = System.Windows.Controls.Image;
using TextBox = System.Windows.Controls.TextBox;
using CheckBox = System.Windows.Controls.CheckBox;
using Clipboard = System.Windows.Clipboard;
using Application = System.Windows.Application;
using MessageBox = System.Windows.MessageBox;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using VerticalAlignment = System.Windows.VerticalAlignment;
using Brushes = System.Windows.Media.Brushes;
using Control = System.Windows.Controls.Control;
using RadioButton = System.Windows.Controls.RadioButton;
using TextBoxBase = System.Windows.Controls.Primitives.TextBoxBase;
using Cursor = System.Windows.Input.Cursor;
using FontFamily = System.Windows.Media.FontFamily;
using ComboBox = System.Windows.Controls.ComboBox;
using ButtonBase = System.Windows.Controls.Primitives.ButtonBase;
using ProgressBar = System.Windows.Controls.ProgressBar;
using Orientation = System.Windows.Controls.Orientation;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Label = System.Windows.Controls.Label;
using MenuItem = System.Windows.Controls.MenuItem;
using ContextMenu = System.Windows.Controls.ContextMenu;
using ToolTip = System.Windows.Controls.ToolTip;
using ScrollViewer = System.Windows.Controls.ScrollViewer;
using Border = System.Windows.Controls.Border;
using Grid = System.Windows.Controls.Grid;
using StackPanel = System.Windows.Controls.StackPanel;
using TextBlock = System.Windows.Controls.TextBlock;
using PasswordBox = System.Windows.Controls.PasswordBox;
using ListBox = System.Windows.Controls.ListBox;
using QRCoder;

namespace Vela;

public class Shell : Window
{
	private sealed record PayMethod(string Label, string Channel, string Id, long Bps, long Fee);

	private string pending = "";

	private long poll;

	private int shopPeriod = 1;

	private int pendingPage = 1;

	private string shopPlanId = "";

	private string visibleOrderId = "";

	private int usingProtocol;

	private long lastProbe;

	private readonly LinkHealth health = new LinkHealth();

	private ConnectionManager conn;

	private ConnectionManager Conn => conn ??= new ConnectionManager(prefs);

	private string wireAddress;

	private static readonly string[][] areas = ReadRegions();

	private const string Site = "https://ios3.cn";

	private static readonly SolidColorBrush Green = ColorOf("#3157CE");

	private static readonly SolidColorBrush Ink = ColorOf("#191B22");

	private static readonly SolidColorBrush Muted = ColorOf("#626C79");

	private static readonly SolidColorBrush Secondary = ColorOf("#525D6B");

	private static readonly SolidColorBrush StatusGreen = ColorOf("#16865D");

	private static readonly SolidColorBrush Paper = ColorOf("#F5F7FA");

	private static readonly SolidColorBrush Mint = ColorOf("#E4EAFB");

	private static readonly SolidColorBrush Line = ColorOf("#E1E5EC");

	private static readonly SolidColorBrush Surface = ColorOf("#FFFFFF");

	private static readonly SolidColorBrush AccentText = ColorOf("#3157CE");

	private static readonly SolidColorBrush Halo = ColorOf("#E7EBF1");

	private static readonly SolidColorBrush Orbit = ColorOf("#D6DFEA");

	private readonly NotifyIcon tray = new NotifyIcon
	{
		Text = "OLVU",
		Icon = (System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath) ?? SystemIcons.Application)
	};

	private readonly RegistryKey prefs = Registry.CurrentUser.CreateSubKey("Software\\Vela3");

	private readonly Grid drawer = new Grid
	{
		Visibility = (Visibility)2,
		Background = (Brush)(object)ColorOf("#66141619")
	};

	private readonly Button nav = new Button
	{
		Content = "☰",
		FontSize = 21.0,
		Background = (Brush)(object)Brushes.Transparent,
		Padding = new Thickness(10.0)
	};

	private readonly DockPanel shell = new DockPanel();

	private readonly StackPanel side = new StackPanel();

	private readonly StackPanel body = new StackPanel();

	private readonly TextBlock msg = T("", 13.0);

	private readonly TextBlock tier = T("尚未订阅", 14.0);

	private readonly TextBlock homeTier = T("尚未订阅", 15.0, bold: true);

	private readonly TextBlock info = T("", 13.0);

	private readonly TextBlock state = T("", 15.0, bold: true);

	private readonly TextBlock connectionTime = T("");

	private readonly TextBlock remaining = T("", 14.0);

	private readonly TextBlock until = T("", 14.0);

	private readonly DispatcherTimer clock = new DispatcherTimer
	{
		Interval = TimeSpan.FromSeconds(1L)
	};

	private readonly ScrollViewer scroll = new ScrollViewer
	{
		VerticalScrollBarVisibility = (ScrollBarVisibility)1
	};

	private Portal api;

	private Plan plan;

	private Gateway chosen;

	private string picked = "";

	private string page = "";

	private string email = "";

	private bool busy;

	private bool checking;

	private bool closing;

	private bool active;

	private bool ready;

	private bool smart;

	private long start;

	private long verified;

	private long next;

	private int attempts;

	private int device;

	private string revision;

	private long resumeAt;

	private int resumeAttempts;

	private const int Build = 25;

	private bool updating;

	private int Protocol => Math.Clamp(Convert.ToInt32(prefs.GetValue("Protocol", 0)), 0, 3);

	private static string V(JsonElement data, string key)
	{
		return Renewal.Value(data, key);
	}

	private static long N(JsonElement data, string key)
	{
		return long.Parse(V(data, key));
	}

	private static string Status(string state)
	{
		return state switch
		{
			"PENDING" => "待付款", 
			"PAID" => "已付款", 
			"CANCELED" => "已取消", 
			"CANCELLED" => "已取消", 
			"EXPIRED" => "已过期", 
			"REFUNDED" => "已退款", 
			_ => "待核实", 
		};
	}

	private static string Cny(long fen)
	{
		return "¥" + ((decimal)fen / 100m).ToString("F2", CultureInfo.InvariantCulture);
	}

	private static JsonElement[] Items(JsonElement d, string key)
	{
		if (d.ValueKind != JsonValueKind.Object || !d.TryGetProperty(key, out var value) || value.ValueKind != JsonValueKind.Array)
		{
			return Array.Empty<JsonElement>();
		}
		return value.EnumerateArray().ToArray();
	}

	private static string DateLabel(string s)
	{
		if (!DateTimeOffset.TryParse(s, out var result))
		{
			return "—";
		}
		return result.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
	}

	private static string Cycle(int m)
	{
		return m switch
		{
			3 => "季付", 
			1 => "月付", 
			_ => "年付", 
		};
	}

	private static Brush OrderColor(string state)
	{
		if (!(state == "PAID"))
		{
			if (!(state == "PENDING"))
			{
				return (Brush)(object)Muted;
			}
			return (Brush)(object)AccentText;
		}
		return (Brush)(object)StatusGreen;
	}

	private static TextBlock ShopText(string s, double size = 14.0, bool bold = false, Brush color = null)
	{
		//IL_0038: Unknown result type (might be due to invalid IL or missing references)
		TextBlock val = T(s, size, bold);
		if (color != null)
		{
			val.Foreground = color;
		}
		((FrameworkElement)val).Margin = new Thickness(0.0, 1.0, 0.0, 3.0);
		return val;
	}

	private static StackPanel ShopCard(Panel parent, bool selected = false)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Expected Obj, but got Unknown
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0013: Unknown result type (might be due to invalid IL or missing references)
		//IL_001e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0028: Unknown result type (might be due to invalid IL or missing references)
		//IL_0032: Unknown result type (might be due to invalid IL or missing references)
		//IL_0047: Unknown result type (might be due to invalid IL or missing references)
		//IL_005f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0069: Unknown result type (might be due to invalid IL or missing references)
		//IL_008e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0098: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bd: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cc: Expected Obj, but got Unknown
		StackPanel val = new StackPanel();
		Add<Border>(parent, new Border
		{
			Child = (UIElement)(object)val,
			Background = (Brush)(object)Surface,
			CornerRadius = new CornerRadius(16.0),
			BorderBrush = (Brush)(object)(selected ? Green : Line),
			BorderThickness = new Thickness(selected ? 1.5 : 1.0),
			Padding = new Thickness(13.0, 9.0, 13.0, 9.0),
			Margin = new Thickness(0.0, 4.0, 0.0, 4.0)
		});
		return val;
	}

	private static void ShopRule(Panel p)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_0015: Unknown result type (might be due to invalid IL or missing references)
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		//IL_0045: Unknown result type (might be due to invalid IL or missing references)
		//IL_0054: Expected Obj, but got Unknown
		Add<Border>(p, new Border
		{
			Height = 1.0,
			Background = (Brush)(object)Line,
			Margin = new Thickness(0.0, 5.0, 0.0, 5.0)
		});
	}

	private static void ShopLine(Panel p, string left, string right, Brush color = null, double size = 13.0)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_002b: Unknown result type (might be due to invalid IL or missing references)
		//IL_003a: Expected Obj, but got Unknown
		//IL_0040: Unknown result type (might be due to invalid IL or missing references)
		//IL_0045: Unknown result type (might be due to invalid IL or missing references)
		//IL_0050: Unknown result type (might be due to invalid IL or missing references)
		//IL_005f: Expected Obj, but got Unknown
		//IL_0065: Unknown result type (might be due to invalid IL or missing references)
		//IL_006a: Unknown result type (might be due to invalid IL or missing references)
		//IL_006b: Unknown result type (might be due to invalid IL or missing references)
		//IL_007a: Expected Obj, but got Unknown
		//IL_00cc: Unknown result type (might be due to invalid IL or missing references)
		Grid val = Add<Grid>(p, new Grid
		{
			Margin = new Thickness(0.0, 2.0, 0.0, 2.0)
		});
		val.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, (GridUnitType)2)
		});
		val.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		Add<TextBlock>((Panel)(object)val, ShopText(left, size, bold: false, (Brush)(object)Muted));
		TextBlock val2 = Add<TextBlock>((Panel)(object)val, ShopText(right, size, bold: true, (Brush)(((object)color) ?? ((object)Ink))));
		((FrameworkElement)val2).Margin = new Thickness(8.0, 1.0, 0.0, 3.0);
		Grid.SetColumn((UIElement)(object)val2, 1);
	}

	private static void ShopChip(Panel p, string s, Brush color)
	{
		//IL_0037: Unknown result type (might be due to invalid IL or missing references)
		//IL_0042: Unknown result type (might be due to invalid IL or missing references)
		//IL_0047: Unknown result type (might be due to invalid IL or missing references)
		//IL_004e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0058: Unknown result type (might be due to invalid IL or missing references)
		//IL_0062: Unknown result type (might be due to invalid IL or missing references)
		//IL_006d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0079: Expected Obj, but got Unknown
		TextBlock val = ShopText(s, 12.0, bold: true, color);
		((FrameworkElement)val).Margin = new Thickness(8.0, 4.0, 8.0, 4.0);
		Add<Border>(p, new Border
		{
			Child = (UIElement)(object)val,
			CornerRadius = new CornerRadius(8.0),
			Background = (Brush)(object)Mint,
			HorizontalAlignment = (HorizontalAlignment)2
		});
	}

	private static Button ShopButton(Panel p, string label, Func<Task> run, bool primary = false)
	{
		//IL_002e: Unknown result type (might be due to invalid IL or missing references)
		//IL_005d: Unknown result type (might be due to invalid IL or missing references)
		Button val = B(p, label, run, primary);
		((FrameworkElement)val).Margin = new Thickness(0.0, 4.0, 0.0, 4.0);
		((Control)val).Padding = new Thickness(7.0, 10.0, 7.0, 10.0);
		((FrameworkElement)val).MinHeight = 40.0;
		return val;
	}

	private static Button ShopLink(Panel p, string label, Func<Task> run)
	{
		//IL_0044: Unknown result type (might be due to invalid IL or missing references)
		Button val = ShopButton(p, label, run);
		((Control)val).Background = (Brush)(object)Brushes.Transparent;
		((Control)val).Foreground = (Brush)(object)AccentText;
		((Control)val).Padding = new Thickness(2.0, 4.0, 2.0, 4.0);
		return val;
	}

	private async Task Shop(string tab)
	{
		if (tab == "订单记录")
		{
			await OrderList(1);
			return;
		}
		JsonElement d = await api.Call<JsonElement>("user?page=1");
		StartPage("会员订阅");
		JsonElement[] plans = (from x in Items(d, "plans")
			where V(x, "id") != ""
			select x).ToArray();
		JsonElement current = (d.TryGetProperty("access", out var value) ? value : default(JsonElement));
		List<PayMethod> methods = new List<PayMethod>();
		JsonElement[] array = Items(d, "methods");
		foreach (JsonElement data in array)
		{
			string text = Renewal.Channel(V(data, "kind"));
			string text2 = V(data, "id");
			long num2 = Renewal.Price(data, "bps");
			long num3 = Renewal.Price(data, "fixedFen");
			if ((!(text != "ALIPAY") || !(text != "WECHAT")) && !(text2 == "") && num2 >= 0 && num3 >= 0)
			{
				methods.Add(new PayMethod((V(data, "label") == "") ? Renewal.ChannelLabel(text) : V(data, "label"), text, text2, num2, num3));
			}
		}
		array = Items(d, "channels");
		for (int num = 0; num < array.Length; num++)
		{
			JsonElement jsonElement = array[num];
			string text3 = Renewal.Channel(jsonElement.ToString());
			if (text3 != "")
			{
				methods.Add(new PayMethod(Renewal.ChannelLabel(text3), text3, "", 0L, 0L));
			}
		}
		StackPanel content = Add<StackPanel>((Panel)(object)body, new StackPanel());
		Draw();
		void Draw()
		{
			//IL_011a: Unknown result type (might be due to invalid IL or missing references)
			//IL_011f: Unknown result type (might be due to invalid IL or missing references)
			//IL_0126: Unknown result type (might be due to invalid IL or missing references)
			//IL_014b: Unknown result type (might be due to invalid IL or missing references)
			//IL_015a: Expected Obj, but got Unknown
			//IL_01be: Unknown result type (might be due to invalid IL or missing references)
			//IL_030e: Unknown result type (might be due to invalid IL or missing references)
			//IL_0318: Expected Obj, but got Unknown
			//IL_0319: Unknown result type (might be due to invalid IL or missing references)
			//IL_0323: Expected Obj, but got Unknown
			//IL_03da: Unknown result type (might be due to invalid IL or missing references)
			//IL_03e4: Expected Obj, but got Unknown
			//IL_03e5: Unknown result type (might be due to invalid IL or missing references)
			//IL_03ef: Expected Obj, but got Unknown
			//IL_062b: Unknown result type (might be due to invalid IL or missing references)
			//IL_0630: Unknown result type (might be due to invalid IL or missing references)
			//IL_063c: Expected Obj, but got Unknown
			//IL_04fd: Unknown result type (might be due to invalid IL or missing references)
			((Panel)content).Children.Clear();
			DateTimeOffset now = DateTimeOffset.UtcNow;
			bool flag = Renewal.Active(V(current, "until"), now);
			if (V(current, "title") != "")
			{
				StackPanel p = ShopCard((Panel)(object)content);
				ShopLine((Panel)(object)p, "当前会员 · " + V(current, "title"), flag ? "有效" : "已到期", (Brush)(object)(flag ? StatusGreen : Muted));
				Add<TextBlock>((Panel)(object)p, ShopText((flag ? (DateLabel(V(current, "until")) + " 到期") : "套餐已到期") + " · " + V(current, "slots") + " 台设备", 12.0));
			}
			UniformGrid p2 = Add<UniformGrid>((Panel)(object)content, new UniformGrid
			{
				Columns = 3,
				Margin = new Thickness(0.0, 4.0, 0.0, 1.0)
			});
			int[] months = Renewal.Months;
			foreach (int m in months)
			{
				((FrameworkElement)ShopButton((Panel)(object)p2, Cycle(m), () =>
				{
					shopPeriod = m;
					Draw();
					return Task.CompletedTask;
				}, m == shopPeriod)).Margin = new Thickness(2.0);
			}
			JsonElement[] array2 = plans.Where((JsonElement x) => Renewal.Eligible(current, x, now) && Renewal.Price(x, Renewal.PriceKey(shopPeriod)) > 0).ToArray();
			if (!array2.Any((JsonElement x) => V(x, "id") == shopPlanId))
			{
				shopPlanId = ((array2.Length == 0) ? "" : V(array2[0], "id"));
			}
			JsonElement[] array3 = plans;
			foreach (JsonElement item in array3)
			{
				bool flag2 = Renewal.Eligible(current, item, now);
				long num4 = Renewal.Price(item, Renewal.PriceKey(shopPeriod));
				long num5 = Renewal.Saving(Renewal.Price(item, "monthly"), num4, shopPeriod);
				bool flag3 = V(item, "id") == shopPlanId && shopPlanId != "";
				StackPanel p3 = ShopCard((Panel)(object)content, flag3);
				DockPanel p4 = Add<DockPanel>((Panel)(object)p3, new DockPanel());
				StackPanel val = Add<StackPanel>((Panel)(object)p4, new StackPanel());
				DockPanel.SetDock((UIElement)(object)val, (Dock)2);
				if (flag3)
				{
					ShopChip((Panel)(object)val, "已选", (Brush)(object)AccentText);
				}
				else if (!flag2)
				{
					ShopChip((Panel)(object)val, "到期后可切换", (Brush)(object)Muted);
				}
				else if (num4 <= 0)
				{
					ShopChip((Panel)(object)val, "暂无报价", (Brush)(object)Muted);
				}
				Add<TextBlock>((Panel)(object)p4, ShopText(V(item, "title"), 19.0, bold: true, (Brush)(object)((Renewal.Price(item, "tier") > 1) ? ColorOf(Pref("Dark", fallback: false) ? "#C8B7FF" : "#6C4FC4") : AccentText)));
				DockPanel p5 = Add<DockPanel>((Panel)(object)p3, new DockPanel());
				StackPanel val2 = Add<StackPanel>((Panel)(object)p5, new StackPanel());
				DockPanel.SetDock((UIElement)(object)val2, (Dock)2);
				if (num5 > 0)
				{
					ShopChip((Panel)(object)val2, "省 " + Cny(num5), (Brush)(object)StatusGreen);
				}
				Add<TextBlock>((Panel)(object)p5, ShopText(((num4 > 0) ? Cny(num4) : "—") + " /" + Cycle(shopPeriod).Substring(0, 1), 26.0, bold: true, (Brush)(object)Ink));
				ShopRule((Panel)(object)p3);
				ShopLine((Panel)(object)p3, "流量 " + V(item, "gib") + " GiB/月", V(item, "slots") + " 台设备");
				if (flag2 && num4 > 0 && !flag3)
				{
					Button val3 = ShopLink((Panel)(object)p3, "选择此套餐", () =>
					{
						shopPlanId = V(item, "id");
						Draw();
						return Task.CompletedTask;
					});
					((FrameworkElement)val3).MinHeight = 28.0;
					((FrameworkElement)val3).Margin = new Thickness(0.0);
				}
			}
			if (plans.Length == 0)
			{
				Add<TextBlock>((Panel)(object)content, ShopText("当前暂无在售套餐。"));
			}
			JsonElement selected = array2.FirstOrDefault((JsonElement x) => V(x, "id") == shopPlanId);
			bool flag4 = selected.ValueKind == JsonValueKind.Object && methods.Count > 0;
			string label;
			if (plans.Length != 0)
			{
				if (methods.Count != 0)
				{
					label = ((!flag4) ? "暂无可续费套餐" : ("继续购买 · " + Cny(Renewal.Price(selected, Renewal.PriceKey(shopPeriod)))));
				}
				else
				{
					label = "支付暂未开放";
				}
			}
			else
			{
				label = "暂无可购套餐";
			}
			((UIElement)ShopButton((Panel)(object)content, label, () =>
			{
				Checkout(selected, shopPeriod, methods);
				return Task.CompletedTask;
			}, primary: true)).IsEnabled = flag4;
			if (methods.Count == 0)
			{
				Add<TextBlock>((Panel)(object)content, ShopText("可浏览套餐，支付通道开通后即可下单。", 12.0));
			}
			UniformGrid p6 = Add<UniformGrid>((Panel)(object)content, new UniformGrid
			{
				Columns = 3
			});
			ShopLink((Panel)(object)p6, "刷新", () => Shop("套餐续费"));
			ShopLink((Panel)(object)p6, "订单记录", () => OrderList(1));
			ShopLink((Panel)(object)p6, "在线客服", Tickets);
		}
	}

	private void Checkout(JsonElement plan, int months, List<PayMethod> methods)
	{
		//IL_0234: Unknown result type (might be due to invalid IL or missing references)
		//IL_0239: Unknown result type (might be due to invalid IL or missing references)
		//IL_0246: Unknown result type (might be due to invalid IL or missing references)
		//IL_0251: Unknown result type (might be due to invalid IL or missing references)
		//IL_0260: Unknown result type (might be due to invalid IL or missing references)
		//IL_026b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0290: Unknown result type (might be due to invalid IL or missing references)
		//IL_029a: Unknown result type (might be due to invalid IL or missing references)
		//IL_02a4: Unknown result type (might be due to invalid IL or missing references)
		//IL_02ae: Unknown result type (might be due to invalid IL or missing references)
		//IL_02c2: Expected Obj, but got Unknown
		//IL_02ce: Unknown result type (might be due to invalid IL or missing references)
		//IL_02d8: Expected Obj, but got Unknown
		if (methods.Count == 0)
		{
			return;
		}
		StartPage("确认订单");
		long amount = Renewal.Price(plan, Renewal.PriceKey(months));
		StackPanel p = ShopCard((Panel)(object)body);
		ShopLine((Panel)(object)p, V(plan, "title"), Cycle(months), (Brush)(object)AccentText, 16.0);
		Add<TextBlock>((Panel)(object)p, ShopText(Cny(amount), 30.0, bold: true, (Brush)(object)Ink));
		Add<TextBlock>((Panel)(object)p, ShopText(months + " 个月 · " + V(plan, "gib") + " GiB/月 · " + V(plan, "slots") + " 台设备", 13.0));
		Add<TextBlock>((Panel)(object)body, ShopText("支付方式", 16.0, bold: true, (Brush)(object)Ink));
		StackPanel p2 = ShopCard((Panel)(object)body);
		List<RadioButton> list = new List<RadioButton>();
		int choice = 0;
		StackPanel p3 = ShopCard((Panel)(object)body);
		TextBlock feeText = Add<TextBlock>((Panel)(object)p3, ShopText(""));
		ShopRule((Panel)(object)p3);
		TextBlock totalText = Add<TextBlock>((Panel)(object)p3, ShopText("", 22.0, bold: true, (Brush)(object)AccentText));
		string requestId = "";
		string requestChoice = "";
		long total = 0L;
		Button submit = ShopButton((Panel)(object)body, "确认下单", async () =>
		{
			PayMethod payMethod2 = methods[choice];
			string text = V(plan, "id") + "|" + months + "|" + payMethod2.Channel + "|" + payMethod2.Id;
			if (true || (int)MessageBox.Show((Window)(object)this, V(plan, "title") + " · " + months + " 个月 · " + payMethod2.Label + "\n应付 " + Cny(total), "确认创建订单", (MessageBoxButton)1, (MessageBoxImage)32, (MessageBoxResult)2) == 1)
			{
				if (requestId == "" || text != requestChoice)
				{
					requestId = Guid.NewGuid().ToString();
					requestChoice = text;
				}
				Dictionary<string, object> dictionary = new Dictionary<string, object>
				{
					{
						"planId",
						V(plan, "id")
					},
					{ "months", months },
					{ "channel", payMethod2.Channel },
					{ "requestId", requestId }
				};
				if (payMethod2.Id != "")
				{
					dictionary.Add("epayId", payMethod2.Id);
				}
				JsonElement jsonElement = await api.Call<JsonElement>("order", dictionary);
				if (V(jsonElement, "id") == "")
				{
					throw new Exception("订单响应不完整，请到订单记录核对。");
				}
				requestId = "";
				requestChoice = "";
				Pay(jsonElement);
			}
		}, primary: true);
		for (int num = 0; num < methods.Count; num++)
		{
			int index = num;
			PayMethod payMethod = methods[num];
			RadioButton val = Add<RadioButton>((Panel)(object)p2, new RadioButton
			{
				Content = payMethod.Label,
				Foreground = (Brush)(object)Ink,
				FontSize = 15.0,
				GroupName = "OlvuPayment",
				Margin = new Thickness(5.0, 7.0, 5.0, 7.0),
				Padding = new Thickness(5.0),
				MinHeight = 30.0
			});
			((ToggleButton)val).Checked += (object _, RoutedEventArgs _) =>
			{
				choice = index;
				Price();
			};
			list.Add(val);
		}
		((ToggleButton)list[0]).IsChecked = true;
		Price();
		ShopLink((Panel)(object)body, "返回套餐", () => Shop("套餐续费"));
		ShopLink((Panel)(object)body, "在线客服", Tickets);
		void Price()
		{
			try
			{
				PayMethod payMethod2 = methods[choice];
				total = Renewal.Total(amount, payMethod2.Bps, payMethod2.Fee);
				feeText.Text = "套餐 " + Cny(amount) + "   ·   手续费 " + Cny(total - amount);
				totalText.Text = "应付 " + Cny(total);
				((ContentControl)submit).Content = "确认下单 · " + Cny(total);
				((UIElement)submit).IsEnabled = true;
			}
			catch (Exception)
			{
				feeText.Text = "价格信息异常，请刷新套餐。";
				totalText.Text = "";
				((ContentControl)submit).Content = "暂不可下单";
				((UIElement)submit).IsEnabled = false;
			}
		}
	}

	private async Task OrderList(int p)
	{
		p = Math.Max(1, p);
		JsonElement d = await api.Call<JsonElement>("user?page=" + p);
		StartPage("订单记录");
		ShopLink((Panel)(object)body, "← 返回首页", () => { Home(); return Task.CompletedTask; });
		JsonElement[] array = Items(d, "sales");
		if (array.Length == 0)
		{
			StackPanel p2 = ShopCard((Panel)(object)body);
			Add<TextBlock>((Panel)(object)p2, ShopText("暂无订单", 17.0, bold: true, (Brush)(object)Ink));
			ShopLink((Panel)(object)p2, "查看会员套餐", () => Shop("套餐续费"));
		}
		JsonElement[] array2 = array;
		foreach (JsonElement order in array2)
		{
			StackPanel p3 = ShopCard((Panel)(object)body);
			string text = V(order, "state");
			ShopLine((Panel)(object)p3, V(order, "title"), Status(text), OrderColor(text), 16.0);
			Add<TextBlock>((Panel)(object)p3, ShopText(Cny(N(order, "totalFen")), 25.0, bold: true, (Brush)(object)Ink));
			Add<TextBlock>((Panel)(object)p3, ShopText(V(order, "months") + " 个月 · " + DateLabel(V(order, "created")), 12.0));
			ShopLink((Panel)(object)p3, "查看订单 ›", () =>
			{
				Pay(order, p);
				return Task.CompletedTask;
			});
		}
		UniformGrid p4 = Add<UniformGrid>((Panel)(object)body, new UniformGrid
		{
			Columns = 3
		});
		((UIElement)ShopLink((Panel)(object)p4, "上一页", () => OrderList(p - 1))).IsEnabled = p > 1;
		ShopLink((Panel)(object)p4, "刷新", () => OrderList(p));
		((UIElement)ShopLink((Panel)(object)p4, "下一页", () => OrderList(p + 1))).IsEnabled = array.Length == 20;
		ShopLink((Panel)(object)body, "在线客服", Tickets);
	}

	private static bool Payable(JsonElement item)
	{
		if (V(item, "state") == "PENDING")
		{
			if (!(V(item, "deadline") == ""))
			{
				return Renewal.Active(V(item, "deadline"), DateTimeOffset.UtcNow);
			}
			return true;
		}
		return false;
	}

	private void Pay(JsonElement item, int sourcePage = 1)
	{
		visibleOrderId = V(item, "id");
		if (V(item, "state") == "PENDING" && V(item, "channel") == "USDT" && Payable(item))
		{
			StartPage("订单详情");
			pending = V(item, "id"); pendingPage = sourcePage; poll = Tunnel.Stamp() + 5;
			string amt = V(item, "cryptoAmount"); string addr = V(item, "payUrl");
			StackPanel c = ShopCard((Panel)(object)body);
			Add<TextBlock>((Panel)(object)c, ShopText("待支付 · 套餐 " + V(item, "title") + " · " + V(item, "months") + " 个月", 13.0)).TextAlignment = (TextAlignment)2;
			Add<TextBlock>((Panel)(object)c, ShopText("实际应到账", 15.0, bold: true, (Brush)(object)AccentText)).TextAlignment = (TextAlignment)2;
			Add<TextBlock>((Panel)(object)c, ShopText(amt + " USDT", 38.0, bold: true, (Brush)(object)Ink)).TextAlignment = (TextAlignment)2;
			string left = ""; try { TimeSpan ts = DateTimeOffset.Parse(V(item, "deadline")) - DateTimeOffset.UtcNow; if (ts < TimeSpan.Zero) ts = TimeSpan.Zero; left = ((int)ts.TotalMinutes).ToString("00") + ":" + ts.Seconds.ToString("00"); } catch {}
			Add<TextBlock>((Panel)(object)c, ShopText("⬢ BSC · BEP20    ◷ " + left, 16.0, bold: true, (Brush)(object)AccentText)).TextAlignment = (TextAlignment)2;
			PaymentQr((Panel)(object)c, addr);
			Add<TextBlock>((Panel)(object)c, ShopText("收款地址 · 仅限 BEP20 网络", 12.0)).TextAlignment = (TextAlignment)2;
			Add<TextBlock>((Panel)(object)c, ShopText(addr, 13.0, bold: true, (Brush)(object)Ink)).TextAlignment = (TextAlignment)2;
			ShopLink((Panel)(object)c, "复制金额", () => { Clipboard.SetText(amt); return Task.CompletedTask; });
			ShopLink((Panel)(object)c, "复制地址", () => { Clipboard.SetText(addr); return Task.CompletedTask; });
			Add<TextBlock>((Panel)(object)c, ShopText("手续费另外承担，到账金额须与订单一致", 12.0)).TextAlignment = (TextAlignment)2;
			ShopButton((Panel)(object)body, "查询支付结果", CheckOrder);
			ShopLink((Panel)(object)body, "返回订单记录", () => OrderList(sourcePage));
			ShopLink((Panel)(object)body, "在线客服", Tickets);
			return;
		}
		StartPage("订单详情");
		StackPanel p = ShopCard((Panel)(object)body);
		string text = V(item, "state");
		Add<TextBlock>((Panel)(object)p, ShopText(Status(text), 18.0, bold: true, OrderColor(text))).TextAlignment = (TextAlignment)2;
		Add<TextBlock>((Panel)(object)p, ShopText(Cny(N(item, "totalFen")), 31.0, bold: true, (Brush)(object)Ink)).TextAlignment = (TextAlignment)2;
		if (text == "PAID")
		{
			Add<TextBlock>((Panel)(object)p, ShopText("平台已确认收款", 13.0, bold: false, (Brush)(object)StatusGreen)).TextAlignment = (TextAlignment)2;
		}
		StackPanel val = ShopCard((Panel)(object)body);
		ShopLine((Panel)(object)val, "套餐", V(item, "title"));
		ShopLine((Panel)(object)val, "周期", V(item, "months") + " 个月");
		ShopLine((Panel)(object)val, "支付方式", Renewal.ChannelLabel(V(item, "channel")));
		Add<TextBlock>((Panel)(object)val, ShopText("订单编号", 12.0));
		Add<TextBlock>((Panel)(object)val, ShopText(V(item, "id"), 12.0, bold: true, (Brush)(object)Ink));
		ShopLink((Panel)(object)val, "复制订单编号", () =>
		{
			Clipboard.SetText(V(item, "id"));
			return Task.CompletedTask;
		});
		if (text == "PENDING")
		{
			pending = V(item, "id");
			pendingPage = sourcePage;
			poll = Tunnel.Stamp() + 5;
			string url = V(item, "payUrl");
			string text2 = V(item, "deadline");
			if (text2 != "")
			{
				Add<TextBlock>((Panel)(object)val, ShopText("支付截止 " + DateLabel(text2), 12.0));
			}
			Uri result;
			if (!Payable(item))
			{
				Add<TextBlock>((Panel)(object)val, ShopText("订单已超过支付期限，请先查询结果，不要继续付款。", 13.0));
			}
			else if (V(item, "channel") == "USDT")
			{
				string amount = V(item, "cryptoAmount");
				if (Renewal.CryptoAddress(url) && Renewal.PositiveAmount(amount))
				{
					Add<TextBlock>((Panel)(object)val, ShopText(amount + " USDT · BEP20 (BSC)", 18.0, bold: true, (Brush)(object)AccentText));
					Add<TextBlock>((Panel)(object)val, ShopText(url, 13.0, bold: true, (Brush)(object)Ink));
					ShopLink((Panel)(object)val, "复制收款地址", () =>
					{
						if (Payable(item))
						{
							Clipboard.SetText(url);
						}
						else
						{
							Note("订单已过期，请查询结果");
						}
						return Task.CompletedTask;
					});
					ShopLink((Panel)(object)val, "复制金额", () =>
					{
						if (Payable(item))
						{
							Clipboard.SetText(amount);
						}
						else
						{
							Note("订单已过期，请查询结果");
						}
						return Task.CompletedTask;
					});
					PaymentQr((Panel)(object)val, url);
				}
				else
				{
					Add<TextBlock>((Panel)(object)val, ShopText("收款信息未生成，请刷新订单。", 13.0));
				}
			}
			else if (Uri.TryCreate(url, UriKind.Absolute, out result) && result.Scheme == "https" && result.UserInfo == "" && !string.IsNullOrEmpty(result.Host))
			{
				Add<TextBlock>((Panel)(object)val, ShopText("收银台 · " + result.Host, 13.0));
				ShopButton((Panel)(object)val, "前往支付", () =>
				{
					if (Payable(item))
					{
						Open(url);
					}
					else
					{
						Note("订单已过期，请查询结果");
					}
					return Task.CompletedTask;
				}, primary: true);
				PaymentQr((Panel)(object)val, url);
			}
			else
			{
				Add<TextBlock>((Panel)(object)val, ShopText("收款链接未生成或不符合 HTTPS 要求。", 13.0));
			}
			ShopButton((Panel)(object)body, "查询支付结果", CheckOrder);
		}
		else if (text == "PAID")
		{
			ShopButton((Panel)(object)body, "返回首页", () =>
			{
				Home();
				return Task.CompletedTask;
			}, primary: true);
		}
		ShopLink((Panel)(object)body, "返回订单记录", () => OrderList(sourcePage));
		ShopLink((Panel)(object)body, "在线客服", Tickets);
	}

	private static void PaymentQr(Panel c, string url)
	{
		//IL_0021: Unknown result type (might be due to invalid IL or missing references)
		//IL_0027: Expected Obj, but got Unknown
		//IL_0048: Unknown result type (might be due to invalid IL or missing references)
		//IL_004d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0054: Unknown result type (might be due to invalid IL or missing references)
		//IL_0063: Unknown result type (might be due to invalid IL or missing references)
		//IL_0088: Unknown result type (might be due to invalid IL or missing references)
		//IL_0097: Expected Obj, but got Unknown
		try
		{
			using QRCodeData data = QRCodeGenerator.GenerateQrCode(url, QRCodeGenerator.ECCLevel.M);
			using PngByteQRCode pngByteQRCode = new PngByteQRCode(data);
			using MemoryStream streamSource = new MemoryStream(pngByteQRCode.GetGraphic(6));
			BitmapImage val = new BitmapImage();
			val.BeginInit();
			val.CacheOption = (BitmapCacheOption)1;
			val.StreamSource = streamSource;
			val.EndInit();
			((Freezable)val).Freeze();
			Add<Image>(c, new Image
			{
				Source = (ImageSource)(object)val,
				Height = 140.0,
				Margin = new Thickness(0.0, 8.0, 0.0, 3.0)
			});
		}
		catch (ArgumentException)
		{
			Add<TextBlock>(c, ShopText("二维码无法生成，请使用上方付款入口。", 12.0));
		}
	}

	private async Task CheckOrder()
	{
		if (pending == "")
		{
			Note("请从订单记录打开待支付订单。");
			return;
		}
		poll = Tunnel.Stamp() + 5;
		JsonElement jsonElement = Items(await api.Call<JsonElement>("user?page=" + pendingPage), "sales").FirstOrDefault((JsonElement x) => V(x, "id") == pending);
		if (jsonElement.ValueKind != JsonValueKind.Object && pendingPage != 1)
		{
			jsonElement = Items(await api.Call<JsonElement>("user?page=1"), "sales").FirstOrDefault((JsonElement x) => V(x, "id") == pending);
			pendingPage = 1;
		}
		if (jsonElement.ValueKind != JsonValueKind.Object)
		{
			pending = "";
			Note("订单位置已变化，请从订单记录重新打开。");
			return;
		}
		string state = V(jsonElement, "state");
		if (state == "PENDING")
		{
			Note("等待平台确认支付…");
			return;
		}
		pending = "";
		if (page == "订单详情" && visibleOrderId == V(jsonElement, "id"))
		{
			Pay(jsonElement, pendingPage);
		}
		if (state == "PAID")
		{
			await Load();
		}
		Note("订单状态：" + Status(state));
	}

	private async Task Tickets()
	{
		JsonElement jsonElement = await api.Call<JsonElement>("tickets/mine?page=1");
		StartPage("在线客服");
		StackPanel p = Card((Panel)(object)body);
		Add<TextBlock>((Panel)(object)p, T("描述遇到的问题，请勿提交密码、密钥或订阅链接。", 13.0));
		TextBox draft = Add<TextBox>((Panel)(object)p, new TextBox
		{
			AcceptsReturn = true,
			Height = 100.0,
			TextWrapping = (TextWrapping)2,
			MaxLength = 1500
		});
		StackPanel p2 = Row((Panel)(object)p);
		B((Panel)(object)p2, "提交工单", async () =>
		{
			string text2 = draft.Text.Trim();
			if (text2.Length != 0)
			{
				await api.Call<JsonElement>("tickets/create", new
				{
					text = text2
				});
				draft.Clear();
				Note("工单已提交");
				await Tickets();
			}
		}, primary: true);
		B((Panel)(object)p2, "刷新回复", Tickets);
		foreach (JsonElement item in jsonElement.EnumerateArray())
		{
			StackPanel p3 = Card((Panel)(object)body);
			Add<TextBlock>((Panel)(object)p3, T(V(item, "text"), 15.0, bold: true));
			string text = V(item, "reply");
			Add<TextBlock>((Panel)(object)p3, T((text == "") ? "等待客服回复" : text));
		}
	}

	private Gateway Best()
	{
		if (!(picked == ""))
		{
			return plan?.nodes.FirstOrDefault((Gateway n) => n.id == picked);
		}
		Gateway[] nodes = plan?.nodes ?? Array.Empty<Gateway>();
		if (Protocol == 0 && nodes.Any((Gateway n) => !Conn.NodeCooling(n.id)))
		{
			nodes = nodes.Where((Gateway n) => !Conn.NodeCooling(n.id)).ToArray();
		}
		if (Conn.Strategy == 0)
		{
			Gateway last = nodes.FirstOrDefault((Gateway n) => n.id == Conn.LastNode);
			if (last != null && (last.latency < 0 || last.latency <= 300))
			{
				return last;
			}
		}
		return nodes.OrderBy((Gateway n) => (n.latency >= 0) ? n.latency : int.MaxValue).FirstOrDefault();
	}

	private void Idle()
	{
		if (active || next > 0)
		{
			throw new Exception("请先断开或取消重连。");
		}
	}

	private void Quota()
	{
		tier.Text = ((plan == null) ? "未获取套餐" : (plan.title + "会员"));
		homeTier.Text = tier.Text;
		remaining.Text = ((plan == null) ? "—" : (((double)Math.Max(0L, long.Parse(plan.quota) - long.Parse(plan.used)) / 1073741824.0).ToString("F2") + " GiB"));
		until.Text = plan?.Expires.ToLocalTime().ToString("yyyy-MM-dd") ?? "—";
	}

	private async Task Load()
	{
		Plan p = (plan = await api.Call<Plan>("desktop"));
		Quota();
		if (active)
		{
			return;
		}
		await Task.WhenAll(p.nodes.Select((Gateway n) => n.Probe()));
		if (!p.devices.Any((Device d) => d.id == device && !d.paused))
		{
			device = p.devices.FirstOrDefault((Device d) => d.name == Environment.MachineName && !d.paused)?.id ?? 0;
		}
	}

	private void Update()
	{
		TimeSpan timeSpan = TimeSpan.FromSeconds(Math.Max(0L, Tunnel.Stamp() - start));
		string text = ((timeSpan.Days > 0) ? (timeSpan.Days + "天 " + timeSpan.ToString("hh\\:mm\\:ss")) : timeSpan.ToString("hh\\:mm\\:ss"));
		TextBlock val = state;
		string text2;
		if (active && health.Misses > 0)
		{
			text2 = "正在复核网络";
		}
		else if (ready)
		{
			text2 = "已连接";
		}
		else if (active)
		{
			text2 = "正在验证握手";
		}
		else
		{
			text2 = ((next > 0) ? ("等待重连 · " + Math.Max(0L, next - Tunnel.Stamp()) + " 秒") : "未连接");
		}
		((TextBlock)val).Text = text2;
		state.Foreground = (Brush)(object)(ready ? StatusGreen : ((active || next > 0) ? AccentText : Secondary));
		connectionTime.Text = (ready ? text : "");
		((UIElement)connectionTime).Visibility = (Visibility)((!ready) ? 2 : 0);
		NotifyIcon val2 = tray;
		string text3;
		if (ready)
		{
			text3 = "OLVU · 已连接";
		}
		else
		{
			text3 = (active ? "OLVU · 等待握手" : "OLVU · 未连接");
		}
		((NotifyIcon)val2).Text = text3;
	}

	private void Routes()
	{
		//IL_001e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0023: Unknown result type (might be due to invalid IL or missing references)
		//IL_002f: Expected Obj, but got Unknown
		//IL_00c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cd: Unknown result type (might be due to invalid IL or missing references)
		//IL_00dd: Expected Obj, but got Unknown
		//IL_00e9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f3: Expected Obj, but got Unknown
		//IL_0105: Unknown result type (might be due to invalid IL or missing references)
		//IL_010f: Expected Obj, but got Unknown
		StartPage("节点线路");
		ShopLink((Panel)(object)body, "← 返回首页", () => { Home(); return Task.CompletedTask; });
		UniformGrid p = Add<UniformGrid>((Panel)(object)body, new UniformGrid
		{
			Columns = 2
		});
		((UIElement)Click((Panel)(object)p, "自动选择", () =>
		{
			Idle();
			picked = "";
			Home();
		}, picked == "")).IsEnabled = !active && next == 0;
		((UIElement)B((Panel)(object)p, "刷新延迟", async () =>
		{
			Idle();
			await Load();
			Routes();
		})).IsEnabled = !active && next == 0;
		Add<TextBlock>((Panel)(object)body, T("搜索节点名称", 12.0));
		TextBox search = Add<TextBox>((Panel)(object)body, new TextBox
		{
			ToolTip = "输入节点名称"
		});
		StackPanel list = Add<StackPanel>((Panel)(object)body, new StackPanel());
		((TextBoxBase)search).TextChanged += (object _, TextChangedEventArgs _) =>
		{
			Draw();
		};
		Draw();
		if (active || next > 0)
		{
			Note("切换线路前请先断开连接。");
		}
		void Draw()
		{
			//IL_00f7: Unknown result type (might be due to invalid IL or missing references)
			//IL_0101: Expected Obj, but got Unknown
			//IL_0193: Unknown result type (might be due to invalid IL or missing references)
			//IL_025a: Unknown result type (might be due to invalid IL or missing references)
			//IL_0289: Unknown result type (might be due to invalid IL or missing references)
			//IL_0290: Expected Obj, but got Unknown
			//IL_02d4: Unknown result type (might be due to invalid IL or missing references)
			//IL_037a: Unknown result type (might be due to invalid IL or missing references)
			//IL_0384: Expected Obj, but got Unknown
			//IL_03b7: Unknown result type (might be due to invalid IL or missing references)
			//IL_0432: Unknown result type (might be due to invalid IL or missing references)
			((Panel)list).Children.Clear();
			if (plan == null)
			{
				Add<TextBlock>((Panel)(object)list, T("尚未获取线路，请刷新。"));
			}
			else
			{
				foreach (Gateway n in from gateway in plan.nodes
					where gateway.name.Contains(search.Text, StringComparison.OrdinalIgnoreCase)
					orderby Pref("fav" + gateway.id, fallback: false) descending, (gateway.latency >= 0) ? gateway.latency : int.MaxValue
					select gateway)
				{
					DockPanel p2 = Add<DockPanel>((Panel)(object)Card((Panel)(object)list, compact: true), new DockPanel());
					string key = "fav" + n.id;
					Button val = Click((Panel)(object)p2, Pref(key, fallback: false) ? "★" : "☆", () =>
					{
						Save(key, !Pref(key, fallback: false));
						Draw();
					});
					((Control)val).Background = (Brush)(object)Mint;
					((FrameworkElement)val).Width = 40.0;
					((Control)val).Padding = new Thickness(6.0, 7.0, 6.0, 7.0);
					DockPanel.SetDock((UIElement)(object)val, (Dock)2);
					Button val2 = Click((Panel)(object)p2, "", () =>
					{
						Idle();
						picked = n.id;
						Home();
					});
					((Control)val2).Background = (Brush)(object)((active ? (chosen?.id == n.id) : (picked == n.id)) ? Mint : Surface);
					((Control)val2).HorizontalContentAlignment = (HorizontalAlignment)3;
					((Control)val2).Padding = new Thickness(7.0, 4.0, 7.0, 4.0);
					((UIElement)val2).IsEnabled = !active && next == 0;
					DockPanel p3 = (DockPanel)(((ContentControl)val2).Content = (object)new DockPanel());
					FrameworkElement val3 = Region(n.name);
					val3.Margin = new Thickness(0.0, 0.0, 11.0, 0.0);
					Add<FrameworkElement>((Panel)(object)p3, val3);
					TextBlock val4 = Add<TextBlock>((Panel)(object)p3, T((active ? (chosen?.id == n.id) : (picked == n.id)) ? "✓" : "", 16.0, bold: true));
					val4.Foreground = (Brush)(object)AccentText;
					DockPanel.SetDock((UIElement)(object)val4, (Dock)2);
					StackPanel p4 = Add<StackPanel>((Panel)(object)p3, new StackPanel());
					((FrameworkElement)Add<TextBlock>((Panel)(object)p4, T(Label(n.name), 14.0, bold: true))).Margin = new Thickness(0.0);
					((FrameworkElement)Add<TextBlock>((Panel)(object)p4, T((n.latency < 0) ? "延迟未测" : (n.latency + " ms"), 12.0))).Margin = new Thickness(0.0, 3.0, 0.0, 0.0);
				}
				if (((Panel)list).Children.Count == 0)
				{
					Add<TextBlock>((Panel)(object)list, T("没有可用的匹配线路。"));
				}
			}
		}
	}

	private void Settings()
	{
		//IL_0085: Unknown result type (might be due to invalid IL or missing references)
		//IL_008c: Expected Obj, but got Unknown
		//IL_00ed: Unknown result type (might be due to invalid IL or missing references)
		//IL_0110: Unknown result type (might be due to invalid IL or missing references)
		//IL_011a: Expected Obj, but got Unknown
		//IL_011c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0121: Unknown result type (might be due to invalid IL or missing references)
		//IL_012b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0135: Unknown result type (might be due to invalid IL or missing references)
		//IL_013f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0149: Unknown result type (might be due to invalid IL or missing references)
		//IL_0169: Expected Obj, but got Unknown
		//IL_0299: Unknown result type (might be due to invalid IL or missing references)
		//IL_02a3: Expected Obj, but got Unknown
		//IL_0317: Unknown result type (might be due to invalid IL or missing references)
		//IL_031c: Unknown result type (might be due to invalid IL or missing references)
		//IL_032e: Unknown result type (might be due to invalid IL or missing references)
		//IL_034c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0371: Unknown result type (might be due to invalid IL or missing references)
		//IL_0380: Expected Obj, but got Unknown
		//IL_0394: Unknown result type (might be due to invalid IL or missing references)
		//IL_039e: Expected Obj, but got Unknown
		//IL_03f1: Unknown result type (might be due to invalid IL or missing references)
		//IL_03f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_0402: Expected Obj, but got Unknown
		StartPage("软件设置");
		StackPanel p = Card((Panel)(object)body, compact: true);
		Add<TextBlock>((Panel)(object)p, T("连接与设备", 15.0, bold: true));
		Add<TextBlock>((Panel)(object)p, T("本机设备", 12.0));
		StackPanel p2 = Card((Panel)(object)body, compact: true);
		Add<TextBlock>((Panel)(object)p2, T("连接协议", 15.0, bold: true));
		ComboBox val = new ComboBox();
		((ItemsControl)val).ItemsSource = new string[4] { "自动选择", "WireGuard", "VLESS Vision", "Shadowsocks" };
		((Selector)val).SelectedIndex = Protocol;
		((UIElement)val).IsEnabled = !active && next == 0;
		((Control)val).Padding = new Thickness(8.0);
		ComboBox protocol = Add<ComboBox>((Panel)(object)p2, val);
		((Selector)protocol).SelectionChanged += (object _, SelectionChangedEventArgs _) =>
		{
			prefs.SetValue("Protocol", ((Selector)protocol).SelectedIndex);
		};
		Add<TextBlock>((Panel)(object)p2, T("连接策略", 15.0, bold: true));
		ComboBox strategy = Add<ComboBox>((Panel)(object)p2, new ComboBox
		{
			Padding = new Thickness(8.0),
			ItemsSource = new string[2] { "稳定优先（上次成功线路）", "速度优先" },
			SelectedIndex = Conn.Strategy,
			IsEnabled = !active && next == 0
		});
		((Selector)strategy).SelectionChanged += (object _, SelectionChangedEventArgs _) =>
		{
			prefs.SetValue("Strategy", ((Selector)strategy).SelectedIndex);
		};
		Add<TextBlock>((Panel)(object)p2, T(Conn.Stats(1) + "\n" + Conn.Stats(2) + "\n" + Conn.Stats(3), 12.0));
		B((Panel)(object)p2, "网络诊断", async () =>
		{
			await Diagnostics();
		});
		ComboBox combo = Add<ComboBox>((Panel)(object)p, new ComboBox
		{
			Padding = new Thickness(8.0),
			Margin = new Thickness(4.0),
			IsEnabled = (!active && next == 0)
		});
		((ItemsControl)combo).Items.Add((object)"为本机新建设备");
		if (plan != null)
		{
			foreach (Device item in plan.devices.Where((Device d) => !d.paused && (d.platform == "WINDOWS" || (string.IsNullOrEmpty(d.platform) && !d.name.StartsWith("Android-", StringComparison.OrdinalIgnoreCase)))))
			{
				((ItemsControl)combo).Items.Add((object)item);
			}
		}
		((Selector)combo).SelectedIndex = 0;
		foreach (Device item2 in ((IEnumerable)((ItemsControl)combo).Items).OfType<Device>())
		{
			if (item2.id == device)
			{
				((Selector)combo).SelectedItem = item2;
			}
		}
		Add<TextBlock>((Panel)(object)p, T("只选择属于本机的原有设备，避免与其他设备共用连接授权。", 12.0));
		B((Panel)(object)p, "管理已绑定设备", DevicesPage);
		((Selector)combo).SelectionChanged += (object _, SelectionChangedEventArgs _) =>
		{
			device = (((Selector)combo).SelectedItem as Device)?.id ?? 0;
		};
		(string, string)[] array = new (string, string)[3]
		{
			("AutoUpdate", "启动时检查更新"),
			("Retry", "断线后自动重连"),
			("Tray", "最小化到系统托盘")
		};
		for (int num = 0; num < array.Length; num++)
		{
			(string, string) pair = array[num];
			CheckBox check = Add<CheckBox>((Panel)(object)p, new CheckBox
			{
				Content = pair.Item2,
				IsChecked = Pref(pair.Item1),
				Margin = new Thickness(6.0, 8.0, 6.0, 8.0)
			});
			((ButtonBase)check).Click += (object _, RoutedEventArgs _) =>
			{
				Save(pair.Item1, ((ToggleButton)check).IsChecked == true);
				if (pair.Item1 == "Retry" && ((ToggleButton)check).IsChecked != true && next > 0)
				{
					next = 0L;
					Note("已取消自动重连");
				}
			};
		}
		Add<TextBlock>((Panel)(object)p, T("智能分流按 IPv4 地址段判断。断开和重连期间可能使用本机网络。", 12.0));
		StackPanel p3 = Card((Panel)(object)body, compact: true);
		Add<TextBlock>((Panel)(object)p3, T("外观", 15.0, bold: true));
		UniformGrid p4 = Add<UniformGrid>((Panel)(object)p3, new UniformGrid
		{
			Columns = 3
		});
		bool flag = Pref("FollowSystem", prefs.GetValue("Dark") == null);
		Click((Panel)(object)p4, "系统", () =>
		{
			Save("FollowSystem", bit: true);
			ApplyTheme(IsDark());
			Settings();
		}, flag);
		bool[] array2 = new bool[2] { false, true };
		foreach (bool dark in array2)
		{
			Click((Panel)(object)p4, dark ? "深色" : "浅色", () =>
			{
				Save("FollowSystem", bit: false);
				Save("Dark", dark);
				ApplyTheme(dark);
				Settings();
			}, !flag && Pref("Dark", fallback: false) == dark);
		}
		B((Panel)(object)p, "检查更新 · RC7", async () =>
		{
			Idle();
			await CheckUpdates(manual: true);
		});
		StackPanel p5 = Card((Panel)(object)body, compact: true);
		Add<TextBlock>((Panel)(object)p5, T("账户", 15.0, bold: true));
		Add<TextBlock>((Panel)(object)p5, T((email == "") ? "已登录" : email, 13.0));
		((UIElement)B((Panel)(object)p5, "刷新套餐和设备", async () =>
		{
			Idle();
			await Load();
			Settings();
		})).IsEnabled = !active && next == 0;
		Click((Panel)(object)p5, "网页用户中心   ↗", () =>
		{
			Open("https://ios3.cn/account");
		});
		B((Panel)(object)p5, "退出登录", async () =>
		{
			if (active || next > 0)
			{
				await Stop();
			}
			Portal.Forget();
			try
			{
				await api.Call<Result>("auth/logout", new object());
			}
			catch
			{
			}
			api.Dispose();
			api = null;
			device = 0;
			plan = null;
			picked = "";
			email = "";
			pending = "";
			LoginView();
		});
	}

	private async Task Diagnostics()
	{
		StartPage("网络诊断");
		StackPanel p = Card((Panel)(object)body, compact: true);
		TextBlock output = Add<TextBlock>((Panel)(object)p, T("正在检测…", 13.0));
		output.TextWrapping = TextWrapping.Wrap;
		List<string> lines = new List<string>();
		lines.Add("客户端版本：Build " + Build + " · RC7");
		lines.Add("连接状态：" + (active ? "已连接 · " + ConnectionManager.Name(usingProtocol) : "未连接"));
		lines.Add("最近断线原因：" + (Conn.LastReason == "" ? "无" : Conn.LastReason));
		lines.Add(Conn.Stats(1));
		lines.Add(Conn.Stats(2));
		lines.Add(Conn.Stats(3));
		try
		{
			IPAddress[] addrs = await Dns.GetHostAddressesAsync("ios3.cn");
			lines.Add("DNS 解析：正常（" + addrs.Length + " 条）");
		}
		catch
		{
			lines.Add("DNS 解析：失败");
		}
		try
		{
			using HttpClient client = new HttpClient { Timeout = TimeSpan.FromSeconds(10.0) };
			using HttpResponseMessage resp = await client.GetAsync(Site + "/api/public");
			lines.Add("官网 API：" + (resp.IsSuccessStatusCode ? "正常" : "异常 " + (int)resp.StatusCode));
			if (resp.Headers.Date.HasValue)
			{
				double skew = Math.Abs((DateTimeOffset.UtcNow - resp.Headers.Date.Value).TotalSeconds);
				lines.Add("系统时间偏差：约 " + skew.ToString("F0") + " 秒" + (skew > 30 ? "（过大，Shadowsocks 2022 需要校时）" : ""));
			}
		}
		catch
		{
			lines.Add("官网 API：无法连接（本地网络或官网异常）");
		}
		Gateway node = chosen ?? plan?.nodes?.FirstOrDefault();
		if (node != null)
		{
			await node.Probe();
			lines.Add("节点 " + node.name + "：" + (node.latency >= 0 ? node.latency + " ms" : "未测得延迟"));
		}
		lines.Add("网络核心：" + (ProxyEngine.Alive ? "运行中" : "未运行"));
		bool tun = NetworkInterface.GetAllNetworkInterfaces().Any((NetworkInterface n) => n.Name == "OLVU-RC" && n.OperationalStatus == OperationalStatus.Up);
		lines.Add("虚拟网卡 OLVU-RC：" + (tun ? "正常" : "未启用"));
		lines.Add("WireGuard 组件：" + (Tunnel.Installed ? "已安装" : "未安装"));
		output.Text = string.Join("\n", lines);
		ConnectionManager.Log("diagnostics run");
		B((Panel)(object)p, "导出脱敏日志到桌面", async () =>
		{
			string path = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "OLVU-diagnostics.txt");
			await File.WriteAllTextAsync(path, output.Text + "\n\n" + ConnectionManager.ExportLog());
			Note("已导出到桌面 OLVU-diagnostics.txt");
		});
		B((Panel)(object)p, "返回软件设置", async () =>
		{
			Settings();
			await Task.CompletedTask;
		});
	}

	private async Task Toggle()
	{
		attempts = 0;
		if (active || next > 0 || Tunnel.Leftover())
		{
			Conn.ManualStop = true;
			Conn.NoteDisconnect("手动断开");
			await Stop();
		}
		else
		{
			Conn.ManualStop = false;
			await Connect(retry: false);
		}
	}

	private async Task Connect(bool retry)
	{
		if (Protocol == 1 && !Tunnel.Installed)
		{
			throw new Exception("未检测到 WireGuard，请完成官方组件安装。");
		}
		Note("正在核对会员和设备…");
		int old = device;
		await Load();
		if (plan.Expires <= DateTime.UtcNow || long.Parse(plan.used) >= long.Parse(plan.quota))
		{
			throw new Denied("套餐已到期或流量已用尽。");
		}
		if (retry && (old != device || !plan.devices.Any((Device d) => d.id == device && d.revision == revision && !d.paused)))
		{
			throw new Denied("设备授权已变更");
		}
		if (retry && !plan.Valid(device, chosen, revision))
		{
			throw new Denied("原线路或设备授权已变化，请重新选择。");
		}
		Gateway node = (retry ? plan.nodes.FirstOrDefault((Gateway n) => n.id == chosen.id) : Best()) ?? throw new Denied("当前线路不可用，请重新选线。");
		if (device == 0)
		{
			if (plan.devices.Length >= plan.slots)
			{
				await DevicesPage();
				throw new Denied("设备名额已满，请管理闲置设备，或在设置中选择本机原有记录。");
			}
			device = (await api.Call<Result>("device/add", new AddDevice
			{
				name = Environment.MachineName
			})).deviceId;
		}
		Profile p = await api.Call<Profile>("desktop/profile", new SelectProfile
		{
			deviceId = device,
			nodeId = node.id
		});
		if (node.host != p.host || node.publicKey != p.publicKey || node.port != p.port || (retry && revision != p.revision))
		{
			throw new Denied("授权或节点已变化，请刷新。");
		}
		chosen = node;
		revision = p.revision;
		start = Tunnel.Stamp();
		Note("正在配置隧道…");
		int mode = Protocol;
		int[] array = Conn.Order(mode, retry ? usingProtocol : 0, node.id);
		if (array.Length == 0)
		{
			throw new Exception("该节点协议正在故障冷却中，请稍后再试或切换节点。");
		}
		foreach (int candidate in array)
		{
			if (candidate == 1 && !Tunnel.Installed)
			{
				continue;
			}
			if (candidate == 2)
			{
				ProxySettings proxy = p.proxy;
				if (proxy == null || proxy.vlessPort <= 0)
				{
					continue;
				}
			}
			if (candidate == 3)
			{
				ProxySettings proxy2 = p.proxy;
				if (proxy2 == null || proxy2.ssPort <= 0)
				{
					continue;
				}
			}
			try
			{
				Note("正在验证连接…");
				start = Tunnel.Stamp();
				if (candidate != 1)
				{
					await ProxyEngine.Start(p, smart, candidate);
				}
				else
				{
					await Task.Run(() =>
					{
						Tunnel.Start(p, smart);
					});
					if (mode == 0 && p.proxy != null)
					{
						bool ok = false;
						for (int i = 0; i < 12; i++)
						{
							await Task.Delay(1000);
							if (await Task.Run(() => Tunnel.Connected(chosen.publicKey, start)))
							{
								ok = true;
								break;
							}
						}
						if (!ok)
						{
							throw new Exception("握手超时");
						}
					}
				}
				health.Failed(success: true);
				Conn.RecordSuccess(candidate, node.id);
				wireAddress = p.address;
				usingProtocol = candidate;
				active = true;
				ready = candidate != 1;
				verified = (lastProbe = Tunnel.Stamp());
				next = 0L;
				if (page == "首页")
				{
					Home();
				}
				Note("");
				return;
			}
			catch (Exception ex)
			{
				Conn.RecordFailure(candidate, node.id, ex.Message);
				if (candidate == 1 && Tunnel.Leftover())
				{
					await Task.Run((Action)Tunnel.Stop);
				}
				if (candidate != 1)
				{
					ProxyEngine.Stop();
				}
				if (mode != 0)
				{
					throw;
				}
			}
		}
		throw new Exception("所选协议不可用或连接超时，请检查节点设置。");
	}

	private async Task Stop()
	{
		next = 0L;
		ready = false;
		Update();
		if (!ProxyEngine.Running)
		{
			await Task.Run((Action)Tunnel.Stop);
		}
		else
		{
			ProxyEngine.Stop();
		}
		active = false;
		if (api != null && page == "首页")
		{
			Home();
			Note("");
		}
		else
		{
			Note("已断开");
		}
		Update();
	}

	private void Schedule()
	{
		if (!active && !closing && !Conn.ManualStop && Pref("Retry") && plan != null && plan.Expires > DateTime.UtcNow && attempts < 23)
		{
			next = Tunnel.Stamp() + LinkHealth.Delay(attempts++);
			if (page == "首页")
			{
				Home();
			}
			Note("网络异常，等待自动恢复。");
		}
	}

	private async Task Tick()
	{
		if (checking || busy || closing)
		{
			return;
		}
		if (api == null)
		{
			if (resumeAt > 0 && Tunnel.Stamp() >= resumeAt)
			{
				await Run(RestoreLogin);
			}
			return;
		}
		checking = true;
		try
		{
			if (!active)
			{
				if (next > 0)
				{
					if (!Pref("Retry") || this.plan.Expires <= DateTime.UtcNow)
					{
						next = 0L;
						if (page == "首页")
						{
							Home();
						}
						Note("重连已取消，请检查套餐与设置。");
						return;
					}
					Update();
					if (Tunnel.Stamp() < next)
					{
						return;
					}
					next = 0L;
					((UIElement)shell).IsEnabled = false;
					try
					{
						await Connect(retry: true);
						return;
					}
					catch (Denied)
					{
						throw;
					}
					catch
					{
						Schedule();
						throw;
					}
					finally
					{
						((UIElement)shell).IsEnabled = true;
						if (!active && page == "首页")
						{
							Home();
						}
					}
				}
				if (pending != "" && Tunnel.Stamp() >= poll)
				{
					await CheckOrder();
				}
				return;
			}
			long now = Tunnel.Stamp();
			if (this.plan.Expires <= DateTime.UtcNow)
			{
				throw new Denied("套餐已过期");
			}
			if (now - verified >= 15)
			{
				try
				{
					Plan plan = await api.Call<Plan>("desktop");
					if (!plan.Valid(device, chosen, revision))
					{
						throw new Denied("当前设备或线路授权已失效");
					}
					this.plan = plan;
					Quota();
					verified = Tunnel.Stamp();
				}
				catch (Denied)
				{
					throw;
				}
				catch
				{
					if (Tunnel.Stamp() - verified >= 60)
					{
						throw new IOException("平台验证超时，已停止连接。");
					}
				}
			}
			bool flag = true;
			if (usingProtocol == 1)
			{
				try
				{
					flag = await Task.Run(() => Tunnel.Connected(chosen.publicKey, start));
				}
				catch
				{
					flag = false;
				}
				if (!flag && !ready && now - start <= 45)
				{
					Update();
					return;
				}
				if (flag)
				{
					health.Failed(success: true);
				}
			}
			else if (!ProxyEngine.Alive)
			{
				throw new IOException("代理服务已停止");
			}
			if (!flag || usingProtocol != 1)
			{
				if (now - lastProbe >= ((health.Misses > 0) ? 5 : 30) || (!ready && health.Misses == 0))
				{
					bool flag2 = ((usingProtocol != 1) ? (await ProxyEngine.Probe()) : (await ProxyEngine.TestAddress(wireAddress)));
					bool success = flag2;
					lastProbe = Tunnel.Stamp();
					if (health.Failed(success))
					{
						throw new IOException("连续四次多目标连接检测失败");
					}
				}
				if (health.Misses > 0)
				{
					Update();
					return;
				}
			}
			if (now - start > 120)
			{
				attempts = 0;
			}
			if (!ready)
			{
				ready = true;
				if (page == "首页")
				{
					Home();
					Note("");
				}
				else
				{
					Note("");
				}
			}
			Update();
			if (active && pending != "" && now >= poll)
			{
				try
				{
					await CheckOrder();
				}
				catch
				{
					Note("订单查询失败，请稍后刷新。");
				}
			}
		}
		catch (Exception ex)
		{
			if (active)
			{
				try
				{
					await Stop();
					if (!(ex is Denied))
					{
						Schedule();
					}
				}
				catch
				{
					Note("未能清理隧道，请再次断开。");
					return;
				}
			}
			Conn.NoteDisconnect(ex.Message);
			Note((next > 0) ? "网络暂不可用，正在等待重连。" : ex.Message);
		}
		finally
		{
			checking = false;
		}
	}

	private static string DeviceDate(string value)
	{
		if (!DateTimeOffset.TryParse(value, out var result))
		{
			return "—";
		}
		return result.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
	}

	private static string DevicePlatform(Device d)
	{
		switch (d.platform)
		{
		case "WINDOWS":
			return "Windows";
		case "ANDROID":
			return "Android";
		case "IOS":
			return "iOS";
		case "MACOS":
			return "macOS";
		case "LINUX":
			return "Linux";
		default:
		{
			string name = d.name;
			return (name != null && name.StartsWith("Android-", StringComparison.OrdinalIgnoreCase)) ? "Android（旧记录）" : "未上报";
		}
		}
	}

	private static void DeviceField(Panel card, string field, string value)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_002b: Unknown result type (might be due to invalid IL or missing references)
		//IL_003a: Expected Obj, but got Unknown
		//IL_0040: Unknown result type (might be due to invalid IL or missing references)
		//IL_0045: Unknown result type (might be due to invalid IL or missing references)
		//IL_004f: Unknown result type (might be due to invalid IL or missing references)
		//IL_005e: Expected Obj, but got Unknown
		//IL_0064: Unknown result type (might be due to invalid IL or missing references)
		//IL_006e: Expected Obj, but got Unknown
		//IL_00a8: Unknown result type (might be due to invalid IL or missing references)
		//IL_0106: Unknown result type (might be due to invalid IL or missing references)
		Grid val = Add<Grid>(card, new Grid
		{
			Margin = new Thickness(5.0, 1.0, 5.0, 1.0)
		});
		val.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(100.0)
		});
		val.ColumnDefinitions.Add(new ColumnDefinition());
		((FrameworkElement)Add<TextBlock>((Panel)(object)val, T(field, 12.0))).Margin = new Thickness(0.0, 3.0, 5.0, 3.0);
		TextBlock val2 = Add<TextBlock>((Panel)(object)val, T(string.IsNullOrWhiteSpace(value) ? "—" : value, 13.0));
		val2.Foreground = (Brush)(object)Ink;
		((FrameworkElement)val2).Margin = new Thickness(0.0, 3.0, 0.0, 3.0);
		Grid.SetColumn((UIElement)(object)val2, 1);
	}

	private async Task<DeviceInventory> Inventory()
	{
		Plan plan = this.plan;
		if (plan != null && plan.deviceManagement == 1)
		{
			return await api.Call<DeviceInventory>("device/list");
		}
		return (await api.Call<DeviceAccess>("user")).access ?? new DeviceInventory
		{
			devices = Array.Empty<Device>()
		};
	}

	private async Task DevicesPage()
	{
		StartPage("设备管理");
		DeviceInventory deviceInventory = await Inventory();
		Device[] array = deviceInventory.devices ?? Array.Empty<Device>();
		StackPanel p = Card((Panel)(object)body, compact: true);
		Add<TextBlock>((Panel)(object)p, T("已绑定设备", 12.0));
		Add<TextBlock>((Panel)(object)p, T(array.Length + " / " + deviceInventory.slots, 27.0, bold: true));
		Add<ProgressBar>((Panel)(object)p, new ProgressBar
		{
			Minimum = 0.0,
			Maximum = Math.Max(1, deviceInventory.slots),
			Value = Math.Min(array.Length, Math.Max(1, deviceInventory.slots)),
			Height = 5.0,
			Margin = new Thickness(5.0, 4.0, 5.0, 6.0),
			Foreground = (Brush)(object)Green,
			Background = (Brush)(object)Mint
		});
		Add<TextBlock>((Panel)(object)p, T("暂停设备仍占名额，解绑后才释放。", 12.0));
		UniformGrid p2 = Add<UniformGrid>((Panel)(object)p, new UniformGrid
		{
			Columns = 2
		});
		B((Panel)(object)p2, "刷新", DevicesPage);
		B((Panel)(object)p2, "升级设备数", () => Shop("套餐续费"));
		if (deviceInventory.deviceManagement != 1)
		{
			Add<TextBlock>((Panel)(object)body, T("平台尚未升级设备资料接口，可查看、暂停或解绑设备。", 12.0));
		}
		if (array.Length == 0)
		{
			Add<TextBlock>((Panel)(object)body, T("暂无绑定设备。首次连接时自动创建。"));
		}
		foreach (Device d in from device in array
			orderby device.id == this.device descending, device.id
			select device)
		{
			StackPanel val = Card((Panel)(object)body, compact: true);
			Add<TextBlock>((Panel)(object)val, T(d.DisplayName, 17.0, bold: true));
			bool flag = d.id == device;
			string s;
			if (d.paused)
			{
				s = "已暂停";
			}
			else if (flag)
			{
				s = (ready ? "当前连接" : "本机选定记录");
			}
			else
			{
				s = "已授权";
			}
			Add<TextBlock>((Panel)(object)val, T(s, 12.0)).Foreground = (Brush)(object)(d.paused ? Muted : (flag ? AccentText : StatusGreen));
			DeviceField((Panel)(object)val, "平台", DevicePlatform(d));
			DeviceField((Panel)(object)val, "设备型号", d.model);
			DeviceField((Panel)(object)val, "客户端版本", d.clientVersion);
			DeviceField((Panel)(object)val, "首次绑定", DeviceDate(d.created));
			DeviceField((Panel)(object)val, "最近配置请求", DeviceDate(d.lastClientAt));
			DeviceField((Panel)(object)val, "最近节点活动", DeviceDate(d.seen));
			UniformGrid p3 = Add<UniformGrid>((Panel)(object)val, new UniformGrid
			{
				Columns = 3
			});
			((UIElement)B((Panel)(object)p3, "改名", () => RenameDevice(d))).IsEnabled = deviceInventory.deviceManagement == 1;
			B((Panel)(object)p3, d.paused ? "恢复" : "暂停", () => ChangeDevice(d, remove: false));
			B((Panel)(object)p3, "解绑", () => ChangeDevice(d, remove: true));
		}
		((UIElement)B((Panel)(object)body, "选择本机设备", async () =>
		{
			Idle();
			await Load();
			Settings();
		})).IsEnabled = !active && next == 0;
	}

	private async Task RenameDevice(Device d)
	{
		Window dialog = new Window
		{
			Title = "编辑设备名称",
			Owner = (Window)(object)this,
			WindowStartupLocation = (WindowStartupLocation)2,
			SizeToContent = (SizeToContent)2,
			Width = 340.0,
			ResizeMode = (ResizeMode)0,
			Background = (Brush)(object)Paper,
			FontFamily = ((Control)this).FontFamily
		};
		StackPanel val = new StackPanel
		{
			Margin = new Thickness(18.0)
		};
		((ContentControl)dialog).Content = val;
		Add<TextBlock>((Panel)(object)val, T("设备名称", 14.0, bold: true));
		TextBox input = Add<TextBox>((Panel)(object)val, new TextBox
		{
			Text = d.DisplayName,
			MaxLength = 40,
			Margin = new Thickness(4.0, 4.0, 4.0, 10.0),
			Padding = new Thickness(8.0)
		});
		((ButtonBase)Add<Button>((Panel)(object)val, new Button
		{
			Content = "保存",
			IsDefault = true,
			Background = (Brush)(object)Green,
			Foreground = (Brush)(object)Brushes.White
		})).Click += (object _, RoutedEventArgs _) =>
		{
			if (!string.IsNullOrWhiteSpace(input.Text))
			{
				dialog.DialogResult = true;
			}
		};
		Add<Button>((Panel)(object)val, new Button
		{
			Content = "取消",
			IsCancel = true
		});
		if (dialog.ShowDialog() == true)
		{
			await api.Call<Result>("device/rename", new
			{
				deviceId = d.id,
				label = input.Text.Trim()
			});
			await DevicesPage();
			Note("名称已更新");
		}
	}

	private async Task ChangeDevice(Device d, bool remove)
	{
		string action;
		if (remove)
		{
			action = "解绑";
		}
		else
		{
			action = (d.paused ? "恢复" : "暂停");
		}
		if ((int)MessageBox.Show((Window)(object)this, action + "「" + d.DisplayName + "」？" + (remove ? "解绑会释放名额并使原授权失效。" : (d.paused ? "设备可以再次连接。" : "此设备将停止获得节点授权。")), "设备管理", (MessageBoxButton)4, (MessageBoxImage)32) != 6)
		{
			return;
		}
		if ((remove || !d.paused) && d.id == device && (active || next > 0))
		{
			await Stop();
		}
		if (!remove)
		{
			await api.Call<Result>("device/pause", new
			{
				deviceId = d.id,
				paused = !d.paused
			});
		}
		else
		{
			await api.Call<Result>("device/remove", new
			{
				deviceId = d.id
			});
			if (d.id == device)
			{
				device = 0;
			}
		}
		await DevicesPage();
		Note(action + "成功");
	}

	private static string[][] ReadRegions()
	{
		using Stream stream = typeof(Shell).Assembly.GetManifestResourceStream("flags.txt");
		using StreamReader streamReader = new StreamReader(stream);
		return (from x in streamReader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries)
			select x.Trim().Split(' ')).ToArray();
	}

	private static string Label(string s)
	{
		return Regex.Replace(s ?? "", "^\\[[A-Z]{2}\\]\\s*", "").Trim();
	}

	private static FrameworkElement Region(string name)
	{
		//IL_00eb: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f2: Expected Obj, but got Unknown
		//IL_0118: Unknown result type (might be due to invalid IL or missing references)
		//IL_011d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0120: Unknown result type (might be due to invalid IL or missing references)
		//IL_0125: Unknown result type (might be due to invalid IL or missing references)
		//IL_0131: Expected Obj, but got Unknown
		//IL_0131: Unknown result type (might be due to invalid IL or missing references)
		//IL_0140: Unknown result type (might be due to invalid IL or missing references)
		//IL_014f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0159: Unknown result type (might be due to invalid IL or missing references)
		//IL_0163: Unknown result type (might be due to invalid IL or missing references)
		//IL_016a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0175: Expected Obj, but got Unknown
		string text = (name ?? "").Trim();
		string[][] array = areas;
		foreach (string[] array2 in array)
		{
			if (text.StartsWith("[" + array2[0] + "]") || (!text.StartsWith("[") && (Regex.IsMatch(text, "^" + array2[0] + "(?![a-zA-Z])", RegexOptions.IgnoreCase) || string.Join(" ", array2[1..^1]).Split('|').Any((string x) => text.Contains(x, StringComparison.OrdinalIgnoreCase)))))
			{
				using (MemoryStream streamSource = new MemoryStream(Convert.FromBase64String(array2[^1])))
				{
					BitmapImage val = new BitmapImage();
					val.BeginInit();
					val.CacheOption = (BitmapCacheOption)1;
					val.StreamSource = streamSource;
					val.EndInit();
					((Freezable)val).Freeze();
					return (FrameworkElement)new Border
					{
						Background = (Brush)new ImageBrush((ImageSource)(object)val)
						{
							Stretch = (Stretch)3
						},
						Width = 26.0,
						Height = 18.0,
						CornerRadius = new CornerRadius(3.0),
						VerticalAlignment = (VerticalAlignment)1,
						ToolTip = array2[0]
					};
				}
			}
		}
		return (FrameworkElement)(object)Icon("节点线路", (Brush)(object)AccentText, 21.0);
	}

	private bool IsDark()
	{
		if (!Pref("FollowSystem", prefs.GetValue("Dark") == null))
		{
			return Pref("Dark", fallback: false);
		}
		return (int)(Registry.GetValue("HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize", "AppsUseLightTheme", 1) ?? ((object)1)) == 0;
	}

	private static SolidColorBrush ColorOf(string s)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_000b: Expected Obj, but got Unknown
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Expected Obj, but got Unknown
		return (SolidColorBrush)((TypeConverter)new BrushConverter()).ConvertFrom((object)s);
	}

	private void ApplyTheme(bool dark)
	{
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		//IL_003c: Unknown result type (might be due to invalid IL or missing references)
		//IL_005f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0082: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00eb: Unknown result type (might be due to invalid IL or missing references)
		//IL_010e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0131: Unknown result type (might be due to invalid IL or missing references)
		//IL_0154: Unknown result type (might be due to invalid IL or missing references)
		//IL_0177: Unknown result type (might be due to invalid IL or missing references)
		//IL_019a: Unknown result type (might be due to invalid IL or missing references)
		Green.Color = ColorOf(dark ? "#3D66E4" : "#365DDB").Color;
		Ink.Color = ColorOf(dark ? "#F4F6FA" : "#191B22").Color;
		Muted.Color = ColorOf(dark ? "#AEB8C9" : "#626C79").Color;
		Secondary.Color = ColorOf(dark ? "#C8D1DE" : "#525D6B").Color;
		StatusGreen.Color = ColorOf(dark ? "#66D6A2" : "#16865D").Color;
		Paper.Color = ColorOf(dark ? "#111216" : "#F6F7F9").Color;
		Surface.Color = ColorOf(dark ? "#1C1E24" : "#FFFFFF").Color;
		Mint.Color = ColorOf(dark ? "#2D3548" : "#E4EAFB").Color;
		Line.Color = ColorOf(dark ? "#363D49" : "#E1E5EC").Color;
		AccentText.Color = ColorOf(dark ? "#A8BDFF" : "#3157CE").Color;
		Halo.Color = ColorOf(dark ? "#232932" : "#E7EBF1").Color;
		Orbit.Color = ColorOf(dark ? "#3C4C67" : "#D6DFEA").Color;
		(string, SolidColorBrush)[] array = new (string, SolidColorBrush)[5]
		{
			("OlvuSurface", Surface),
			("OlvuInk", Ink),
			("OlvuLine", Line),
			("OlvuPaper", Paper),
			("OlvuMint", Mint)
		};
		for (int i = 0; i < array.Length; i++)
		{
			(string, SolidColorBrush) tuple = array[i];
			Application.Current.Resources[(object)tuple.Item1] = tuple.Item2.Clone();
		}
	}

	private static Path Icon(string name, Brush stroke, double size = 19.0)
	{
		//IL_01d8: Unknown result type (might be due to invalid IL or missing references)
		//IL_01dd: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e9: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f0: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ff: Unknown result type (might be due to invalid IL or missing references)
		//IL_0206: Unknown result type (might be due to invalid IL or missing references)
		//IL_020d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0214: Unknown result type (might be due to invalid IL or missing references)
		//IL_021b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0222: Unknown result type (might be due to invalid IL or missing references)
		//IL_0229: Unknown result type (might be due to invalid IL or missing references)
		//IL_0231: Expected Obj, but got Unknown
		string text = name switch
		{
			"首页" => "M3,11 L12,3 21,11 M5,10 L5,21 10,21 10,15 14,15 14,21 19,21 19,10", 
			"节点线路" => "M12,2 A10,10 0 1 0 12,22 A10,10 0 1 0 12,2 M2,12 L22,12 M12,2 C5,7 5,17 12,22 M12,2 C19,7 19,17 12,22", 
			"套餐续费" => "M3,6 L21,6 21,18 3,18Z M3,10 L21,10 M7,15 L11,15", 
			"设备管理" => "M2,4 L16,4 16,15 2,15Z M7,15 L7,19 M4,19 L10,19 M18,9 L22,9 22,21 16,21 16,16", 
			"订单记录" => "M6,3 L18,3 18,21 6,21Z M9,8 L15,8 M9,12 L15,12 M9,16 L13,16", 
			"在线客服" => "M3,13 L3,11 A9,9 0 0 1 21,11 L21,17 17,21 12,21 M3,12 L7,12 7,18 3,18Z M17,12 L21,12 21,18 17,18Z", 
			"软件设置" => "M4,6 L20,6 M4,12 L20,12 M4,18 L20,18 M8,3 L8,9 M16,9 L16,15 M10,15 L10,21", 
			"个人中心" => "M12,3 A4,4 0 1 0 12,11 A4,4 0 1 0 12,3 M4,21 L4,18 C4,11 20,11 20,18 L20,21", 
			"back" => "M15,4 L7,12 15,20 M7,12 L22,12", 
			"close" => "M5,5 L19,19 M19,5 L5,19", 
			"next" => "M9,5 L16,12 9,19", 
			_ => "M4,6 L20,6 M4,12 L20,12 M4,18 L20,18", 
		};
		return new Path
		{
			Data = Geometry.Parse(text),
			Stroke = stroke,
			StrokeThickness = 1.65,
			StrokeStartLineCap = (PenLineCap)2,
			StrokeEndLineCap = (PenLineCap)2,
			StrokeLineJoin = (PenLineJoin)2,
			Width = size,
			Height = size,
			Stretch = (Stretch)2,
			VerticalAlignment = (VerticalAlignment)1
		};
	}

	private static void MenuContent(Button b, string label, Brush color)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000d: Expected Obj, but got Unknown
		//IL_0025: Unknown result type (might be due to invalid IL or missing references)
		//IL_002a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0031: Unknown result type (might be due to invalid IL or missing references)
		//IL_0038: Unknown result type (might be due to invalid IL or missing references)
		//IL_005d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0067: Unknown result type (might be due to invalid IL or missing references)
		//IL_0073: Expected Obj, but got Unknown
		StackPanel val = new StackPanel
		{
			Orientation = (Orientation)0
		};
		Add<Path>((Panel)(object)val, Icon(label, color));
		Add<TextBlock>((Panel)(object)val, new TextBlock
		{
			Text = label,
			Foreground = color,
			Margin = new Thickness(12.0, 0.0, 0.0, 0.0),
			VerticalAlignment = (VerticalAlignment)1
		});
		((ContentControl)b).Content = val;
	}

	private bool Pref(string key, bool fallback = true)
	{
		return Convert.ToInt32(prefs.GetValue(key, fallback ? 1 : 0)) == 1;
	}

	private void Save(string key, bool bit)
	{
		prefs.SetValue(key, bit ? 1 : 0);
	}

	private static TextBlock T(string s, double size = 15.0, bool bold = false)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0013: Unknown result type (might be due to invalid IL or missing references)
		//IL_0028: Unknown result type (might be due to invalid IL or missing references)
		//IL_002f: Unknown result type (might be due to invalid IL or missing references)
		//IL_003a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0033: Unknown result type (might be due to invalid IL or missing references)
		//IL_0044: Unknown result type (might be due to invalid IL or missing references)
		//IL_0069: Unknown result type (might be due to invalid IL or missing references)
		//IL_0074: Expected Obj, but got Unknown
		return new TextBlock
		{
			Text = s,
			FontSize = size,
			Foreground = (Brush)(object)(bold ? Ink : Muted),
			TextWrapping = (TextWrapping)2,
			FontWeight = (bold ? FontWeights.Medium : FontWeights.Normal),
			Margin = new Thickness(5.0, 5.0, 5.0, 6.0)
		};
	}

	private static A Add<A>(Panel p, A a) where A : UIElement
	{
		FrameworkElement val = (FrameworkElement)((((object)a) is FrameworkElement) ? ((object)a) : null);
		if (val != null)
		{
			DependencyObject parent = val.Parent;
			Panel val2 = (Panel)(object)((parent is Panel) ? parent : null);
			if (val2 != null)
			{
				val2.Children.Remove((UIElement)(object)a);
			}
		}
		p.Children.Add((UIElement)(object)a);
		return a;
	}

	private static StackPanel Row(Panel p)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_000d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0019: Expected Obj, but got Unknown
		return Add<StackPanel>(p, new StackPanel
		{
			Orientation = (Orientation)0,
			HorizontalAlignment = (HorizontalAlignment)1
		});
	}

	private static Button B(Panel p, string s, Func<Task> act, bool primary = false)
	{
		//IL_000e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0013: Unknown result type (might be due to invalid IL or missing references)
		//IL_001a: Unknown result type (might be due to invalid IL or missing references)
		//IL_002f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0044: Unknown result type (might be due to invalid IL or missing references)
		//IL_0050: Expected Obj, but got Unknown
		//IL_0058: Unknown result type (might be due to invalid IL or missing references)
		//IL_0062: Expected Obj, but got Unknown
		Button val = Add<Button>(p, new Button
		{
			Content = s,
			Background = (Brush)(object)(primary ? Green : Mint),
			Foreground = (Brush)(object)(primary ? Brushes.White : Ink),
			HorizontalContentAlignment = (HorizontalAlignment)1
		});
		((ButtonBase)val).Click += async (object _, RoutedEventArgs _) =>
		{
			await ((Shell)(object)Application.Current.MainWindow).Run(act);
		};
		return val;
	}

	private static Button Click(Panel p, string s, Action act, bool primary = false)
	{
		return B(p, s, () =>
		{
			act();
			return Task.CompletedTask;
		}, primary);
	}

	private static StackPanel Card(Panel p, bool compact = false)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Expected Obj, but got Unknown
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0017: Unknown result type (might be due to invalid IL or missing references)
		//IL_0021: Unknown result type (might be due to invalid IL or missing references)
		//IL_002b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0036: Unknown result type (might be due to invalid IL or missing references)
		//IL_0040: Unknown result type (might be due to invalid IL or missing references)
		//IL_004a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0071: Unknown result type (might be due to invalid IL or missing references)
		//IL_007b: Unknown result type (might be due to invalid IL or missing references)
		//IL_009e: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b4: Expected Obj, but got Unknown
		StackPanel val = new StackPanel();
		Add<Border>(p, new Border
		{
			Background = (Brush)(object)Surface,
			CornerRadius = new CornerRadius(14.0),
			BorderBrush = (Brush)(object)Line,
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness((double)(compact ? 12 : 17), (double)(compact ? 8 : 17), (double)(compact ? 12 : 17), (double)(compact ? 8 : 17)),
			Margin = new Thickness(2.0, (double)(compact ? 4 : 6), 2.0, (double)(compact ? 4 : 6)),
			Child = (UIElement)(object)val
		});
		return val;
	}

	private static void Open(string url)
	{
		if (!Uri.TryCreate(url, UriKind.Absolute, out Uri result) || result.Scheme != "https" || result.UserInfo != "")
		{
			throw new Exception("仅支持 HTTPS 网页");
		}
		Process.Start(new ProcessStartInfo(result.AbsoluteUri)
		{
			UseShellExecute = true
		});
	}

	public Shell()
	{
		//IL_003b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0040: Unknown result type (might be due to invalid IL or missing references)
		//IL_004b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0069: Expected Obj, but got Unknown
		//IL_007f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0084: Unknown result type (might be due to invalid IL or missing references)
		//IL_008b: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a0: Expected Obj, but got Unknown
		//IL_00a1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cb: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e4: Expected Obj, but got Unknown
		//IL_00e5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ef: Expected Obj, but got Unknown
		//IL_00f0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fa: Expected Obj, but got Unknown
		//IL_00fb: Unknown result type (might be due to invalid IL or missing references)
		//IL_0105: Expected Obj, but got Unknown
		//IL_01d6: Unknown result type (might be due to invalid IL or missing references)
		//IL_01db: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ed: Expected Obj, but got Unknown
		//IL_01ee: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f3: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ff: Expected Obj, but got Unknown
		//IL_024a: Unknown result type (might be due to invalid IL or missing references)
		//IL_024f: Unknown result type (might be due to invalid IL or missing references)
		//IL_02ae: Unknown result type (might be due to invalid IL or missing references)
		//IL_02b8: Expected Obj, but got Unknown
		//IL_02d5: Unknown result type (might be due to invalid IL or missing references)
		//IL_02db: Expected Obj, but got Unknown
		//IL_0306: Unknown result type (might be due to invalid IL or missing references)
		//IL_030b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0317: Unknown result type (might be due to invalid IL or missing references)
		//IL_031f: Expected Obj, but got Unknown
		//IL_0325: Unknown result type (might be due to invalid IL or missing references)
		//IL_032a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0339: Unknown result type (might be due to invalid IL or missing references)
		//IL_0340: Unknown result type (might be due to invalid IL or missing references)
		//IL_034b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0352: Unknown result type (might be due to invalid IL or missing references)
		//IL_0377: Unknown result type (might be due to invalid IL or missing references)
		//IL_0386: Expected Obj, but got Unknown
		//IL_0394: Unknown result type (might be due to invalid IL or missing references)
		//IL_039e: Expected Obj, but got Unknown
		//IL_03a6: Unknown result type (might be due to invalid IL or missing references)
		//IL_03b0: Expected Obj, but got Unknown
		//IL_03b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_03b5: Unknown result type (might be due to invalid IL or missing references)
		//IL_03da: Unknown result type (might be due to invalid IL or missing references)
		//IL_03e4: Unknown result type (might be due to invalid IL or missing references)
		//IL_03f4: Expected Obj, but got Unknown
		//IL_0438: Unknown result type (might be due to invalid IL or missing references)
		//IL_0442: Expected Obj, but got Unknown
		//IL_0482: Unknown result type (might be due to invalid IL or missing references)
		//IL_04c2: Unknown result type (might be due to invalid IL or missing references)
		//IL_0536: Unknown result type (might be due to invalid IL or missing references)
		//IL_0569: Unknown result type (might be due to invalid IL or missing references)
		//IL_056f: Expected Obj, but got Unknown
		//IL_064d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0657: Expected Obj, but got Unknown
		((Window)this).Title = "OLVU";
		((FrameworkElement)this).Width = 420.0;
		Rect workArea = SystemParameters.WorkArea;
		((FrameworkElement)this).Height = Math.Min(620.0, workArea.Height - 12.0);
		((FrameworkElement)this).MinWidth = 375.0;
		((FrameworkElement)this).MinHeight = 525.0;
		ApplyTheme(IsDark());
		((Window)this).WindowStartupLocation = (WindowStartupLocation)1;
		((Control)this).Background = (Brush)(object)Paper;
		((Control)this).FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI");
		((Control)this).FontSize = 14.0;
		((FrameworkElement)this).UseLayoutRounding = true;
		TextOptions.SetTextFormattingMode((DependencyObject)(object)this, (TextFormattingMode)1);
		Grid val = (Grid)(((ContentControl)this).Content = (object)new Grid());
		((Panel)val).Children.Add((UIElement)(object)shell);
		((Panel)val).Children.Add((UIElement)(object)drawer);
		ScrollViewer child = new ScrollViewer
		{
			Content = side,
			VerticalScrollBarVisibility = (ScrollBarVisibility)1
		};
		Add<Border>((Panel)(object)drawer, new Border
		{
			Width = 250.0,
			HorizontalAlignment = (HorizontalAlignment)0,
			Background = (Brush)(object)Surface,
			Child = (UIElement)(object)child,
			Padding = new Thickness(12.0, 12.0, 12.0, 10.0)
		});
		((UIElement)drawer).MouseLeftButtonDown += (object _, MouseButtonEventArgs e) =>
		{
			if (((RoutedEventArgs)e).OriginalSource == drawer)
			{
				((UIElement)drawer).Visibility = (Visibility)2;
			}
		};
		((UIElement)this).PreviewKeyDown += (object _, KeyEventArgs e) =>
		{
			//IL_0001: Unknown result type (might be due to invalid IL or missing references)
			//IL_0008: Invalid comparison between Unknown and I4
			if ((int)e.Key == 13)
			{
				((UIElement)drawer).Visibility = (Visibility)2;
			}
		};
		Grid val2 = new Grid
		{
			Margin = new Thickness(13.0, 6.0, 13.0, 2.0),
			Height = 48.0
		};
		DockPanel.SetDock((UIElement)(object)val2, (Dock)1);
		((Panel)shell).Children.Add((UIElement)(object)val2);
		((FrameworkElement)nav).HorizontalAlignment = (HorizontalAlignment)0;
		((Panel)val2).Children.Add((UIElement)(object)nav);
		((ButtonBase)nav).Click += (object _, RoutedEventArgs _) =>
		{
			if (page != "首页")
			{
				Home();
			}
			else
			{
				((UIElement)drawer).Visibility = (Visibility)0;
			}
		};
		StackPanel val3 = Row((Panel)(object)val2);
		((FrameworkElement)val3).VerticalAlignment = (VerticalAlignment)1;
		Add<Path>((Panel)(object)val3, BrandMark(22.0, (Brush)(object)AccentText));
		Add<TextBlock>((Panel)(object)val3, T("OLVU", 21.0, bold: true)).FontWeight = FontWeights.SemiBold;
		msg.TextAlignment = (TextAlignment)2;
		((FrameworkElement)msg).Margin = new Thickness(22.0, 4.0, 22.0, 8.0);
		((UIElement)msg).Visibility = (Visibility)2;
		DockPanel.SetDock((UIElement)(object)msg, (Dock)3);
		((Panel)shell).Children.Add((UIElement)(object)msg);
		((ContentControl)scroll).Content = body;
		((FrameworkElement)body).Margin = new Thickness(18.0, 2.0, 18.0, 8.0);
		((Panel)shell).Children.Add((UIElement)(object)scroll);
		smart = Pref("Smart");
		ContextMenuStrip val4 = new ContextMenuStrip();
		((ToolStrip)val4).Items.Add("显示 OLVU", (System.Drawing.Image)null, (EventHandler)((object? _, EventArgs _) =>
		{
			Restore();
		}));
		((ToolStrip)val4).Items.Add("连接 / 断开", (System.Drawing.Image)null, (EventHandler)(async (object? _, EventArgs _) =>
		{
			Restore();
			if (api != null)
			{
				await Run(Toggle);
			}
		}));
		((ToolStrip)val4).Items.Add("退出", (System.Drawing.Image)null, (EventHandler)((object? _, EventArgs _) =>
		{
			((Window)this).Close();
		}));
		tray.ContextMenuStrip = val4;
		tray.DoubleClick += (object? _, EventArgs _) =>
		{
			Restore();
		};
		tray.Visible = true;
		((Window)this).StateChanged += (object? _, EventArgs _) =>
		{
			//IL_0001: Unknown result type (might be due to invalid IL or missing references)
			//IL_0007: Invalid comparison between Unknown and I4
			if ((int)((Window)this).WindowState == 1 && Pref("Tray"))
			{
				((Window)this).Hide();
			}
		};
		((Window)this).Closing += async (object? _, CancelEventArgs e) =>
		{
			if (!closing)
			{
				e.Cancel = true;
				if (busy || checking)
				{
					Note("正在处理请求，请稍后再退出。");
				}
				else
				{
					await Run(async () =>
					{
						if (active || Tunnel.Leftover())
						{
							await Stop();
						}
						closing = true;
						clock.Stop();
						((Component)(object)tray).Dispose();
						api?.Dispose();
						prefs.Dispose();
						_ = ((DispatcherObject)this).Dispatcher.BeginInvoke((Delegate)new Action(base.Close), Array.Empty<object>());
					});
				}
			}
		};
		((Window)this).Activated += (object? _, EventArgs _) =>
		{
			ApplyTheme(IsDark());
		};
		clock.Tick += async (object? _, EventArgs _) =>
		{
			await Tick();
		};
		SystemEvents.PowerModeChanged += (object? _, PowerModeChangedEventArgs e) =>
		{
			if (e.Mode == PowerModes.Resume)
			{
				Dispatcher.BeginInvoke(new Action(() =>
				{
					ConnectionManager.Log("resume from sleep");
					health.Reset();
					lastProbe = 0L;
					if (!active && next > 0 && !Conn.ManualStop)
					{
						next = Tunnel.Stamp() + 2;
					}
				}));
			}
		};
		NetworkChange.NetworkAvailabilityChanged += (object? _, NetworkAvailabilityEventArgs e) =>
		{
			if (e.IsAvailable)
			{
				Dispatcher.BeginInvoke(new Action(() =>
				{
					ConnectionManager.Log("network available");
					lastProbe = 0L;
					if (!active && next > 0 && !Conn.ManualStop)
					{
						next = Tunnel.Stamp() + 2;
					}
				}));
			}
		};
		((FrameworkElement)this).Loaded += async (object _, RoutedEventArgs _) =>
		{
			LoginView();
			await Run(async () =>
			{
				if (Tunnel.Leftover())
				{
					await Stop();
				}
				await RestoreLogin();
			});
			clock.Start();
			if (Pref("AutoUpdate"))
			{
				CheckUpdates(manual: false);
			}
		};
	}

	private void Restore()
	{
		((Window)this).Show();
		((Window)this).WindowState = (WindowState)0;
		((Window)this).Activate();
	}

	private void Note(string s)
	{
		msg.Text = s;
		((UIElement)msg).Visibility = (Visibility)(string.IsNullOrWhiteSpace(s) ? 2 : 0);
	}

	private async Task Run(Func<Task> action)
	{
		if (busy || checking)
		{
			Note("请求处理中，请稍候。");
			return;
		}
		busy = true;
		((UIElement)shell).IsEnabled = false;
		try
		{
			await action();
		}
		catch (Exception ex)
		{
			Note(ex.Message);
		}
		finally
		{
			busy = false;
			((UIElement)shell).IsEnabled = true;
		}
	}

	private void StartPage(string title)
	{
		//IL_00c1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cb: Expected Obj, but got Unknown
		//IL_0112: Unknown result type (might be due to invalid IL or missing references)
		//IL_0117: Unknown result type (might be due to invalid IL or missing references)
		//IL_0123: Expected Obj, but got Unknown
		//IL_0156: Unknown result type (might be due to invalid IL or missing references)
		//IL_0343: Unknown result type (might be due to invalid IL or missing references)
		//IL_01da: Unknown result type (might be due to invalid IL or missing references)
		//IL_02e9: Unknown result type (might be due to invalid IL or missing references)
		((UIElement)drawer).Visibility = (Visibility)2;
		((UIElement)nav).Visibility = (Visibility)((api == null) ? 2 : 0);
		((ContentControl)nav).Content = Icon((title == "首页") ? "menu" : "back", (Brush)(object)Ink, 21.0);
		AutomationProperties.SetName((DependencyObject)(object)nav, (title == "首页") ? "打开菜单" : "返回首页");
		Note("");
		page = title;
		((Panel)body).Children.Clear();
		scroll.ScrollToTop();
		((Panel)side).Children.Clear();
		DockPanel p = Add<DockPanel>((Panel)(object)side, new DockPanel());
		Button val = Click((Panel)(object)p, "", () =>
		{
			((UIElement)drawer).Visibility = (Visibility)2;
		});
		((ContentControl)val).Content = Icon("close", (Brush)(object)Muted, 17.0);
		((Control)val).Background = (Brush)(object)Brushes.Transparent;
		DockPanel.SetDock((UIElement)(object)val, (Dock)2);
		StackPanel p2 = Add<StackPanel>((Panel)(object)p, new StackPanel
		{
			Orientation = (Orientation)0
		});
		Add<Path>((Panel)(object)p2, BrandMark(23.0, (Brush)(object)AccentText));
		Add<TextBlock>((Panel)(object)p2, T("OLVU", 24.0, bold: true)).FontWeight = FontWeights.SemiBold;
		if (api != null)
		{
			StackPanel p3 = Card((Panel)(object)side, compact: true);
			Button val2 = Click((Panel)(object)p3, "个人中心", Account);
			((Control)val2).Background = (Brush)(object)Brushes.Transparent;
			((Control)val2).HorizontalContentAlignment = (HorizontalAlignment)0;
			MenuContent(val2, "个人中心", (Brush)(object)Ink);
			((FrameworkElement)tier).Margin = new Thickness(10.0, 1.0, 0.0, 4.0);
			Add<TextBlock>((Panel)(object)p3, tier);
			string[] array = new string[7] { "首页", "节点线路", "设备管理", "套餐续费", "订单记录", "在线客服", "软件设置" };
			foreach (string name in array)
			{
				Button val3 = B((Panel)(object)side, name, () =>
				{
					((UIElement)drawer).Visibility = (Visibility)2;
					return Go(name);
				});
				((Control)val3).HorizontalContentAlignment = (HorizontalAlignment)0;
				((Control)val3).Background = (Brush)(object)((name == title) ? Mint : Brushes.Transparent);
				((Control)val3).Foreground = (Brush)(object)((name == title) ? AccentText : Ink);
				MenuContent(val3, name, ((Control)val3).Foreground);
				((Control)val3).Padding = new Thickness(13.0, 12.0, 13.0, 12.0);
			}
		}
		((FrameworkElement)Add<TextBlock>((Panel)(object)side, T("OLVU 3.0 · RC7", 12.0))).Margin = new Thickness(13.0, 18.0, 0.0, 0.0);
		if (title != "首页")
		{
			Add<TextBlock>((Panel)(object)body, T(title, 23.0, bold: true));
		}
	}

	private Task Go(string name)
	{
		switch (name)
		{
		case "套餐续费":
		case "订单记录":
			return Shop(name);
		case "在线客服":
			return Tickets();
		case "设备管理":
			return DevicesPage();
		case "软件设置":
			Settings();
			break;
		case "节点线路":
			Routes();
			break;
		default:
			Home();
			break;
		}
		return Task.CompletedTask;
	}

	private async Task RestoreLogin()
	{
		resumeAt = 0L;
		Portal saved;
		try
		{
			saved = Portal.Resume(out var _);
		}
		catch (Exception ex) when ((ex is CryptographicException || ex is InvalidDataException) ? true : false)
		{
			Portal.Forget();
			Note("无法读取保存的会话，请重新登录。");
			return;
		}
		if (saved == null)
		{
			return;
		}
		try
		{
			await saved.Call<Result>("auth/refresh", new object(), retry: false);
		}
		catch (Exception ex2) when ((ex2 is HttpRequestException || ex2 is OperationCanceledException) ? true : false)
		{
			saved.Dispose();
			if (resumeAttempts < 5)
			{
				resumeAt = Tunnel.Stamp() + LinkHealth.Delay(resumeAttempts++);
			}
			Note((resumeAt > 0) ? "网络暂不可用，将自动恢复登录。" : "暂时无法恢复登录，请联网后重新打开。");
			return;
		}
		catch
		{
			saved.Dispose();
			throw;
		}
		api = saved;
		resumeAttempts = 0;
		await Enter();
	}

	private void LoginView()
	{
		//IL_0062: Unknown result type (might be due to invalid IL or missing references)
		//IL_0067: Unknown result type (might be due to invalid IL or missing references)
		//IL_0078: Expected Obj, but got Unknown
		//IL_009a: Unknown result type (might be due to invalid IL or missing references)
		//IL_009f: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e7: Expected Obj, but got Unknown
		//IL_00f9: Unknown result type (might be due to invalid IL or missing references)
		//IL_0103: Expected Obj, but got Unknown
		//IL_0110: Unknown result type (might be due to invalid IL or missing references)
		//IL_011a: Expected Obj, but got Unknown
		//IL_011c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0121: Unknown result type (might be due to invalid IL or missing references)
		//IL_012c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0151: Unknown result type (might be due to invalid IL or missing references)
		//IL_0160: Expected Obj, but got Unknown
		StartPage("欢迎回来");
		Add<TextBlock>((Panel)(object)body, T("使用现有账号登录 OLVU", 14.0));
		StackPanel p = Card((Panel)(object)body);
		Add<TextBlock>((Panel)(object)p, T("邮箱"));
		TextBox mail = Add<TextBox>((Panel)(object)p, new TextBox
		{
			Text = email
		});
		Add<TextBlock>((Panel)(object)p, T("密码"));
		PasswordBox pass = Add<PasswordBox>((Panel)(object)p, new PasswordBox
		{
			Padding = new Thickness(10.0),
			Margin = new Thickness(3.0, 7.0, 3.0, 15.0)
		});
		((TextBoxBase)mail).TextChanged += (object _, TextChangedEventArgs _) =>
		{
			resumeAt = 0L;
		};
		pass.PasswordChanged += (object _, RoutedEventArgs _) =>
		{
			resumeAt = 0L;
		};
		CheckBox keep = Add<CheckBox>((Panel)(object)p, new CheckBox
		{
			Content = "记住登录 · 仅限私人电脑",
			Margin = new Thickness(6.0, 8.0, 6.0, 20.0)
		});
		B((Panel)(object)p, "登录", async () =>
		{
			resumeAt = 0L;
			Portal a = new Portal("https://ios3.cn")
			{
				Remember = (((ToggleButton)keep).IsChecked == true)
			};
			email = mail.Text.Trim();
			try
			{
				await a.Call<Result>("auth/login", new Login
				{
					email = email,
					password = pass.Password
				});
				if (!a.Remember)
				{
					Portal.Forget();
				}
			}
			catch
			{
				a.Dispose();
				throw;
			}
			finally
			{
				pass.Clear();
			}
			api = a;
			await Enter();
		}, primary: true).IsDefault = true;
		Click((Panel)(object)p, "注册账号 / 找回密码    ↗", () =>
		{
			Open("https://ios3.cn/auth");
		});
		Note("使用原有平台账号登录");
	}

	private async Task Enter()
	{
		Home();
		Note("正在读取会员信息…");
		await Load();
		Home();
		Note("");
	}

	private void Account()
	{
		StartPage("个人中心");
		Quota();
		StackPanel p = Card((Panel)(object)body);
		Add<TextBlock>((Panel)(object)p, T((email == "") ? "已登录" : email, 18.0, bold: true));
		Add<TextBlock>((Panel)(object)p, T(tier.Text));
		Add<TextBlock>((Panel)(object)p, T("剩余流量    " + remaining.Text));
		Add<TextBlock>((Panel)(object)p, T("到期时间    " + until.Text));
		B((Panel)(object)body, "续费会员", () => Shop("套餐续费"), primary: true);
		B((Panel)(object)body, "设备管理\u3000›", DevicesPage);
		Click((Panel)(object)body, "软件设置\u3000›", Settings);
		B((Panel)(object)body, "订单记录", () => Shop("订单记录"));
		B((Panel)(object)body, "在线客服", Tickets);
	}

	private static Path BrandMark(double size, Brush fill)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0015: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0023: Unknown result type (might be due to invalid IL or missing references)
		//IL_002a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0031: Unknown result type (might be due to invalid IL or missing references)
		//IL_0039: Expected Obj, but got Unknown
		return new Path
		{
			Data = Geometry.Parse("M2,54 C2,24 25,4 50,4 C70,4 86,14 96,27 L78,45 C70,35 60,28 49,28 C29,28 14,43 2,54 Z M98,46 C98,76 75,96 50,96 C30,96 14,86 4,73 L22,55 C30,65 40,72 51,72 C71,72 86,57 98,46 Z"),
			Width = size,
			Height = size,
			Stretch = (Stretch)2,
			Fill = fill,
			VerticalAlignment = (VerticalAlignment)1
		};
	}

	private void Home()
	{
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0010: Unknown result type (might be due to invalid IL or missing references)
		//IL_0035: Unknown result type (might be due to invalid IL or missing references)
		//IL_003f: Unknown result type (might be due to invalid IL or missing references)
		//IL_004e: Unknown result type (might be due to invalid IL or missing references)
		//IL_005d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0065: Expected Obj, but got Unknown
		//IL_0073: Unknown result type (might be due to invalid IL or missing references)
		//IL_0078: Unknown result type (might be due to invalid IL or missing references)
		//IL_0082: Unknown result type (might be due to invalid IL or missing references)
		//IL_008c: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ab: Expected Obj, but got Unknown
		//IL_0103: Unknown result type (might be due to invalid IL or missing references)
		//IL_0108: Unknown result type (might be due to invalid IL or missing references)
		//IL_0117: Unknown result type (might be due to invalid IL or missing references)
		//IL_0126: Unknown result type (might be due to invalid IL or missing references)
		//IL_0130: Unknown result type (might be due to invalid IL or missing references)
		//IL_013a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0145: Unknown result type (might be due to invalid IL or missing references)
		//IL_0150: Unknown result type (might be due to invalid IL or missing references)
		//IL_015a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0165: Expected Obj, but got Unknown
		//IL_0165: Unknown result type (might be due to invalid IL or missing references)
		//IL_016a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0172: Expected Obj, but got Unknown
		//IL_0181: Unknown result type (might be due to invalid IL or missing references)
		//IL_0186: Unknown result type (might be due to invalid IL or missing references)
		//IL_0196: Unknown result type (might be due to invalid IL or missing references)
		//IL_019e: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ad: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b4: Unknown result type (might be due to invalid IL or missing references)
		//IL_01bb: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c2: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d1: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e0: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ec: Expected Obj, but got Unknown
		//IL_00e2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ec: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f4: Unknown result type (might be due to invalid IL or missing references)
		//IL_0103: Expected Obj, but got Unknown
		//IL_0263: Unknown result type (might be due to invalid IL or missing references)
		//IL_026e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0273: Unknown result type (might be due to invalid IL or missing references)
		//IL_027a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0284: Unknown result type (might be due to invalid IL or missing references)
		//IL_028e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0298: Unknown result type (might be due to invalid IL or missing references)
		//IL_02a2: Unknown result type (might be due to invalid IL or missing references)
		//IL_02a9: Unknown result type (might be due to invalid IL or missing references)
		//IL_02b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_02bb: Unknown result type (might be due to invalid IL or missing references)
		//IL_02c5: Unknown result type (might be due to invalid IL or missing references)
		//IL_02cf: Unknown result type (might be due to invalid IL or missing references)
		//IL_02e1: Expected Obj, but got Unknown
		//IL_02f5: Unknown result type (might be due to invalid IL or missing references)
		//IL_02ff: Expected Obj, but got Unknown
		//IL_032f: Unknown result type (might be due to invalid IL or missing references)
		//IL_033a: Unknown result type (might be due to invalid IL or missing references)
		//IL_033f: Unknown result type (might be due to invalid IL or missing references)
		//IL_034e: Unknown result type (might be due to invalid IL or missing references)
		//IL_035d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0390: Unknown result type (might be due to invalid IL or missing references)
		//IL_03b5: Unknown result type (might be due to invalid IL or missing references)
		//IL_03bf: Unknown result type (might be due to invalid IL or missing references)
		//IL_03cb: Expected Obj, but got Unknown
		//IL_03f2: Unknown result type (might be due to invalid IL or missing references)
		//IL_040b: Unknown result type (might be due to invalid IL or missing references)
		//IL_044c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0480: Unknown result type (might be due to invalid IL or missing references)
		//IL_049c: Unknown result type (might be due to invalid IL or missing references)
		//IL_04a1: Unknown result type (might be due to invalid IL or missing references)
		//IL_04aa: Expected Obj, but got Unknown
		//IL_04b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_04b5: Unknown result type (might be due to invalid IL or missing references)
		//IL_04bd: Unknown result type (might be due to invalid IL or missing references)
		//IL_04c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_04d2: Unknown result type (might be due to invalid IL or missing references)
		//IL_04dc: Unknown result type (might be due to invalid IL or missing references)
		//IL_04e3: Unknown result type (might be due to invalid IL or missing references)
		//IL_0508: Unknown result type (might be due to invalid IL or missing references)
		//IL_0517: Expected Obj, but got Unknown
		//IL_06b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_06bd: Expected Obj, but got Unknown
		//IL_06c3: Unknown result type (might be due to invalid IL or missing references)
		//IL_06c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_06d0: Unknown result type (might be due to invalid IL or missing references)
		//IL_06db: Unknown result type (might be due to invalid IL or missing references)
		//IL_06e5: Unknown result type (might be due to invalid IL or missing references)
		//IL_06ef: Unknown result type (might be due to invalid IL or missing references)
		//IL_0714: Unknown result type (might be due to invalid IL or missing references)
		//IL_071e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0743: Unknown result type (might be due to invalid IL or missing references)
		//IL_0752: Expected Obj, but got Unknown
		//IL_0781: Unknown result type (might be due to invalid IL or missing references)
		//IL_0795: Unknown result type (might be due to invalid IL or missing references)
		//IL_07a6: Unknown result type (might be due to invalid IL or missing references)
		//IL_07ad: Expected Obj, but got Unknown
		//IL_05b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_0850: Unknown result type (might be due to invalid IL or missing references)
		//IL_086e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0878: Expected Obj, but got Unknown
		//IL_08b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_0650: Unknown result type (might be due to invalid IL or missing references)
		//IL_093c: Unknown result type (might be due to invalid IL or missing references)
		//IL_095c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0961: Unknown result type (might be due to invalid IL or missing references)
		//IL_0970: Unknown result type (might be due to invalid IL or missing references)
		//IL_0995: Unknown result type (might be due to invalid IL or missing references)
		//IL_099f: Unknown result type (might be due to invalid IL or missing references)
		//IL_09af: Expected Obj, but got Unknown
		//IL_09c5: Unknown result type (might be due to invalid IL or missing references)
		//IL_09cf: Expected Obj, but got Unknown
		//IL_0a1a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0a67: Unknown result type (might be due to invalid IL or missing references)
		//IL_0a89: Unknown result type (might be due to invalid IL or missing references)
		//IL_0a8e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0ab3: Unknown result type (might be due to invalid IL or missing references)
		//IL_0ac2: Expected Obj, but got Unknown
		//IL_0ac8: Unknown result type (might be due to invalid IL or missing references)
		//IL_0acd: Unknown result type (might be due to invalid IL or missing references)
		//IL_0ad8: Unknown result type (might be due to invalid IL or missing references)
		//IL_0ae7: Expected Obj, but got Unknown
		//IL_0aed: Unknown result type (might be due to invalid IL or missing references)
		//IL_0af2: Unknown result type (might be due to invalid IL or missing references)
		//IL_0afd: Unknown result type (might be due to invalid IL or missing references)
		//IL_0b0c: Expected Obj, but got Unknown
		//IL_0b0d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0b17: Expected Obj, but got Unknown
		//IL_0b55: Unknown result type (might be due to invalid IL or missing references)
		//IL_0b85: Unknown result type (might be due to invalid IL or missing references)
		//IL_0b9e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0bb8: Unknown result type (might be due to invalid IL or missing references)
		//IL_0bc2: Expected Obj, but got Unknown
		//IL_0c07: Unknown result type (might be due to invalid IL or missing references)
		//IL_0c37: Unknown result type (might be due to invalid IL or missing references)
		//IL_0c60: Unknown result type (might be due to invalid IL or missing references)
		StartPage("首页");
		Grid val = new Grid
		{
			Margin = new Thickness(0.0, 7.0, 0.0, 2.0),
			Width = 190.0,
			Height = 190.0,
			HorizontalAlignment = (HorizontalAlignment)1
		};
		Add<Grid>((Panel)(object)body, val);
		Border val2 = Add<Border>((Panel)(object)val, new Border
		{
			CornerRadius = new CornerRadius(103.0),
			Background = (Brush)(object)(ready ? Mint : Halo)
		});
		if (active && !ready)
		{
			((UIElement)val2).BeginAnimation(UIElement.OpacityProperty, (AnimationTimeline)new DoubleAnimation(0.4, 1.0, new Duration(TimeSpan.FromSeconds(0.7)))
			{
				AutoReverse = true,
				RepeatBehavior = RepeatBehavior.Forever
			});
		}
		Border val3 = new Border
		{
			Width = 166.0,
			Height = 166.0,
			CornerRadius = new CornerRadius(87.0),
			Background = (Brush)(object)Green,
			BorderBrush = (Brush)(object)Green,
			BorderThickness = new Thickness(1.0)
		};
		StackPanel p = (StackPanel)(object)(((Decorator)val3).Child = (UIElement)new StackPanel
		{
			VerticalAlignment = (VerticalAlignment)1
		});
		Brush white = (Brush)(object)Brushes.White;
		Add<Path>((Panel)(object)p, new Path
		{
			Data = Geometry.Parse("M 50,5 L 50,49 M 24,20 A 41,41 0 1 0 76,20"),
			Stroke = white,
			StrokeThickness = 5.0,
			StrokeStartLineCap = (PenLineCap)2,
			StrokeEndLineCap = (PenLineCap)2,
			HorizontalAlignment = (HorizontalAlignment)1,
			Width = 51.0,
			Height = 53.0,
			Stretch = (Stretch)2
		});
		string s;
		if (active)
		{
			s = "断开连接";
		}
		else
		{
			s = ((next > 0) ? "取消重连" : "一键连接");
		}
		TextBlock val5 = Add<TextBlock>((Panel)(object)p, T(s, 16.0, bold: true));
		val5.Foreground = (Brush)(object)Brushes.White;
		val5.TextAlignment = (TextAlignment)2;
		((FrameworkElement)val5).Margin = new Thickness(0.0, 10.0, 0.0, 0.0);
		Button val6 = Add<Button>((Panel)(object)val, new Button
		{
			Content = val3,
			Padding = new Thickness(0.0),
			Margin = new Thickness(0.0),
			HorizontalAlignment = (HorizontalAlignment)1,
			VerticalAlignment = (VerticalAlignment)1,
			Background = (Brush)(object)Brushes.Transparent,
			BorderThickness = new Thickness(0.0),
			ToolTip = val5.Text
		});
		AutomationProperties.SetName((DependencyObject)(object)val6, val5.Text);
		((ButtonBase)val6).Click += async (object _, RoutedEventArgs _) =>
		{
			await Run(Toggle);
		};
		StackPanel val7 = Row((Panel)(object)body);
		((FrameworkElement)val7).Margin = new Thickness(0.0, 10.0, 0.0, 0.0);
		Add<Ellipse>((Panel)(object)val7, new Ellipse
		{
			Width = 7.0,
			Height = 7.0,
			Fill = (Brush)(object)(ready ? StatusGreen : ((active || next > 0) ? AccentText : Muted)),
			Margin = new Thickness(0.0, 0.0, 7.0, 0.0),
			VerticalAlignment = (VerticalAlignment)1
		});
		state.TextAlignment = (TextAlignment)2;
		state.FontSize = 13.0;
		state.FontWeight = FontWeights.Medium;
		((FrameworkElement)state).Margin = new Thickness(0.0);
		Add<TextBlock>((Panel)(object)val7, state);
		connectionTime.FontSize = 13.0;
		connectionTime.Foreground = (Brush)(object)Secondary;
		connectionTime.FontWeight = FontWeights.Normal;
		((FrameworkElement)connectionTime).Margin = new Thickness(12.0, 0.0, 0.0, 0.0);
		Add<TextBlock>((Panel)(object)val7, connectionTime);
		Update();
		StackPanel val8 = new StackPanel
		{
			Orientation = (Orientation)0
		};
		Add<Border>((Panel)(object)body, new Border
		{
			Child = (UIElement)(object)val8,
			Background = (Brush)(object)Line,
			CornerRadius = new CornerRadius(12.0),
			HorizontalAlignment = (HorizontalAlignment)1,
			Margin = new Thickness(0.0, 15.0, 0.0, 16.0)
		});
		bool[] array = new bool[2] { true, false };
		foreach (bool split in array)
		{
			Button val9 = Click((Panel)(object)val8, split ? "智能" : "全局", () =>
			{
				Idle();
				Save("Smart", split);
				smart = split;
				Home();
				Note("");
			}, smart == split);
			((FrameworkElement)val9).Width = 103.0;
			((Control)val9).FontSize = 13.0;
			((FrameworkElement)val9).Height = 31.0;
			((FrameworkElement)val9).Margin = new Thickness(1.0);
			((Control)val9).Background = (Brush)(object)((smart == split) ? (IsDark() ? Green : Surface) : Brushes.Transparent);
			((Control)val9).Foreground = (Brush)(object)((smart == split) ? (IsDark() ? Brushes.White : AccentText) : Secondary);
			((FrameworkElement)val9).Tag = "Mode";
			((Control)val9).Padding = new Thickness(12.0, 4.0, 12.0, 4.0);
			((UIElement)val9).IsEnabled = !active && next == 0;
			Button val10 = val9;
			string toolTip;
			if (((UIElement)val9).IsEnabled)
			{
				toolTip = (split ? "按 IPv4 地址段智能分流" : "全部流量通过隧道");
			}
			else
			{
				toolTip = "连接中请先断开再切换模式";
			}
			((FrameworkElement)val10).ToolTip = toolTip;
			ToolTipService.SetShowOnDisabled((DependencyObject)(object)val9, true);
		}
		StackPanel val11 = new StackPanel();
		Add<Border>((Panel)(object)body, new Border
		{
			Child = (UIElement)(object)val11,
			Background = (Brush)(object)Surface,
			CornerRadius = new CornerRadius(15.0),
			Padding = new Thickness(17.0, 12.0, 17.0, 14.0),
			Margin = new Thickness(2.0, 0.0, 2.0, 0.0)
		});
		Button val12 = Click((Panel)(object)val11, "", Routes);
		((Control)val12).Background = (Brush)(object)Brushes.Transparent;
		((Control)val12).Padding = new Thickness(0.0);
		((FrameworkElement)val12).Margin = new Thickness(0.0);
		((Control)val12).HorizontalContentAlignment = (HorizontalAlignment)3;
		DockPanel p2 = (DockPanel)(((ContentControl)val12).Content = (object)new DockPanel());
		Path val13 = Icon("next", (Brush)(object)Muted, 16.0);
		DockPanel.SetDock((UIElement)(object)val13, (Dock)2);
		Add<Path>((Panel)(object)p2, val13);
		string name;
		if (active)
		{
			name = chosen?.name;
		}
		else
		{
			name = ((picked == "") ? null : Best()?.name);
		}
		FrameworkElement val14 = Region(name);
		val14.Margin = new Thickness(3.0, 0.0, 12.0, 0.0);
		DockPanel.SetDock((UIElement)(object)val14, (Dock)0);
		Add<FrameworkElement>((Panel)(object)p2, val14);
		StackPanel p3 = Add<StackPanel>((Panel)(object)p2, new StackPanel());
		((FrameworkElement)Add<TextBlock>((Panel)(object)p3, T("当前线路", 11.0))).Margin = new Thickness(0.0, 0.0, 0.0, 2.0);
		string s2;
		if (active)
		{
			s2 = chosen?.name ?? "正在连接";
		}
		else
		{
			s2 = ((picked == "") ? "自动选择线路" : (Best()?.name ?? "重新选择线路"));
		}
		TextBlock val15 = Add<TextBlock>((Panel)(object)p3, T(Label(s2), 14.0, bold: true));
		((FrameworkElement)val15).Margin = new Thickness(0.0);
		val15.TextWrapping = (TextWrapping)1;
		val15.TextTrimming = (TextTrimming)1;
		Quota();
		Add<Border>((Panel)(object)val11, new Border
		{
			Height = 1.0,
			Margin = new Thickness(0.0, 12.0, 0.0, 8.0),
			Background = (Brush)(object)Line
		});
		homeTier.FontSize = 14.0;
		DockPanel p4 = Add<DockPanel>((Panel)(object)val11, new DockPanel());
		Button val16 = B((Panel)(object)p4, "续费", () => Shop("套餐续费"));
		DockPanel.SetDock((UIElement)(object)val16, (Dock)2);
		((FrameworkElement)val16).VerticalAlignment = (VerticalAlignment)1;
		((Control)val16).Padding = new Thickness(12.0, 7.0, 12.0, 7.0);
		((Control)val16).FontSize = 12.0;
		((Control)val16).Foreground = (Brush)(object)AccentText;
		((FrameworkElement)homeTier).Margin = new Thickness(2.0, 0.0, 2.0, 0.0);
		((FrameworkElement)homeTier).VerticalAlignment = (VerticalAlignment)1;
		Add<TextBlock>((Panel)(object)p4, homeTier);
		Grid val17 = Add<Grid>((Panel)(object)val11, new Grid
		{
			Margin = new Thickness(2.0, 5.0, 2.0, 0.0)
		});
		val17.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, (GridUnitType)2)
		});
		val17.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, (GridUnitType)2)
		});
		StackPanel p5 = Add<StackPanel>((Panel)(object)val17, new StackPanel());
		((FrameworkElement)Add<TextBlock>((Panel)(object)p5, T("到期时间", 11.0))).Margin = new Thickness(0.0, 0.0, 0.0, 1.0);
		Add<TextBlock>((Panel)(object)p5, until);
		until.FontSize = 13.0;
		until.FontWeight = FontWeights.Normal;
		((FrameworkElement)until).Margin = new Thickness(0.0);
		until.Foreground = (Brush)(object)Ink;
		StackPanel val18 = Add<StackPanel>((Panel)(object)val17, new StackPanel());
		Grid.SetColumn((UIElement)(object)val18, 1);
		((FrameworkElement)Add<TextBlock>((Panel)(object)val18, T("剩余流量", 11.0))).Margin = new Thickness(0.0, 0.0, 0.0, 1.0);
		Add<TextBlock>((Panel)(object)val18, remaining);
		remaining.FontSize = 13.0;
		remaining.FontWeight = FontWeights.Normal;
		remaining.Foreground = (Brush)(object)Ink;
		((FrameworkElement)remaining).Margin = new Thickness(0.0);
	}

	private async Task CheckUpdates(bool manual)
	{
		if (updating || closing)
		{
			return;
		}
		updating = true;
		try
		{
			using HttpClient client = new HttpClient(new HttpClientHandler
			{
				AllowAutoRedirect = false,
				UseCookies = false
			})
			{
				Timeout = TimeSpan.FromMinutes(4L),
				MaxResponseContentBufferSize = 262144L
			};
			client.DefaultRequestHeaders.UserAgent.ParseAdd("OLVU/3.0-RC7");
			using JsonDocument doc = JsonDocument.Parse(await client.GetByteArrayAsync("https://ios3.cn/downloads/olvu-update.json"));
			JsonElement rootElement = doc.RootElement;
			JsonElement value2;
			int @int;
			if (!rootElement.TryGetProperty("windowsBuild", out var value))
			{
				value2 = rootElement.GetProperty("build");
				@int = value2.GetInt32();
			}
			else
			{
				@int = value.GetInt32();
			}
			int version = @int;
			if (version <= 25)
			{
				if (manual)
				{
					Note("当前已是最新版本");
				}
				return;
			}
			string file = "OLVU-Windows-" + version + ".exe";
			string expected = rootElement.GetProperty(rootElement.TryGetProperty("windowsBuild", out value2) ? "windowsHash" : "windows").GetString();
			using JsonDocument release = JsonDocument.Parse(await client.GetByteArrayAsync("https://api.github.com/repos/MM889900/vela-vpn/releases/tags/olvu-build-" + version));
			JsonElement asset = release.RootElement.GetProperty("assets").EnumerateArray().Single((JsonElement a) => a.GetProperty("name").GetString() == file);
			if (asset.GetProperty("digest").GetString() != "sha256:" + expected)
			{
				throw new InvalidDataException();
			}
			if (closing || active || next > 0 || (!manual && (busy || checking)) || (int)MessageBox.Show((Window)(object)this, "发现版本 " + version + "，下载并安装？安装器将请求管理员权限，当前为未签名测试版。", "OLVU 更新", (MessageBoxButton)4, (MessageBoxImage)64) != 6)
			{
				return;
			}
			string folder = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "OlvuRC1");
			if (!string.Equals(System.IO.Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory), folder, StringComparison.OrdinalIgnoreCase))
			{
				throw new InvalidDataException();
			}
			string path = System.IO.Path.Combine(folder, "upgrade-" + Guid.NewGuid().ToString("N") + ".exe");
			Note("正在下载更新…");
			using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5L));
			using HttpResponseMessage response = await client.GetAsync("https://ios3.cn/downloads/" + file, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
			response.EnsureSuccessStatusCode();
			long size = asset.GetProperty("size").GetInt64();
			if (size < 1 || size > 200000000 || response.Content.Headers.ContentLength != size)
			{
				throw new InvalidDataException();
			}
			using (FileStream fs = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
			{
				await using Stream input = await response.Content.ReadAsStreamAsync();
				byte[] buf = new byte[65536];
				int num;
				while ((num = await input.ReadAsync(buf, timeout.Token)) > 0)
				{
					if (fs.Length + num > size)
					{
						throw new InvalidDataException();
					}
					await fs.WriteAsync(buf.AsMemory(0, num), timeout.Token);
				}
				fs.Position = 0L;
				bool flag = fs.Length != size;
				if (!flag)
				{
					flag = Convert.ToHexStringLower(await SHA256.HashDataAsync(fs)) != expected;
				}
				if (flag)
				{
					throw new InvalidDataException();
				}
			}
			if (closing || active || next > 0 || (!manual && (busy || checking)))
			{
				File.Delete(path);
				Note("连接状态变化，请断开后重新检查");
				return;
			}
			Process.Start(new ProcessStartInfo(path)
			{
				UseShellExecute = true,
				WorkingDirectory = folder
			});
			closing = true;
			clock.Stop();
			((Component)(object)tray).Dispose();
			api?.Dispose();
			prefs.Dispose();
			Application.Current.Shutdown();
		}
		catch
		{
			if (manual && !closing)
			{
				Note("未能验证更新，请检查网络或稍后重试");
			}
		}
		finally
		{
			updating = false;
		}
	}
}
