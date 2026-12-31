using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Luma
{
    public class Options
    {
        public int Kind, Quality = 1, Height, Fps, Rate, Channels, Speed = 1, Seconds = 5, AudioK, Rotate, Width;
        public string Format = "MP4", Codec = "H.264", Device = "Auto";
        public double Start, Length;
        public bool Mute, Clean = true, Normalize;
        public Options Copy()
        {
            return (Options)MemberwiseClone();
        }

        public bool Animated
        {
            get
            {
                return Kind == 2 && (Format == "GIF" || Format == "WebP animiert" || Format == "APNG");
            }
        }

        public bool CopyStreams
        {
            get
            {
                return Codec == "Kopieren";
            }
        }

        public bool Hardware
        {
            get
            {
                return Kind == 0 && (Codec == "H.264" || Codec == "HEVC" || Codec == "AV1");
            }
        }

        public string Ext
        {
            get
            {
                return Format.Split(' ')[0].ToLowerInvariant();
            }
        }

        public static string[][] Types =
        {
            new[]
            {
                "MP4",
                "MKV",
                "MOV",
                "WebM",
                "AVI",
                "M4V",
                "TS",
                "FLV",
                "WMV",
                "MPG",
                "OGV"
            },
            new[]
            {
                "MP3",
                "WAV",
                "FLAC",
                "M4A",
                "AAC",
                "OGG",
                "Opus",
                "AIFF",
                "WMA",
                "AC3",
                "ALAC",
                "MKA"
            },
            new[]
            {
                "PNG",
                "JPG",
                "WebP",
                "AVIF",
                "BMP",
                "TIFF",
                "GIF",
                "WebP animiert",
                "APNG",
                "TGA",
                "JP2",
                "QOI",
                "EXR",
                "PPM",
                "PCX",
                "ICO"
            }
        };
        public static string[] Codecs(string format)
        {
            switch (format)
            {
                case "MP4":
                    return new[]
                    {
                        "H.264",
                        "HEVC",
                        "AV1",
                        "MPEG-4",
                        "Kopieren"
                    };
                case "MKV":
                    return new[]
                    {
                        "H.264",
                        "HEVC",
                        "AV1",
                        "VP9",
                        "ProRes",
                        "FFV1",
                        "Kopieren"
                    };
                case "MOV":
                    return new[]
                    {
                        "H.264",
                        "HEVC",
                        "ProRes",
                        "ProRes 4444",
                        "Kopieren"
                    };
                case "WebM":
                    return new[]
                    {
                        "VP9",
                        "AV1",
                        "VP8",
                        "Kopieren"
                    };
                case "M4V":
                case "TS":
                    return new[]
                    {
                        "H.264",
                        "HEVC"
                    };
                case "AVI":
                    return new[]
                    {
                        "MPEG-4",
                        "MJPEG",
                        "FFV1"
                    };
                case "WMV":
                    return new[]
                    {
                        "WMV2"
                    };
                case "MPG":
                    return new[]
                    {
                        "MPEG-2"
                    };
                case "OGV":
                    return new[]
                    {
                        "Theora"
                    };
                case "WAV":
                case "AIFF":
                    return new[]
                    {
                        "PCM 16 Bit",
                        "PCM 24 Bit",
                        "PCM 32 Bit"
                    };
                case "MKA":
                    return new[]
                    {
                        "FLAC",
                        "Opus",
                        "AAC",
                        "MP3",
                        "Kopieren"
                    };
                case "M4A":
                    return new[]
                    {
                        "AAC",
                        "ALAC"
                    };
                case "OGG":
                    return new[]
                    {
                        "Vorbis",
                        "Opus",
                        "FLAC"
                    };
                case "FLV":
                    return new[]
                    {
                        "H.264"
                    };
                default:
                    return new[]
                    {
                        format
                    };
            }
        }

        public string FileExt
        {
            get
            {
                return Ext == "alac" ? "m4a" : Ext;
            }
        }

        public bool Lossless
        {
            get
            {
                return new[]
                {
                    "ALAC",
                    "WAV",
                    "AIFF",
                    "FLAC"
                }.Contains(Format) || Codec == "ALAC" || Codec == "FLAC";
            }
        }
    }

    public class Info
    {
        public string Path, Video, Audio, Container;
        public int W, H, Hz;
        public bool Still;
        public double Duration;
        public string Kind
        {
            get
            {
                return Still ? "Bild" : Video == null ? "Audio" : "Video";
            }
        }
    }

    public static class Engine
    {
        public static string Bin = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bin");
        public static string Q(string s)
        {
            return "\"" + s.Replace("\"", "") + "\"";
        }

        public static string Num(double n)
        {
            return n.ToString("0.###", CultureInfo.InvariantCulture);
        }

        public static string Run(string exe, string args, CancellationToken cancel, int timeout = 0, Action<string> progress = null)
        {
            var si = new ProcessStartInfo(Path.Combine(Bin, exe + ".exe"), args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardErrorEncoding = Encoding.UTF8,
                StandardOutputEncoding = Encoding.UTF8,
                WorkingDirectory = Bin
            };
            var err = new StringBuilder();
            var output = new StringBuilder();
            using (var p = new Process
            {
                StartInfo = si
            }

            )
            {
                p.OutputDataReceived += (s, e) =>
                {
                    if (e.Data == null)
                        return;
                    if (progress != null)
                        progress(e.Data);
                    else if (output.Length < 1048576)
                        output.AppendLine(e.Data);
                };
                p.ErrorDataReceived += (s, e) =>
                {
                    if (e.Data != null && err.Length < 8192)
                        err.AppendLine(e.Data);
                };
                cancel.ThrowIfCancellationRequested();
                p.Start();
                p.StandardInput.Close();
                using (cancel.Register(() =>
                {
                    try
                    {
                        p.Kill();
                    }
                    catch
                    {
                    }
                }))
                {
                    p.BeginErrorReadLine();
                    p.BeginOutputReadLine();
                    if (timeout > 0 && !p.WaitForExit(timeout))
                    {
                        try
                        {
                            p.Kill();
                        }
                        catch
                        {
                        }

                        throw new Exception("Zeitlimit bei " + exe + " erreicht.");
                    }

                    p.WaitForExit();
                    cancel.ThrowIfCancellationRequested();
                    if (p.ExitCode != 0)
                        throw new Exception(err.Length > 0 ? err.ToString().Trim() : exe + " wurde mit Code " + p.ExitCode + " beendet.");
                    return output.ToString();
                }
            }
        }

        public class Probe
        {
            public StreamInfo[] streams;
            public Container format;
        }

        public class StreamInfo
        {
            public string codec_name, codec_type, nb_frames;
            public int width, height, sample_rate;
            public Dictionary<string, int> disposition;
        }

        public class Container
        {
            public string format_name, duration;
        }

        static string Input(string path)
        {
            if (new[]
            {
                ".avs",
                ".vpy",
                ".m3u8",
                ".m3u",
                ".ffconcat",
                ".sdp",
                ".lnk"
            }.Contains(Path.GetExtension(path).ToLowerInvariant()))
                throw new Exception("Bitte eine lokale Mediendatei auswählen.");
            return " -protocol_whitelist file -i " + Q(path);
        }

        public static Info Read(string path, CancellationToken token)
        {
            var json = Run("ffprobe", "-v error -show_entries stream=codec_type,codec_name,width,height,sample_rate,nb_frames:stream_disposition=attached_pic:format=duration,format_name -of json" + Input(path), token, 30000);
            var p = new JavaScriptSerializer().Deserialize<Probe>(json);
            var m = new Info
            {
                Path = path,
                Container = p.format.format_name
            };
            double.TryParse(p.format.duration, NumberStyles.Float, CultureInfo.InvariantCulture, out m.Duration);
            foreach (var st in p.streams)
            {
                if (st.codec_type == "audio" && m.Audio == null)
                {
                    m.Audio = st.codec_name;
                    m.Hz = st.sample_rate;
                }

                if (st.codec_type == "video" && m.Video == null && (st.disposition == null || !st.disposition.ContainsKey("attached_pic") || st.disposition["attached_pic"] == 0))
                {
                    m.Video = st.codec_name;
                    m.W = st.width;
                    m.H = st.height;
                }
            }

            if (m.Audio == null && m.Video == null)
                throw new Exception("Keine lesbare Bild- oder Tonspur gefunden.");
            m.Still = m.Video != null && m.Audio == null && (m.Container.Contains("image2") || m.Container.EndsWith("_pipe") && m.Video != "webp_anim" || m.Container == "jpegxl_anim" && m.Duration == 0 || new[]
            {
                ".avif",
                ".heic",
                ".heif",
                ".jxl",
                ".ico",
                ".jp2",
                ".exr",
                ".tga",
                ".bmp",
                ".qoi"
            }.Contains(Path.GetExtension(path).ToLowerInvariant()) || m.Container == "gif" && p.streams[0].nb_frames == "1");
            return m;
        }

        public static string DeviceName(string name)
        {
            switch (name)
            {
                case "amf":
                    return "AMD AMF";
                case "nvenc":
                    return "NVIDIA NVENC";
                case "qsv":
                    return "Intel Quick Sync";
                default:
                    return name;
            }
        }

        public static string Encoder(string codec, string dev)
        {
            string c = codec == "H.264" ? "h264" : codec.ToLowerInvariant();
            if (dev != "CPU")
                return c + "_" + dev;
            switch (codec)
            {
                case "H.264":
                    return "libx264";
                case "HEVC":
                    return "libx265";
                case "AV1":
                    return "libaom-av1";
                case "VP9":
                    return "libvpx-vp9";
                case "VP8":
                    return "libvpx";
                case "ProRes":
                case "ProRes 4444":
                    return "prores_ks";
                case "MPEG-4":
                    return "mpeg4";
                case "MPEG-2":
                    return "mpeg2video";
                case "Theora":
                    return "libtheora";
                default:
                    return c;
            }
        }

        public static bool Test(string dev, string codec)
        {
            try
            {
                Run("ffmpeg", "-v error -nostdin -f lavfi -i color=size=640x360:rate=30 -frames:v 3 -pix_fmt nv12 -c:v " + Encoder(codec, dev) + " -f null -", CancellationToken.None, 15000);
                return true;
            }
            catch
            {
                return false;
            }
        }

        static string Sound(Options o)
        {
            var f = o.Format;
            string codec = o.Codec;
            if (o.Kind == 0)
            {
                if (o.Mute)
                    return " -an";
                codec = f == "WebM" ? "Opus" : f == "AVI" ? "MP3" : f == "OGV" ? "Vorbis" : f == "MPG" ? "MP2" : f == "WMV" ? "WMA" : o.Codec.StartsWith("ProRes") ? "PCM 24 Bit" : o.Codec == "FFV1" ? "PCM 16 Bit" : "AAC";
            }

            int k = o.AudioK > 0 ? o.AudioK : new[]
            {
                128,
                192,
                256
            }[o.Quality], rate = o.Rate;
            string a = "";
            switch (codec)
            {
                case "WMA":
                    a = "wmav2 -b:a " + Math.Min(k, 192) + "k";
                    break;
                case "Opus":
                    a = "libopus -b:a " + k + "k";
                    rate = 48000;
                    break;
                case "MP3":
                    a = "libmp3lame -b:a " + k + "k";
                    break;
                case "Vorbis":
                    a = "libvorbis -q:a " + new[]
                    {
                        3,
                        5,
                        8
                    }[o.Quality];
                    break;
                case "AC3":
                    a = "ac3 -b:a " + k + "k";
                    rate = 48000;
                    break;
                case "MP2":
                    a = "mp2 -b:a " + k + "k";
                    rate = 48000;
                    break;
                case "FLAC":
                    a = "flac -compression_level 8";
                    break;
                case "ALAC":
                    a = "alac";
                    break;
                case "AAC":
                    a = "aac -b:a " + k + "k";
                    break;
                default:
                    a = "pcm_s" + codec.Split(' ')[1] + (o.Format == "AIFF" ? "be" : "le");
                    break;
            }

            if (rate > 48000 && (codec == "MP3" || codec == "WMA"))
                rate = 48000;
            if (o.Normalize && rate == 0)
                rate = 48000;
            return " -c:a " + a + (rate == 0 ? "" : " -ar " + rate) + (o.Channels == 0 ? "" : " -ac " + o.Channels) + (o.Normalize ? " -af loudnorm=I=-16:TP=-1.5:LRA=11" : "");
        }

        static string Video(Options o, string dev)
        {
            int q = new[]
            {
                27,
                22,
                17
            }[o.Quality];
            string c = o.Codec;
            string s = " -c:v " + Encoder(c, dev);
            if (dev != "CPU")
            {
                int n = c == "AV1" && dev == "amf" ? q * 4 : q;
                s += " -pix_fmt nv12";
                if (dev == "amf")
                    return s + " -rc cqp -qp_i " + (n - 2) + " -qp_p " + n + " -quality " + new[]
                    {
                        "speed",
                        "balanced",
                        "quality"
                    }[o.Speed];
                if (dev == "nvenc")
                    return s + " -rc vbr -cq " + q + " -b:v 0 -preset " + new[]
                    {
                        "p2",
                        "p4",
                        "p6"
                    }[o.Speed];
                return s + " -global_quality " + q + " -preset " + new[]
                {
                    "veryfast",
                    "medium",
                    "slow"
                }[o.Speed];
            }

            switch (c)
            {
                case "ProRes":
                    return s + " -profile:v 3 -pix_fmt yuv422p10le";
                case "ProRes 4444":
                    return s + " -profile:v 4 -pix_fmt yuva444p10le";
                case "FFV1":
                    return s + " -level 3";
                case "H.264":
                case "HEVC":
                    return s + " -pix_fmt yuv420p -crf " + q + " -preset " + new[]
                    {
                        "veryfast",
                        "medium",
                        "slow"
                    }[o.Speed];
                case "AV1":
                    return s + " -pix_fmt yuv420p -crf " + (q + 9) + " -b:v 0 -cpu-used " + new[]
                    {
                        8,
                        6,
                        4
                    }[o.Speed] + " -row-mt 1";
                case "VP9":
                case "VP8":
                    return s + " -pix_fmt yuv420p -crf " + (q + 8) + (c == "VP9" ? " -b:v 0 -row-mt 1" : " -b:v 4M") + " -cpu-used " + new[]
                    {
                        5,
                        3,
                        1
                    }[o.Speed];
                case "Theora":
                    return s + " -pix_fmt yuv420p -q:v " + new[]
                    {
                        4,
                        7,
                        9
                    }[o.Quality];
                default:
                    return s + " -pix_fmt " + (c == "MJPEG" ? "yuvj420p" : "yuv420p") + " -q:v " + new[]
                    {
                        9,
                        5,
                        2
                    }[o.Quality];
            }
        }

        static string Image(Options o)
        {
            int q = o.Quality;
            switch (o.Format)
            {
                case "JPG":
                    return " -c:v mjpeg -pix_fmt yuvj444p -q:v " + new[]
                    {
                        9,
                        4,
                        2
                    }[q];
                case "GIF":
                    return " -loop 0 -c:v gif";
                case "APNG":
                    return " -plays 0 -f apng -c:v apng";
                case "WebP":
                case "WebP animiert":
                    return " -c:v " + (o.Animated ? "libwebp_anim -loop 0" : "libwebp") + " -quality " + new[]
                    {
                        62,
                        84,
                        96
                    }[q];
                case "AVIF":
                    return " -c:v libaom-av1 -still-picture 1 -cpu-used 6 -crf " + new[]
                    {
                        38,
                        28,
                        17
                    }[q] + " -f avif";
                case "ICO":
                    return " -c:v png -f ico";
                case "JP2":
                    return " -c:v jpeg2000 -format jp2";
                case "TIFF":
                    return " -c:v tiff -compression_algo deflate";
                default:
                    return "";
            }
        }

        public static string Args(Info m, Options o, string dev, string temp)
        {
            if (o.Kind == 1 && m.Audio == null)
                throw new Exception("Keine Tonspur vorhanden. Wähle Video oder Bild.");
            if ((o.Kind == 2 || o.Mute) && m.Video == null && o.Kind != 1)
                throw new Exception("Eine Bildspur wird benötigt. Wähle Audio oder ein Video mit Ton.");
            if (o.CopyStreams && m.Still)
                throw new Exception("Für Standbilder wähle bitte einen Video-Encoder.");
            if (o.Start >= m.Duration && m.Duration > 0 && !m.Still)
                throw new Exception("Der Start liegt hinter dem Ende der Datei.");
            bool wave = m.Video == null && o.Kind == 0, loop = m.Still && (o.Kind == 0 || o.Animated);
            string s = "-nostdin -hide_banner -loglevel error -nostats -progress pipe:1 -n";
            if (o.Start > 0 && !m.Still)
                s += " -ss " + Num(o.Start);
            s += Input(m.Path);
            if (loop)
                s += " -t " + Num(o.Length > 0 ? o.Length : o.Seconds);
            else if (o.Length > 0)
                s += " -t " + Num(o.Length);
            if (o.Clean)
                s += " -map_metadata -1 -map_chapters -1";
            if (o.CopyStreams)
            {
                if (wave)
                    throw new Exception("Für eine Wellenform wähle bitte einen Video-Encoder.");
                if (o.Kind == 1)
                    return s + " -map 0:a:0 -vn -c:a copy " + Q(temp);
                return s + " -map 0:V:0" + (o.Mute ? "" : " -map 0:a:0?") + " -c copy " + Q(temp);
            }

            if (o.Kind == 1)
                return s + " -map 0:a:0 -vn" + Sound(o) + " " + Q(temp);
            var filters = new List<string>();
            if (loop)
                filters.Add("loop=loop=-1:size=1:start=0");
            if (o.Rotate > 0)
                filters.Add(new[] { "", "transpose=clock", "hflip,vflip", "transpose=cclock" }[o.Rotate]);
            if (o.Height > 0 && o.Kind == 0)
                filters.Add("scale=-2:" + o.Height + ":flags=lanczos");
            if (o.Format == "ICO")
                filters.Add("scale=256:256:force_original_aspect_ratio=decrease:flags=lanczos,format=rgba,pad=256:256:(ow-iw)/2:(oh-ih)/2:color=black@0");
            else if (o.Kind == 2 && o.Width > 0)
                filters.Add("scale=" + o.Width + ":-1:flags=lanczos");
            if (o.Kind == 0)
                filters.Add("pad=ceil(iw/2)*2:ceil(ih/2)*2");
            int fps = o.Fps;
            if (o.Kind == 0 && o.Format == "MPG" && fps != 25 && fps != 30)
                fps = 25;
            if (o.Animated && fps == 0)
                fps = 15;
            if (fps > 0 && (o.Kind == 0 || o.Animated))
                filters.Add("fps=" + fps);
            if (loop || o.Length > 0)
                filters.Add("trim=duration=" + Num(o.Length > 0 ? o.Length : o.Seconds));
            if (o.Format == "GIF")
                filters.Add("split[palin][g];[palin]palettegen=stats_mode=single[p];[g][p]paletteuse=new=1:dither=sierra2_4a");
            string vf = string.Join(",", filters);
            if (wave)
                s += " -filter_complex " + Q("[0:a:0]showwaves=s=1280x720:mode=cline:rate=30:colors=0x65e5ff|0x9781ff,format=yuv420p," + vf + "[waves]") + " -map \"[waves]\"";
            else
                s += " -map 0:V:0" + (vf.Length > 0 ? " -vf " + Q(vf) : "");
            if (o.Kind == 0)
            {
                s += Video(o, dev);
                if (m.Audio != null && !o.Mute)
                    s += " -map 0:a:0" + Sound(o);
                if (o.Format == "MP4" || o.Format == "MOV" || o.Format == "M4V")
                    s += " -movflags +faststart -f " + (o.Format == "MOV" ? "mov" : "mp4") + (o.Codec == "HEVC" ? " -tag:v hvc1" : "");
            }
            else
                s += " -an" + Image(o) + (o.Animated ? "" : " -frames:v 1" + (o.Format == "AVIF" || o.Format == "ICO" ? "" : " -f image2 -update 1"));
            return s + " " + Q(temp);
        }

        public static string Convert(Info m, Options o, string folder, string[] devices, CancellationToken token, Action<double, string> update)
        {
            Directory.CreateDirectory(folder);
            string stem = Path.GetFileNameWithoutExtension(m.Path);
            var tries = new List<string>();
            if (o.Hardware && o.Device == "Auto")
                tries.AddRange(devices);
            tries.Add(o.Hardware && o.Device != "Auto" ? o.Device : "CPU");
            double total = m.Still ? o.Seconds : m.Duration - o.Start;
            if (o.Length > 0)
                total = Math.Min(total > 0 && !m.Still ? total : o.Length, o.Length);
            foreach (string dev in tries.Distinct())
            {
                token.ThrowIfCancellationRequested();
                string tmp = Path.Combine(folder, ".luma-" + Guid.NewGuid().ToString("N") + "." + o.FileExt);
                try
                {
                    string args = Args(m, o, dev, tmp);
                    update(0, o.CopyStreams ? "Kopie" : DeviceName(dev));
                    try
                    {
                        Run("ffmpeg", args, token, 0, line =>
                        {
                            long time;
                            if (line.StartsWith("out_time_us=") && long.TryParse(line.Substring(12), out time) && total > 0)
                                update(Math.Min(.995, Math.Max(0, time / 1000000.0 / total)), o.CopyStreams ? "Kopie" : DeviceName(dev));
                        });
                        if (!File.Exists(tmp) || new FileInfo(tmp).Length == 0)
                            throw new Exception("Die Ausgabe ist leer. Prüfe Start und Dauer.");
                    }
                    catch (Exception ex)
                    {
                        token.ThrowIfCancellationRequested();
                        if (o.Device == "Auto" && dev != "CPU")
                            continue;
                        throw new Exception((o.CopyStreams ? "Spur kann nicht kopiert werden. Bitte einen anderen Container oder Codec wählen." : DeviceName(dev)) + " · " + ex.Message);
                    }

                    token.ThrowIfCancellationRequested();
                    for (int i = 0;; i++)
                    {
                        string target = Path.Combine(folder, stem + (i == 0 ? "" : " (" + (i + 1) + ")") + "." + o.FileExt);
                        try
                        {
                            File.Move(tmp, target);
                            return target;
                        }
                        catch (IOException)
                        {
                            if (!File.Exists(target) || i > 9999)
                                throw;
                        }
                    }
                }
                finally
                {
                    try
                    {
                        File.Delete(tmp);
                    }
                    catch
                    {
                    }
                }
            }

            throw new Exception("Kein Encoder verfügbar.");
        }
    }
}
