@rem Interactive AutoKiss Flow wrapper for build-all.ps1.
@echo off
setlocal EnableExtensions

if not exist "%~dp0.dependencies\" goto dependencies_missing

:choose_reference_source
set "USE_DEPS="
set /p "USE_DEPS=Use local .dependencies references for both KK and KKS? [Y/n]: "
if "%USE_DEPS%"=="" set "USE_DEPS=Y"
if /i "%USE_DEPS%"=="Y" goto use_dependencies
if /i "%USE_DEPS%"=="YES" goto use_dependencies
if /i "%USE_DEPS%"=="N" goto ask_kk_root
if /i "%USE_DEPS%"=="NO" goto ask_kk_root
echo Please enter Y or N.
goto choose_reference_source

:dependencies_missing
echo Local .dependencies directory was not found.
goto ask_kk_root

:use_dependencies
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0build-all.ps1"
goto finish

:ask_kk_root
set "KK_ROOT="
set /p "KK_ROOT=KK reference root (for example the KK game folder): "
set "KK_ROOT=%KK_ROOT:"=%"
if "%KK_ROOT%"=="" (
    echo A KK reference root is required.
    goto ask_kk_root
)

:ask_kks_root
set "KKS_ROOT="
set /p "KKS_ROOT=KKS reference root (for example the KKS game folder): "
set "KKS_ROOT=%KKS_ROOT:"=%"
if "%KKS_ROOT%"=="" (
    echo A KKS reference root is required.
    goto ask_kks_root
)

powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0build-all.ps1" -KKGameRoot "%KK_ROOT%" -KKSGameRoot "%KKS_ROOT%"

:finish
set "EXIT_CODE=%ERRORLEVEL%"
if not "%EXIT_CODE%"=="0" pause
endlocal & exit /b %EXIT_CODE%
