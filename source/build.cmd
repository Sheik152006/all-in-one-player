@echo off
rem "build.cmd module" builds the PowerShell photo editing module, PhotoEdit.dll.
rem Builds "All-in-One Player.exe" one folder up, beside libmpv-2.dll. Run "All-in-One Player.exe" --install afterwards.
setlocal
cd /d "%~dp0"
set FW=C:\Windows\Microsoft.NET\Framework64\v4.0.30319
set REFS=/r:%FW%\WPF\PresentationFramework.dll /r:%FW%\WPF\PresentationCore.dll /r:%FW%\WPF\WindowsBase.dll /r:%FW%\WPF\UIAutomationProvider.dll /r:%FW%\WPF\UIAutomationTypes.dll /r:System.Xaml.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:Microsoft.CSharp.dll
set WEB="/r:..\Microsoft.Web.WebView2.Core.dll" "/r:..\Microsoft.Web.WebView2.Wpf.dll"
set RES=/res:Theme.xaml,Theme.xaml /res:MainWindow.xaml,MainWindow.xaml /res:Music.xaml,Music.xaml /res:Radio.xaml,Radio.xaml /res:Dj.xaml,Dj.xaml /res:Deck.xaml,Deck.xaml /res:app.ico,app.ico
set SRC=App.cs Previews.cs YouTube.cs Sites.cs Dial.cs Nets.cs Music.cs Radio.cs Tv.cs TvPage.cs Dj.cs DjEngine.cs AutoDj.cs Beats.cs DjSet.cs Extras.cs Library.cs SettingsPage.cs Controls.cs Imaging.cs Settings.cs Mpv.cs Install.cs Luts.cs EditCore.cs EditMore.cs EditLayers.cs EditPlus.cs Psd.cs EditDoc.cs EditSteps.cs EditView.cs Editor.cs EditorPlus.cs
set SMA=C:\Windows\Microsoft.NET\assembly\GAC_MSIL\System.Management.Automation\v4.0_3.0.0.0__31bf3856ad364e35\System.Management.Automation.dll
if /i "%~1"=="module" (
  "%FW%\csc.exe" /nologo /codepage:65001 /unsafe /optimize+ /platform:x64 /define:MODULE /target:library %REFS% "/r:%SMA%" "/out:..\PhotoEdit.dll" PhotoCmd.cs Luts.cs EditCore.cs EditMore.cs EditLayers.cs EditPlus.cs Psd.cs EditDoc.cs EditSteps.cs Imaging.cs Settings.cs Mpv.cs Controls.cs
) else if "%~1"=="" (
  "%FW%\csc.exe" /nologo /codepage:65001 /unsafe /optimize+ /platform:x64 /target:winexe /win32icon:app.ico /win32manifest:app.manifest %REFS% %WEB% %RES% "/out:..\All-in-One Player.exe" %SRC%
) else (
  "%FW%\csc.exe" /nologo /codepage:65001 /unsafe /optimize+ /platform:x64 /define:TEST /target:exe /main:AioPlayer.Tests /win32icon:app.ico /win32manifest:app.manifest %REFS% %WEB% %RES% "/out:%~1" %SRC% Tests.cs Tests2.cs Tests3.cs Tests4.cs Tests5.cs Tests6.cs Tests7.cs
)
