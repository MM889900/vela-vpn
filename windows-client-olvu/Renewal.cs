using System;
using System.Linq;
using System.Text.Json;
namespace Vela;

public enum RenewalState { NoPlans, BrowseOnly, Checkout }
public static class Renewal {
 public static RenewalState Resolve(int plans,int methods) =>
     plans==0 ? RenewalState.NoPlans : methods==0 ? RenewalState.BrowseOnly : RenewalState.Checkout;
 public static int[] Months => new[]{1,3,12};
 public static string PriceKey(int months)=>months switch{1=>"monthly",3=>"quarterly",12=>"yearly",_=>throw new ArgumentException("period")};
 public static string Value(JsonElement data,string key)=>data.ValueKind==JsonValueKind.Object&&data.TryGetProperty(key,out var v)?v.ToString():"";
 public static long Price(JsonElement data,string key)=>long.TryParse(Value(data,key),out var fen)?fen:-1;
 public static long Saving(long monthly,long price,int months){
     if(monthly<=0||price<=0||(months!=3&&months!=12))return 0;
     try{return Math.Max(0,checked(monthly*months-price));}catch(OverflowException){return 0;}
 }
 public static bool Active(string until,DateTimeOffset now)=>DateTimeOffset.TryParse(until,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.AssumeUniversal,out var end)&&end>now;
 public static bool Eligible(JsonElement current,JsonElement plan,DateTimeOffset now)=>
     !Active(Value(current,"until"),now)||(Value(current,"title")==Value(plan,"title")&&Value(current,"tier")==Value(plan,"tier")&&Value(current,"slots")==Value(plan,"slots"));
 public static long Total(long price,long bps,long fixedFen){
     if(price<=0||bps<0||fixedFen<0)throw new ArgumentException("price");
     return checked(price+(long)decimal.Round((decimal)price*bps/10000m,0,MidpointRounding.AwayFromZero)+fixedFen);
 }
 public static string Channel(string s)=>s switch{"alipay" or "ALIPAY"=>"ALIPAY","wxpay" or "wechat" or "WECHAT"=>"WECHAT","USDT"=>"USDT",_=>""};
 public static string ChannelLabel(string s)=>s switch{"ALIPAY"=>"支付宝","WECHAT"=>"微信支付","USDT"=>"USDT · TRC20",_=>"未知渠道"};
 public static bool CryptoAddress(string s)=>System.Text.RegularExpressions.Regex.IsMatch(s??"",@"\AT[1-9A-HJ-NP-Za-km-z]{33}\z");
 public static bool PositiveAmount(string s)=>decimal.TryParse(s,System.Globalization.NumberStyles.AllowDecimalPoint,System.Globalization.CultureInfo.InvariantCulture,out var v)&&v>0;
 public static string[] Prices(JsonElement plan) =>
     new[]{"monthly","quarterly","yearly"}.Select(key=>{
         if(!plan.TryGetProperty(key,out var value) || !long.TryParse(value.ToString(),out var fen) || fen<0)
             return "暂无报价";
         return "¥"+(fen/100m).ToString("F2",System.Globalization.CultureInfo.InvariantCulture);
     }).ToArray();
}
