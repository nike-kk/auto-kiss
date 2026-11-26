@rem Interactive AutoKiss wrapper for build.ps1.
@echo off
setlocal EnableExtensions

:choose_target
set "TARGET="
set /p "TARGET=Build target [KK/KKS]: "
if /i "%TARGET%"=="KK" goto target_ok
if /i "%TARGET%"=="KKS" goto target_ok
echo Please enter KK or KKS.
goto choose_target

:target_ok
:choose_product
set "PRODUCT="
set /p "PRODUCT=Product [AutoKiss/AutoHSetup]: "
if /i "%PRODUCT%"=="AutoKiss" goto product_ok
if /i "%PRODUCT%"=="AutoHSetup" goto product_ok
echo Please enter AutoKiss or AutoHSetup.
goto choose_product

:product_ok
if not exist "%~dp0..\.dependencies\" goto dependencies_missing

:choose_reference_source
set "USE_DEPS="
set /p "USE_DEPS=Use local .dependencies references? [Y/n]: "
if "%USE_DEPS%"=="" set "USE_DEPS=Y"
if /i "%USE_DEPS%"=="Y" goto use_dependencies
if /i "%USE_DEPS%"=="YES" goto use_dependencies
if /i "%USE_DEPS%"=="N" goto ask_reference_root
if /i "%USE_DEPS%"=="NO" goto ask_reference_root
echo Please enter Y or N.
goto choose_reference_source

:dependencies_missing
echo Local .dependencies directory was not found.
goto ask_reference_root

:use_dependencies
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1" -Target %TARGET% -Product %PRODUCT%
goto finish

:ask_reference_root
set "GAME_ROOT="
set /p "GAME_ROOT=Reference root (for example the %TARGET% game folder): "
set "GAME_ROOT=%GAME_ROOT:"=%"
if "%GAME_ROOT%"=="" (
    echo A reference root is required when .dependencies is not used.
    goto ask_reference_root
)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1" -Target %TARGET% -Product %PRODUCT% -GameRoot "%GAME_ROOT%"

:finish
set "EXIT_CODE=%ERRORLEVEL%"
if not "%EXIT_CODE%"=="0" pause
endlocal & exit /b %EXIT_CODE%
