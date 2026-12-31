using System;
using System.IO;
using System.Linq;
using System.Threading;
using Luma;

class Test
{
    static void Main(string[] a)
    {
        Engine.Bin = Path.GetFullPath("build/Luma/bin");
        var dir = "build/tests";
        Directory.CreateDirectory(dir);
        var ct = CancellationToken.None;
        Action<string> gen = args => Engine.Run("ffmpeg", "-v error -y -f lavfi -i " + args, ct);
        gen("color=cyan:s=321x241:d=1 -frames:v 1 ../../../build/tests/Test.png");
        gen("testsrc2=s=320x240:d=1 -c:v libvpx-vp9 -cpu-used 6 ../../../build/tests/Copy.webm");
        gen("sine=frequency=500:duration=1 ../../../build/tests/Ton.wav");
        gen("testsrc2=s=640x360:r=30:d=2 -f lavfi -i sine=frequency=510:duration=2 -c:v libx264 -preset ultrafast -c:a aac " + Engine.Q(Path.GetFullPath(dir + "/Grüße 100%.mp4")));
        var vp = Engine.Read(Path.GetFullPath(dir + "/Copy.webm"), ct);
        var v = Engine.Read(Path.GetFullPath(dir + "/Grüße 100%.mp4"), ct);
        var im = Engine.Read(Path.GetFullPath(dir + "/Test.png"), ct);
        var au = Engine.Read(Path.GetFullPath(dir + "/Ton.wav"), ct);
        Console.WriteLine(v.Kind + " " + im.Kind + " " + au.Kind);
        Action<Info, Options> check = (m, o) =>
        {
            string name = o.Format + " " + o.Codec + " " + m.Kind + " " + o.Device;
            if (a.Length > 0 && !a.Contains(o.Format))
                return;
            try
            {
                var result = Engine.Convert(m, o, Path.GetFullPath(dir + "/out"), new string[0], ct, (x, y) =>
                {
                });
                var r = Engine.Read(result, ct);
                if (o.Kind == 1 ? r.Audio == null : r.Video == null)
                    throw new Exception("Ausgabespur fehlt");
                Console.WriteLine("OK " + name + " " + r.Video + " " + r.Audio + " " + r.Duration + " " + r.W + "x" + r.H);
                File.Delete(result);
            }
            catch (Exception e)
            {
                Environment.ExitCode = 1;
                Console.WriteLine("FAIL " + name + "\n" + e.Message);
            }
        };
        for (int i = 0; i < 3; i++)
            foreach (string f in Options.Types[i])
                foreach (string c in Options.Codecs(f))
                {
                    var o = new Options
                    {
                        Kind = i,
                        Format = f,
                        Codec = c,
                        Speed = 0,
                        Length = .45,
                        Device = "CPU"
                    };
                    check(o.CopyStreams && f == "WebM" ? vp : v, o);
                }

        foreach (var c in new[]
        {
            "H.264",
            "HEVC",
            "AV1"
        }

        )
        {
            if (Engine.Test("amf", c))
                check(v, new Options { Codec = c, Device = "amf" });
            else
                Console.WriteLine("amf unsupported " + c);
        }

        check(im, new Options { Length = 1.5 });
        check(im, new Options { Kind = 2, Format = "GIF", Length = .5 });
        check(au, new Options { });
        var folder = Path.GetFullPath(dir + "/special");
        var src = new CancellationTokenSource();
        Directory.CreateDirectory(folder);
        string proof = Path.Combine(folder, Path.GetFileName(v.Path));
        if (!File.Exists(proof))
            File.Copy(v.Path, proof);
        string fallback = "";
        string copy = Engine.Convert(v, new Options { Device = "Auto" }, folder, new[] { "nvenc_unavailable" }, ct, (x, y) => fallback = y);
        if (fallback != "CPU" || copy == proof || !File.ReadAllBytes(proof).SequenceEqual(File.ReadAllBytes(v.Path)))
            throw new Exception("FAIL fallback or overwrite");
        Console.WriteLine("OK fallback + existing file protected");
        try
        {
            Engine.Convert(im, new Options { Codec = "AV1", Length = 1000 }, folder, new string[0], src.Token, (x, y) => src.CancelAfter(140));
            throw new Exception("FAIL no cancellation");
        }
        catch (OperationCanceledException)
        {
            if (Directory.GetFiles(folder, ".luma-*").Length > 0)
                throw;
            Console.WriteLine("OK cancellation");
        }

        try
        {
            Engine.Convert(im, new Options { Kind = 1, Format = "MP3", Codec = "MP3" }, folder, new string[0], ct, (x, y) =>
            {
            });
            throw new Exception("FAIL missing audio");
        }
        catch (Exception e)
        {
            if (!e.Message.Contains("Tonspur"))
                throw;
            Console.WriteLine("OK rejected missing audio");
        }

        check(v, new Options { Normalize = true, Start = .2, Length = 1, Height = 720, Rotate = 1, Fps = 25 });
    }
}
