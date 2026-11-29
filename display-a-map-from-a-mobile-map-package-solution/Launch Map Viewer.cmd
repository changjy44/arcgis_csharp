@echo off
setlocal
set "MAPVIEWER_EXE=DisplayAMapFromAMobileMapPackage.exe"
pushd "%~dp0" || goto inaccessible

for %%F in ("%MAPVIEWER_EXE%" "coreclr.dll" "hostfxr.dll" "runtimecore.dll" "SMBuildings.mmpk") do (
    if not exist "%%~F" goto incomplete
)

set "MAPVIEWER_LOG=%TEMP%\MapViewer-startup-%RANDOM%-%RANDOM%.log"
set "COREHOST_TRACE=1"
set "COREHOST_TRACEFILE=%MAPVIEWER_LOG%"

echo Starting Map Viewer. Keep this window open until the app exits.
start "" /wait ".\%MAPVIEWER_EXE%"
set "MAPVIEWER_EXIT=%ERRORLEVEL%"

if "%MAPVIEWER_EXIT%"=="0" (
    if exist "%MAPVIEWER_LOG%" del /q "%MAPVIEWER_LOG%"
    popd
    exit /b 0
)

set "COREHOST_TRACE="
set "COREHOST_TRACEFILE="
>>"%MAPVIEWER_LOG%" echo.
>>"%MAPVIEWER_LOG%" echo Map Viewer exit code: %MAPVIEWER_EXIT%
>>"%MAPVIEWER_LOG%" echo Processor architecture: %PROCESSOR_ARCHITECTURE%
if defined PROCESSOR_ARCHITEW6432 >>"%MAPVIEWER_LOG%" echo Native architecture: %PROCESSOR_ARCHITEW6432%
>>"%MAPVIEWER_LOG%" echo Recent Windows application errors for %MAPVIEWER_EXE%:

powershell.exe -NoProfile -Command "Get-WinEvent -FilterHashtable @{LogName='Application'; Id=1000,1026; StartTime=(Get-Date).AddMinutes(-5)} -ErrorAction SilentlyContinue | Where-Object { $_.Message -like ('*' + $env:MAPVIEWER_EXE + '*') } | Select-Object -First 4 | Format-List TimeCreated,ProviderName,Id,Message | Out-String -Width 160" >>"%MAPVIEWER_LOG%" 2>&1

echo Map Viewer exited with code %MAPVIEWER_EXIT%.
echo Startup log: "%MAPVIEWER_LOG%"
pause
popd
exit /b %MAPVIEWER_EXIT%

:incomplete
echo The publish folder is incomplete. Extract the entire ZIP before launching.
pause
popd
exit /b 1

:inaccessible
echo The publish folder could not be opened. Extract the ZIP to a local folder.
pause
exit /b 1
