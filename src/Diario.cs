using System;
using System.IO;

namespace Temporizador
{
    /// <summary>
    /// Apunta en Temporizador.log qué se abre, qué se cierra y los errores.
    /// No guarda las teclas que se pulsan.
    /// </summary>
    static class Diario
    {
        const long TamanoMaximo = 100000; // en bytes; al pasarlo se empieza un archivo nuevo

        static readonly string ruta = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Temporizador.log");

        public static void Apuntar(string mensaje)
        {
            try
            {
                if (File.Exists(ruta) && new FileInfo(ruta).Length > TamanoMaximo) File.Delete(ruta);

                string hora = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff ");
                File.AppendAllText(ruta, hora + mensaje + Environment.NewLine);
            }
            catch
            {
                // No poder escribir el diario nunca debe estropear el temporizador.
            }
        }
    }
}
