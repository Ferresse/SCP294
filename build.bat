@echo off
rem Builds SCP294 and copies SCP294.dll into %APPDATA%\EXILED\Plugins.
rem Output is also saved to build.log so it can be checked afterwards.
cd /d "%~dp0"
dotnet build -c Release -nologo -clp:NoSummary > build.log 2>&1
set RESULT=%ERRORLEVEL%
type build.log
echo.
if %RESULT%==0 (
  echo BUILD SUCCEEDED - restart the server to load the new version.
) else (
  echo BUILD FAILED - see the errors above or in build.log
)
echo.
pause
