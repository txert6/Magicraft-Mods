$ErrorActionPreference='Stop'
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$target=Join-Path $PSScriptRoot 'test-bin'
[void][IO.Directory]::CreateDirectory($target)
$src=@('DirectCheckout','CheckoutPolicy.g','Shelf','ShopPresentation','Sales','NativeSales','NativeSaleSmoke' | ForEach-Object {Join-Path $PSScriptRoot ($_+'.cs')})
$exe=Join-Path $target 'NativeSaleSmoke.exe'
& $csc /nologo /checked+ /codepage:65001 /target:exe "/out:$exe" @src
if($LASTEXITCODE -ne 0){throw "Sale test compiler failed: $LASTEXITCODE"}
& $exe
if($LASTEXITCODE -ne 0){throw "Sale functional checks failed: $LASTEXITCODE"}
