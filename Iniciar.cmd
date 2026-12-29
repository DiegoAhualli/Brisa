@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%fx%\csc.exe" goto fail
if not exist bin mkdir bin
set "extra="
set "kind=winexe"
if /i "%~1"=="test" set "kind=exe"
if /i "%~1"=="test" set "extra=tests\Preview.cs"
"%fx%\csc.exe" /nologo /codepage:65001 /platform:x64 /win32icon:assets\Brisa.ico /resource:assets\Brisa.ico,Brisa.ico /win32manifest:src\Brisa.manifest /target:%kind% /optimize+ /out:bin\Brisa.exe /resource:src\Main.xaml,Main.xaml /r:"%fx%\WPF\PresentationCore.dll" /r:"%fx%\WPF\PresentationFramework.dll" /r:"%fx%\WPF\WindowsBase.dll" /r:"%fx%\System.Xaml.dll" src\App.cs src\Dashboard.cs src\ActivityUI.cs src\PrivacyUI.cs src\CatalogUI.cs src\Icons.cs %extra% src\Cleaner.cs src\Metrics.cs src\Activity.cs src\Privacy.cs src\Catalog.cs /r:Microsoft.CSharp.dll /r:System.Management.dll
if errorlevel 1 goto fail
if /i "%~1"=="test" goto test
if /i "%~1"=="build" (
 popd
 exit /b 0
)
start "" "%CD%\bin\Brisa.exe"
popd
exit /b 0
:test
"%fx%\csc.exe" /nologo /codepage:65001 /platform:x64 /out:bin\Tests.exe tests\Tests.cs src\Cleaner.cs src\Metrics.cs src\Activity.cs src\Privacy.cs src\Catalog.cs /r:Microsoft.CSharp.dll /r:System.Management.dll
if errorlevel 1 goto fail
bin\Tests.exe || goto fail
bin\Brisa.exe --test-ui
if not "%errorlevel%"=="0" goto fail
if defined BRISA_PREVIEW if not exist bin\Brisa-0.5.4-Resumen.png goto fail
call "%~f0" build || goto fail
start "" /wait "%CD%\bin\Brisa.exe" --test-ui
if not "%errorlevel%"=="0" goto fail
popd
exit /b 0
:fail
echo Error. Verifica .NET Framework 4.8 y Windows x64. Cerra Brisa antes de recompilar.
if not defined CI pause
popd
exit /b 1
