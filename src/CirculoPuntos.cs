using System;
using System.Windows;
using System.Windows.Media;

namespace Temporizador
{
    /// <summary>
    /// Puntos en círculo, como los minutos de un reloj. Se apagan uno a uno desde las doce,
    /// en el sentido de las agujas, según se gasta el tiempo.
    /// </summary>
    sealed class CirculoPuntos : FrameworkElement
    {
        readonly int cantidad;
        readonly int cadaCuantosGrande;
        readonly double radioCirculo, radioGrande, radioPequeno;
        readonly Color colorGastado, colorGrande;

        double parteQueQueda = 1; // de 1 (recién empezado) a 0 (acabado)
        double intensidad = 1;    // de 1 (color normal) a 0 (como gastados); sirve para el latido final

        /// <param name="cadaCuantosGrande">5 = un punto grande cada cinco; 1 = todos grandes.</param>
        public CirculoPuntos(int cantidad, int cadaCuantosGrande, double radioCirculo, double radioGrande, double radioPequeno, Color colorGastado, Color colorGrande)
        {
            this.cantidad = cantidad;
            this.cadaCuantosGrande = cadaCuantosGrande;
            this.radioCirculo = radioCirculo;
            this.radioGrande = radioGrande;
            this.radioPequeno = radioPequeno;
            this.colorGastado = colorGastado;
            this.colorGrande = colorGrande;
        }

        public void Mostrar(double nuevaParte, double nuevaIntensidad)
        {
            // Se llama diez veces por segundo: si el cambio no se va a notar, no se vuelve a pintar.
            bool casiIgual = Math.Abs(nuevaParte - parteQueQueda) < 0.0002 && Math.Abs(nuevaIntensidad - intensidad) < 0.01;
            if (casiIgual) return;

            parteQueQueda = nuevaParte;
            intensidad = nuevaIntensidad;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext lienzo)
        {
            var centro = new Point(ActualWidth / 2, ActualHeight / 2);
            double gastados = (1 - parteQueQueda) * cantidad; // con decimales: el punto actual se apaga poco a poco

            for (int i = 0; i < cantidad; i++)
            {
                double encendido = Math.Max(0, Math.Min(1, i + 1 - gastados)) * intensidad;
                bool esGrande = i % cadaCuantosGrande == 0;
                var color = Mezclar(colorGastado, esGrande ? colorGrande : Ajustes.PuntoPequeno, encendido);
                double radio = esGrande ? radioGrande : radioPequeno;

                double angulo = i * 2 * Math.PI / cantidad;
                var posicion = new Point(centro.X + radioCirculo * Math.Sin(angulo), centro.Y - radioCirculo * Math.Cos(angulo));
                lienzo.DrawEllipse(new SolidColorBrush(color), null, posicion, radio, radio);
            }
        }

        /// <summary>Color intermedio: 0 da el primero y 1 da el segundo.</summary>
        static Color Mezclar(Color desde, Color hasta, double cuanto)
        {
            return Color.FromArgb(
                Mezclar(desde.A, hasta.A, cuanto),
                Mezclar(desde.R, hasta.R, cuanto),
                Mezclar(desde.G, hasta.G, cuanto),
                Mezclar(desde.B, hasta.B, cuanto));
        }

        static byte Mezclar(byte desde, byte hasta, double cuanto)
        {
            return (byte)Math.Round(desde + (hasta - desde) * cuanto);
        }
    }
}
