@echo off
rem Dois cliques aqui sobem todo o PragFy (edicao Pessoal) neste PC. Veja o iniciar.ps1.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0iniciar.ps1" %*
echo.
pause
