@echo off
rem NZBstreamer starten: server + webclient, daarna opent de browser.
pwsh -NoProfile -ExecutionPolicy Bypass -File "%~dp0start.ps1" %*
