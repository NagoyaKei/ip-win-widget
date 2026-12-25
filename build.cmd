@echo off
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
"%FW%\csc.exe" /nologo /codepage:65001 /target:winexe /optimize+ /warnaserror+ /win32manifest:"%~dp0app.manifest" /win32icon:"%~dp0icon.ico" /out:"%~dp0ip-win-widget.exe" /lib:"%FW%\WPF" /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.Web.Extensions.dll "%~dp0IpWidget.cs"
