@echo off
setlocal

REM -------------------------------------------------
REM nasazeni do verzovaneho adresare <cil>\<projekt>\<projekt>_<verze>
REM pouziti: copy_to_JisApp.bat [cilovy adresar]   (vychozi C:\JisApp, napr. N:\JisApp nebo \\server\JisApp)
REM existujici verzi neprepisuje - muze byt prave spustena, nutno zvysit verzi ve version.txt
REM jmeno projektu = jmeno adresare, ve kterem je tento soubor (koren repozitare s version.txt)
REM promenne JIS_* - bez predpony by se predaly do MSBuild jako vlastnosti (OUTDIR = OutDir, VERSION = Version)
REM spolecny soubor pro vsechny projekty - vzor: C:\VSPROJECT\JisResources\Nastroje\copy_to_JisApp.bat
REM -------------------------------------------------

cd /d "%~dp0"
for %%I in ("%CD%") do set JIS_PROJECT=%%~nxI

set JIS_ROOT=%~1
if "%JIS_ROOT%"=="" set JIS_ROOT=C:\JisApp

REM projekt v podadresari <projekt>\<projekt>.csproj, nebo primo v koreni repozitare
set JIS_PROJDIR=
if exist "%JIS_PROJECT%\%JIS_PROJECT%.csproj" set JIS_PROJDIR=%JIS_PROJECT%\
set JIS_CSPROJ=%JIS_PROJDIR%%JIS_PROJECT%.csproj
set JIS_OUTDIR=%JIS_PROJDIR%bin\Release\net48

echo.
echo ==========================================
echo PROJECT : %JIS_PROJECT%
echo ==========================================
echo.

if not exist "%JIS_CSPROJ%" (
echo Projekt %JIS_CSPROJ% nenalezen.
pause
exit /b 1
)

REM -------------------------------------------------
REM nacteni verze
REM -------------------------------------------------

set /p JIS_VERSION=<version.txt

echo VERSION : %JIS_VERSION%
echo.

set JIS_TARGET=%JIS_ROOT%\%JIS_PROJECT%\%JIS_PROJECT%_%JIS_VERSION%

if exist "%JIS_TARGET%" (
echo Adresar %JIS_TARGET% uz existuje.
echo Zvyste verzi ve version.txt.
pause
exit /b 1
)

REM -------------------------------------------------
REM build  (stary vystup smazat - nekopirovat zastarale knihovny)
REM JisPack=false - JisResources nezvysuje verzi a nevytvari nupkg
REM spousti se z korene repozitare - nektere csproj ctou version.txt relativne k aktualnimu adresari
REM -------------------------------------------------

if exist "%JIS_PROJDIR%bin\Release" rmdir /s /q "%JIS_PROJDIR%bin\Release"

dotnet build "%JIS_CSPROJ%" -c Release -p:JisPack=false

if errorlevel 1 (
echo.
echo BUILD FAILED
pause
exit /b 1
)

REM -------------------------------------------------
REM kopirovani release
REM -------------------------------------------------

echo.
echo Copying files to:
echo %JIS_TARGET%
echo.

mkdir "%JIS_TARGET%"

xcopy /E /Y /I "%JIS_OUTDIR%" "%JIS_TARGET%"

if errorlevel 1 (
echo.
echo COPY FAILED
pause
exit /b 1
)

REM -------------------------------------------------
REM sestavy (rdlc), ktere nejsou soucasti vystupu programu - spolecny adresar <cil>\Reports (Goa.PathReports)
REM -------------------------------------------------

if exist "%JIS_PROJDIR%Reports\*.rdlc" if not exist "%JIS_OUTDIR%\Reports\*.rdlc" (
if not exist "%JIS_ROOT%\Reports" mkdir "%JIS_ROOT%\Reports"
xcopy /Y /I "%JIS_PROJDIR%Reports\*.rdlc" "%JIS_ROOT%\Reports"
if errorlevel 1 (
echo.
echo COPY REPORTS FAILED
pause
exit /b 1
)
)

echo.
echo ==========================================
echo RELEASE READY
echo ==========================================
echo.

echo %JIS_TARGET%

pause
exit /b 0
