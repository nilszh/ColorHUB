using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;

// Ein Gerät, wie OpenRGB es meldet.
class RgbZone { public string Name; public int Min, Max, Leds; }
class RgbDevice { public int Index, Type, Leds; public string Name; public List<RgbZone> Zones = new List<RgbZone>(); }

// Spricht mit OpenRGB über dessen Netzwerk-Schnittstelle, Protokoll 3 (Documentation/OpenRGBSDK.md).
// Nicht für mehrere Threads gedacht: Nur der Licht-Thread benutzt sie.
class RgbClient : IDisposable
{
    const int Version = 3, MaxPacket = 4 * 1024 * 1024;
    readonly TcpClient tcp;
    readonly NetworkStream net;
    public bool ListChanged; // OpenRGB hat eine neue Geräteliste angekündigt
    int version;

    public RgbClient(int port)
    {
        tcp = new TcpClient();
        try
        {
            tcp.Connect("127.0.0.1", port);
            tcp.NoDelay = true;
            net = tcp.GetStream();
            net.ReadTimeout = 5000; net.WriteTimeout = 5000;
            Send(0, 40, BitConverter.GetBytes(Version));
            version = Math.Min(Version, BitConverter.ToInt32(Wait(40), 0));
            if (version < 3) throw new IOException("OpenRGB ist zu alt");
            Send(0, 50, Encoding.ASCII.GetBytes("ColorHUB\0"));
        }
        catch { tcp.Close(); throw; }
    }

    public void Dispose() { tcp.Close(); }

    void Send(int device, int id, byte[] data)
    {
        var m = new MemoryStream();
        var w = new BinaryWriter(m);
        w.Write(Encoding.ASCII.GetBytes("ORGB")); w.Write(device); w.Write(id); w.Write(data.Length); w.Write(data);
        net.Write(m.GetBuffer(), 0, (int)m.Length);
    }

    byte[] Bytes(int n)
    {
        var b = new byte[n];
        for (int at = 0; at < n; ) { int r = net.Read(b, at, n - at); if (r <= 0) throw new IOException("OpenRGB hat die Verbindung getrennt"); at += r; }
        return b;
    }

    int Read(out byte[] data)
    {
        var h = Bytes(16);
        if (Encoding.ASCII.GetString(h, 0, 4) != "ORGB") throw new IOException("Unerwartete Antwort von OpenRGB");
        int id = BitConverter.ToInt32(h, 8), size = BitConverter.ToInt32(h, 12);
        if (size < 0 || size > MaxPacket) throw new IOException("Antwort von OpenRGB ist zu groß");
        data = Bytes(size);
        if (id == 100) ListChanged = true;
        return id;
    }

    byte[] Wait(int want) { byte[] d; while (Read(out d) != want) { } return d; }

    // Holt ab, was OpenRGB von selbst schickt.
    public void Poll()
    {
        if (tcp.Client.Poll(0, SelectMode.SelectRead) && tcp.Available == 0) throw new IOException("OpenRGB wurde beendet");
        byte[] d; while (tcp.Available >= 16) Read(out d);
    }

    public List<RgbDevice> List()
    {
        ListChanged = false;
        Send(0, 0, new byte[0]);
        int n = BitConverter.ToInt32(Wait(0), 0);
        var l = new List<RgbDevice>();
        for (int i = 0; i < n; i++) { Send(i, 1, BitConverter.GetBytes(version)); l.Add(Parse(i, Wait(1))); }
        return l;
    }

    static string Str(BinaryReader r) { return Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16())).TrimEnd('\0'); }

    static RgbDevice Parse(int index, byte[] data)
    {
        var r = new BinaryReader(new MemoryStream(data));
        r.ReadInt32();
        var d = new RgbDevice { Index = index, Type = r.ReadInt32(), Name = Str(r) };
        for (int i = 0; i < 5; i++) Str(r); // Hersteller, Beschreibung, Version, Seriennummer, Ort
        int modes = r.ReadUInt16(); r.ReadInt32();
        for (int i = 0; i < modes; i++) { Str(r); r.ReadBytes(12 * 4); r.ReadBytes(4 * r.ReadUInt16()); }
        int zones = r.ReadUInt16();
        for (int i = 0; i < zones; i++)
        {
            var z = new RgbZone { Name = Str(r) };
            r.ReadInt32(); z.Min = r.ReadInt32(); z.Max = r.ReadInt32(); z.Leds = r.ReadInt32();
            r.ReadBytes(r.ReadUInt16());
            d.Zones.Add(z);
        }
        int leds = r.ReadUInt16();
        for (int i = 0; i < leds; i++) { Str(r); r.ReadInt32(); }
        d.Leds = r.ReadUInt16();
        return d;
    }

    // Schaltet auf direkte Steuerung. Sie ist nach einem Neustart des PCs wieder weg, nichts wird im Gerät gespeichert.
    public void Direct(int device) { Send(device, 1100, new byte[0]); }

    public void Resize(int device, int zone, int leds)
    {
        var m = new MemoryStream(); var w = new BinaryWriter(m);
        w.Write(zone); w.Write(leds);
        Send(device, 1000, m.ToArray());
    }

    public void Paint(RgbDevice d, int rgb)
    {
        var m = new MemoryStream(); var w = new BinaryWriter(m);
        w.Write(4 + 2 + 4 * d.Leds); w.Write((ushort)d.Leds);
        int bgr = (rgb & 0xFF) << 16 | rgb & 0xFF00 | rgb >> 16 & 0xFF;
        for (int i = 0; i < d.Leds; i++) w.Write(bgr);
        Send(d.Index, 1050, m.ToArray());
    }
}
