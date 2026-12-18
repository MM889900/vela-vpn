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
        Expect(Tunnel.Rate(250000, -1, 2).Contains("1.00 Mbps"));
        Expect(Tunnel.Rate(-1, 0, 0).Contains("0.00 Mbps"));
        var k = Convert.ToBase64String(new byte[32]);
        var p =
            new Profile { privateKey = k, publicKey = k, host = "jp.example.com", port = 51820, address = "10.96.0.2" };
        Expect(p.Config().Contains("Endpoint = jp.example.com:51820"));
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
