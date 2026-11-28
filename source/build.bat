@echo off
setlocal
pushd "%~dp0"
set "WCYDECODE_CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%WCYDECODE_CSC%" set "WCYDECODE_CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%WCYDECODE_CSC%" goto missing
"%WCYDECODE_CSC%" /nologo /utf8output /target:winexe /platform:anycpu /optimize+ /checked- /codepage:65001 /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Web.Extensions.dll /win32manifest:app.manifest /win32icon:wcydecode.ico /out:..\wcydecode.exe *.cs
if errorlevel 1 goto failed
echo Build successful: ..\wcydecode.exe
popd
pause
exit /b 0
:missing
echo .NET Framework C# compiler was not found. Install .NET Framework 4.8.
:failed
echo Build failed. See error above.
popd
pause
exit /b 1
