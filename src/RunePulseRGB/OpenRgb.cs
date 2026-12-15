using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace RunePulseRGB;

// OpenRGB SDK protocol 1. Leave hardware modes and saved profiles alone.
internal sealed class OpenRgb(int port = 6742) : IDevice
{
    private TcpClient client;
    private BinaryReader input;
    private BinaryWriter output;
    private readonly Dictionary<int, byte[]> originals = new();
    private readonly Dictionary<int, byte[]> frames = new();
    private const uint Magic = 0x4247524f; // ORGB, little endian

    private void Write(int index, int id, byte[] data)
    {
        output.Write(Magic);
        output.Write(index);
        output.Write(id);
        output.Write(data.Length);
        output.Write(data);
        output.Flush();
    }

    private byte[] Request(int index, int id, byte[] data)
    {
        Write(index, id, data);
        if (input.ReadUInt32() != Magic || input.ReadInt32() != index || input.ReadInt32() != id)
            throw new InvalidDataException("Unexpected OpenRGB response.");
        int length = input.ReadInt32();
        if (length < 4 || length > 8 * 1024 * 1024) throw new InvalidDataException("Invalid SDK payload size.");
        byte[] response = input.ReadBytes(length);
        if (response.Length != length) throw new EndOfStreamException();
        return response;
    }

    internal static byte[] Parse(byte[] data)
    {
        using var stream = new MemoryStream(data);
        using var reader = new BinaryReader(stream);
        string Text() => Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadUInt16())).TrimEnd('\0');
        if (reader.ReadInt32() != data.Length) throw new InvalidDataException("Invalid controller size.");
        reader.ReadInt32(); // device type
        for (int i = 0; i < 6; i++) Text(); // name, vendor, description, version, serial, location
        int modes = reader.ReadUInt16(), active = reader.ReadInt32();
        bool direct = false;
        for (int i = 0; i < modes; i++)
        {
            string name = Text();
            if (i == active) direct = name.Equals("Direct", StringComparison.OrdinalIgnoreCase);
            stream.Position += 9 * 4; // mode properties in protocol 1
            int colors = reader.ReadUInt16();
            stream.Position += colors * 4;
        }
        if (!direct) return null;
        int zones = reader.ReadUInt16();
        for (int i = 0; i < zones; i++)
        {
            Text();
            stream.Position += 16;
            int matrixBytes = reader.ReadUInt16();
            stream.Position += matrixBytes;
        }
        int leds = reader.ReadUInt16();
        for (int i = 0; i < leds; i++) { Text(); reader.ReadUInt32(); }
        int count = reader.ReadUInt16();
        if (count == 0 || count != leds) return null;
        if (stream.Length - stream.Position != count * 4) throw new InvalidDataException("Invalid LED data.");
        // UpdateLEDs takes a length-prefixed array of RGBX pixels.
        var frame = new byte[6 + 4 * count];
        BitConverter.GetBytes(frame.Length).CopyTo(frame, 0);
        BitConverter.GetBytes((ushort)count).CopyTo(frame, 4);
        Buffer.BlockCopy(data, (int)stream.Position, frame, 6, 4 * count);
        return frame;
    }

    private void Connect()
    {
        client = new TcpClient { NoDelay = true, ReceiveTimeout = 1000, SendTimeout = 1000 };
        if (!client.ConnectAsync(IPAddress.Loopback, port).Wait(1200)) throw new TimeoutException("OpenRGB unavailable.");
        var stream = client.GetStream();
        input = new BinaryReader(stream);
        output = new BinaryWriter(stream);
        var version = BitConverter.GetBytes(1);
        if (BitConverter.ToInt32(Request(0, 40, version), 0) < 1) throw new IOException("OpenRGB SDK v1 required.");
        Write(0, 50, Encoding.ASCII.GetBytes("RunePulseRGB\0"));
        int devices = BitConverter.ToInt32(Request(0, 0, Array.Empty<byte>()), 0);
        if (devices < 0 || devices > 256) throw new IOException("Invalid OpenRGB device count.");
        for (int i = 0; i < devices; i++)
        {
            var saved = Parse(Request(i, 1, version));
            if (saved == null) continue;
            originals.Add(i, saved);
            frames.Add(i, (byte[])saved.Clone());
        }
        if (frames.Count == 0) throw new IOException("No OpenRGB controllers in Direct mode.");
    }

    private void Close()
    {
        client?.Dispose();
        client = null;
        originals.Clear();
        frames.Clear();
    }

    public void Send(int color)
    {
        try
        {
            if (client == null) Connect();
            // A device-list change invalidates controller indices. Re-enumerate before writing again.
            if (client.Client.Poll(0, SelectMode.SelectRead)) throw new IOException("OpenRGB connection or device list changed.");
            foreach (var pair in frames)
            {
                var pixels = pair.Value;
                for (int i = 6; i < pixels.Length; i += 4)
                {
                    pixels[i] = (byte)(color >> 16);
                    pixels[i + 1] = (byte)(color >> 8);
                    pixels[i + 2] = (byte)color;
                    pixels[i + 3] = 0;
                }
                Write(pair.Key, 1050, pixels);
            }
        }
        catch { Close(); throw; }
    }

    public void Release(ReleaseBehavior behavior, ReleaseSettings settings)
    {
        try
        {
            // Never reconnect to write an old snapshot to a new device list.
            if (client == null || behavior == ReleaseBehavior.ReleaseOnly ||
                client.Client.Poll(0, SelectMode.SelectRead)) return;
            int color = settings.FinalColor(behavior);
            if (color != Lights.Idle) Send(color);
            else foreach (var pair in originals) Write(pair.Key, 1050, pair.Value);
        }
        finally { Close(); }
    }
}
