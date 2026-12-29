@echo off
rem Vuelve a crear Temporizador.exe a partir de Temporizador.cs. Cierra antes el programa (icono junto al reloj, Salir).
cd /d "%~dp0"
set NET=C:\Windows\Microsoft.NET\Framework64\v4.0.30319
"%NET%\csc.exe" /nologo /codepage:65001 /target:winexe /optimize+ /platform:x64 /win32manifest:app.manifest /out:Temporizador.exe /r:"%NET%\WPF\PresentationFramework.dll" /r:"%NET%\WPF\PresentationCore.dll" /r:"%NET%\WPF\WindowsBase.dll" /r:"%NET%\System.Xaml.dll" /r:System.Windows.Forms.dll /r:System.Drawing.dll Temporizador.cs
