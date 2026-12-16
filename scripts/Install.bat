@echo off
setlocal
pushd "%~dp0"
if errorlevel 1 (
    echo Install failed: cannot open the extracted folder. Extract the zip again and retry.
    pause
    exit /b 1
)
powershell -ExecutionPolicy Bypass -File install.ps1
set "result=%ERRORLEVEL%"
echo.
if "%result%"=="0" (
    echo Installation succeeded. Start Inventor to use the add-in.
) else (
    echo Installation failed. Read the message above, correct the problem, and run Install.bat again.
)
popd
pause
exit /b %result%
