using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WF = System.Windows.Forms;

namespace Temporizador
{
    /// <summary>
    /// Pantalla completa difuminada para elegir los minutos.
    /// No recibe las teclas directamente: se las pasa el Controlador desde Teclado.
    /// </summary>
    sealed class VentanaMinutos : Window
    {
        const int MaximoDeCifras = 3;
        const int SegundosSinTocarNada = 30;

        /// <summary>Si hay una abierta. La versión pequeña del reloj lo mira para no ponerse encima.</summary>
        public static bool Abierta { get; private set; }

        public event Action PideCerrar;
        public readonly WF.Screen Pantalla;

        readonly UIElement capaBorrosa;
        readonly TextBlock numero;
        readonly DispatcherTimer cierreAutomatico;
        string cifras = "";

        public int Minutos { get { return cifras == "" ? 0 : int.Parse(cifras); } }

        public VentanaMinutos(WF.Screen pantalla)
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

            // Windows no difumina lo que hay detrás de una ventana normal, así que se usa una foto de
            // la pantalla: la nítida queda debajo y la borrosa aparece encima poco a poco.
            BitmapSource nitida, borrosa;
            CapturaPantalla.Hacer(pantalla.Bounds, out nitida, out borrosa);

            numero = CrearNumero();
            capaBorrosa = CrearCapaBorrosa(borrosa, numero);

            var contenido = new Grid();
            contenido.Children.Add(new Image { Source = nitida, Stretch = Stretch.Fill });
            contenido.Children.Add(capaBorrosa);
            Content = contenido;

            // Si nadie escribe nada se cierra sola, para no dejar el teclado ocupado.
            cierreAutomatico = new DispatcherTimer { Interval = TimeSpan.FromSeconds(SegundosSinTocarNada) };
            cierreAutomatico.Tick += (s, e) =>
            {
                cierreAutomatico.Stop();
                AvisarCierre();
            };

            SourceInitialized += (s, e) =>
            {
                Nativo.QuitarFoco(this);
                OcuparPantalla();
            };
            Loaded += (s, e) =>
            {
                OcuparPantalla(); // otra vez: WPF puede recolocar la ventana al mostrarla
                capaBorrosa.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(160)));
            };
            MouseDown += (s, e) => AvisarCierre();
            Closed += (s, e) =>
            {
                cierreAutomatico.Stop();
                Abierta = false;
            };

            Abierta = true;
            MostrarCifras();
        }

        static TextBlock CrearNumero()
        {
            return new TextBlock
            {
                FontFamily = Ajustes.Letra,
                FontSize = 240,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                LineHeight = 220,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight
            };
        }

        static UIElement CrearCapaBorrosa(ImageSource fondo, UIElement numero)
        {
            var palabraMinutos = new TextBlock
            {
                Text = "minutos",
                FontFamily = Ajustes.Letra,
                FontSize = 36,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            var centro = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            centro.Children.Add(numero);
            centro.Children.Add(palabraMinutos);

            var oscurecido = new Border { Background = new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)) };

            var capa = new Grid { Opacity = 0 }; // empieza invisible; la animación la hace aparecer
            capa.Children.Add(new Image { Source = fondo, Stretch = Stretch.Fill });
            capa.Children.Add(oscurecido);
            capa.Children.Add(centro);
            return capa;
        }

        void OcuparPantalla()
        {
            var zona = Pantalla.Bounds;
            Nativo.Colocar(this, zona.X, zona.Y, zona.Width, zona.Height);
        }

        void AvisarCierre() { if (PideCerrar != null) PideCerrar(); }

        public void AnadirDigito(int digito)
        {
            bool ceroInicial = cifras == "" && digito == 0;
            if (cifras.Length >= MaximoDeCifras || ceroInicial) return;
            cifras += digito;
            MostrarCifras();
        }

        public void BorrarDigito()
        {
            if (cifras.Length > 0) cifras = cifras.Substring(0, cifras.Length - 1);
            MostrarCifras();
        }

        void MostrarCifras()
        {
            bool vacio = cifras == "";
            numero.Text = vacio ? "0" : cifras;
            numero.Foreground = vacio ? new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)) : Brushes.White;

            // Cada tecla vuelve a poner a cero la cuenta del cierre automático.
            cierreAutomatico.Stop();
            cierreAutomatico.Start();
        }

        /// <summary>Quita el difuminado poco a poco y luego cierra la ventana.</summary>
        public void Desvanecer()
        {
            cierreAutomatico.Stop();
            var animacion = new DoubleAnimation(0, TimeSpan.FromMilliseconds(120));
            animacion.Completed += (s, e) => Close();
            capaBorrosa.BeginAnimation(OpacityProperty, animacion);
        }
    }
}
