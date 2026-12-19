package cn.ios3.vela;

import java.net.URI;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.Instant;
import java.util.Locale;

final class MobileCommercePolicy {
    private MobileCommercePolicy() {}
    static int months(int index) {
        if(index<0||index>2)throw new IllegalArgumentException("period");
        return new int[]{1,3,12}[index];
    }
    static String priceKey(int months) {
        switch(months){case 1:return "monthly";case 3:return "quarterly";case 12:return "yearly";default:throw new IllegalArgumentException("period");}
    }
    static String period(int months) {
        switch(months){case 1:return "月付";case 3:return "季付";case 12:return "年付";default:return "未知周期";}
    }
    static long total(long baseFen,long bps,long fixedFen) {
        if(baseFen<=0||bps<0||fixedFen<0)throw new IllegalArgumentException("price");
        // Identical to the server's positive Math.round(base * bps / 10000).
        long fee=BigDecimal.valueOf(baseFen).multiply(BigDecimal.valueOf(bps))
          .divide(BigDecimal.valueOf(10000),0,RoundingMode.HALF_UP).longValueExact();
        return Math.addExact(Math.addExact(baseFen,fee),fixedFen);
    }
    static long saving(long monthlyFen,long periodFen,int months){
        if(monthlyFen<=0||periodFen<=0||(months!=3&&months!=12))return 0;
        try{return Math.max(0,Math.subtractExact(Math.multiplyExact(monthlyFen,months),periodFen));}
        catch(ArithmeticException ex){return 0;}
    }
    static String money(long fen){return "¥"+BigDecimal.valueOf(fen,2).toPlainString();}
    static String channel(String kind){
        switch(kind){case "alipay":case "ALIPAY":return "ALIPAY";case "wxpay":case "WECHAT":return "WECHAT";case "USDT":return "USDT";default:return "";}
    }
    static String channelLabel(String c){
        switch(c){case "ALIPAY":return "支付宝";case "WECHAT":return "微信支付";case "USDT":return "USDT · TRC20";default:return "未知渠道";}
    }
    static String host(String raw) {
        try {
            URI u=URI.create(raw);
            if(!"https".equalsIgnoreCase(u.getScheme())||u.getHost()==null||u.getUserInfo()!=null||u.getRawAuthority()==null)return "";
            return u.getHost();
        }catch(IllegalArgumentException ex){return "";}
    }
    static boolean cryptoAddress(String s){return s!=null&&s.matches("T[1-9A-HJ-NP-Za-km-z]{33}");}
    static boolean positiveAmount(String s){try{return new BigDecimal(s).signum()>0;}catch(Exception ex){return false;}}
    static boolean active(String end,long now){
        try{return Instant.parse(end).toEpochMilli()>now;}catch(Exception ex){return false;}
    }
    static boolean allowedPlan(String until,String currentTitle,int currentTier,int currentSlots,String title,int tier,int slots,long now){
        return !active(until,now)||(currentTitle.equals(title)&&currentTier==tier&&currentSlots==slots);
    }
    static String orderStatus(String s){
        switch(s){case "PENDING":return "待支付";case "PAID":return "已支付";case "CANCELED":case "CANCELLED":return "已取消";case "EXPIRED":return "已过期";case "REFUNDED":return "已退款";default:return "待核实";}
    }
}
