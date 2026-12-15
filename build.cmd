@echo off
rem Builds the launcher and puts the finished files in "Launcher\Doudi Launcher".
rem The result runs on any Windows 10/11 PC. The .NET runtime is inside the exe.
cd /d "%~dp0"
dotnet publish src\DoudiLauncher.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o "Doudi Launcher"
if errorlevel 1 (
  echo.
  echo Build failed.
  pause
  exit /b 1
)
echo.
echo Done. Run: %~dp0Doudi Launcher\DoudiLauncher.exe
pause
