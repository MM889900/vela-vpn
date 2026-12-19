package cn.ios3.vela;

import static cn.ios3.vela.MobileCommercePolicy.*;

public final class MobileCommercePolicyTest {
    static void eq(Object a,Object b){if(!a.equals(b))throw new AssertionError(a+" != "+b);}
    static void check(boolean b){if(!b)throw new AssertionError();}
    public static void main(String[] args){
        eq(months(0),1);eq(months(1),3);eq(months(2),12);eq(priceKey(12),"yearly");
        eq(total(1000,100,2),1012L);eq(total(199,250,3),207L);eq(total(1001,500,0),1051L);
        eq(total(50,100,0),51L);eq(money(1234),"¥12.34");
        eq(saving(1900,18000,12),4800L);eq(saving(3200,30000,12),8400L);
        eq(saving(1900,5200,3),500L);eq(saving(0,200,12),0L);eq(saving(100,150,1),0L);
        eq(saving(100,350,3),0L);eq(saving(Long.MAX_VALUE,100,12),0L);
        eq(channel("wxpay"),"WECHAT");eq(channel("alipay"),"ALIPAY");eq(channel("unknown"),"");
        eq(host("https://pay.example.com/checkout?a=1"),"pay.example.com");
        for(String url:new String[]{"http://pay.example.com","javascript:alert(1)","https://pay.example.com@evil.invalid","file:///tmp/pay","//pay.example.com","https:///pay"})eq(host(url),"");
        check(positiveAmount("1.0001"));check(!positiveAmount("-1"));check(!positiveAmount("NaN"));
        check(cryptoAddress("T"+"A".repeat(33)));check(!cryptoAddress("T"+"0".repeat(33)));
        long now=java.time.Instant.parse("2026-12-19T00:00:00Z").toEpochMilli();
        check(allowedPlan("2027-01-01T00:00:00Z","轻航",1,3,"轻航",1,3,now));
        check(!allowedPlan("2027-01-01T00:00:00Z","轻航",1,3,"远航",2,5,now));
        check(allowedPlan("2026-01-01T00:00:00Z","轻航",1,3,"远航",2,5,now));
        eq(orderStatus("PAID"),"已支付");eq(orderStatus("PENDING"),"待支付");eq(orderStatus("SOMETHING"),"待核实");
        try{total(-1,0,0);throw new AssertionError();}catch(IllegalArgumentException expected){}
        System.out.println("Mobile commerce policy checks passed");
    }
}
