using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using WF = System.Windows.Forms;

namespace Temporizador
{
    /// <summary>
    /// Tarjeta con la cuenta atrás, abajo a la derecha. Es la que lleva el tiempo:
    /// también actualiza la versión pequeña (VentanaMini) y decide cuál de las dos se ve.
    /// </summary>
    sealed class VentanaReloj : Window
    {
        public event Action Terminado, PideCerrar;

        readonly WF.Screen pantalla;
        readonly TimeSpan duracion;

        // Se guarda la hora de final en vez de ir restando segundos. Así no se desvía aunque el
        // ordenador vaya lento, y al volver de la suspensión marca el tiempo correcto.
        // En UTC, para que no le afecte el cambio de hora.
        readonly DateTime horaFinal;

        readonly CirculoPuntos puntos = new CirculoPuntos(60, 5, 83, 4.2, 2.6, Ajustes.PuntoGastado, Ajustes.PuntoGrande) { Width = 176, Height = 176 };
        readonly Cifras cifras = new Cifras(new SolidColorBrush(Ajustes.Texto), FontWeights.Bold);
        readonly VentanaMini mini = new VentanaMini();
        readonly DispatcherTimer pulso;
        bool haTerminado;

        public VentanaReloj(TimeSpan duracion, WF.Screen pantalla)
        {
            this.duracion = duracion;
            this.pantalla = pantalla;
            horaFinal = DateTime.UtcNow + duracion;

            Title = "Temporizador - reloj";
            Width = Ajustes.AnchoTarjeta;
            Height = Ajustes.AltoTarjeta;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;

            var botones = CrearBotones();
            Content = CrearTarjeta(botones);

            MouseEnter += (s, e) => botones.Visibility = Visibility.Visible;
            MouseLeave += (s, e) => botones.Visibility = Visibility.Hidden;
            MouseLeftButtonDown += (s, e) =>
            {
                if (haTerminado) AvisarCierre();
                else DragMove();
            };
            SourceInitialized += (s, e) =>
            {
                Nativo.QuitarFoco(this);
                ColocarEnLaEsquina();
            };
            Loaded += (s, e) => ColocarEnLaEsquina();

            mini.MouseLeftButtonDown += (s, e) =>
            {
                Diario.Apuntar("clic en el pequeno");
                Ajustes.EnPequeno = false;
                VerEnGrande();
            };

            // Diez veces por segundo, para que los puntos se apaguen con suavidad.
            pulso = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(100) };
            pulso.Tick += (s, e) => Actualizar();
        }

        // ---------- Aspecto ----------

        UIElement CrearTarjeta(UIElement botones)
        {
            var interior = new Grid();
            interior.Children.Add(puntos);
            interior.Children.Add(cifras);
            interior.Children.Add(botones);

            return new Border
            {
                Background = new SolidColorBrush(Ajustes.Fondo),
                CornerRadius = new CornerRadius(14),
                BorderBrush = new SolidColorBrush(Color.FromArgb(40, 0, 0, 0)),
                BorderThickness = new Thickness(1),
                Child = interior
            };
        }

        /// <summary>Botones "-" y "x" de la esquina. Solo se ven con el ratón encima.</summary>
        StackPanel CrearBotones()
        {
            const string dibujoMenos = "M0,5 L10,5";
            const string dibujoEquis = "M0,0 L10,10 M10,0 L0,10";

            var botones = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(4),
                Visibility = Visibility.Hidden
            };
            botones.Children.Add(CrearBoton(dibujoMenos, "Dejar en pequeño junto a la hora", () =>
            {
                Diario.Apuntar("clic en -");
                Ajustes.EnPequeno = true;
                VerEnPequeno();
            }));
            botones.Children.Add(CrearBoton(dibujoEquis, "Quitar temporizador", AvisarCierre));
            return botones;
        }

        static UIElement CrearBoton(string dibujo, string ayuda, Action alPulsar)
        {
            var boton = new Border
            {
                Width = 32,
                Height = 32,
                Background = Brushes.Transparent, // sin fondo, solo se podría pulsar justo en las líneas
                Cursor = Cursors.Hand,
                ToolTip = ayuda,
                Child = new Path
                {
                    Data = Geometry.Parse(dibujo),
                    Stroke = new SolidColorBrush(Color.FromRgb(110, 110, 110)),
                    StrokeThickness = 1.6,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            boton.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true; // que el clic no llegue a la tarjeta y empiece a arrastrarla
                alPulsar();
            };
            return boton;
        }

        void ColocarEnLaEsquina()
        {
            var zona = pantalla.WorkingArea; // la pantalla sin la barra de tareas

            // Primero se lleva a su pantalla, porque cada una puede tener una escala distinta
            // (100 %, 150 %...) y hasta que no está en ella no se puede saber cuál es.
            Nativo.Mover(this, zona.Right - 400, zona.Bottom - 300);

            double escala = VisualTreeHelper.GetDpi(this).DpiScaleX;
            int ancho = (int)Math.Round(Ajustes.AnchoTarjeta * escala);
            int alto = (int)Math.Round(Ajustes.AltoTarjeta * escala);
            int margen = (int)Math.Round(Ajustes.MargenTarjeta * escala);
            Nativo.Colocar(this, zona.Right - ancho - margen, zona.Bottom - alto - margen, ancho, alto);
        }

        // ---------- Mostrar y quitar ----------

        public void Empezar()
        {
            Actualizar();
            pulso.Start();
            if (Ajustes.EnPequeno) VerEnPequeno();
            else Show();
        }

        public void Quitar()
        {
            pulso.Stop();
            mini.Close();
            Close();
        }

        void VerEnPequeno()
        {
            Hide();
            mini.Mostrar(true);
        }

        void VerEnGrande()
        {
            mini.Mostrar(false);
            Show();
        }

        void AvisarCierre() { if (PideCerrar != null) PideCerrar(); }

        // ---------- Cuenta atrás ----------

        void Actualizar()
        {
            var queda = horaFinal - DateTime.UtcNow;
            if (queda > TimeSpan.Zero) MostrarTiempo(queda);
            else MostrarFinal(-queda);
        }

        void MostrarTiempo(TimeSpan queda)
        {
            // Se redondea hacia arriba para que empiece en 10:00 y no en 9:59.
            int segundos = (int)Math.Ceiling(queda.TotalSeconds);
            string texto = (segundos / 60) + ":" + (segundos % 60).ToString("00");
            double parteQueQueda = queda.TotalSeconds / duracion.TotalSeconds;

            bool esLargo = texto.Length > 5; // de 100 minutos en adelante
            cifras.Mostrar(texto, esLargo ? 46 : 54);
            puntos.Mostrar(parteQueQueda, 1);
            mini.Actualizar(texto, parteQueQueda);
        }

        void MostrarFinal(TimeSpan desdeElFinal)
        {
            if (!haTerminado)
            {
                haTerminado = true;
                cifras.Mostrar("0:00", 54);
                VerEnGrande(); // al acabar siempre se ve en grande
                if (Terminado != null) Terminado();
            }

            // Los puntos laten una vez por segundo hasta que se cierra.
            double momento = desdeElFinal.TotalSeconds % 1.0;
            double latido = 0.5 + 0.5 * Math.Cos(momento * 2 * Math.PI);
            puntos.Mostrar(1, 0.15 + 0.85 * latido);
        }
    }
}
