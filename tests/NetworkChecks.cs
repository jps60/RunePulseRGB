using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using RunePulseRGB;

internal static class NetworkChecks
{
    public static void Run(Action<bool,string> check)
    {
        var settings = new ReleaseSettings { Color = 0x010203 };
        foreach (var mode in Enum.GetValues<ReleaseBehavior>())
        {
            int final = mode == ReleaseBehavior.TurnOff ? 0 :
                mode == ReleaseBehavior.CustomColor ? 0x010203 : Lights.Idle;
            using var udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            udp.Client.ReceiveTimeout = 1500;
            var source = new IPEndPoint(IPAddress.Any, 0);
            var strip = new Wled(IPAddress.Loopback, 2, ((IPEndPoint)udp.Client.LocalEndPoint).Port);
            strip.Send(0x123456);
            check(udp.Receive(ref source).SequenceEqual(Wled.Frame(0x123456, 2)), "WLED timed frame " + mode);
            strip.Release(mode, settings);
            strip.Release(mode, settings);
            if (final != Lights.Idle)
            {
                var expected = Wled.Frame(final, 2);
                expected[1] = 255;
                check(udp.Receive(ref source).SequenceEqual(expected), "WLED override " + mode);
            }
            check(!udp.Client.Poll(20000, SelectMode.SelectRead), "WLED no extra writes " + mode);

            using var server = new TcpListener(IPAddress.Loopback, 0);
            server.Start();
            var engine = new GameSense();
            typeof(GameSense).GetField("port", BindingFlags.NonPublic | BindingFlags.Instance)!
                .SetValue(engine, ((IPEndPoint)server.LocalEndpoint).Port);
            var task = Task.Run(() => engine.Release(mode, settings));
            if (mode != ReleaseBehavior.ReleaseOnly)
            {
                using var peer = server.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
                peer.ReceiveTimeout = 2000;
                var stream = peer.GetStream();
                using var reader = new StreamReader(stream, Encoding.ASCII);
                var route = reader.ReadLine();
                int size = 0;
                while (reader.ReadLine() is { Length: > 0 } line)
                    if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                        size = int.Parse(line.Split(':')[1]);
                var body = new char[size];
                reader.ReadBlock(body, 0, size);
                check(final == Lights.Idle ? route.Contains("/stop_game ") :
                    route.Contains("/game_event ") && new string(body) == GameSense.Payload(final), "GameSense " + mode);
                stream.Write(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"));
            }
            task.WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
            engine.Release(mode, settings);
            check(!server.Pending(), "GameSense no extra events " + mode);
        }
    }
}
