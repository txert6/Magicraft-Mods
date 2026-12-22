$ErrorActionPreference='Stop'
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$dst=Join-Path $PSScriptRoot 'test-bin'; [void][IO.Directory]::CreateDirectory($dst)
$exe=Join-Path $dst 'SaleWindowSmoke.exe'
$src=@('DirectCheckout','CheckoutPolicy.g','Shelf','ShopPresentation','Sales','ShopSaleWindow','ShopOrder','SaleWindowSmoke' | ForEach-Object {Join-Path $PSScriptRoot ($_+'.cs')})
& $csc /nologo /checked+ /codepage:65001 /nowarn:0649,0414 /target:exe "/out:$exe" @src
if($LASTEXITCODE -ne 0){throw 'Sale window test compiler failed'}
& $exe
if($LASTEXITCODE -ne 0){throw 'Sale window checks failed'}
