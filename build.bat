@echo off
setlocal
set FX=C:\Windows\Microsoft.NET\Framework64\v4.0.30319
set CSC=%FX%\csc.exe
set WPF=%FX%\WPF
if not exist "%CSC%" (
    echo ERROR: .NET Framework C# compiler not found at %CSC%
    exit /b 1
)
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ ^
    /win32icon:"%~dp0IconLight.ico" ^
    /resource:"%~dp0IconLight.ico",RealmeBudsPortable.IconLight.ico ^
    /resource:"%~dp0IconDark.ico",RealmeBudsPortable.IconDark.ico ^
    /out:"%~dp0..\OpenBuds Control.exe" ^
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Xaml.dll ^
    /r:"%WPF%\WindowsBase.dll" /r:"%WPF%\PresentationCore.dll" /r:"%WPF%\PresentationFramework.dll" ^
    "%~dp0Program.cs" "%~dp0BluetoothTransport.cs" "%~dp0ModelCatalog.cs" "%~dp0OppoProtocol.cs" "%~dp0BudsSession.cs" "%~dp0WpfTheme.cs" "%~dp0MainWindow.cs"
if errorlevel 1 exit /b 1
echo Build succeeded: %~dp0..\OpenBuds Control.exe
