@echo off
rem Builds TLRPResourceEditor (Release). Output log: build_log.txt next to this file.
cd /d "%~dp0"
set LOG=%~dp0build_log.txt
echo Build started %date% %time% > "%LOG%"
set MSB=
for /f "usebackq delims=" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.Component.MSBuild -find MSBuild\**\Bin\MSBuild.exe 2^>nul`) do set MSB=%%i
if defined MSB (
  echo Using "%MSB%" >> "%LOG%"
  if not exist "packages\Fody.1.30.0-beta01" "%MSB%" TLRPResourceEditor.sln /t:restore /p:RestorePackagesConfig=true /v:minimal /nologo >> "%LOG%" 2>&1
  "%MSB%" TLRPResourceEditor.sln /p:Configuration=Release /v:minimal /nologo >> "%LOG%" 2>&1
) else (
  echo vswhere/MSBuild not found, using dotnet msbuild >> "%LOG%"
  dotnet msbuild TLRPResourceEditor.sln /p:Configuration=Release /v:minimal /nologo >> "%LOG%" 2>&1
)
echo EXITCODE=%ERRORLEVEL% >> "%LOG%"
