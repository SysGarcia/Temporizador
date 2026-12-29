@echo off
rem Crea Temporizador.exe a partir de los archivos de la carpeta src.
rem Usa el compilador que ya trae Windows: no hay que instalar nada.
rem Si el programa está abierto, ciérralo antes (icono junto a la hora, Salir).
rem Para dejar el .exe en otro sitio:  compilar.cmd C:\ruta\Temporizador.exe

chcp 65001 >nul
cd /d "%~dp0"
set "NET=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
set "SALIDA=%~1"
if "%SALIDA%"=="" set "SALIDA=Temporizador.exe"

"%NET%\csc.exe" /nologo /codepage:65001 /target:winexe /optimize+ /platform:x64 ^
  /win32manifest:app.manifest /win32icon:icono.ico /out:"%SALIDA%" ^
  /r:"%NET%\WPF\PresentationFramework.dll" ^
  /r:"%NET%\WPF\PresentationCore.dll" ^
  /r:"%NET%\WPF\WindowsBase.dll" ^
  /r:"%NET%\System.Xaml.dll" ^
  /r:System.Windows.Forms.dll ^
  /r:System.Drawing.dll ^
  src\*.cs || exit /b 1

echo Listo: %SALIDA%
