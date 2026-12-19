$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (!(Test-Path (Join-Path $framework 'csc.exe'))) {
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
}
$compiler = Join-Path $framework 'csc.exe'
$wpf = Join-Path $framework 'WPF'
if (!(Test-Path $compiler)) { throw '.NET Framework C# compiler not found.' }
$source = Join-Path $PSScriptRoot 'FMFaceConverter.cs'
$output = Join-Path $PSScriptRoot 'FM_Face_Converter_v1.3.0.exe'
& $compiler /nologo /target:winexe /platform:anycpu /optimize+ "/out:$output" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Xml.dll /reference:System.Xaml.dll /reference:System.Runtime.Serialization.dll "/reference:$wpf\PresentationCore.dll" "/reference:$wpf\WindowsBase.dll" $source
if ($LASTEXITCODE -ne 0) { throw "Build failed: $LASTEXITCODE" }
Get-Item -LiteralPath $output
