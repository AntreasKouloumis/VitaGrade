@echo off
rem Starts the hub
if exist "%~dp0..\VitaGrade.exe" (start "" "%~dp0..\VitaGrade.exe") else (echo VitaGrade.exe is not built yet. & pause)
