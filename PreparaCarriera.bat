@echo off
setlocal
rem Use Windows PowerShell modules even when started from PowerShell 7.
set "PSModulePath=%SystemRoot%\System32\WindowsPowerShell\v1.0\Modules"
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoLogo -NoProfile -STA -ExecutionPolicy RemoteSigned -File "%~dp0PreparaCarriera.ps1" %*
set "result=%ERRORLEVEL%"
if not "%result%"=="0" echo Preparazione non completata. Consultare il messaggio sopra.
if "%~1"=="" pause
exit /b %result%
