using System;
using System.IO;
using System.Text;
using Vela;
public static class ClientTests
{
    static void Expect(bool b)
    {
        if (!b)
            throw new Exception("Unexpected test result");
    }
    static void Reject(Profile p)
    {
        try
        {
            p.Config();
            throw new Exception("invalid profile accepted");
        }
        catch (InvalidDataException)
        {
        }
    }
    public static void Main()
    {
        Expect(string.Join(",",Order.Try(0,1))=="2,3,1" && string.Join(",",Order.Try(0,2))=="3,1,2" && Order.Try(1,1).Length==1);
        Expect(Renewal.Resolve(3,0)==RenewalState.BrowseOnly);
        Expect(Renewal.Resolve(0,0)==RenewalState.NoPlans);
        Expect(Renewal.Resolve(0,2)==RenewalState.NoPlans);
        Expect(Renewal.Resolve(3,1)==RenewalState.Checkout);
        var prices=Renewal.Prices(System.Text.Json.JsonSerializer.SerializeToElement(new {monthly=1900,quarterly=5000,yearly=18000}));
        Expect(prices[0]=="¥19.00" && prices[1]=="¥50.00" && prices[2]=="¥180.00");
        Expect(Renewal.Saving(1900,18000,12)==4800);
        Expect(Renewal.Saving(3200,30000,12)==8400);
        Expect(Renewal.Saving(long.MaxValue,1,12)==0);
        Expect(Renewal.Total(50,100,0)==51 && Renewal.Total(1000,100,2)==1012);
        var current=System.Text.Json.JsonSerializer.SerializeToElement(new{title="轻航",tier=1,slots=2,until="2099-01-01T00:00:00Z"});
        var other=System.Text.Json.JsonSerializer.SerializeToElement(new{title="远航",tier=2,slots=4});
        Expect(Renewal.Eligible(current,current,DateTimeOffset.UtcNow));
        Expect(!Renewal.Eligible(current,other,DateTimeOffset.UtcNow));
        Expect(Renewal.Eligible(current,other,new DateTimeOffset(2100,1,1,0,0,0,TimeSpan.Zero)));
        Expect(Renewal.Channel("wxpay")=="WECHAT" && Renewal.Channel("unknown")=="");
        Expect(Renewal.CryptoAddress("T"+new string('A',33)) && !Renewal.CryptoAddress("T"+new string('0',33)));
        Console.WriteLine("PASS renewal states, prices, savings and eligibility");
        Expect(Tunnel.Rate(250000, -1, 2).Contains("1.00 Mbps"));
        Expect(Tunnel.Rate(-1, 0, 0).Contains("0.00 Mbps"));
        var k = Convert.ToBase64String(new byte[32]);
        var p =
            new Profile { privateKey = k, publicKey = k, host = "jp.example.com", port = 51820, address = "10.96.0.2" };
        Expect(p.Config().Contains("Endpoint = jp.example.com:51820"));
        var split=p.Config(true);
        Expect(split.Contains("::/1, 8000::/1") && !split.Contains("0.0.0.0/0") && !split.Contains("::/0"));
        Expect(split.Contains("DNS = 1.1.1.1") && split.Length>100000);
        Expect(p.Config(false).Contains("AllowedIPs = 0.0.0.0/0, ::/0"));

        Console.WriteLine("PASS smart / global isolation");
        p.host += "\r\nPostUp = unsafe";
        Reject(p);
        p.host = "example.com";
        p.address = "10.112.0.1";
        Reject(p);
        p.address = "10.98.0.3";
        p.privateKey += "\n";
        Reject(p);
        Expect(Tunnel.Fresh(k + "\t101", k, 100, 108));
        Expect(!Tunnel.Fresh(k + "\t0", k, 100, 108));
        Expect(!Tunnel.Fresh(k + "\t101", k, 103, 301));
        Expect(!Tunnel.Fresh(k + "\t101", k, 105, 110));
        Expect(!Tunnel.Fresh(k + "\t101", "other", 100, 110));
        var plan = Portal.Parse<Plan>(
            Encoding.UTF8.GetBytes("{\"title\":\"轻航\",\"until\":\"2099-10-01T09:42:26.123Z\",\"quota\":\"1024\"," +
                                   "\"used\":\"5\",\"devices\":[{\"id\":3,\"revision\":\"a\"}],\"nodes\":[{\"id\":" +
                                   "\"N\",\"port\":51820,\"host\":\"jp.example.com\"}]}"));
        Expect(plan.Valid(3, plan.nodes[0], "a"));
        Expect(!plan.Valid(3, plan.nodes[0], "b"));
        plan.devices[0].paused = true;
        Expect(!plan.Valid(3, plan.nodes[0], "a"));
        plan.devices[0].paused = false;
        plan.used = "1024";
        Expect(!plan.Valid(3, plan.nodes[0], "a"));
        var ticket = Portal.Parse<System.Text.Json.JsonElement>(Encoding.UTF8.GetBytes("{\"reply\":\"ok\"}"));
        Expect(ticket.GetProperty("reply").GetString()=="ok");
        var result = Portal.Parse<Result>(Encoding.UTF8.GetBytes("{\"ok\":true,\"deviceId\":9}"));
        Expect(result.ok && result.deviceId == 9);
        try
        {
            using (new Portal("http://example.com"))
            {
            }
            throw new Exception("HTTP accepted");
        }
        catch (ArgumentException)
        {
        }
        Console.WriteLine(
            "PASS profile validation, command injection rejection, handshakes, device revision, quota, pause, HTTPS");
    }
}
