using System;
using System.IO;
using System.Media;
using System.Windows.Threading;

namespace Temporizador
{
    /// <summary>Sonido de la alarma: dos notas de campana en bucle, creadas por el propio programa.</summary>
    sealed class Campana
    {
        SoundPlayer sonido;
        DispatcherTimer limite;

        public void Sonar()
        {
            Parar();
            sonido = new SoundPlayer(CrearSonido());
            sonido.PlayLooping();

            limite = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Ajustes.SegundosDeSonido) };
            limite.Tick += (s, e) => Parar();
            limite.Start();
        }

        public void Parar()
        {
            if (limite != null)
            {
                limite.Stop();
                limite = null;
            }
            if (sonido != null)
            {
                sonido.Stop();
                sonido.Dispose();
                sonido = null;
            }
        }

        /// <summary>Crea en memoria un archivo WAV mono de 16 bits.</summary>
        static Stream CrearSonido()
        {
            const int muestrasPorSegundo = 44100;
            const int bytesPorMuestra = 2;
            const int muestras = (int)(muestrasPorSegundo * 1.6); // 1,6 segundos, con el silencio final
            const int bytesDeSonido = muestras * bytesPorMuestra;

            var memoria = new MemoryStream();
            var wav = new BinaryWriter(memoria);

            // Cabecera WAV: el orden y el tamaño de cada dato los fija el formato.
            wav.Write("RIFF".ToCharArray());
            wav.Write(36 + bytesDeSonido);
            wav.Write("WAVEfmt ".ToCharArray());
            wav.Write(16);                                   // tamaño de este bloque
            wav.Write((short)1);                             // sin comprimir
            wav.Write((short)1);                             // un canal
            wav.Write(muestrasPorSegundo);
            wav.Write(muestrasPorSegundo * bytesPorMuestra); // bytes por segundo
            wav.Write((short)bytesPorMuestra);
            wav.Write((short)16);                            // bits por muestra
            wav.Write("data".ToCharArray());
            wav.Write(bytesDeSonido);

            for (int i = 0; i < muestras; i++)
            {
                double segundo = (double)i / muestrasPorSegundo;
                double valor = Nota(segundo, 880) + Nota(segundo - 0.22, 1174.66); // la, y luego re
                wav.Write((short)(Math.Max(-1, Math.Min(1, valor)) * 32000));
            }

            wav.Flush();
            memoria.Position = 0;
            return memoria;
        }

        /// <summary>Una nota que empieza de golpe y se apaga poco a poco, como una campana.</summary>
        static double Nota(double segundo, double frecuencia)
        {
            if (segundo < 0) return 0; // todavía no le toca sonar

            double subida = Math.Min(1, segundo / 0.005); // 5 ms de entrada, para que no haga "clac"
            double apagado = Math.Exp(-4.5 * segundo);
            double onda = Math.Sin(2 * Math.PI * frecuencia * segundo) + 0.3 * Math.Sin(4 * Math.PI * frecuencia * segundo);
            return 0.38 * subida * apagado * onda;
        }
    }
}
