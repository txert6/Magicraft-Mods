$ErrorActionPreference='Stop'
$sdk=((dotnet --list-sdks | Select-Object -First 1) -split '\s+')[0]
$csc=Join-Path "$env:ProgramFiles\dotnet\sdk\$sdk" 'Roslyn\bincore\csc.dll'
$r=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs=@('mscorlib','System','System.Core'|ForEach-Object{"/reference:"+(Join-Path $r ($_+'.dll'))})
$s=@('GameApiStubs','NativeAdapterSmoke','NativeCheckout','OrbPolicy','NativeWands','WandSlotRules','BagShadow','ShadowSlots','StagedInsertion','FirstVacantSlot','DirectCheckout','CheckoutPolicy.g' | ForEach-Object{Join-Path $PSScriptRoot ($_+'.cs')})
$p=Join-Path $PSScriptRoot 'test-bin';[void][IO.Directory]::CreateDirectory($p)
$exe=Join-Path $p 'NativeAdapterSmoke.exe'
& dotnet $csc /nologo /langversion:latest /nostdlib+ /checked+ /target:exe "/out:$exe" @refs @s
if($LASTEXITCODE -ne 0){throw "C# compiler error ($LASTEXITCODE)"}
& $exe
if($LASTEXITCODE -ne 0){throw "Adapter test failure ($LASTEXITCODE)"}
