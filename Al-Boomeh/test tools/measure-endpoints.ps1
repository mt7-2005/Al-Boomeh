# measure-endpoints.ps1
# Day 9, Part 1: calls every GET endpoint that reads the seeded tables, throws away the first call,
# then calls it 10 more times and prints the median, slowest first.
#
# Run it from PowerShell, with the API running:
#   .\measure-endpoints.ps1 -Token "eyJhbGciOi..."
#
# The token: log in as the Admin in Swagger and copy the access token.

param(
    [Parameter(Mandatory = $true)] [string] $Token,
    [string] $BaseUrl = "https://localhost:7027",
    [int]    $Runs    = 10,
    [string] $OutFile = "endpoint-timings.csv"
)

# ---------------------------------------------------------------
# Put real ids from YOUR database here, before you run the script.
# Pick busy ones: a customer with many orders, a big store, and so on.
# The SQL queries in the chat help you find them.
# ---------------------------------------------------------------
$CustomerId  = 13190
$OrderId     = 76083
$OrderCode   = "261225100084"
$LineId      = 341980
$StoreId     = 29
$ProductId   = 23200
$CategoryId  = 11
$AddressId   = 19752
$Area        = "Lednerside"
$OrderStatus = 5   # a value of enStatus
$StoreStatus = 1   # a value of StoreStatusEnum
$Page        = "pageNumber=1&pageSize=20"

# Left out: endpoints that read only tables the Seeder does not fill
# (OrderFeedback, Card, Voucher, Issue tables, FavStore, Analytics, Extra, Driver).
# On empty tables their numbers mean nothing.
$Endpoints = @(
    # Orders
    "/api/Orders?$Page",
    "/api/Orders/$OrderId",
    "/api/Orders/code/$OrderCode",
    "/api/Orders/count?storeId=$StoreId&status=$OrderStatus",
    "/api/Orders/count-today",
    "/api/Orders/avg-order-value-last-month",
    "/api/Orders/code/$OrderCode/lines",
    "/api/Orders/$OrderId/status-history",
    "/api/Orders/lines/$LineId",
    "/api/Orders/$OrderId/status",

    # Customers
    "/api/Customers?$Page",
    "/api/Customers/GetCustomers?$Page",
    "/api/Customers/$CustomerId/orders?$Page",
    "/api/Customers/$CustomerId",
    "/api/Customers/count-by-status",
    "/api/Customers/$CustomerId/addresses",

    # Stores
    "/api/Stores?$Page",
    "/api/Stores/$StoreId/orders?$Page",
    "/api/Stores/$StoreId",
    "/api/Stores/by-status?status=$StoreStatus&$Page",
    "/api/Stores/by-area?area=$Area&$Page",
    "/api/Stores/count-by-status",

    # Products
    "/api/Products/$ProductId",
    "/api/Products/by-store?storeId=$StoreId&$Page",
    "/api/Products/by-category?categoryId=$CategoryId&$Page",
    "/api/Products/out-of-stock?storeid=$StoreId&$Page",
    "/api/Products/top?storeId=$StoreId",

    # Small ones
    "/api/Categories?$Page",
    "/api/Categories/$CategoryId",
    "/api/Addresses/$AddressId",
    "/api/Auth/me"
)

Add-Type -AssemblyName System.Net.Http
# No automatic redirects: when HttpClient follows a redirect to another
# address, it drops the Authorization header, and the call answers 401.
$handler = [System.Net.Http.HttpClientHandler]::new()
$handler.AllowAutoRedirect = $false
$client = [System.Net.Http.HttpClient]::new($handler)
$client.BaseAddress = [Uri]$BaseUrl
$client.Timeout = [TimeSpan]::FromSeconds(120)
$client.DefaultRequestHeaders.Authorization =
    [System.Net.Http.Headers.AuthenticationHeaderValue]::new("Bearer", $Token)

function Invoke-Once([string] $path) {
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    try {
        $response = $client.GetAsync($path).GetAwaiter().GetResult()
        $null = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
        $code = [int]$response.StatusCode
    }
    catch {
        $code = "ERR"
    }
    $sw.Stop()
    return @{ Ms = $sw.Elapsed.TotalMilliseconds; Code = $code }
}

function Get-Median([double[]] $values) {
    $sorted = $values | Sort-Object
    $n = $sorted.Count
    if ($n % 2 -eq 1) { return $sorted[[int][math]::Floor($n / 2)] }
    return ($sorted[$n / 2 - 1] + $sorted[$n / 2]) / 2
}

$results = @()
$i = 0
foreach ($path in $Endpoints) {
    $i++
    Write-Host ("[{0}/{1}] {2}" -f $i, $Endpoints.Count, $path)

    # 1. The first call is thrown away.
    $warmup = Invoke-Once $path

    # 2. Then $Runs calls, one after another.
    $times = @()
    $codes = @()
    for ($r = 0; $r -lt $Runs; $r++) {
        $one = Invoke-Once $path
        $times += $one.Ms
        $codes += $one.Code
    }

    # 3. The median, not the average.
    $results += [pscustomobject]@{
        Endpoint = $path
        MedianMs = [math]::Round((Get-Median $times), 1)
        MinMs    = [math]::Round(($times | Measure-Object -Minimum).Minimum, 1)
        MaxMs    = [math]::Round(($times | Measure-Object -Maximum).Maximum, 1)
        Status   = ($codes | Select-Object -Unique) -join ","
    }
}

$client.Dispose()

$sortedResults = $results | Sort-Object MedianMs -Descending
$sortedResults | Format-Table -AutoSize
$sortedResults | Export-Csv -Path $OutFile -NoTypeInformation -Encoding UTF8
Write-Host "Saved to $OutFile"

$bad = $sortedResults | Where-Object { $_.Status -notmatch '^2\d\d$' }
if ($sortedResults | Where-Object { $_.Status -match '30[1278]' }) {
    Write-Host ""
    Write-Host "Some calls answered with a redirect (3xx). Run the API with the https profile, and pass its https address as -BaseUrl." -ForegroundColor Yellow
}
if ($bad) {
    Write-Host ""
    Write-Host "These did not answer 2xx every time. Fix the id, or the role of the token, and run them again:" -ForegroundColor Yellow
    $bad | Format-Table Endpoint, Status -AutoSize
}
