using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Globalization;
using System.Web.Script.Serialization;
using Microsoft.Win32;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: AssemblyTitle("Luma Media Converter")]
[assembly: AssemblyVersion("1.0.0.0")]
namespace Luma
{
    public class Saved
    {
        public string Folder = "";
        public bool Reveal;
        public List<Preset> Presets = new List<Preset>();
        public Options Last = new Options();
    }

    public class Preset
    {
        public string Name;
        public Options Settings;
    }

    class Job
    {
        public string Path, Result, Fault, Note, Device;
        public long Bytes;
        public Info Meta;
        public Options Fixed;
        public TextBlock Label, State;
        public ProgressBar Progress;
        public Image Thumb;
        public bool Done
        {
            get
            {
                return Result != null;
            }
        }

        public CancellationTokenSource Check = new CancellationTokenSource();
    }

    class UI
    {
        static Stream Resource(string name)
        {
            return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        }

        static BitmapImage Art(string name)
        {
            using (var st = Resource(name))
            {
                var b = new BitmapImage();
                b.BeginInit();
                b.CacheOption = BitmapCacheOption.OnLoad;
                b.StreamSource = st;
                b.EndInit();
                b.Freeze();
                return b;
            }
        }

        Window w;
        T Get<T>(string s)
        {
            return (T)w.FindName(s);
        }

        Button B(string s)
        {
            return Get<Button>(s);
        }

        ComboBox C(string s)
        {
            return Get<ComboBox>(s);
        }

        TextBlock T(string s)
        {
            return Get<TextBlock>(s);
        }

        static Brush Ink(string s)
        {
            return (Brush)new BrushConverter().ConvertFromString(s);
        }

        Brush R(string key)
        {
            return (Brush)w.FindResource(key);
        }

        void Show(string name, bool value)
        {
            Get<UIElement>(name).Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        }

        void Active(Button b, bool on)
        {
            b.Background = on ? R("selected") : Brushes.Transparent;
            b.Foreground = on ? Ink("#ADFAFF") : R("dim");
            b.BorderBrush = on ? Ink("#5988E2FF") : Brushes.Transparent;
        }

        void Click(string s, Action f)
        {
            B(s).Click += (a, b) => f();
        }

        List<Job> queue = new List<Job>(), history = new List<Job>();
        bool hist, freeze, busy, scanning = true, closeAfter;
        string[] families =
        {
            "Video",
            "Audio",
            "Image"
        }, qualities =
        {
            "Small",
            "Medium",
            "High"
        };
        Dictionary<string, string[]> gpu = new Dictionary<string, string[]>();
        string[] Devices(string codec)
        {
            return gpu.ContainsKey(codec) ? gpu[codec] : new string[0];
        }

        string[] choices;
        int[] heights =
        {
            0,
            2160,
            1440,
            1080,
            720,
            540,
            480,
            360
        }, widths =
        {
            0,
            4096,
            3840,
            2560,
            2048,
            1920,
            1600,
            1280,
            1080,
            800,
            640,
            512,
            256
        }, rates =
        {
            0,
            44100,
            48000,
            96000
        }, fps =
        {
            0,
            12,
            15,
            24,
            25,
            30,
            50,
            60,
            120
        };
        Saved saved = new Saved();
        Options[] modes =
        {
            new Options(),
            new Options
            {
                Kind = 1,
                Format = "MP3",
                Codec = "MP3"
            },
            new Options
            {
                Kind = 2,
                Format = "PNG",
                Codec = "PNG"
            }
        };
        Options opt;
        static string store = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LumaConverter", "settings.json");
        CancellationTokenSource stop;
        Action accept;
        StackPanel fields;
        bool Modal
        {
            get
            {
                return Get<Border>("Overlay").IsVisible || Get<Border>("Overlay").Visibility == Visibility.Visible;
            }
        }

        void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(store));
                saved.Last = opt;
                File.WriteAllText(store, new JavaScriptSerializer().Serialize(saved));
            }
            catch
            {
            }
        }

        [STAThread]
        static void Main(string[] args)
        {
            try
            {
                var app = new Application();
                var ui = new UI();
                ui.SetUp();
                ui.w.Loaded += async (s, e) =>
                {
                    if (!File.Exists(Path.Combine(Engine.Bin, "ffmpeg.exe")) || !File.Exists(Path.Combine(Engine.Bin, "ffprobe.exe")))
                    {
                        ui.Error("Der Unterordner bin fehlt. Bitte das gesamte ZIP-Archiv entpacken und Luma.exe im entpackten Ordner starten.");
                        return;
                    }

                    if (args.Length > 0)
                        ui.AddFiles(args);
                    await ui.Scan();
                };
                app.Run(ui.w);
            }
            catch (Exception e)
            {
                MessageBox.Show(e.Message, "Luma", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        void SetUp()
        {
            using (var stream = Resource("Window.xaml"))
                w = (Window)XamlReader.Load(stream);
            w.Icon = Get<Image>("Logo").Source = Art("logo.png");
            Get<Image>("Glass").Source = Art("glass.png");
            fields = Get<StackPanel>("Fields");
            var frosted = Get<Border>("Frost");
            var surface = Get<Grid>("Surface");
            var bg = new ImageBrush(Get<Image>("Glass").Source)
            {
                Stretch = Stretch.Fill,
                ViewboxUnits = BrushMappingMode.RelativeToBoundingBox
            };
            frosted.Background = bg;
            surface.SizeChanged += (s, e) =>
            {
                var pt = frosted.TranslatePoint(new Point(), surface);
                if (surface.ActualWidth > 0 && surface.ActualHeight > 0)
                    bg.Viewbox = new Rect(pt.X / surface.ActualWidth, pt.Y / surface.ActualHeight, frosted.ActualWidth / surface.ActualWidth, frosted.ActualHeight / surface.ActualHeight);
            };
            w.Width = Math.Min(w.Width, SystemParameters.WorkArea.Width - 18);
            w.Height = Math.Min(w.Height, SystemParameters.WorkArea.Height - 12);
            w.StateChanged += (s, e) =>
            {
                bool max = w.WindowState == WindowState.Maximized;
                B("Max").Content = max ? "\uE923" : "\uE922";
                Get<Grid>("Surface").Margin = new Thickness(max ? 7 : 0);
            };
            Click("Min", () => w.WindowState = WindowState.Minimized);
            Click("Max", () => w.WindowState = w.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
            Click("Close", () => w.Close());
            Click("Choose", Pick);
            Click("Add", Pick);
            Click("Clear", () =>
            {
                if (hist)
                    history.Clear();
                else
                {
                    foreach (var j in queue)
                        j.Check.Cancel();
                    queue.Clear();
                }

                Draw();
            });
            Click("QueueTab", () =>
            {
                hist = false;
                Draw();
            });
            Click("HistoryTab", () =>
            {
                hist = true;
                Draw();
            });
            Click("Go", () =>
            {
                if (busy)
                {
                    stop.Cancel();
                    T("GoText").Text = "Abbruch …";
                }
                else if (queue.Count == 0)
                    Pick();
                else
                    Start();
            });
            Click("More", Advanced);
            Click("Profiles", Presets);
            Click("Prefs", Preferences);
            Click("Folder", PickFolder);
            Click("Browse", PickFolder);
            Click("Apply", () =>
            {
                if (accept != null)
                    accept();
                else
                    Hide();
            });
            Click("Back", Hide);
            w.Closing += (s, e) =>
            {
                if (busy)
                {
                    e.Cancel = true;
                    if (MessageBox.Show(w, "Laufenden Export abbrechen und Luma schließen?", "Luma", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                    {
                        closeAfter = true;
                        stop.Cancel();
                    }
                }
                else
                {
                    foreach (var j in queue)
                        j.Check.Cancel();
                    Save();
                }
            };
            w.PreviewKeyDown += (s, e) =>
            {
                if (Modal)
                {
                    if (e.Key == Key.Escape)
                        Hide();
                    return;
                }

                if (e.Key == Key.O && Keyboard.Modifiers == ModifierKeys.Control && !busy)
                    Pick();
                if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control && B("Go").IsEnabled && !busy && queue.Count > 0)
                    Start();
            };
            w.DragOver += (s, e) =>
            {
                e.Effects = !Modal && !busy && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
                Get<Border>("DropArea").BorderBrush = e.Effects == DragDropEffects.Copy ? R("cta") : R("edge");
            };
            w.DragLeave += (s, e) => Get<Border>("DropArea").BorderBrush = R("edge");
            w.Drop += (s, e) =>
            {
                Get<Border>("DropArea").BorderBrush = R("edge");
                if (!busy && !Modal && e.Data.GetDataPresent(DataFormats.FileDrop))
                    AddFiles((string[])e.Data.GetData(DataFormats.FileDrop));
            };
            for (int i = 0; i < 3; i++)
            {
                int n = i;
                Click(families[i], () => SetMode(modes[n]));
                Click(qualities[i], () =>
                {
                    opt.Quality = n;
                    Sync();
                });
            }

            Changed("Format", i =>
            {
                opt.Format = Options.Types[opt.Kind][i];
                opt.Codec = Options.Codecs(opt.Format)[0];
                Sync();
            });
            Changed("Codec", i =>
            {
                opt.Codec = Options.Codecs(opt.Format)[i];
                Sync();
            });
            Changed("Size", i =>
            {
                if (opt.Kind == 0)
                    opt.Height = heights[i];
                else if (opt.Kind == 1)
                    opt.Rate = rates[i];
                else
                    opt.Width = widths[i];
            });
            Changed("Rate", i =>
            {
                if (opt.Kind == 1)
                    opt.Channels = i;
                else if (opt.Kind == 2 && !opt.Animated)
                    opt.Rotate = i;
                else
                    opt.Fps = fps[i];
            });
            Changed("Device", i =>
            {
                opt.Device = choices[i];
                Sync();
            });
            try
            {
                var st = new JavaScriptSerializer().Deserialize<Saved>(File.ReadAllText(store));
                if (st != null && st.Last != null && st.Presets != null && Options.Types[st.Last.Kind].Contains(st.Last.Format) && Options.Codecs(st.Last.Format).Contains(st.Last.Codec))
                    saved = st;
            }
            catch
            {
            }

            SetMode(saved.Last);
            Draw();
        }

        void Changed(string key, Action<int> cb)
        {
            var c = C(key);
            c.SelectionChanged += (s, e) =>
            {
                if (!freeze && c.SelectedIndex >= 0)
                {
                    cb(c.SelectedIndex);
                    UpdateRows();
                }
            };
        }

        void SetMode(Options x)
        {
            opt = x;
            modes[x.Kind] = x;
            Sync();
            UpdateRows();
        }

        void Set(string key, IEnumerable<string> items, int idx)
        {
            var c = C(key);
            c.ItemsSource = items.ToArray();
            c.SelectedIndex = Math.Max(0, idx);
        }

        void Sync()
        {
            freeze = true;
            bool video = opt.Kind == 0, audio = opt.Kind == 1, img = opt.Kind == 2, anim = opt.Animated;
            for (int i = 0; i < 3; i++)
            {
                Active(B(families[i]), i == opt.Kind);
                Active(B(qualities[i]), i == opt.Quality);
            }

            string[] types = Options.Types[opt.Kind], codes = Options.Codecs(opt.Format);
            Set("Format", types, Array.IndexOf(types, opt.Format));
            Set("Codec", codes, Array.IndexOf(codes, opt.Codec));
            C("Codec").IsEnabled = codes.Length > 1;
            bool single = img || (audio && codes.Length == 1);
            Show("CodecBox", !single);
            Get<ColumnDefinition>("CodecCol").Width = single ? new GridLength(0) : new GridLength(1.15, GridUnitType.Star);
            Get<StackPanel>("FormBox").Margin = new Thickness(0, 0, single ? 0 : 6, 0);
            bool quality = video ? (!opt.Codec.StartsWith("ProRes") && opt.Codec != "FFV1") : audio ? !opt.Lossless : new[]
            {
                "JPG",
                "WebP",
                "WebP animiert",
                "AVIF"
            }.Contains(opt.Format);
            Show("QualBox", quality && !opt.CopyStreams);
            Show("Dimensions", !opt.CopyStreams);
            T("SizeLabel").Text = video ? "Auflösung" : audio ? "Abtastrate" : "Breite";
            T("RateLabel").Text = audio ? "Kanäle" : video || anim ? "Bildrate" : "Drehung";
            int[] vals = video ? heights : audio ? rates : widths;
            Set("Size", vals.Select(n => n == 0 ? "Original" : n + (video ? "p" : audio ? " Hz" : " px")), Array.IndexOf(vals, video ? opt.Height : audio ? opt.Rate : opt.Width));
            if (audio)
                Set("Rate", new[] { "Original", "Mono", "Stereo" }, opt.Channels);
            else if (video || anim)
                Set("Rate", fps.Select(n => n == 0 ? (anim ? "15 fps (Auto)" : "Original") : n + " fps"), Array.IndexOf(fps, opt.Fps));
            else
                Set("Rate", new[] { "Keine", "90° rechts", "180°", "90° links" }, opt.Rotate);
            bool fixedRate = audio && (opt.Codec == "Opus" || opt.Codec == "AC3");
            if (fixedRate)
                Set("Size", new[] { "48000 Hz" }, 0);
            if (opt.Format == "ICO")
                Set("Size", new[] { "256 px" }, 0);
            C("Size").IsEnabled = !fixedRate && opt.Format != "ICO";
            Show("DeviceBox", video && !opt.CopyStreams);
            var ok = Devices(opt.Codec);
            choices = new[]
            {
                "Auto"
            }.Concat(ok).Concat(new[] { "CPU" }).ToArray();
            if (!scanning && opt.Hardware && !choices.Contains(opt.Device))
                opt.Device = "Auto";
            if (opt.Hardware)
                Set("Device", choices.Select(n => n == "Auto" ? "Automatisch" : n == "CPU" ? "Nur CPU" : Engine.DeviceName(n)), Array.IndexOf(choices, opt.Device));
            else
                Set("Device", new[] { "Nur CPU" }, 0);
            C("Device").IsEnabled = opt.Hardware;
            string active = opt.Device == "Auto" ? (ok.FirstOrDefault() ?? "CPU") : opt.Device;
            T("Hint").Text = video ? (opt.Hardware && scanning ? "Hardware wird geprüft …" : (opt.Hardware && active != "CPU" ? Engine.DeviceName(active) + "  ·  " + opt.Codec + " verfügbar" : "CPU  ·  " + Engine.Encoder(opt.Codec, "CPU"))) : audio ? "Erste Tonspur  ·  Audio ohne Video" : anim ? "Animation in Endlosschleife" : "Einzelbild am gewählten Startzeitpunkt";
            if (opt.CopyStreams)
                T("Hint").Text = "Ohne Neukodierung. Die Spuren müssen zum Container passen. Schnitt ab Schlüsselbild.";
            if (!img && opt.Mute && video)
                T("Hint").Text += "  ·  ohne Ton";
            freeze = false;
        }

        async Task Scan()
        {
            scanning = true;
            Sync();
            Ready();
            gpu = await Task.Run(() =>
            {
                var ret = new Dictionary<string, string[]>();
                var vendors = new List<string>();
                try
                {
                    using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                    {
                        foreach (string sub in key.GetSubKeyNames().Where(n => n.Length == 4))
                        {
                            using (var child = key.OpenSubKey(sub))
                            {
                                var name = ("" + child.GetValue("DriverDesc")).ToLowerInvariant();
                                if (name.Contains("nvidia"))
                                    vendors.Add("nvenc");
                                if (name.Contains("amd") || name.Contains("radeon"))
                                    vendors.Add("amf");
                                if (name.Contains("intel"))
                                    vendors.Add("qsv");
                            }
                        }
                    }
                }
                catch
                {
                }

                if (vendors.Count == 0)
                    vendors.AddRange(new[] { "nvenc", "amf", "qsv" });
                foreach (var codec in new[]
                {
                    "H.264",
                    "HEVC",
                    "AV1"
                }

                )
                    ret[codec] = vendors.Distinct().Where(v => Engine.Test(v, codec)).ToArray();
                return ret;
            });
            scanning = false;
            Sync();
            Ready();
        }

        void Pick()
        {
            var dlg = new OpenFileDialog
            {
                Title = "Medien hinzufügen",
                Multiselect = true,
                Filter = "Alle Dateien|*.*|Video|*.mp4;*.mov;*.mkv;*.webm;*.avi;*.m4v;*.wmv;*.ts;*.mpg|Audio|*.mp3;*.wav;*.flac;*.ogg;*.opus;*.m4a;*.aac;*.aiff|Bild|*.png;*.jpg;*.jpeg;*.bmp;*.tiff;*.avif;*.webp;*.gif;*.heic;*.tga"
            };
            if (dlg.ShowDialog(w) == true)
                AddFiles(dlg.FileNames);
        }

        void PickFolder()
        {
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Zielordner für Luma auswählen",
                SelectedPath = saved.Folder ?? ""
            }

            )
            {
                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    saved.Folder = dlg.SelectedPath;
                    Ready();
                }
            }
        }

        static string Bytes(long n)
        {
            string[] units =
            {
                "B",
                "KB",
                "MB",
                "GB",
                "TB"
            };
            int k = 0;
            double v = n;
            while (v >= 1024 && k < 4)
            {
                v /= 1024;
                k++;
            }

            return v.ToString("0.#") + " " + units[k];
        }

        static string Time(double s)
        {
            return s <= 0 ? "" : TimeSpan.FromSeconds(s).ToString(s < 3600 ? @"mm\:ss" : @"hh\:mm\:ss");
        }

        static string Details(Job j)
        {
            var m = j.Meta;
            if (m == null)
                return j.Fault != null ? "Nicht lesbar" : "Medien werden geprüft …";
            return string.Join("   ·   ", new[] { (m.Video ?? m.Audio).ToUpperInvariant(), m.Video == null ? m.Hz + " Hz" : m.W + " × " + m.H, m.Still ? "" : Time(m.Duration), Bytes(j.Bytes) }.Where(s => s != ""));
        }

        SemaphoreSlim gate = new SemaphoreSlim(3);
        async void Probe(Job j)
        {
            await gate.WaitAsync();
            var ct = j.Check.Token;
            try
            {
                var meta = await Task.Run(() => Engine.Read(j.Path, ct));
                j.Meta = meta;
                if (meta.Video == null && j.Thumb != null)
                {
                    var g = j.Thumb.Parent as Grid;
                    if (g != null)
                        ((TextBlock)g.Children[0]).Text = "\uE8D6";
                }

                if (meta.Video != null)
                {
                    try
                    {
                        var bmp = await Task.Run(() =>
                        {
                            string path = Path.Combine(Path.GetTempPath(), "lu-" + Guid.NewGuid().ToString("N") + ".jpg");
                            try
                            {
                                Engine.Run("ffmpeg", "-v error -nostdin -n -protocol_whitelist file -i " + Engine.Q(j.Path) + " -map 0:V:0 -vf scale=160:96:force_original_aspect_ratio=decrease -frames:v 1 -update 1 " + Engine.Q(path), ct, 12000);
                                var b = new BitmapImage();
                                using (var f = File.OpenRead(path))
                                {
                                    b.BeginInit();
                                    b.StreamSource = f;
                                    b.CacheOption = BitmapCacheOption.OnLoad;
                                    b.EndInit();
                                    b.Freeze();
                                }

                                return b;
                            }
                            finally
                            {
                                try
                                {
                                    File.Delete(path);
                                }
                                catch
                                {
                                }
                            }
                        });
                        j.Thumb.Source = bmp;
                    }
                    catch
                    {
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                j.Fault = ex.Message;
            }
            finally
            {
                gate.Release();
                UpdateRows();
                Ready();
            }
        }

        void AddFiles(string[] paths)
        {
            hist = false;
            var added = new List<Job>();
            foreach (string path in paths)
            {
                try
                {
                    var files = Directory.Exists(path) ? Directory.GetFiles(path) : new[]
                    {
                        path
                    };
                    foreach (string f in files)
                    {
                        if (!File.Exists(f))
                            continue;
                        var j = new Job
                        {
                            Path = Path.GetFullPath(f),
                            Bytes = new FileInfo(f).Length
                        };
                        added.Add(j);
                        queue.Add(j);
                    }
                }
                catch (Exception ex)
                {
                    Error(ex.Message);
                }
            }

            Draw();
            foreach (var j in added)
                Probe(j);
        }

        void Ready()
        {
            T("FolderText").Text = string.IsNullOrEmpty(saved.Folder) ? "Neben der Quelldatei" : saved.Folder;
            T("FolderText").ToolTip = T("FolderText").Text;
            bool loading = queue.Any(j => j.Meta == null && j.Fault == null);
            B("Go").IsEnabled = busy || queue.Count == 0 || (!loading && !scanning && queue.Any(j => j.Meta != null));
            if (!busy)
                T("Status").Text = loading ? "Analysiere …" : queue.Count == 0 ? "Bereit" : queue.Count + " " + (queue.Count == 1 ? "Datei" : "Dateien") + "  ·  " + Bytes(queue.Sum(j => j.Bytes));
            Show("Total", busy);
            B("Clear").IsEnabled = !busy;
            B("Add").IsEnabled = !busy;
            foreach (var key in new[]
            {
                "Controls",
                "Browse",
                "Folder",
                "Prefs"
            }

            )
                Get<UIElement>(key).IsEnabled = !busy;
            if (!busy)
            {
                T("GoText").Text = "Konvertieren";
                T("GoIcon").Text = "\uE768";
                B("Go").Background = R("cta");
            }
            else
            {
                T("GoText").Text = "Abbrechen";
                T("GoIcon").Text = "\uE71A";
                B("Go").Background = Ink("#FFADB3");
            }
        }

        void Draw()
        {
            var rows = Get<StackPanel>("Rows");
            rows.Children.Clear();
            var list = hist ? history : queue;
            Show("NoHistory", hist && list.Count == 0);
            Show("Empty", !hist && list.Count == 0);
            Show("Scroll", list.Count > 0);
            Active(B("QueueTab"), !hist);
            Active(B("HistoryTab"), hist);
            T("ListTitle").Text = hist ? "Verlauf" : "Warteschlange";
            T("Count").Text = list.Count.ToString();
            Show("Clear", list.Count > 0);
            Show("Add", !hist && list.Count > 0);
            foreach (var j in list)
                rows.Children.Add(Row(j));
            UpdateRows();
            Ready();
        }

        Button Icon(string glyph, string tip, Action f)
        {
            var b = new Button
            {
                Content = glyph,
                ToolTip = tip,
                Style = (Style)w.FindResource("icon"),
                Width = 32,
                Height = 33
            };
            b.Click += (s, e) => f();
            return b;
        }

        static void OpenFolder(string file)
        {
            try
            {
                Process.Start("explorer.exe", "/select," + Engine.Q(file));
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        Border Row(Job j)
        {
            var panel = new DockPanel();
            var tools = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(tools, Dock.Right);
            panel.Children.Add(tools);
            if (j.Done)
            {
                tools.Children.Add(Icon("\uE8B7", j.Result, () => OpenFolder(j.Result)));
                tools.Children.Add(Icon("\uE710", "Ergebnis hinzufügen", () => AddFiles(new[] { j.Result })));
            }
            else
            {
                var pin = Icon("\uE718", j.Fixed == null ? "Aktuelle Ausgabe für diese Datei festlegen" : "Festlegung lösen", () =>
                {
                    j.Fixed = j.Fixed == null ? opt.Copy() : null;
                    Draw();
                });
                if (j.Fixed != null)
                    pin.Foreground = Ink("#7AEFFF");
                tools.Children.Add(pin);
                tools.Children.Add(Icon("\uE8C8", "Duplizieren", () => AddFiles(new[] { j.Path })));
                tools.Children.Add(Icon("\uE711", "Entfernen", () =>
                {
                    queue.Remove(j);
                    j.Check.Cancel();
                    Draw();
                }));
            }

            tools.IsEnabled = !busy;
            var preview = new Grid();
            preview.Children.Add(new TextBlock { Text = j.Meta != null && j.Meta.Video == null ? "\uE8D6" : "\uE8A5", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 21, Foreground = R("dim"), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center });
            j.Thumb = new Image
            {
                Source = j.Thumb == null ? null : j.Thumb.Source,
                Stretch = Stretch.Uniform
            };
            preview.Children.Add(j.Thumb);
            panel.Children.Add(new Border { Width = 76, Height = 58, Margin = new Thickness(0, 0, 13, 0), CornerRadius = new CornerRadius(8), Background = Ink("#50030917"), Child = preview });
            var desc = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center
            };
            panel.Children.Add(desc);
            desc.Children.Add(new TextBlock { Text = Path.GetFileName(j.Result ?? j.Path), ToolTip = j.Result ?? j.Path, TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = FontWeights.SemiBold });
            j.Label = new TextBlock
            {
                Foreground = R("dim"),
                FontSize = 12,
                Margin = new Thickness(0, 4, 0, 3),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            desc.Children.Add(j.Label);
            j.State = new TextBlock
            {
                FontSize = 12,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Cursor = Cursors.Hand
            };
            desc.Children.Add(j.State);
            j.State.MouseLeftButtonUp += (s, e) =>
            {
                if (j.Fault != null)
                    Error(j.Fault);
                else if (j.Done)
                    OpenFolder(j.Result);
            };
            j.Progress = new ProgressBar
            {
                Height = 3,
                Background = Ink("#365077"),
                Foreground = Ink("#6BECFF"),
                Margin = new Thickness(0, 5, 0, 0),
                BorderThickness = new Thickness(0),
                Visibility = Visibility.Collapsed
            };
            desc.Children.Add(j.Progress);
            return new Border
            {
                Child = panel,
                Background = Ink("#AC10192F"),
                BorderBrush = Ink("#29D6F1FF"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(12, 11, 8, 11),
                Margin = new Thickness(0, 0, 0, 9)
            };
        }

        void UpdateRows()
        {
            foreach (var j in hist ? history : queue)
            {
                var o = j.Fixed ?? opt;
                j.Label.Text = j.Done ? Bytes(j.Bytes) + "   ·   " + j.Device + "   ·   " + Path.GetFileName(j.Path) : Details(j);
                j.State.Foreground = Ink(j.Fault != null ? "#FFB2B7" : j.Done ? "#81F0C8" : "#94DEFF");
                bool missing = j.Meta != null && ((j.Meta.Audio == null && o.Kind == 1) || (j.Meta.Video == null && (o.Kind == 2 || o.Mute && o.Kind == 0)));
                if (missing && !j.Done)
                    j.State.Foreground = Ink("#FFCE8B");
                j.State.Text = j.Fault != null ? "Fehler · Details anzeigen" : missing && !j.Done ? (o.Kind == 1 ? "Keine Tonspur · Ziel ändern" : "Keine Bildspur · Ziel ändern") : j.Done ? "Fertig   ·   Im Ordner anzeigen" : j.Note ?? ((j.Fixed == null ? "→  " : "Fixiert   →  ") + o.Format + (o.Format == o.Codec ? "" : "   ·   " + o.Codec) + (o.Start > 0 ? "   ·   ab " + Engine.Num(o.Start) + " s" : "") + (o.Length > 0 ? "   ·   " + Engine.Num(o.Length) + " s" : ""));
                j.State.ToolTip = j.Fault ?? j.State.Text;
            }
        }

        async void Start()
        {
            if (busy || scanning)
                return;
            hist = false;
            busy = true;
            stop = new CancellationTokenSource();
            var batch = queue.Where(x => x.Meta != null).ToArray();
            foreach (var j in batch)
            {
                j.Note = null;
                j.Fault = null;
            }

            Get<ProgressBar>("Total").Value = 0;
            Draw();
            int count = 0;
            bool aborted = false;
            try
            {
                foreach (var j in batch)
                {
                    if (stop.IsCancellationRequested)
                    {
                        aborted = true;
                        break;
                    }

                    var o = (j.Fixed ?? opt).Copy();
                    string folder = string.IsNullOrEmpty(saved.Folder) ? Path.GetDirectoryName(j.Path) : saved.Folder;
                    var devs = Devices(o.Codec);
                    var token = stop.Token;
                    int idx = count++;
                    int last = -1;
                    Action<double, string> update = (v, d) =>
                    {
                        int percent = (int)(v * 100);
                        if (last == percent && percent != 0)
                            return;
                        last = percent;
                        w.Dispatcher.BeginInvoke(new Action(() =>
                        {
                            if (!busy || j.Done || token.IsCancellationRequested)
                                return;
                            j.Device = d;
                            j.Note = d + "   ·   " + percent + " %";
                            if (!hist)
                            {
                                j.Progress.Visibility = Visibility.Visible;
                                j.Progress.Value = percent;
                                j.State.Text = j.Note;
                            }

                            T("Status").Text = (idx + 1) + " / " + batch.Length + "   ·   " + percent + " %";
                            Get<ProgressBar>("Total").Value = (idx + v) * 100 / batch.Length;
                        }));
                    };
                    try
                    {
                        string result = await Task.Run(() => Engine.Convert(j.Meta, o, folder, devs, token, update));
                        j.Bytes = new FileInfo(result).Length;
                        j.Result = result;
                        j.Fixed = o;
                        queue.Remove(j);
                        history.Insert(0, j);
                    }
                    catch (OperationCanceledException)
                    {
                        aborted = true;
                        j.Note = "Abgebrochen";
                        break;
                    }
                    catch (Exception e)
                    {
                        j.Fault = e.Message;
                    }

                    Draw();
                }
            }
            finally
            {
                busy = false;
                stop.Dispose();
                int ok = batch.Count(x => x.Done);
                hist = queue.Count == 0 && history.Count > 0;
                Draw();
                T("Status").Text = aborted ? "Abgebrochen" : ok + " fertig" + (queue.Count > 0 ? "  ·  " + queue.Count + " offen" : "");
                if (closeAfter)
                    w.Close();
                else if (saved.Reveal && ok > 0)
                    OpenFolder(history[0].Result);
            }
        }

        void Dialog(string title, string action, Action apply)
        {
            fields.Children.Clear();
            T("DialogTitle").Text = title;
            B("Apply").Content = action;
            accept = apply;
            Show("Overlay", true);
            Get<Grid>("Root").IsEnabled = false;
            B("Apply").Focus();
            ((ScrollViewer)fields.Parent).ScrollToTop();
        }

        void Hide()
        {
            Show("Overlay", false);
            Get<Grid>("Root").IsEnabled = true;
            accept = null;
        }

        void Words(string s)
        {
            fields.Children.Add(new TextBlock { Text = s, Foreground = R("dim"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(1, 8, 2, 7), FontSize = 13 });
        }

        void Error(string text)
        {
            Dialog("Hinweis", "Schließen", null);
            Words(text);
        }

        ComboBox Select(string title, string[] labels, int idx)
        {
            Words(title);
            var box = new ComboBox
            {
                ItemsSource = labels,
                SelectedIndex = Math.Max(idx, 0)
            };
            fields.Children.Add(box);
            return box;
        }

        TextBox Box(string title, string text)
        {
            Words(title);
            var b = new TextBox
            {
                Text = text
            };
            fields.Children.Add(b);
            return b;
        }

        Button ActionBtn(string label, Action action)
        {
            var b = new Button
            {
                Content = label,
                Margin = new Thickness(0, 8, 0, 1)
            };
            b.Click += (s, e) => action();
            fields.Children.Add(b);
            return b;
        }

        CheckBox Check(string title, bool init)
        {
            var c = new CheckBox
            {
                Content = title,
                IsChecked = init,
                Foreground = Brushes.White,
                Margin = new Thickness(1, 13, 0, 2),
                VerticalContentAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand
            };
            fields.Children.Add(c);
            return c;
        }

        void Preferences()
        {
            CheckBox reveal = null;
            Dialog("Einstellungen", "Speichern", () =>
            {
                saved.Reveal = reveal.IsChecked == true;
                Save();
                Hide();
            });
            Words("Video-Encoder auf diesem PC");
            foreach (string dev in new[]
            {
                "nvenc",
                "amf",
                "qsv"
            }

            )
            {
                var codes = gpu.Where(x => x.Value.Contains(dev)).Select(x => x.Key);
                Words(Engine.DeviceName(dev) + "    ·    " + (scanning ? "Prüfung läuft …" : codes.Any() ? string.Join(", ", codes) : "nicht verfügbar"));
            }

            Words("Automatisch versucht zuerst die verfügbaren GPU-Encoder und wechselt bei einem Fehler zur CPU. Nur CPU nutzt Software-Encoding.");
            ActionBtn("Hardware erneut prüfen", async () =>
            {
                Hide();
                await Scan();
                Preferences();
            }).IsEnabled = !scanning;
            reveal = Check("Nach dem Export den Ordner öffnen", saved.Reveal);
            ActionBtn("Wieder neben der Quelldatei speichern", () =>
            {
                saved.Folder = "";
                Ready();
                Hide();
            });
            Words("Luma 1.0   ·   Windows x64   ·   FFmpeg 9.1\nAlle Medien werden auf diesem PC verarbeitet. Der Verlauf gilt für diese Sitzung. Vorgaben bleiben lokal gespeichert.");
        }

        void Presets()
        {
            TextBox name = null;
            Dialog("Vorgaben", "Aktuelle Ausgabe speichern", () =>
            {
                string n = name.Text.Trim();
                if (n.Length == 0)
                {
                    name.Focus();
                    return;
                }

                if (saved.Presets.Any(p => p.Name == n))
                {
                    MessageBox.Show(w, "Dieser Name ist bereits vergeben.");
                    return;
                }

                saved.Presets.Add(new Preset { Name = n, Settings = opt.Copy() });
                Save();
                Hide();
            });
            ActionBtn("Video   ·   MP4 / H.264   ·   1080p", () =>
            {
                SetMode(new Options { Height = 1080 });
                Hide();
            });
            ActionBtn("Video   ·   MP4 / HEVC   ·   Kompakt", () =>
            {
                SetMode(new Options { Codec = "HEVC", Quality = 0 });
                Hide();
            });
            ActionBtn("Schnitt   ·   MOV / ProRes 422 HQ", () =>
            {
                SetMode(new Options { Format = "MOV", Codec = "ProRes" });
                Hide();
            });
            ActionBtn("Musik   ·   MP3   ·   320 kbit/s", () =>
            {
                SetMode(new Options { Kind = 1, Format = "MP3", Codec = "MP3", AudioK = 320, Quality = 2 });
                Hide();
            });
            ActionBtn("Animation   ·   GIF   ·   640 px / 15 fps", () =>
            {
                SetMode(new Options { Kind = 2, Format = "GIF", Codec = "GIF", Width = 640, Fps = 15 });
                Hide();
            });
            if (saved.Presets.Count > 0)
                Words("Eigene Vorgaben");
            foreach (var item in saved.Presets)
            {
                var row = new DockPanel
                {
                    Margin = new Thickness(0, 6, 0, 0)
                };
                var del = Icon("\uE74D", "Entfernen", () =>
                {
                    saved.Presets.Remove(item);
                    Save();
                    Presets();
                });
                DockPanel.SetDock(del, Dock.Right);
                row.Children.Add(del);
                var b = new Button
                {
                    Content = item.Name + "   ·   " + item.Settings.Format
                };
                b.Click += (s, e) =>
                {
                    SetMode(item.Settings.Copy());
                    Hide();
                };
                row.Children.Add(b);
                fields.Children.Add(row);
            }

            name = Box("Neue Vorgabe für " + opt.Format + " speichern", "");
            name.MaxLength = 36;
        }

        static bool Number(TextBox b, out double v)
        {
            v = 0;
            if (b == null)
                return true;
            return double.TryParse(b.Text.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out v) && v >= 0 && v <= 864000;
        }

        void Advanced()
        {
            TextBox start = null, len = null;
            ComboBox speed = null, seconds = null, bit = null, rot = null;
            CheckBox mute = null, norm = null, clean = null;
            int[] ks =
            {
                0,
                96,
                128,
                160,
                192,
                224,
                256,
                320
            };
            int[] secs =
            {
                3,
                5,
                10,
                15,
                30,
                60
            };
            Dialog("Erweiterte Einstellungen", "Übernehmen", () =>
            {
                double x, y;
                if (!Number(start, out x) || !Number(len, out y))
                {
                    MessageBox.Show(w, "Bitte Sekunden zwischen 0 und 864000 eingeben.");
                    return;
                }

                opt.Start = x;
                opt.Length = y;
                if (speed != null)
                    opt.Speed = speed.SelectedIndex;
                if (seconds != null)
                    opt.Seconds = secs[seconds.SelectedIndex];
                if (rot != null)
                    opt.Rotate = rot.SelectedIndex;
                if (bit != null)
                    opt.AudioK = ks[bit.SelectedIndex];
                if (mute != null)
                    opt.Mute = mute.IsChecked == true;
                if (norm != null)
                    opt.Normalize = norm.IsChecked == true;
                opt.Clean = clean.IsChecked == true;
                Sync();
                UpdateRows();
                Hide();
            });
            start = Box("Startpunkt in Sekunden", Engine.Num(opt.Start));
            if (opt.Kind != 2 || opt.Animated)
                len = Box("Dauer in Sekunden   ·   0 für die gesamte Datei", Engine.Num(opt.Length));
            if (!opt.CopyStreams && (opt.Kind == 0 || opt.Animated))
            {
                seconds = Select("Standbilddauer bei Dauer 0", secs.Select(i => i + " Sekunden").ToArray(), Array.IndexOf(secs, opt.Seconds));
            }

            if (opt.Kind == 0)
            {
                if (opt.Hardware || opt.Codec.StartsWith("VP"))
                    speed = Select("Encodergeschwindigkeit", new[] { "Schnell", "Ausgewogen", "Gründlich" }, opt.Speed);
                if (!opt.CopyStreams)
                    rot = Select("Drehung", new[] { "Keine", "90° rechts", "180°", "90° links" }, opt.Rotate);
                mute = Check("Tonspur entfernen", opt.Mute);
            }

            if (opt.Kind != 2 && !opt.CopyStreams)
            {
                if (!opt.Lossless && !opt.Codec.StartsWith("ProRes") && opt.Codec != "FFV1" && opt.Codec != "Vorbis" && opt.Codec != "Theora")
                    bit = Select("Audio-Bitrate", ks.Select(k => k == 0 ? "Nach Qualität" : k + " kbit/s").ToArray(), Array.IndexOf(ks, opt.AudioK));
                norm = Check("Lautheit auf −16 LUFS normalisieren", opt.Normalize);
            }

            clean = Check("Quellmetadaten und Kapitel verwerfen", opt.Clean);
            ActionBtn("Einstellungen für diesen Medientyp zurücksetzen", () =>
            {
                int k = opt.Kind;
                SetMode(new Options { Kind = k, Format = Options.Types[k][0], Codec = Options.Codecs(Options.Types[k][0])[0] });
                Hide();
            });
        }
    }
}
