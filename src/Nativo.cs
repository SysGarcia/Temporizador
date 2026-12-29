using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using D = System.Drawing;

namespace Temporizador
{
    /// <summary>
    /// Todo lo que se le pide directamente a Windows porque .NET no lo ofrece.
    /// Las constantes y funciones en inglés conservan su nombre oficial, para poder buscarlas
    /// en la documentación de Microsoft.
    /// </summary>
    static class Nativo
    {
        // ---------- Teclado ----------

        public const int WH_KEYBOARD_LL = 13;
        public const int WM_KEYDOWN = 0x100;
        public const int WM_SYSKEYDOWN = 0x104; // teclas pulsadas con Alt
        public const uint LLKHF_EXTENDED = 1;

        public delegate IntPtr FuncionGancho(int codigo, IntPtr mensaje, IntPtr datos);

        /// <summary>KBDLLHOOKSTRUCT. El orden de los campos lo fija Windows: no se puede cambiar.</summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct DatosTecla
        {
            public uint Tecla, CodigoFisico, Marcas, Hora;
            public IntPtr Extra;
        }

        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int tipo, FuncionGancho funcion, IntPtr modulo, uint hilo);
        [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr gancho);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr gancho, int codigo, IntPtr mensaje, IntPtr datos);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int tecla);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string nombre);

        // ---------- Imágenes ----------

        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr objeto);

        // ---------- Ventanas ----------

        const int GWL_STYLE = -16;
        const int GWL_EXSTYLE = -20;
        const int WS_CAPTION = 0x00C00000;
        const int WS_MAXIMIZE = 0x01000000;
        const int WS_EX_TOOLWINDOW = 0x80;
        const int WS_EX_NOACTIVATE = 0x08000000;
        const uint SWP_NOSIZE = 0x1;
        const uint SWP_NOACTIVATE = 0x10;
        const uint GA_ROOT = 2;
        static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        const string ClaseBarraDeTareas = "Shell_TrayWnd";
        const string ClaseIconosDerecha = "TrayNotifyWnd";

        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }

        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr ventana, IntPtr detrasDe, int x, int y, int ancho, int alto, uint opciones);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr ventana, int cual);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr ventana, int cual, int valor);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string clase, string titulo);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr padre, IntPtr despuesDe, string clase, string titulo);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr ventana, out RECT zona);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT punto);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr ventana, uint cual);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr ventana, StringBuilder nombre, int maximo);

        /// <summary>Hace que la ventana no robe el foco al pulsarla ni aparezca en Alt+Tab.</summary>
        public static void QuitarFoco(Window ventana)
        {
            var id = new WindowInteropHelper(ventana).Handle;
            SetWindowLong(id, GWL_EXSTYLE, GetWindowLong(id, GWL_EXSTYLE) | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
        }

        /// <summary>Mueve la ventana y la deja por encima de las demás. En píxeles reales, no en unidades de WPF.</summary>
        public static void Mover(Window ventana, int x, int y)
        {
            SetWindowPos(new WindowInteropHelper(ventana).Handle, HWND_TOPMOST, x, y, 0, 0, SWP_NOACTIVATE | SWP_NOSIZE);
        }

        /// <summary>Como Mover, pero cambiando también el tamaño.</summary>
        public static void Colocar(Window ventana, int x, int y, int ancho, int alto)
        {
            SetWindowPos(new WindowInteropHelper(ventana).Handle, HWND_TOPMOST, x, y, ancho, alto, SWP_NOACTIVATE);
        }

        /// <summary>Dónde están la barra de tareas y sus iconos de la derecha. Devuelve false si no los encuentra.</summary>
        public static bool BuscarBarraDeTareas(out Int32Rect barra, out Int32Rect iconos)
        {
            barra = iconos = Int32Rect.Empty;

            var ventanaBarra = FindWindow(ClaseBarraDeTareas, null);
            var ventanaIconos = FindWindowEx(ventanaBarra, IntPtr.Zero, ClaseIconosDerecha, null);
            if (ventanaBarra == IntPtr.Zero || ventanaIconos == IntPtr.Zero) return false;

            RECT zonaBarra, zonaIconos;
            if (!GetWindowRect(ventanaBarra, out zonaBarra) || !GetWindowRect(ventanaIconos, out zonaIconos)) return false;

            barra = ComoRectangulo(zonaBarra);
            iconos = ComoRectangulo(zonaIconos);
            return true;
        }

        static Int32Rect ComoRectangulo(RECT zona)
        {
            return new Int32Rect(zona.Left, zona.Top, zona.Right - zona.Left, zona.Bottom - zona.Top);
        }

        /// <summary>
        /// Si lo que se ve en ese punto es la barra de tareas. Solo cuenta la barra:
        /// los menús y los avisos de Windows sí pueden quedar por encima del reloj.
        /// </summary>
        public static bool EstaLaBarraEn(int x, int y)
        {
            var ventana = WindowFromPoint(new POINT { X = x, Y = y });
            return GetAncestor(ventana, GA_ROOT) == FindWindow(ClaseBarraDeTareas, null);
        }

        /// <summary>Si el programa que se está usando ocupa toda la pantalla, como un juego o un vídeo.</summary>
        public static bool HayPantallaCompleta(D.Rectangle pantalla)
        {
            var ventana = GetForegroundWindow();
            RECT zona;
            if (ventana == IntPtr.Zero || !GetWindowRect(ventana, out zona)) return false;

            bool ocupaTodo = zona.Left <= pantalla.Left && zona.Top <= pantalla.Top
                && zona.Right >= pantalla.Right && zona.Bottom >= pantalla.Bottom;
            if (!ocupaTodo || EsDeWindows(ventana)) return false;

            // Una ventana normal maximizada también ocupa toda la pantalla si la barra se esconde sola,
            // pero conserva su barra de título. Un juego o un vídeo no la tienen.
            int estilo = GetWindowLong(ventana, GWL_STYLE);
            bool maximizada = (estilo & WS_MAXIMIZE) != 0;
            bool conBarraDeTitulo = (estilo & WS_CAPTION) == WS_CAPTION;
            return !(maximizada && conBarraDeTitulo);
        }

        /// <summary>Escritorio, barra de tareas, menú Inicio y vista de tareas: ocupan la pantalla, pero no cuentan.</summary>
        static bool EsDeWindows(IntPtr ventana)
        {
            var nombre = new StringBuilder(64);
            GetClassName(ventana, nombre, nombre.Capacity);
            switch (nombre.ToString())
            {
                case "Progman":
                case "WorkerW":
                case ClaseBarraDeTareas:
                case "Windows.UI.Core.CoreWindow":
                case "XamlExplorerHostIslandWindow":
                    return true;
                default:
                    return false;
            }
        }
    }
}
