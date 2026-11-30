@echo off
setlocal
cd /d "%~dp0"

where dotnet >nul 2>nul
if errorlevel 1 (
    echo .NET 8 SDK introuvable.
    echo Installe-le depuis : https://dotnet.microsoft.com/download/dotnet/8.0
    pause
    exit /b 1
)

if /i "%~1"=="full" goto full

echo === Build leger : un seul .exe, necessite le .NET 8 Desktop Runtime ===
dotnet publish Corrector.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -o dist
goto end

:full
echo === Build autonome : un seul .exe, aucun prerequis (plus gros) ===
dotnet publish Corrector.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o dist

:end
if errorlevel 1 (
    echo Echec de la publication.
    pause
    exit /b 1
)
echo.
echo Termine : dist\Corrector.exe
pause
