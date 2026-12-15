using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace RunePulseRGB;

internal sealed class Wled(IPAddress address, int count, int port = 21324) : IDevice
{
    private UdpClient client;

    internal static byte[] Frame(int color, int count)
    {
        var frame = new byte[2 + count * 3];
        frame[0] = 2; // DRGB
        frame[1] = 2; // return to previous preset after two seconds of silence
        for (int i = 2; i < frame.Length; i += 3)
        {
            frame[i] = (byte)(color >> 16);
            frame[i+1] = (byte)(color >> 8);
            frame[i+2] = (byte)color;
        }
        return frame;
    }

    public void Send(int color)
    {
        client ??= new UdpClient();
        var data = Frame(color, count);
        client.Send(data, data.Length, new IPEndPoint(address, port));
    }

    public void Release(ReleaseBehavior behavior, ReleaseSettings settings)
    {
        try
        {
            int color = settings.FinalColor(behavior);
            if (client == null || color == Lights.Idle) return;
            var data = Frame(color, count);
            data[1] = 255; // Explicit override until another command. No preset writes.
            client.Send(data, data.Length, new IPEndPoint(address, port));
        }
        finally { client?.Dispose(); client = null; }
    }
}

internal sealed class GameSense : IDevice
{
    private const string Game = "\"game\":\"RUNEPULSERGB\"";
    private const string Event = Game + ",\"event\":\"STATUS\"";
    private int port;

    internal static int ReadPort(string json)
    {
        var match = Regex.Match(json, @"""address""\s*:\s*""(?:127\.0\.0\.1|localhost):(\d{1,5})""");
        if (!ushort.TryParse(match.Groups[1].Value, out var result) || result == 0)
            throw new IOException("No local GameSense endpoint.");
        return result;
    }

    private static string Handler(string type, string zone) =>
        "{\"device-type\":\"" + type + "\",\"zone\":\"" + zone +
        "\",\"mode\":\"context-color\",\"context-frame-key\":\"status\"}";

    internal static string Binding()
    {
        var small = "zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen".Split(' ');
        var tens = "zero ten twenty thirty forty fifty sixty seventy eighty ninety one-hundred".Split(' ');
        var zones = Enumerable.Range(1, 103).Select(i => i < 20 ? small[i] :
            tens[i / 10] + (i % 10 == 0 ? "" : "-" + small[i % 10]));
        var handlers = zones.Select(zone => Handler("rgb-zoned-device", zone))
            .Append(Handler("rgb-per-key-zones", "all"));
        return "{" + Event + ",\"min_value\":0,\"max_value\":16777215,\"handlers\":[" + string.Join(",", handlers) + "]}";
    }

    internal static string Payload(int color) =>
        "{" + Event + ",\"data\":{\"value\":" + color + ",\"frame\":{\"status\":{\"red\":" +
        (color >> 16) + ",\"green\":" + ((color >> 8) & 255) + ",\"blue\":" + (color & 255) + "}}}}";

    private void Post(int endpoint, string route, string body)
    {
        var request = WebRequest.CreateHttp("http://127.0.0.1:" + endpoint + "/" + route);
        request.Proxy = null;
        request.AllowAutoRedirect = false;
        request.Timeout = request.ReadWriteTimeout = 800;
        request.Method = "POST";
        request.ContentType = "application/json";
        var bytes = Encoding.UTF8.GetBytes(body);
        request.ContentLength = bytes.Length;
        using (var stream = request.GetRequestStream()) stream.Write(bytes, 0, bytes.Length);
        using var response = (HttpWebResponse)request.GetResponse();
        if ((int)response.StatusCode >= 300) throw new IOException("GameSense rejected " + route);
    }

    public void Send(int color)
    {
        if (port == 0)
        {
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "SteelSeries");
            var path = new[] { "GG", "SteelSeries Engine 3" }.Select(dir => Path.Combine(root, dir, "coreProps.json"))
                .FirstOrDefault(File.Exists) ?? throw new IOException("Start SteelSeries GG with Engine enabled.");
            int endpoint = ReadPort(File.ReadAllText(path));
            Post(endpoint, "game_metadata", "{" + Game + ",\"game_display_name\":\"Valheim RunePulseRGB\",\"developer\":\"Swiftfingers\"}");
            Post(endpoint, "bind_game_event", Binding());
            port = endpoint;
        }
        Post(port, "game_event", Payload(color));
    }

    public void Release(ReleaseBehavior behavior, ReleaseSettings settings)
    {
        int endpoint = port;
        port = 0;
        if (endpoint == 0 || behavior == ReleaseBehavior.ReleaseOnly) return;
        int color = settings.FinalColor(behavior);
        // Engine owns the profile. A final event lasts only until its inactivity timeout.
        if (color != Lights.Idle) Post(endpoint, "game_event", Payload(color));
        else Post(endpoint, "stop_game", "{" + Game + "}");
    }
}
