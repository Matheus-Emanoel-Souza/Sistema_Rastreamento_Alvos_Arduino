@echo off
setlocal EnableDelayedExpansion
REM ============================================================
REM Compila o RadarTorres (Release), mostrando uma animacao de
REM progresso durante o restore/build, abre o aplicativo ao final e
REM fecha a janela sozinha -- sem esperar ENTER quando tudo deu certo.
REM
REM Uso:
REM   build.bat            compila em Release (dotnet restore + build),
REM                         ja roda o app compilado (via run.bat) e
REM                         fecha a janela do build automaticamente
REM
REM A "%%" mostrada durante a compilacao e uma ANIMACAO/estimativa, nao
REM o progresso real do MSBuild (a CLI do dotnet nao expoe isso de
REM forma simples em texto puro) -- serve so pra indicar visualmente
REM que o processo esta rodando. Em caso de ERRO (restore ou build),
REM a janela continua mostrando o log completo e espera "Pressione
REM ENTER" antes de fechar -- so o caminho de SUCESSO fecha sozinho,
REM depois de abrir o aplicativo.
REM
REM Para publicar um instalador distribuivel (self-contained +
REM Inno Setup), use build\publish.ps1 em vez deste script:
REM   powershell -ExecutionPolicy Bypass -File build\publish.ps1
REM ============================================================

set "SOLUTION=%~dp0RadarTorres.sln"
set "LOGDIR=%TEMP%\RadarTorres-build"
if not exist "%LOGDIR%" mkdir "%LOGDIR%" >nul 2>nul

REM Backspace de verdade (caractere 0x08) para reescrever a mesma linha
REM no console a cada atualizacao da animacao, em vez de imprimir uma
REM linha nova a cada tick (truque classico de batch).
for /F %%A in ('"prompt $H &for %%B in (1) do rem"') do set "BS=%%A"
set "APAGAR=%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%%BS%"

where dotnet >nul 2>nul
if errorlevel 1 (
    echo [ERRO] .NET SDK nao encontrado no PATH. Instale o .NET 9 SDK:
    echo        https://dotnet.microsoft.com/download/dotnet/9.0
    goto :fim
)

REM Um RadarTorres aberto a partir do bin\Release trava o .exe/.dll e o
REM build falha com MSB3027 ("arquivo em uso por outro processo") --
REM pior: o run.bat abriria o executavel ANTIGO. Fecha essas copias
REM antes de compilar: primeiro pedindo para fechar a janela e, se
REM nao fecharem em 10 s (ex.: dialogo aberto), encerrando o processo.
REM So mexe em copias DESTE executavel (nao no app instalado nem no
REM build Debug).
set "EXE=%~dp0src\RadarTorres.App\bin\Release\net9.0-windows\RadarTorres.App.exe"
powershell -NoProfile -ExecutionPolicy Bypass -Command "$p = @(Get-Process -Name RadarTorres.App -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $env:EXE }); if ($p.Count -eq 0) { exit 0 }; Write-Host ('==> Fechando ' + $p.Count + ' copia(s) aberta(s) do RadarTorres para liberar o executavel...'); $p | ForEach-Object { [void]$_.CloseMainWindow() }; $p | ForEach-Object { if (-not $_.WaitForExit(10000)) { Stop-Process -Id $_.Id -Force } }; exit 0"

set "RESTORE_LOG=%LOGDIR%\restore.log"
set "BUILD_LOG=%LOGDIR%\build.log"

call :RodarComAnimacao "Restaurando pacotes NuGet" restore restore "" "%RESTORE_LOG%"
if not "!STEP_OK!"=="1" (
    echo.
    echo [ERRO] Falha no dotnet restore. Log completo:
    echo ----------------------------------------------------------------------
    type "%RESTORE_LOG%"
    echo ----------------------------------------------------------------------
    goto :fim
)

call :RodarComAnimacao "Compilando RadarTorres.sln (Release)" build build "-c Release --no-restore" "%BUILD_LOG%"
if not "!STEP_OK!"=="1" (
    echo.
    echo [ERRO] Falha no dotnet build. Log completo:
    echo ----------------------------------------------------------------------
    type "%BUILD_LOG%"
    echo ----------------------------------------------------------------------
    goto :fim
)

echo.
echo ==^> Build concluido com sucesso. Log completo:
echo ----------------------------------------------------------------------
type "%BUILD_LOG%"
echo ----------------------------------------------------------------------
echo.
echo ==^> Abrindo o aplicativo...
call "%~dp0run.bat" --sem-verificar
exit /b 0

:fim
echo.
set /p _="Pressione ENTER para fechar..."
exit /b 0

REM ---------------------------------------------------------------
REM :RodarComAnimacao <rotulo exibido> <nome curto da etapa> <verbo do dotnet> <args extras> <arquivo de log>
REM Roda "dotnet <verbo> "%SOLUTION%" <args extras>" em segundo plano
REM (saida redirecionada para o log), mostra uma animacao de "%%"
REM enquanto isso e define STEP_OK=1/0 ao final, conforme o codigo de
REM saida real do comando. Verbo/args vem separados (em vez de um
REM comando pronto com aspas embutidas) porque batch nao tem como
REM escapar aspas dentro de aspas -- assim cada aspas so aparece uma
REM vez, sem aninhamento.
REM ---------------------------------------------------------------
:RodarComAnimacao
set "ROTULO=%~1"
set "ETAPA=%~2"
set "VERBO=%~3"
set "EXTRA=%~4"
set "LOG=%~5"
set "RUNNER=%LOGDIR%\%ETAPA%.cmd"
set "DONE_FLAG=%LOGDIR%\%ETAPA%.done"
set "EXIT_FLAG=%LOGDIR%\%ETAPA%.exit"
if exist "%DONE_FLAG%" del /q "%DONE_FLAG%" >nul 2>nul
if exist "%EXIT_FLAG%" del /q "%EXIT_FLAG%" >nul 2>nul

REM Mini-script proprio pra etapa, cada comando na sua propria linha: e
REM o jeito robusto de capturar o errorlevel do dotnet de verdade (numa
REM unica linha encadeada com "&", o cmd expande %%errorlevel%% de uma
REM vez so, ANTES do dotnet rodar de fato -- sempre voltaria 0). O
REM "(echo ...)" entre parenteses evita o cmd confundir um errorlevel
REM que comeca com digito (0, 1, 2...) com uma redireccao de handle
REM numerico (ex.: "0>arquivo" viraria redirecionar stdin, nao gravar
REM "0" no arquivo).
> "%RUNNER%" echo @echo off
>> "%RUNNER%" echo dotnet %VERBO% "%SOLUTION%" %EXTRA% ^>"%LOG%" 2^>^&1
>> "%RUNNER%" echo (echo %%errorlevel%%^)^>"%EXIT_FLAG%"
>> "%RUNNER%" echo (echo done^)^>"%DONE_FLAG%"

start "" /b cmd /c "%RUNNER%"

set "SPIN=- \ /"
set /a PCT=5
:anim_loop
if exist "%DONE_FLAG%" goto :anim_done
for %%S in (%SPIN%) do (
    set /a PCT+=!RANDOM! %% 4 + 1
    if !PCT! gtr 95 set /a PCT=95
    <nul set /p "=%APAGAR%  %ROTULO%... !PCT!%% %%S   "
    ping -n 2 127.0.0.1 >nul
)
goto :anim_loop

:anim_done
<nul set /p "=%APAGAR%  %ROTULO%... 100%%          "
echo.
set /p STEP_EXIT=<"%EXIT_FLAG%"
if "!STEP_EXIT!"=="0" (set "STEP_OK=1") else (set "STEP_OK=0")
exit /b 0
