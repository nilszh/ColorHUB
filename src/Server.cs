using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

// Liefert die Oberfläche, nur für diesen PC.
class Server
{
    readonly HttpListener http = new HttpListener();
    readonly int port;
    public Server(int port) { this.port = port; http.Prefixes.Add("http://localhost:" + port + "/"); }
    public void Start() { http.Start(); new Thread(Loop) { IsBackground = true, Name = "Webserver" }.Start(); }
    public void Stop() { try { http.Close(); } catch { } }

    void Loop()
    {
        while (http.IsListening)
        {
            HttpListenerContext c;
            try { c = http.GetContext(); } catch { return; }
            ThreadPool.QueueUserWorkItem(delegate { try { Answer(c); } catch (Exception e) { Store.Log("Webserver: " + e.Message); try { c.Response.Abort(); } catch { } } });
        }
    }

    void Answer(HttpListenerContext c)
    {
        string path = c.Request.Url.AbsolutePath, type = "application/json"; byte[] b; int code = 200;
        // Fremde Webseiten können den Kopf X-Hub nicht setzen und haben einen anderen Host.
        bool here = c.Request.IsLocal && c.Request.UserHostName == "localhost:" + port;
        if (!here || path.StartsWith("/api/") && c.Request.Headers["X-Hub"] != "local") { code = 403; b = Json(new { error = "Nicht erlaubt" }); }
        else if (path == "/") { type = "text/html; charset=utf-8"; b = Page(); c.Response.Headers["Content-Security-Policy"] = "default-src 'self'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; frame-ancestors 'none'"; }
        else try { b = Json(Api(path, c.Request)); } catch (Exception e) { code = 400; b = Json(new { error = e.Message }); }
        c.Response.StatusCode = code; c.Response.ContentType = type; c.Response.Headers["Cache-Control"] = "no-store"; c.Response.Headers["X-Content-Type-Options"] = "nosniff";
        c.Response.ContentLength64 = b.Length; c.Response.OutputStream.Write(b, 0, b.Length); c.Response.Close();
    }

    static object Api(string path, HttpListenerRequest q)
    {
        bool post = q.HttpMethod == "POST";
        if (path == "/api/save" && post) Store.Save(new JavaScriptSerializer().Deserialize<Settings>(Body(q)));
        else if (path == "/api/rescan" && post) Light.Rescan();
        else if (path == "/api/autostart" && post) Program.SetAutostart(Body(q) == "true");
        else if ((path == "/api/ram/setup" || path == "/api/ram/remove") && post) Ram.Setup(path.EndsWith("setup"));
        else if (path == "/api/programs") return new { programs = Programs.List() };
        else if ((path == "/api/programs/off" || path == "/api/programs/on") && post)
        {
            Programs.Switch(new JavaScriptSerializer().Deserialize<string[]>(Body(q)), path.EndsWith("off"));
            return new { programs = Programs.List() };
        }
        else if (path == "/api/update/search" && post) Updates.Search(true);
        else if (path == "/api/update/older" && post) return Updates.Older();
        else if (path == "/api/update/seen" && post) Updates.Seen();
        else if (path == "/api/update/install" && post) Updates.Install(new JavaScriptSerializer().Deserialize<string>(Body(q)));
        else if (path != "/api/state") throw new Exception("Unbekannter Aufruf");
        return new { settings = Store.Now, light = Light.State(), fans = Fans.State(), autostart = Program.Autostart(), version = Program.Version, update = Updates.State() };
    }

    static string Body(HttpListenerRequest q)
    {
        if (q.ContentLength64 < 0 || q.ContentLength64 > 200000) throw new Exception("Zu viele Daten");
        using (var r = new StreamReader(q.InputStream, Encoding.UTF8)) return r.ReadToEnd();
    }
    static byte[] Json(object o) { return Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(o)); }
    static byte[] Page() { using (var s = typeof(Server).Assembly.GetManifestResourceStream("app.html")) using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); } }
}
