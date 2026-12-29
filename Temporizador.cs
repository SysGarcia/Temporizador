// Temporizador: Intro del teclado numérico -> overlay para poner minutos -> reloj de puntos abajo a la derecha.
// Se compila con compilar.cmd (usa el compilador que ya trae Windows, C# 5).
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using D = System.Drawing;
using WF = System.Windows.Forms;

[assembly: AssemblyTitle("Temporizador")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace Temporizador
{
    static class Ajustes
    {
        public const double Ancho = 300, Alto = 200, Margen = 16;
        public const int SegundosDeSonido = 60;
        public static readonly Color Fondo = Color.FromRgb(255, 255, 255);
        public static readonly Color PuntoPequeno = Color.FromRgb(0xBF, 0x63, 0xB9);
        public static readonly Color Punto = Color.FromRgb(0x9C, 0x48, 0x96);
        public static readonly Color Texto = Color.FromRgb(28, 28, 28);
        public static readonly Color PuntoGastado = Color.FromRgb(0xEB, 0xDC, 0xEA);
        public static readonly FontFamily Letra = new FontFamily("Tw Cen MT, Segoe UI");
        const string Clave = @"Software\Temporizador";

        // Recuerda si el último reloj se dejó en pequeño, para que el siguiente empiece igual.
        public static bool EnPequeno
        {
            get { using (var k = Registry.CurrentUser.OpenSubKey(Clave)) return k != null && Equals(k.GetValue("EnPequeno"), 1); }
            set { using (var k = Registry.CurrentUser.CreateSubKey(Clave)) k.SetValue("EnPequeno", value ? 1 : 0); }
        }

        public static bool BarraClara
        {
            get
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    return k != null && Equals(k.GetValue("SystemUsesLightTheme"), 1);
            }
        }
    }

    // Apunta en Temporizador.log qué se abre y se cierra, y los errores. No guarda lo que se escribe.
    static class Diario
    {
        static readonly string ruta = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Temporizador.log");

        public static void Apuntar(string que)
        {
            try
            {
                if (File.Exists(ruta) && new FileInfo(ruta).Length > 100000) File.Delete(ruta);
                File.AppendAllText(ruta, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff ") + que + Environment.NewLine);
            }
            catch { }
        }
    }

    static class Programa    {
        [STAThread]
        static void Main()
        {
            bool primero;
            using (var mutex = new Mutex(true, "TemporizadorIntroNumerico", out primero))
            {
                if (!primero) return;
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                var control = new Control_(app);
                app.DispatcherUnhandledException += (s, e) =>
                {
                    // Nunca dejar el teclado capturado por un fallo.
                    Diario.Apuntar("ERROR " + e.Exception);
                    control.CerrarOverlayDeGolpe();
                    e.Handled = true;
                };
                app.Startup += (s, e) => control.Arrancar();
                app.Run();
                control.Dispose();
            }
        }
    }

    // Une teclado, overlay, reloj, sonido e icono de la bandeja.
    sealed class Control_ : IDisposable
    {
        const string ClaveInicio = @"Software\Microsoft\Windows\CurrentVersion\Run";
        readonly Application app;
        readonly Teclado teclado;
        readonly Campana campana = new Campana();
        WF.NotifyIcon bandeja;
        Overlay overlay;
        Reloj reloj;

        public Control_(Application app)
        {
            this.app = app;
            teclado = new Teclado(app.Dispatcher);
            teclado.Abrir += AbrirOverlay;
            teclado.PararAlarma += () => { Diario.Apuntar("alarma parada con Intro"); CerrarReloj(); };
            teclado.Digito += d => { if (overlay != null) overlay.Digito(d); };
            teclado.Borrar += () => { if (overlay != null) overlay.Borrar(); };
            teclado.Confirmar += Confirmar;
            teclado.Cancelar += () => { Diario.Apuntar("overlay cancelado con Esc"); CerrarOverlay(); };
        }

        public void Arrancar()
        {
            if (!teclado.Instalar())
            {
                MessageBox.Show("No he podido escuchar el teclado, así que el temporizador no puede funcionar.", "Temporizador");
                app.Shutdown();
                return;
            }
            CrearBandeja();
            Diario.Apuntar("programa abierto");
        }

        void AbrirOverlay()
        {
            if (overlay != null) return;
            try
            {
                var o = new Overlay(WF.Screen.FromPoint(WF.Cursor.Position));
                o.PideCerrar += () => { Diario.Apuntar("overlay cerrado por clic o por espera"); CerrarOverlay(); };
                overlay = o;
                o.Show();
                Diario.Apuntar("overlay abierto");
            }
            catch (Exception ex)
            {
                Diario.Apuntar("ERROR al abrir overlay " + ex);
                CerrarOverlayDeGolpe();
            }
        }

        void Confirmar()
        {
            if (overlay == null) { teclado.OverlayAbierto = false; return; }
            int minutos = overlay.Minutos;
            var pantalla = overlay.Pantalla;
            Diario.Apuntar("confirmado: " + minutos + " min");
            CerrarOverlay();
            if (minutos > 0) Empezar(minutos, pantalla);
        }

        void Empezar(int minutos, WF.Screen pantalla)
        {
            CerrarReloj();
            reloj = new Reloj(TimeSpan.FromMinutes(minutos), pantalla);
            reloj.Terminado += () => { Diario.Apuntar("tiempo acabado"); teclado.AlarmaSonando = true; campana.Sonar(); };
            reloj.PideCerrar += () => { Diario.Apuntar("reloj quitado con clic"); CerrarReloj(); };
            reloj.Empezar();
            Diario.Apuntar("reloj empezado, en pequeno: " + Ajustes.EnPequeno);
        }

        void CerrarReloj()
        {
            teclado.AlarmaSonando = false;
            campana.Parar();
            if (reloj == null) return;
            var r = reloj;
            reloj = null;
            r.Quitar();
        }

        void CerrarOverlay()
        {
            teclado.OverlayAbierto = false;
            if (overlay == null) return;
            var o = overlay;
            overlay = null;
            o.Desvanecer();
        }

        public void CerrarOverlayDeGolpe()
        {
            teclado.OverlayAbierto = false;
            var o = overlay;
            overlay = null;
            if (o != null) try { o.Close(); } catch { }
        }

        void CrearBandeja()
        {
            var menu = new WF.ContextMenuStrip();
            menu.Items.Add("Nuevo temporizador", null, (s, e) =>
            {
                teclado.OverlayAbierto = true;
                app.Dispatcher.BeginInvoke(new Action(AbrirOverlay));
            });
            var tecla = new WF.ToolStripMenuItem("Usar el Intro del teclado numérico") { Checked = true, CheckOnClick = true };
            tecla.CheckedChanged += (s, e) => teclado.Pausado = !tecla.Checked;
            menu.Items.Add(tecla);
            var inicio = new WF.ToolStripMenuItem("Iniciar con Windows") { Checked = IniciaConWindows() };
            inicio.Click += (s, e) => { PonerInicio(!inicio.Checked); inicio.Checked = IniciaConWindows(); };
            menu.Items.Add(inicio);
            menu.Items.Add(new WF.ToolStripSeparator());
            menu.Items.Add("Salir", null, (s, e) => app.Shutdown());
            bandeja = new WF.NotifyIcon { Icon = DibujarIcono(), Text = "Temporizador", ContextMenuStrip = menu, Visible = true };
        }

        static bool IniciaConWindows()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(ClaveInicio))
                return k != null && k.GetValue("Temporizador") != null;
        }

        static void PonerInicio(bool activar)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(ClaveInicio))
            {
                if (activar) k.SetValue("Temporizador", "\"" + Assembly.GetExecutingAssembly().Location + "\"");
                else k.DeleteValue("Temporizador", false);
            }
        }

        static D.Icon DibujarIcono()
        {
            using (var b = new D.Bitmap(32, 32))
            {
                using (var g = D.Graphics.FromImage(b))
                using (var p = new D.SolidBrush(D.Color.FromArgb(Ajustes.Punto.R, Ajustes.Punto.G, Ajustes.Punto.B)))
                {
                    g.SmoothingMode = D.Drawing2D.SmoothingMode.AntiAlias;
                    for (int i = 0; i < 8; i++)
                    {
                        double a = i * Math.PI / 4;
                        g.FillEllipse(p, (float)(16 + 11.5 * Math.Sin(a) - 3.5), (float)(16 - 11.5 * Math.Cos(a) - 3.5), 7f, 7f);
                    }
                }
                return D.Icon.FromHandle(b.GetHicon());
            }
        }

        public void Dispose()
        {
            teclado.Dispose();
            campana.Parar();
            if (bandeja != null) { bandeja.Visible = false; bandeja.Dispose(); }
        }
    }

    // Escucha el teclado en su propio hilo para que nunca se atasque.
    // Con el overlay abierto recoge aquí los números: así no hace falta quitarle el foco a nada.
    sealed class Teclado : IDisposable
    {
        public volatile bool OverlayAbierto, AlarmaSonando, Pausado;
        public event Action Abrir, PararAlarma, Borrar, Confirmar, Cancelar;
        public event Action<int> Digito;

        readonly Dispatcher ui;
        readonly HashSet<int> retenidas = new HashSet<int>();
        Nativo.HookProc proc;
        Dispatcher hilo;
        IntPtr hook;

        public Teclado(Dispatcher ui) { this.ui = ui; }

        public bool Instalar()
        {
            using (var listo = new ManualResetEvent(false))
            {
                var t = new Thread(() =>
                {
                    hilo = Dispatcher.CurrentDispatcher;
                    proc = AlPulsar;
                    hook = Nativo.SetWindowsHookEx(13, proc, Nativo.GetModuleHandle(null), 0);
                    listo.Set();
                    if (hook != IntPtr.Zero) Dispatcher.Run();
                    if (hook != IntPtr.Zero) Nativo.UnhookWindowsHookEx(hook);
                });
                t.IsBackground = true;
                t.Priority = ThreadPriority.AboveNormal;
                t.SetApartmentState(ApartmentState.STA);
                t.Start();
                listo.WaitOne();
            }
            return hook != IntPtr.Zero;
        }

        IntPtr AlPulsar(int codigo, IntPtr wParam, IntPtr lParam)
        {
            if (codigo >= 0)
            {
                var k = (Nativo.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Nativo.KBDLLHOOKSTRUCT));
                bool extendida = (k.flags & 1) != 0;
                int id = (int)k.vkCode | (extendida ? 0x100 : 0);
                int msg = wParam.ToInt32();
                bool bajada = msg == 0x100 || msg == 0x104;
                if (bajada ? Bajada((int)k.vkCode, extendida, id) : retenidas.Remove(id))
                    return new IntPtr(1);
            }
            return Nativo.CallNextHookEx(hook, codigo, wParam, lParam);
        }

        // Devuelve true si la tecla es nuestra y no debe llegar a otros programas.
        bool Bajada(int vk, bool extendida, int id)
        {
            bool repetida = retenidas.Contains(id);
            bool introNumerico = vk == 0x0D && extendida;

            if (!OverlayAbierto)
            {
                if (repetida) return true;
                if (!introNumerico || Pausado || HayModificador(true)) return false;
                retenidas.Add(id);
                if (AlarmaSonando) Enviar(PararAlarma);
                else { OverlayAbierto = true; Enviar(Abrir); }
                return true;
            }

            if (EsModificadorOMultimedia(vk) || HayModificador(false)) return false;
            retenidas.Add(id);
            if (vk == 0x08) { Enviar(Borrar); return true; }
            if (repetida) return true;
            if (vk == 0x0D) Enviar(Confirmar);
            else if (vk == 0x1B) Enviar(Cancelar);
            else
            {
                int d = ComoDigito(vk, extendida);
                if (d >= 0) ui.BeginInvoke(new Action(() => { if (Digito != null) Digito(d); }));
            }
            return true;
        }

        void Enviar(Action a) { if (a != null) ui.BeginInvoke(a); }

        static bool Pulsada(int vk) { return (Nativo.GetAsyncKeyState(vk) & 0x8000) != 0; }

        static bool HayModificador(bool conMayus)
        {
            return Pulsada(0x11) || Pulsada(0x12) || Pulsada(0x5B) || Pulsada(0x5C) || (conMayus && Pulsada(0x10));
        }

        static bool EsModificadorOMultimedia(int vk)
        {
            return (vk >= 0x10 && vk <= 0x12) || vk == 0x14 || vk == 0x5B || vk == 0x5C || vk == 0x90 || vk == 0x2C
                || (vk >= 0xA0 && vk <= 0xB7);
        }

        static int ComoDigito(int vk, bool extendida)
        {
            if (vk >= 0x30 && vk <= 0x39) return vk - 0x30;
            if (vk >= 0x60 && vk <= 0x69) return vk - 0x60;
            if (extendida) return -1;
            // Teclado numérico con Bloq Num apagado.
            return Array.IndexOf(new[] { 0x2D, 0x23, 0x28, 0x22, 0x25, 0x0C, 0x27, 0x24, 0x26, 0x21 }, vk);
        }

        public void Dispose() { if (hilo != null) hilo.InvokeShutdown(); }
    }

    // Pantalla completa difuminada con el número en el centro.
    sealed class Overlay : Window
    {
        public static bool Abierto;
        public event Action PideCerrar;
        public readonly WF.Screen Pantalla;
        readonly UIElement encima;
        readonly TextBlock numero;
        readonly DispatcherTimer olvido;
        string texto = "";

        public int Minutos { get { return texto == "" ? 0 : int.Parse(texto); } }

        public Overlay(WF.Screen pantalla)
        {
            Pantalla = pantalla;
            Title = "Temporizador - minutos";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            Background = Brushes.Black;
            Cursor = Cursors.Arrow;

            BitmapSource nitida, borrosa;
            Captura.Hacer(pantalla.Bounds, out nitida, out borrosa);

            numero = new TextBlock
            {
                FontFamily = Ajustes.Letra, FontSize = 240, FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center, LineHeight = 220,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight
            };
            var minutos = new TextBlock
            {
                Text = "minutos", FontFamily = Ajustes.Letra, FontSize = 36, Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            var centro = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            centro.Children.Add(numero);
            centro.Children.Add(minutos);

            var capa = new Grid { Opacity = 0 };
            capa.Children.Add(new Image { Source = borrosa, Stretch = Stretch.Fill });
            capa.Children.Add(new Border { Background = new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)) });
            capa.Children.Add(centro);
            encima = capa;

            var todo = new Grid();
            todo.Children.Add(new Image { Source = nitida, Stretch = Stretch.Fill });
            todo.Children.Add(capa);
            Content = todo;
            Pintar();

            SourceInitialized += (s, e) => { Nativo.SinFoco(this); Colocar(); };
            Loaded += (s, e) =>
            {
                Colocar();
                capa.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(160)));
            };
            MouseDown += (s, e) => { if (PideCerrar != null) PideCerrar(); };

            // Si te vas sin escribir nada, se quita solo y devuelve el teclado.
            olvido = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            olvido.Tick += (s, e) => { olvido.Stop(); if (PideCerrar != null) PideCerrar(); };
            olvido.Start();
            Closed += (s, e) => { olvido.Stop(); Abierto = false; };
            Abierto = true;
        }

        void Colocar()
        {
            var b = Pantalla.Bounds;
            Nativo.Mover(this, b.X, b.Y, b.Width, b.Height);
        }

        public void Digito(int d)
        {
            if (texto.Length >= 3 || (texto == "" && d == 0)) return;
            texto += d;
            Pintar();
        }

        public void Borrar()
        {
            if (texto.Length > 0) texto = texto.Substring(0, texto.Length - 1);
            Pintar();
        }

        void Pintar()
        {
            numero.Text = texto == "" ? "0" : texto;
            numero.Foreground = texto == "" ? new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)) : Brushes.White;
            if (olvido != null) { olvido.Stop(); olvido.Start(); }
        }

        public void Desvanecer()
        {
            olvido.Stop();
            var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(120));
            a.Completed += (s, e) => Close();
            encima.BeginAnimation(OpacityProperty, a);
        }
    }

    static class Captura
    {
        public static void Hacer(D.Rectangle zona, out BitmapSource nitida, out BitmapSource borrosa)
        {
            using (var bmp = new D.Bitmap(zona.Width, zona.Height, D.Imaging.PixelFormat.Format32bppRgb))
            {
                using (var g = D.Graphics.FromImage(bmp))
                    g.CopyFromScreen(zona.Location, D.Point.Empty, zona.Size);
                IntPtr h = bmp.GetHbitmap();
                try
                {
                    nitida = Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    nitida.Freeze();
                }
                finally { Nativo.DeleteObject(h); }
            }

            // Se difumina en pequeño: es rápido y al estirarlo queda igual de suave.
            const int radio = 14;
            int w = zona.Width / 4, alto = zona.Height / 4;
            var img = new Image
            {
                Source = nitida, Stretch = Stretch.Fill, Width = w + radio * 4, Height = alto + radio * 4,
                Margin = new Thickness(-radio * 2),
                Effect = new BlurEffect { Radius = radio, RenderingBias = RenderingBias.Quality }
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            var caja = new Grid { Width = w, Height = alto, ClipToBounds = true, Background = Brushes.Black };
            caja.Children.Add(img);
            caja.Measure(new Size(w, alto));
            caja.Arrange(new Rect(0, 0, w, alto));
            var r = new RenderTargetBitmap(w, alto, 96, 96, PixelFormats.Pbgra32);
            r.Render(caja);
            r.Freeze();
            borrosa = r;
        }
    }

    // Tarjeta de 300 x 200 con el reloj de puntos. Lleva la cuenta y mueve también la versión pequeña.
    sealed class Reloj : Window
    {
        public event Action Terminado, PideCerrar;
        readonly WF.Screen pantalla;
        readonly TimeSpan total;
        readonly DateTime fin;
        readonly Puntos puntos = new Puntos(60, 5, 83, 4.2, 2.6, Ajustes.PuntoGastado, Ajustes.Punto) { Width = 176, Height = 176 };
        readonly Cifras numero = new Cifras(new SolidColorBrush(Ajustes.Texto), FontWeights.Bold);
        readonly Mini mini = new Mini();
        readonly DispatcherTimer pulso;
        bool terminado;

        public Reloj(TimeSpan total, WF.Screen pantalla)
        {
            this.total = total;
            this.pantalla = pantalla;
            fin = DateTime.UtcNow + total;

            Title = "Temporizador - reloj";
            Width = Ajustes.Ancho;
            Height = Ajustes.Alto;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;

            var botones = new StackPanel
            {
                Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(4), Visibility = Visibility.Hidden
            };
            botones.Children.Add(Boton("M0,5 L10,5", "Dejar en pequeño junto a la hora", () => { Diario.Apuntar("clic en -"); Ajustes.EnPequeno = true; Encoger(); }));
            botones.Children.Add(Boton("M0,0 L10,10 M10,0 L0,10", "Quitar temporizador", PedirCerrar));

            var dentro = new Grid();
            dentro.Children.Add(puntos);
            dentro.Children.Add(numero);
            dentro.Children.Add(botones);
            Content = new Border
            {
                Background = new SolidColorBrush(Ajustes.Fondo), CornerRadius = new CornerRadius(14),
                BorderBrush = new SolidColorBrush(Color.FromArgb(40, 0, 0, 0)), BorderThickness = new Thickness(1), Child = dentro
            };

            MouseEnter += (s, e) => botones.Visibility = Visibility.Visible;
            MouseLeave += (s, e) => botones.Visibility = Visibility.Hidden;
            MouseLeftButtonDown += (s, e) => { if (terminado) PedirCerrar(); else DragMove(); };
            SourceInitialized += (s, e) => { Nativo.SinFoco(this); Colocar(); };
            Loaded += (s, e) => Colocar();
            mini.MouseLeftButtonDown += (s, e) => { Diario.Apuntar("clic en el pequeno"); Ajustes.EnPequeno = false; Agrandar(); };

            pulso = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(100) };
            pulso.Tick += (s, e) => Avanzar();
        }

        static FrameworkElement Boton(string dibujo, string ayuda, Action alPulsar)
        {
            var b = new Border
            {
                Width = 32, Height = 32, Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = ayuda,
                Child = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse(dibujo), Stroke = new SolidColorBrush(Color.FromRgb(110, 110, 110)), StrokeThickness = 1.6,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                }
            };
            b.MouseLeftButtonDown += (s, e) => { e.Handled = true; alPulsar(); };
            return b;
        }

        public void Empezar()
        {
            Avanzar();
            pulso.Start();
            if (Ajustes.EnPequeno) Encoger(); else Show();
        }

        public void Quitar()
        {
            pulso.Stop();
            mini.Close();
            Close();
        }

        void PedirCerrar() { if (PideCerrar != null) PideCerrar(); }

        void Encoger() { Hide(); mini.Mostrar(true); }

        void Agrandar() { mini.Mostrar(false); Show(); }

        void Colocar()
        {
            var a = pantalla.WorkingArea;
            Nativo.Mover(this, a.Right - 400, a.Bottom - 300, 0, 0); // primero a su pantalla, para saber su escala
            double e = VisualTreeHelper.GetDpi(this).DpiScaleX;
            int w = (int)Math.Round(Ajustes.Ancho * e), h = (int)Math.Round(Ajustes.Alto * e), m = (int)Math.Round(Ajustes.Margen * e);
            Nativo.Mover(this, a.Right - w - m, a.Bottom - h - m, w, h);
        }

        void Avanzar()
        {
            var queda = fin - DateTime.UtcNow;
            if (queda <= TimeSpan.Zero)
            {
                if (!terminado)
                {
                    terminado = true;
                    numero.Poner("0:00", 54);
                    Agrandar(); // al acabar siempre se ve en grande
                    if (Terminado != null) Terminado();
                }
                // Los puntos laten hasta que lo pares.
                double t = (-queda.TotalSeconds) % 1.0;
                puntos.Poner(1, 0.15 + 0.85 * (0.5 + 0.5 * Math.Cos(t * 2 * Math.PI)));
                return;
            }
            int s = (int)Math.Ceiling(queda.TotalSeconds);
            string texto = (s / 60) + ":" + (s % 60).ToString("00");
            double fraccion = queda.TotalSeconds / total.TotalSeconds;
            numero.Poner(texto, texto.Length > 5 ? 46 : 54);
            puntos.Poner(fraccion, 1);
            mini.Poner(texto, fraccion);
        }
    }

    // Versión pequeña: tiempo y reloj redondo sobre la barra de tareas, pegados a los iconos de la derecha.
    sealed class Mini : Window
    {
        readonly Puntos puntos;
        readonly Cifras numero;
        bool activa;

        public Mini()
        {
            bool clara = Ajustes.BarraClara;
            byte tono = (byte)(clara ? 0 : 255);
            Title = "Temporizador - mini";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            Height = 40;
            SizeToContent = SizeToContent.Width;
            Cursor = Cursors.Hand;

            numero = new Cifras(clara ? Brushes.Black : Brushes.White, FontWeights.Normal) { Margin = new Thickness(0, 0, 6, 0) };
            puntos = new Puntos(12, 1, 7.6, 1.4, 1.4, Color.FromArgb(70, tono, tono, tono), Ajustes.PuntoPequeno) { Width = 18, Height = 18 };
            var fila = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(9, 0, 7, 0) };
            fila.Children.Add(numero);
            fila.Children.Add(puntos);
            // Casi transparente en vez de transparente del todo, para que se pueda pulsar en cualquier punto.
            var normal = new SolidColorBrush(Color.FromArgb(1, tono, tono, tono));
            var encima = new SolidColorBrush(Color.FromArgb(24, tono, tono, tono));
            var caja = new Border { CornerRadius = new CornerRadius(5), Background = normal, Child = fila };
            Content = caja;
            MouseEnter += (s, e) => caja.Background = encima;
            MouseLeave += (s, e) => caja.Background = normal;
            SourceInitialized += (s, e) => { Nativo.SinFoco(this); Colocar(); };
            SizeChanged += (s, e) => Colocar();
        }

        public void Mostrar(bool si)
        {
            activa = si;
            if (si) { Show(); Colocar(); } else Hide();
        }

        public void Poner(string texto, double fraccion)
        {
            numero.Poner(texto, 15);
            puntos.Poner(fraccion, 1);
            if (!activa) return;
            // Con un juego o un vídeo a pantalla completa se aparta.
            bool tapar = Nativo.PantallaCompleta(WF.Screen.PrimaryScreen.Bounds);
            if (tapar == IsVisible) { if (tapar) Hide(); else Show(); }
            if (IsVisible) Colocar();
        }

        int x, y;

        void Colocar()
        {
            if (new WindowInteropHelper(this).Handle == IntPtr.Zero) return;
            Int32Rect barra, iconos;
            if (!Nativo.Barra(out barra, out iconos)) return;
            double e = VisualTreeHelper.GetDpi(this).DpiScaleX;
            int w = (int)Math.Ceiling(ActualWidth * e), h = (int)Math.Round(Height * e);
            int nx = iconos.X - w - (int)Math.Round(4 * e), ny = barra.Y + (barra.Height - h) / 2;
            bool tapada = !Overlay.Abierto && Nativo.TapadaPorLaBarra(nx + w / 2, ny + h / 2);
            if (nx == x && ny == y && !tapada) return;
            x = nx;
            y = ny;
            Nativo.Mover(this, x, y, 0, 0);
        }
    }

    // Números con casillas iguales, para que no bailen al pasar los segundos.
    sealed class Cifras : StackPanel
    {
        readonly Brush color;
        readonly FontWeight peso;
        string texto;

        public Cifras(Brush color, FontWeight peso)
        {
            this.color = color;
            this.peso = peso;
            Orientation = Orientation.Horizontal;
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.Center;
        }

        public void Poner(string nuevo, double cuerpo)
        {
            if (nuevo == texto) return;
            if (texto == null || texto.Length != nuevo.Length)
            {
                Children.Clear();
                foreach (char c in nuevo)
                    Children.Add(new TextBlock
                    {
                        FontFamily = Ajustes.Letra, FontWeight = peso, FontSize = cuerpo, Foreground = color,
                        Width = cuerpo * (c == ':' ? 0.27 : 0.56), TextAlignment = TextAlignment.Center
                    });
            }
            for (int i = 0; i < nuevo.Length; i++) ((TextBlock)Children[i]).Text = nuevo[i].ToString();
            texto = nuevo;
        }
    }

    // Puntos en círculo, como los minutos de un reloj; se apagan desde las doce.
    sealed class Puntos : FrameworkElement
    {
        readonly int cuantos, cadaCuantos;
        readonly double radio, grande, pequeno;
        readonly Color gastado, colorGrande;
        double fraccion = 1, fuerza = 1;

        public Puntos(int cuantos, int cadaCuantos, double radio, double grande, double pequeno, Color gastado, Color colorGrande)
        {
            this.cuantos = cuantos; this.cadaCuantos = cadaCuantos; this.radio = radio;
            this.grande = grande; this.pequeno = pequeno; this.gastado = gastado; this.colorGrande = colorGrande;
        }

        public void Poner(double f, double alfa)
        {
            if (Math.Abs(f - fraccion) < 0.0002 && Math.Abs(alfa - fuerza) < 0.01) return;
            fraccion = f;
            fuerza = alfa;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            var c = new Point(ActualWidth / 2, ActualHeight / 2);
            double gastados = (1 - fraccion) * cuantos;
            for (int i = 0; i < cuantos; i++)
            {
                double a = i * 2 * Math.PI / cuantos, vivo = Math.Max(0, Math.Min(1, i + 1 - gastados)) * fuerza;
                bool esGrande = i % cadaCuantos == 0;
                var p = esGrande ? colorGrande : Ajustes.PuntoPequeno;
                var color = Color.FromArgb(Mezcla(gastado.A, p.A, vivo), Mezcla(gastado.R, p.R, vivo), Mezcla(gastado.G, p.G, vivo), Mezcla(gastado.B, p.B, vivo));
                double r = esGrande ? grande : pequeno;
                dc.DrawEllipse(new SolidColorBrush(color), null, new Point(c.X + radio * Math.Sin(a), c.Y - radio * Math.Cos(a)), r, r);
            }
        }

        static byte Mezcla(byte de, byte a, double t) { return (byte)Math.Round(de + (a - de) * t); }
    }

    // Dos notas de campana generadas al vuelo, en bucle.
    sealed class Campana
    {
        System.Media.SoundPlayer sonido;
        DispatcherTimer limite;

        public void Sonar()
        {
            Parar();
            sonido = new System.Media.SoundPlayer(Generar());
            sonido.PlayLooping();
            limite = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Ajustes.SegundosDeSonido) };
            limite.Tick += (s, e) => Parar();
            limite.Start();
        }

        public void Parar()
        {
            if (limite != null) { limite.Stop(); limite = null; }
            if (sonido != null) { sonido.Stop(); sonido.Dispose(); sonido = null; }
        }

        static Stream Generar()
        {
            const int hz = 44100;
            int n = (int)(hz * 1.6);
            var m = new MemoryStream();
            var w = new BinaryWriter(m);
            w.Write("RIFF".ToCharArray()); w.Write(36 + n * 2); w.Write("WAVEfmt ".ToCharArray());
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(hz); w.Write(hz * 2); w.Write((short)2); w.Write((short)16);
            w.Write("data".ToCharArray()); w.Write(n * 2);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / hz;
                double v = Nota(t, 880) + Nota(t - 0.22, 1174.66);
                w.Write((short)(Math.Max(-1, Math.Min(1, v)) * 32000));
            }
            w.Flush();
            m.Position = 0;
            return m;
        }

        static double Nota(double t, double f)
        {
            if (t < 0) return 0;
            double ataque = Math.Min(1, t / 0.005);
            return 0.38 * ataque * Math.Exp(-4.5 * t) * (Math.Sin(2 * Math.PI * f * t) + 0.3 * Math.Sin(4 * Math.PI * f * t));
        }
    }

    static class Nativo
    {
        public delegate IntPtr HookProc(int codigo, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public IntPtr dwExtraInfo; }

        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int id, HookProc p, IntPtr mod, uint hilo);
        [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h, int codigo, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string nombre);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr tras, int x, int y, int w, int alto, uint flags);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);

        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string clase, string titulo);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr padre, IntPtr tras, string clase, string titulo);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint cual);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);

        public static bool Barra(out Int32Rect barra, out Int32Rect iconos)
        {
            barra = iconos = Int32Rect.Empty;
            var b = FindWindow("Shell_TrayWnd", null);
            var i = FindWindowEx(b, IntPtr.Zero, "TrayNotifyWnd", null);
            RECT rb, ri;
            if (b == IntPtr.Zero || i == IntPtr.Zero || !GetWindowRect(b, out rb) || !GetWindowRect(i, out ri)) return false;
            barra = new Int32Rect(rb.L, rb.T, rb.R - rb.L, rb.B - rb.T);
            iconos = new Int32Rect(ri.L, ri.T, ri.R - ri.L, ri.B - ri.T);
            return true;
        }

        // Solo cuenta la barra: los menús y avisos sí pueden quedar por encima.
        public static bool TapadaPorLaBarra(int x, int y)
        {
            var p = new POINT { X = x, Y = y };
            return GetAncestor(WindowFromPoint(p), 2) == FindWindow("Shell_TrayWnd", null);
        }

        public static bool PantallaCompleta(D.Rectangle pantalla)
        {
            var h = GetForegroundWindow();
            RECT r;
            if (h == IntPtr.Zero || !GetWindowRect(h, out r)) return false;
            if (r.L > pantalla.Left || r.T > pantalla.Top || r.R < pantalla.Right || r.B < pantalla.Bottom) return false;
            var s = new System.Text.StringBuilder(64);
            GetClassName(h, s, 64);
            string clase = s.ToString();
            if (clase == "Progman" || clase == "WorkerW" || clase == "Shell_TrayWnd" || clase == "Windows.UI.Core.CoreWindow" || clase == "XamlExplorerHostIslandWindow") return false;
            // Una ventana maximizada normal tiene marco y deja ver la barra.
            return (GetWindowLong(h, -16) & 0x01000000) == 0 || (GetWindowLong(h, -16) & 0x00C00000) != 0x00C00000;
        }

        // No roba el foco ni aparece en Alt+Tab.
        public static void SinFoco(Window v)
        {
            var h = new WindowInteropHelper(v).Handle;
            SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x08000000 | 0x80);
        }

        // En píxeles reales; con ancho 0 solo mueve.
        public static void Mover(Window v, int x, int y, int w, int alto)
        {
            uint flags = 0x10 | (w == 0 ? 1u : 0u);
            SetWindowPos(new WindowInteropHelper(v).Handle, new IntPtr(-1), x, y, w, alto, flags);
        }
    }
}
