using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Temporizador
{
    /// <summary>
    /// Texto del tiempo ("9:59") con todas las cifras igual de anchas.
    /// Así los números no bailan de un lado a otro al pasar los segundos.
    /// </summary>
    sealed class Cifras : StackPanel
    {
        // Anchos en proporción al tamaño de la letra.
        const double AnchoCifra = 0.56;
        const double AnchoDosPuntos = 0.27;

        readonly Brush color;
        readonly FontWeight grosor;
        string textoActual;

        public Cifras(Brush color, FontWeight grosor)
        {
            this.color = color;
            this.grosor = grosor;
            Orientation = Orientation.Horizontal;
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.Center;
        }

        public void Mostrar(string texto, double tamano)
        {
            if (texto == textoActual) return;

            // Las casillas solo se crean de nuevo si cambia cuántas hay (de 10:00 a 9:59, por ejemplo).
            bool mismasCasillas = textoActual != null && textoActual.Length == texto.Length;
            if (!mismasCasillas) CrearCasillas(texto, tamano);

            for (int i = 0; i < texto.Length; i++)
                ((TextBlock)Children[i]).Text = texto[i].ToString();
            textoActual = texto;
        }

        void CrearCasillas(string texto, double tamano)
        {
            Children.Clear();
            foreach (char caracter in texto)
            {
                Children.Add(new TextBlock
                {
                    FontFamily = Ajustes.Letra,
                    FontWeight = grosor,
                    FontSize = tamano,
                    Foreground = color,
                    Width = tamano * (caracter == ':' ? AnchoDosPuntos : AnchoCifra),
                    TextAlignment = TextAlignment.Center
                });
            }
        }
    }
}
