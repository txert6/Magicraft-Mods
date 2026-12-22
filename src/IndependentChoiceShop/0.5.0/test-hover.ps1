$ErrorActionPreference='Stop'
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$target=Join-Path $PSScriptRoot 'test-bin'
[void][IO.Directory]::CreateDirectory($target)
$src=@('DirectCheckout','CheckoutPolicy.g','ShopPresentation','ShopCardButton','Shelf','Sales','ShopHoverWindow','ShopFilters','HoverSmoke'|ForEach-Object{Join-Path $PSScriptRoot ($_+'.cs')})
$exe=Join-Path $target 'HoverSmoke.exe'
& $csc /checked+ /codepage:65001 /nologo /nowarn:0649 /target:exe "/out:$exe" @src
if($LASTEXITCODE -ne 0){throw 'Compile failed'}
& $exe
if($LASTEXITCODE -ne 0){throw 'Hover smoke checks failed'}
