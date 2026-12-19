using System;
using System.Linq;
using System.Text.Json;
namespace Vela;

public enum RenewalState { NoPlans, BrowseOnly, Checkout }
public static class Renewal {
 public static RenewalState Resolve(int plans,int methods) =>
     plans==0 ? RenewalState.NoPlans : methods==0 ? RenewalState.BrowseOnly : RenewalState.Checkout;
 public static string[] Prices(JsonElement plan) =>
     new[]{"monthly","quarterly","yearly"}.Select(key=>{
         if(!plan.TryGetProperty(key,out var value) || !long.TryParse(value.ToString(),out var fen) || fen<0)
             return "暂无报价";
         return "¥"+(fen/100m).ToString("F2",System.Globalization.CultureInfo.InvariantCulture);
     }).ToArray();
}
