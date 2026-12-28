using System;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Vela;

public static class Renewal
{
	public static int[] Months => new int[3] { 1, 3, 12 };

	public static RenewalState Resolve(int plans, int methods)
	{
		if (plans != 0)
		{
			if (methods != 0)
			{
				return RenewalState.Checkout;
			}
			return RenewalState.BrowseOnly;
		}
		return RenewalState.NoPlans;
	}

	public static string PriceKey(int months)
	{
		return months switch
		{
			1 => "monthly", 
			3 => "quarterly", 
			12 => "yearly", 
			_ => throw new ArgumentException("period"), 
		};
	}

	public static string Value(JsonElement data, string key)
	{
		if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty(key, out var value))
		{
			return "";
		}
		return value.ToString();
	}

	public static long Price(JsonElement data, string key)
	{
		if (!long.TryParse(Value(data, key), out var result))
		{
			return -1L;
		}
		return result;
	}

	public static long Saving(long monthly, long price, int months)
	{
		if (monthly <= 0 || price <= 0 || (months != 3 && months != 12))
		{
			return 0L;
		}
		try
		{
			return Math.Max(0L, checked(monthly * months - price));
		}
		catch (OverflowException)
		{
			return 0L;
		}
	}

	public static bool Active(string until, DateTimeOffset now)
	{
		if (DateTimeOffset.TryParse(until, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var result))
		{
			return result > now;
		}
		return false;
	}

	public static bool Eligible(JsonElement current, JsonElement plan, DateTimeOffset now)
	{
		if (Active(Value(current, "until"), now))
		{
			if (Value(current, "title") == Value(plan, "title") && Value(current, "tier") == Value(plan, "tier"))
			{
				return Value(current, "slots") == Value(plan, "slots");
			}
			return false;
		}
		return true;
	}

	public static long Total(long price, long bps, long fixedFen)
	{
		if (price <= 0 || bps < 0 || fixedFen < 0)
		{
			throw new ArgumentException("price");
		}
		return checked(price + (long)decimal.Round((decimal)price * (decimal)bps / 10000m, 0, MidpointRounding.AwayFromZero) + fixedFen);
	}

	public static string Channel(string s)
	{
		switch (s)
		{
		case "alipay":
		case "ALIPAY":
			return "ALIPAY";
		case "wxpay":
		case "wechat":
		case "WECHAT":
			return "WECHAT";
		case "USDT":
			return "USDT";
		default:
			return "";
		}
	}

	public static string ChannelLabel(string s)
	{
		return s switch
		{
			"ALIPAY" => "支付宝", 
			"WECHAT" => "微信支付", 
			"USDT" => "USDT · BEP20 (BSC)", 
			_ => "未知渠道", 
		};
	}

	public static bool CryptoAddress(string s)
	{
		return Regex.IsMatch(s ?? "", "\\A0x[a-fA-F0-9]{40}\\z");
	}

	public static bool PositiveAmount(string s)
	{
		if (decimal.TryParse(s, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var result))
		{
			return result > 0m;
		}
		return false;
	}

	public static string[] Prices(JsonElement plan)
	{
		return new string[3] { "monthly", "quarterly", "yearly" }.Select((string key) => (!plan.TryGetProperty(key, out var value) || !long.TryParse(value.ToString(), out var result) || result < 0) ? "暂无报价" : ("¥" + ((decimal)result / 100m).ToString("F2", CultureInfo.InvariantCulture))).ToArray();
	}
}
