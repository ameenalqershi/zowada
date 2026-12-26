@echo off
cd /d "%~dp0backend\src\Zowada.Api"
where dotnet >nul 2>nul || (echo Install the .NET 10 SDK first: https://dotnet.microsoft.com/download/dotnet/10.0 & pause & exit /b 1)
echo Starting... open http://localhost:5080
start "" cmd /c "timeout /t 8 >nul & start http://localhost:5080"
dotnet run -c Release
pause
