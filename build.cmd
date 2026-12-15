@echo off
setlocal
pushd "%~dp0" || exit /b 1
dotnet msbuild build.proj -t:Package -nologo -m:1 %*
set "BUILD_RESULT=%ERRORLEVEL%"
popd
exit /b %BUILD_RESULT%
