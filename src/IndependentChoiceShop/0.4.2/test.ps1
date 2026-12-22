
param([Parameter(Mandatory=$true)][string]$GameDir)
$ErrorActionPreference='Stop'
$csc= Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(!(Test-Path -LiteralPath $csc)){throw 'Standalone host compiler unavailable.'}
$target=Join-Path $PSScriptRoot 'test-bin'
[void][IO.Directory]::CreateDirectory($target)
$core=@((Join-Path $PSScriptRoot 'DirectCheckout.cs'),(Join-Path $PSScriptRoot 'CheckoutPolicy.g.cs'))
$layout=@((Join-Path $PSScriptRoot 'Shelf.cs'),(Join-Path $PSScriptRoot 'StagedInsertion.cs'),(Join-Path $PSScriptRoot 'FirstVacantSlot.cs'),(Join-Path $PSScriptRoot 'ShopPauseLease.cs'),(Join-Path $PSScriptRoot 'OrbPolicy.cs'), (Join-Path $PSScriptRoot 'ShopPresentation.cs'))
foreach($test in @('PortableCoreSmoke','NativeRulesSmoke','ModalSmoke','WorldOrbSmoke','PresentationSmoke')){
 $output=Join-Path $target ($test+'.exe')
 $src=Join-Path $PSScriptRoot ($test+'.cs')
 & $csc /checked+ /codepage:65001 /nologo /target:exe "/out:$output" @core @layout $src
 if($LASTEXITCODE -ne 0){throw "Compile $test failed ($LASTEXITCODE)."}
 & $output
 if($LASTEXITCODE -ne 0){throw "Test $test failed ($LASTEXITCODE)."}
}
