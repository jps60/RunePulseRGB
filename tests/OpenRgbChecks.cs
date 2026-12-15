using System.Net;
using System.Net.Sockets;
using System.Text;
using RunePulseRGB;

internal static class OpenRgbChecks
{
    private static byte[] Controller(string mode)
    {
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        void Text(string text)
        {
            writer.Write((ushort)(text.Length + 1));
            writer.Write(Encoding.ASCII.GetBytes(text + "\0"));
        }
        writer.Write(0);
        writer.Write(1);
        foreach (var text in new[] { "Lamp", "Vendor", "Desk", "1", "123", "USB" }) Text(text);
        writer.Write((ushort)1);
        writer.Write(0);
        Text(mode);
        writer.Write(new byte[36]);
        writer.Write((ushort)0);
        writer.Write((ushort)1);
        Text("Zone");
        writer.Write(new byte[16]);
        writer.Write((ushort)0);
        writer.Write((ushort)2);
        Text("A"); writer.Write(0);
        Text("B"); writer.Write(1);
        writer.Write((ushort)2);
        writer.Write(new byte[] { 1,2,3,0,4,5,6,0 });
        buffer.Position = 0;
        writer.Write((int)buffer.Length);
        return buffer.ToArray();
    }

    public static void Run(Action<bool,string> check)
    {
        check(OpenRgb.Parse(Controller("Rainbow")) == null, "skip hardware modes");
        foreach (var mode in Enum.GetValues<ReleaseBehavior>()) Session(check, mode);
        Session(check, ReleaseBehavior.Automatic, changed: true);
    }

    private static void Session(Action<bool,string> check, ReleaseBehavior mode, bool changed = false)
    {
        using var pending = new ManualResetEventSlim();
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var device = new OpenRgb(((IPEndPoint)server.LocalEndpoint).Port);
        var task = Task.Run(() =>
        {
            using var peer = server.AcceptTcpClient();
            peer.ReceiveTimeout = 3000;
            using var stream = peer.GetStream();
            using var reader = new BinaryReader(stream);
            using var writer = new BinaryWriter(stream);
            byte[] Receive(int id, byte[] response = null)
            {
                if (reader.ReadUInt32() != 0x4247524f || reader.ReadInt32() != 0 || reader.ReadInt32() != id)
                    throw new Exception("Invalid OpenRGB header");
                byte[] data = reader.ReadBytes(reader.ReadInt32());
                if (response != null)
                {
                    writer.Write(0x4247524f);
                    writer.Write(0);
                    writer.Write(id);
                    writer.Write(response.Length);
                    writer.Write(response);
                }
                return data;
            }
            Receive(40, BitConverter.GetBytes(4));
            Receive(50);
            Receive(0, BitConverter.GetBytes(1));
            Receive(1, Controller("Direct"));
            check(Receive(1050).SequenceEqual(new byte[] {14,0,0,0,2,0,18,52,86,0,18,52,86,0}), "OpenRGB update");
            if (changed)
            {
                writer.Write(0x4247524f);
                writer.Write(0);
                writer.Write(100);
                writer.Write(0);
                writer.Flush();
                pending.Set();
            }
            if (!changed && mode != ReleaseBehavior.ReleaseOnly)
            {
                byte[] pixels = mode switch
                {
                    ReleaseBehavior.CustomColor => new byte[] {9,8,7,0,9,8,7,0},
                    ReleaseBehavior.TurnOff => new byte[8],
                    _ => new byte[] {1,2,3,0,4,5,6,0}
                };
                check(Receive(1050).Skip(6).SequenceEqual(pixels), "OpenRGB final LEDs " + mode);
            }
            try { check(stream.ReadByte() == -1, "OpenRGB no extra writes " + mode); }
            catch (IOException) when (changed) { /* Reset with unread notification. */ }
        });
        device.Send(0x123456);
        if (changed)
        {
            if (!pending.Wait(2000)) throw new TimeoutException();
            var field = typeof(OpenRgb).GetField("client", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            var connection = (TcpClient)field.GetValue(device)!;
            check(connection.Client.Poll(1000000, SelectMode.SelectRead), "OpenRGB change pending");
        }
        var settings = new ReleaseSettings { Color = 0x090807 };
        device.Release(mode, settings);
        device.Release(mode, settings);
        task.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
    }
}
