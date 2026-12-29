using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using WF = System.Windows.Forms;

namespace Temporizador
{
    /// <summary>
    /// Versión pequeña del reloj, sobre la barra de tareas y pegada a los iconos de la derecha.
    /// Windows 11 no deja meter nada dentro de la barra, así que es una ventana puesta encima
    /// que comprueba a menudo si sigue en su sitio.
    /// </summary>
    sealed class VentanaMini : Window
    {
        readonly CirculoPuntos puntos;
        readonly Cifras cifras;
        bool activa;               // si toca verla; puede estar escondida un rato por un juego o un vídeo
        int ultimaX, ultimaY;

        public VentanaMini()
        {
            bool barraClara = Ajustes.BarraClara;
            byte tono = (byte)(barraClara ? 0 : 255); // negro sobre barra clara, blanco sobre oscura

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

            cifras = new Cifras(barraClara ? Brushes.Black : Brushes.White, FontWeights.Normal) { Margin = new Thickness(0, 0, 6, 0) };
            puntos = new CirculoPuntos(12, 1, 7.6, 1.4, 1.4, Color.FromArgb(70, tono, tono, tono), Ajustes.PuntoPequeno) { Width = 18, Height = 18 };

            var fila = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(9, 0, 7, 0) };
            fila.Children.Add(cifras);
            fila.Children.Add(puntos);

            // El fondo es casi transparente, pero no del todo: en lo que es transparente del todo
            // los clics pasan a la ventana de debajo.
            var fondoNormal = new SolidColorBrush(Color.FromArgb(1, tono, tono, tono));
            var fondoConRaton = new SolidColorBrush(Color.FromArgb(24, tono, tono, tono));
            var caja = new Border { CornerRadius = new CornerRadius(5), Background = fondoNormal, Child = fila };
            Content = caja;

            MouseEnter += (s, e) => caja.Background = fondoConRaton;
            MouseLeave += (s, e) => caja.Background = fondoNormal;
            SourceInitialized += (s, e) =>
            {
                Nativo.QuitarFoco(this);
                ColocarEnLaBarra();
            };
            SizeChanged += (s, e) => ColocarEnLaBarra();
        }

        public void Mostrar(bool mostrar)
        {
            activa = mostrar;
            if (mostrar)
            {
                Show();
                ColocarEnLaBarra();
            }
            else Hide();
        }

        public void Actualizar(string texto, double parteQueQueda)
        {
            cifras.Mostrar(texto, 15);
            puntos.Mostrar(parteQueQueda, 1);
            if (!activa) return;

            // Con un juego o un vídeo a pantalla completa se aparta, y vuelve al terminar.
            bool hayPantallaCompleta = Nativo.HayPantallaCompleta(WF.Screen.PrimaryScreen.Bounds);
            if (hayPantallaCompleta && IsVisible) Hide();
            else if (!hayPantallaCompleta && !IsVisible) Show();

            if (IsVisible) ColocarEnLaBarra();
        }

        void ColocarEnLaBarra()
        {
            bool ventanaCreada = new WindowInteropHelper(this).Handle != IntPtr.Zero;
            if (!ventanaCreada) return;

            Int32Rect barra, iconos;
            if (!Nativo.BuscarBarraDeTareas(out barra, out iconos)) return;

            double escala = VisualTreeHelper.GetDpi(this).DpiScaleX;
            int ancho = (int)Math.Ceiling(ActualWidth * escala);
            int alto = (int)Math.Round(Height * escala);
            int separacion = (int)Math.Round(4 * escala);
            int x = iconos.X - ancho - separacion;
            int y = barra.Y + (barra.Height - alto) / 2;

            // Al pulsar la barra, Windows la pone por delante y taparía el reloj. Solo se mueve si hace
            // falta, y no mientras se eligen los minutos, para no aparecer encima de esa ventana.
            bool tapada = !VentanaMinutos.Abierta && Nativo.EstaLaBarraEn(x + ancho / 2, y + alto / 2);
            if (x == ultimaX && y == ultimaY && !tapada) return;

            ultimaX = x;
            ultimaY = y;
            Nativo.Mover(this, x, y);
        }
    }
}
