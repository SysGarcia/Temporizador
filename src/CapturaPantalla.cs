using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using D = System.Drawing;

namespace Temporizador
{
    /// <summary>
    /// Hace una foto de la pantalla y su versión borrosa, para el fondo de VentanaMinutos.
    /// Las imágenes solo están en memoria: no se guardan en el disco.
    /// </summary>
    static class CapturaPantalla
    {
        const int Reduccion = 4;
        const int RadioDifuminado = 14;

        public static void Hacer(D.Rectangle zona, out BitmapSource nitida, out BitmapSource borrosa)
        {
            nitida = Fotografiar(zona);
            borrosa = Difuminar(nitida, zona.Width / Reduccion, zona.Height / Reduccion);
        }

        static BitmapSource Fotografiar(D.Rectangle zona)
        {
            using (var imagen = new D.Bitmap(zona.Width, zona.Height, D.Imaging.PixelFormat.Format32bppRgb))
            {
                using (var lienzo = D.Graphics.FromImage(imagen))
                    lienzo.CopyFromScreen(zona.Location, D.Point.Empty, zona.Size);

                IntPtr copia = imagen.GetHbitmap();
                try
                {
                    var foto = Imaging.CreateBitmapSourceFromHBitmap(copia, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    foto.Freeze();
                    return foto;
                }
                finally
                {
                    // CRÍTICO: .NET no libera esta copia por su cuenta. Sin esta línea, cada vez que
                    // se abre la ventana se perderían varios megas de memoria.
                    Nativo.DeleteObject(copia);
                }
            }
        }

        /// <summary>Difumina en pequeño: es más rápido y, al estirarlo, queda igual de suave.</summary>
        static BitmapSource Difuminar(BitmapSource foto, int ancho, int alto)
        {
            // La imagen sobresale por los cuatro lados; si no, el difuminado dejaría los bordes oscuros.
            const int sobra = RadioDifuminado * 2;
            var imagen = new Image
            {
                Source = foto,
                Stretch = Stretch.Fill,
                Width = ancho + sobra * 2,
                Height = alto + sobra * 2,
                Margin = new Thickness(-sobra),
                Effect = new BlurEffect { Radius = RadioDifuminado, RenderingBias = RenderingBias.Quality }
            };
            RenderOptions.SetBitmapScalingMode(imagen, BitmapScalingMode.HighQuality);

            var marco = new Grid { Width = ancho, Height = alto, ClipToBounds = true, Background = Brushes.Black };
            marco.Children.Add(imagen);

            // Como no está en ninguna ventana, hay que pedirle a mano que se coloque antes de pintarlo.
            marco.Measure(new Size(ancho, alto));
            marco.Arrange(new Rect(0, 0, ancho, alto));

            var resultado = new RenderTargetBitmap(ancho, alto, 96, 96, PixelFormats.Pbgra32);
            resultado.Render(marco);
            resultado.Freeze();
            return resultado;
        }
    }
}
