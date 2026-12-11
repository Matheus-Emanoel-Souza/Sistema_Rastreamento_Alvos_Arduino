@echo off
REM ============================================================
REM Roda o RadarTorres compilado em Release.
REM
REM Uso:
REM   run.bat                  abre o app; se o executavel nao existir
REM                            ou estiver mais velho que o codigo-fonte
REM                            (.cs/.xaml/.csproj), recompila antes com
REM                            build.bat (que abre o app ao terminar)
REM   run.bat --sem-verificar  abre direto, sem checar se esta
REM                            atualizado (usado pelo build.bat)
REM
REM Se o RadarTorres (deste mesmo executavel) ja estiver aberto, nao
REM abre uma segunda copia: varias copias abertas travam o .exe e
REM impedem o build.bat de substituir o executavel.
REM ============================================================
setlocal

set "RAIZ=%~dp0"
set "PASTA_BIN=%RAIZ%src\RadarTorres.App\bin\Release\net9.0-windows"
set "EXE=%PASTA_BIN%\RadarTorres.App.exe"
set "DLL=%PASTA_BIN%\RadarTorres.App.dll"
set "FONTES=%RAIZ%src\RadarTorres.App"

if /I "%~1"=="--sem-verificar" goto :abrir

if not exist "%DLL%" (
    echo ==^> Executavel ainda nao compilado. Compilando com build.bat...
    call "%RAIZ%build.bat"
    exit /b
)

REM Codigo-fonte mais novo que a DLL compilada = executavel desatualizado.
powershell -NoProfile -ExecutionPolicy Bypass -Command "$dll = (Get-Item -LiteralPath $env:DLL).LastWriteTime; $novo = Get-ChildItem -Path $env:FONTES -Recurse -File -Include *.cs,*.xaml,*.csproj | Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' -and $_.LastWriteTime -gt $dll } | Select-Object -First 1; if ($novo) { Write-Host ('    Alterado depois do ultimo build: ' + $novo.FullName.Substring($env:FONTES.Length + 1)); exit 1 }; exit 0"
if errorlevel 1 (
    echo ==^> O executavel esta desatualizado. Recompilando com build.bat...
    call "%RAIZ%build.bat"
    exit /b
)

:abrir
if not exist "%EXE%" (
    echo [ERRO] Executavel nao encontrado em:
    echo        %EXE%
    echo.
    echo Compile o app primeiro com build.bat.
    exit /b 1
)

powershell -NoProfile -ExecutionPolicy Bypass -Command "if (Get-Process -Name RadarTorres.App -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $env:EXE }) { exit 1 }; exit 0"
if errorlevel 1 (
    echo ==^> O RadarTorres ja esta aberto. Use a janela existente ou feche-a antes
    echo     de abrir de novo.
    exit /b 0
)

echo ==^> Iniciando RadarTorres.App...
start "" "%EXE%"
exit /b 0
