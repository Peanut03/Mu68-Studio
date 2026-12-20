param([string]$Name='Mu68-Studio.exe')
$ErrorActionPreference='Stop'
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$wpf=Join-Path $fx 'WPF'
& gcc.exe -std=c99 -O2 -shared -static-libgcc '-Wl,--export-all-symbols,--no-insert-timestamp' -s ../source/monocypher.c -o MuCrypto64.dll
if($LASTEXITCODE){throw 'Unable to compile the Windows crypto library'}
& "$fx\csc.exe" /nologo /target:winexe /resource:PrevStudioBase.hex,PrevStudioBase.hex /resource:PrevStudioLegacy.hex,PrevStudioLegacy.hex /resource:V41StudioBase.hex,V41StudioBase.hex /resource:V41StudioLegacy.hex,V41StudioLegacy.hex /resource:V40StudioBase.hex,V40StudioBase.hex /resource:V40StudioLegacy.hex,V40StudioLegacy.hex /resource:V39StudioBase.hex,V39StudioBase.hex /resource:V39StudioLegacy.hex,V39StudioLegacy.hex /resource:Standalone.hex,Standalone.hex /resource:StudioBase.hex,StudioBase.hex /resource:StudioLegacy.hex,StudioLegacy.hex /resource:MuCrypto64.dll,MuCrypto64.dll /resource:OldBase.hex,OldBase.hex /resource:OldLegacy.hex,OldLegacy.hex /platform:x64 /r:System.Security.dll /optimize+ /codepage:65001 /r:System.dll /r:System.Core.dll /r:System.Management.dll /r:System.Xaml.dll /r:"$wpf\PresentationCore.dll" /r:"$wpf\PresentationFramework.dll" /r:"$wpf\WindowsBase.dll" /out:$Name /main:Mu68Calibration.Studio *.cs
exit $LASTEXITCODE
