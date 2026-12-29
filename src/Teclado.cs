using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;

namespace Temporizador
{
    /// <summary>
    /// Escucha el teclado de todo Windows y avisa con eventos.
    ///
    /// CRÍTICO: Windows llama a AlPulsar con cada tecla y espera la respuesta antes de seguir.
    /// Por eso escucha en un hilo propio y solo encola avisos: si tardara, el teclado iría a
    /// tirones y Windows podría dejar de avisarnos.
    ///
    /// - Normalmente solo se queda con el Intro del teclado numérico.
    /// - Mientras se eligen los minutos se queda con casi todas las teclas. Así la ventana de los
    ///   minutos no tiene que quitarle el foco al programa que se esté usando.
    /// </summary>
    sealed class Teclado : IDisposable
    {
        // Los escribe la interfaz y los lee el hilo del teclado; de ahí "volatile".
        public volatile bool EligiendoMinutos;
        public volatile bool AlarmaSonando;
        public volatile bool Pausado;

        public event Action Abrir, PararAlarma, Borrar, Confirmar, Cancelar;
        public event Action<int> Digito;

        readonly Dispatcher interfaz;

        // Teclas cuya pulsación nos hemos quedado. También hay que quedarse con su soltada: si no,
        // el otro programa vería soltar una tecla que nunca vio pulsar.
        readonly HashSet<int> teclasNuestras = new HashSet<int>();

        // CRÍTICO: hay que guardar el delegado en un campo. Si no, .NET lo borra de la memoria
        // y el programa se cierra cuando Windows intenta llamarlo.
        Nativo.FuncionGancho funcionGancho;
        IntPtr gancho;
        Dispatcher hiloTeclado;

        public Teclado(Dispatcher interfaz) { this.interfaz = interfaz; }

        /// <summary>Empieza a escuchar. Devuelve false si Windows no lo permite.</summary>
        public bool Instalar()
        {
            using (var listo = new ManualResetEvent(false))
            {
                var hilo = new Thread(() =>
                {
                    hiloTeclado = Dispatcher.CurrentDispatcher;
                    funcionGancho = AlPulsar;
                    gancho = Nativo.SetWindowsHookEx(Nativo.WH_KEYBOARD_LL, funcionGancho, Nativo.GetModuleHandle(null), 0);
                    listo.Set();
                    if (gancho == IntPtr.Zero) return;

                    Dispatcher.Run(); // se queda aquí hasta Dispose
                    Nativo.UnhookWindowsHookEx(gancho);
                });
                hilo.IsBackground = true;
                hilo.Priority = ThreadPriority.AboveNormal;
                hilo.SetApartmentState(ApartmentState.STA);
                hilo.Start();
                listo.WaitOne();
            }
            return gancho != IntPtr.Zero;
        }

        /// <summary>Windows llama aquí cada vez que se pulsa o se suelta una tecla.</summary>
        IntPtr AlPulsar(int codigo, IntPtr mensaje, IntPtr datos)
        {
            if (codigo >= 0)
            {
                var info = (Nativo.DatosTecla)Marshal.PtrToStructure(datos, typeof(Nativo.DatosTecla));
                int tecla = (int)info.Tecla;

                // Los dos Intro tienen el mismo código; el del teclado numérico va marcado como "extendido".
                bool extendida = (info.Marcas & Nativo.LLKHF_EXTENDED) != 0;
                int id = tecla | (extendida ? 0x100 : 0);

                int tipo = mensaje.ToInt32();
                bool seHaPulsado = tipo == Nativo.WM_KEYDOWN || tipo == Nativo.WM_SYSKEYDOWN;

                bool esNuestra = seHaPulsado ? AlBajar(tecla, extendida, id) : teclasNuestras.Remove(id);
                if (esNuestra) return new IntPtr(1); // 1 = la tecla no llega a ningún otro programa
            }
            return Nativo.CallNextHookEx(gancho, codigo, mensaje, datos);
        }

        /// <summary>Devuelve true si la tecla es nuestra y no debe llegar a otros programas.</summary>
        bool AlBajar(int tecla, bool extendida, int id)
        {
            return EligiendoMinutos
                ? AlBajarEligiendoMinutos(tecla, extendida, id)
                : AlBajarNormal(tecla, extendida, id);
        }

        bool AlBajarNormal(int tecla, bool extendida, int id)
        {
            // Una tecla mantenida se repite sola: si la primera vez fue nuestra, las repeticiones también.
            if (teclasNuestras.Contains(id)) return true;

            bool esIntroNumerico = tecla == Teclas.Intro && extendida;
            if (!esIntroNumerico || Pausado || HayModificador(true)) return false;

            teclasNuestras.Add(id);
            if (AlarmaSonando)
            {
                Avisar(PararAlarma);
            }
            else
            {
                // Se activa ya, sin esperar a la ventana, para no perder números escritos muy deprisa.
                EligiendoMinutos = true;
                Avisar(Abrir);
            }
            return true;
        }

        bool AlBajarEligiendoMinutos(int tecla, bool extendida, int id)
        {
            // Se dejan pasar el volumen, Alt+Tab, Ctrl+C y similares.
            if (EsModificadorOMultimedia(tecla) || HayModificador(false)) return false;

            bool esRepeticion = !teclasNuestras.Add(id);

            // Borrar es la única que puede repetirse al mantenerla pulsada.
            if (tecla == Teclas.Retroceso)
            {
                Avisar(Borrar);
                return true;
            }
            if (esRepeticion) return true;

            if (tecla == Teclas.Intro) Avisar(Confirmar);
            else if (tecla == Teclas.Escape) Avisar(Cancelar);
            else
            {
                int digito = ComoDigito(tecla, extendida);
                if (digito >= 0) interfaz.BeginInvoke(new Action(() => { if (Digito != null) Digito(digito); }));
            }
            return true; // el resto de teclas no hace nada, pero tampoco llega al programa de debajo
        }

        /// <summary>Encola el aviso en la interfaz y vuelve enseguida, sin esperar a que termine.</summary>
        void Avisar(Action aviso) { if (aviso != null) interfaz.BeginInvoke(aviso); }

        static bool EstaPulsada(int tecla) { return (Nativo.GetAsyncKeyState(tecla) & 0x8000) != 0; }

        static bool HayModificador(bool contarMayusculas)
        {
            return EstaPulsada(Teclas.Control) || EstaPulsada(Teclas.Alt)
                || EstaPulsada(Teclas.WindowsIzquierda) || EstaPulsada(Teclas.WindowsDerecha)
                || (contarMayusculas && EstaPulsada(Teclas.Mayusculas));
        }

        static bool EsModificadorOMultimedia(int tecla)
        {
            return (tecla >= Teclas.Mayusculas && tecla <= Teclas.Alt)
                || tecla == Teclas.BloqMayus || tecla == Teclas.BloqNum || tecla == Teclas.ImprPant
                || tecla == Teclas.WindowsIzquierda || tecla == Teclas.WindowsDerecha
                || (tecla >= Teclas.PrimeraMultimedia && tecla <= Teclas.UltimaMultimedia);
        }

        /// <summary>Número de 0 a 9 que corresponde a la tecla, o -1 si no es un número.</summary>
        static int ComoDigito(int tecla, bool extendida)
        {
            if (tecla >= Teclas.Cero && tecla <= Teclas.Cero + 9) return tecla - Teclas.Cero;
            if (tecla >= Teclas.CeroNumerico && tecla <= Teclas.CeroNumerico + 9) return tecla - Teclas.CeroNumerico;

            // Con Bloq Num apagado el teclado numérico manda flechas, Inicio, Fin... Las flechas
            // de verdad van marcadas como extendidas, y así se distinguen.
            if (extendida) return -1;
            return Array.IndexOf(Teclas.NumericoSinBloqNum, tecla);
        }

        public void Dispose() { if (hiloTeclado != null) hiloTeclado.InvokeShutdown(); }

        /// <summary>Códigos de tecla de Windows (en su documentación, "virtual-key codes").</summary>
        static class Teclas
        {
            public const int Retroceso = 0x08, Intro = 0x0D, Escape = 0x1B;
            public const int Mayusculas = 0x10, Control = 0x11, Alt = 0x12;
            public const int WindowsIzquierda = 0x5B, WindowsDerecha = 0x5C;
            public const int BloqMayus = 0x14, BloqNum = 0x90, ImprPant = 0x2C;
            public const int Cero = 0x30, CeroNumerico = 0x60;

            // Mayúsculas, Ctrl y Alt de cada lado, teclas de navegador, volumen y reproducción.
            public const int PrimeraMultimedia = 0xA0, UltimaMultimedia = 0xB7;

            // En orden del 0 al 9: Insert, Fin, Abajo, AvPág, Izquierda, Centro, Derecha, Inicio, Arriba, RePág.
            public static readonly int[] NumericoSinBloqNum = { 0x2D, 0x23, 0x28, 0x22, 0x25, 0x0C, 0x27, 0x24, 0x26, 0x21 };
        }
    }
}
