# count-queries.ps1
# Day 9, Part 2: calls every list endpoint with 20 rows and with 50 rows,
# and counts the SQL queries that each call ran, from the API's console log.
#
# 1. Start the API so that its console output also goes to a file:
#      dotnet run --project Al-Boomeh --launch-profile https | Tee-Object -FilePath api-console.log
#    EF Core's SQL logging must be at Information, so the log shows every query.
#
# 2. In another PowerShell, from this folder:
#      .\count-queries.ps1 -Token "token from Swagger" -LogFile "C:\path\to\api-console.log"
#
# Queries of the outbox relay and of OrdersCountBackService run on their own,
# every few seconds. They are left out of the counts.

param(
    [Parameter(Mandatory = $true)] [string] $Token,
    [Parameter(Mandatory = $true)] [string] $LogFile,
    [string] $BaseUrl = "https://localhost:7027",
    [string] $OutFile = "query-counts.csv",
    # Print the first SQL line of every counted query.
    [switch] $ShowSql
)

# ---------------------------------------------------------------
# Ids from your database.
# ---------------------------------------------------------------
$CustomerId  = 13190
$StoreId     = 29
$CategoryId  = 11
$Area        = "Lednerside"
$StoreStatus = 1
$OrderId     = 76083

# Lists without pages: two calls each, with a different number of rows.
# Put a second id here that returns a different number of rows.
$NoPageCalls = @(
    "/api/Customers/$CustomerId/addresses",
    "/api/Customers/1/addresses",
    "/api/Orders/code/261225100084/lines",
    "/api/Orders/code/261212484013/lines",
    "/api/Orders/$OrderId/status-history",
    "/api/Orders/1/status-history"
)

# Lists with pages: each one is called with 20 and with 50.
$PagedCalls = @(
    "/api/Orders?pageNumber=1&pageSize={0}",
    "/api/Customers?pageNumber=1&pageSize={0}",
    "/api/Customers/GetCustomers?pageNumber=1&pageSize={0}",
    "/api/Customers/$CustomerId/orders?pageNumber=1&pageSize={0}",
    "/api/Stores?pageNumber=1&pageSize={0}",
    "/api/Stores/$StoreId/orders?pageNumber=1&pageSize={0}",
    "/api/Stores/by-status?status=$StoreStatus&pageNumber=1&pageSize={0}",
    "/api/Stores/by-area?area=$Area&pageNumber=1&pageSize={0}",
    "/api/Products/by-store?storeId=$StoreId&pageNumber=1&pageSize={0}",
    "/api/Products/by-category?categoryId=$CategoryId&pageNumber=1&pageSize={0}",
    "/api/Products/out-of-stock?storeid=$StoreId&pageNumber=1&pageSize={0}",
    "/api/Categories?pageNumber=1&pageSize={0}"
)

# Not lists, but the task asks for their counts too.
$SingleCalls = @(
    "/api/Orders/$OrderId",
    "/api/Products/top?storeId=$StoreId"
)

# SQL that runs on its own, not because of the call.
$Ignore = @(
    "OutboxMessages",
    "[o].[Status] IN (1, 2, 3, 4)"
)

if (-not (Test-Path $LogFile)) { throw "Log file not found: $LogFile" }

Add-Type -AssemblyName System.Net.Http
$handler = [System.Net.Http.HttpClientHandler]::new()
$handler.AllowAutoRedirect = $false
$client = [System.Net.Http.HttpClient]::new($handler)
$client.BaseAddress = [Uri]$BaseUrl
$client.Timeout = [TimeSpan]::FromSeconds(120)
$client.DefaultRequestHeaders.Authorization =
    [System.Net.Http.Headers.AuthenticationHeaderValue]::new("Bearer", $Token)

# Reads what the API added to the log since the last read.
$script:LogPos = (Get-Item $LogFile).Length
function Read-NewLog {
    $fs = [System.IO.File]::Open($LogFile, 'Open', 'Read', 'ReadWrite')
    try {
        $bom = New-Object byte[] 2
        $null = $fs.Read($bom, 0, 2)
        $encoding = if ($bom[0] -eq 0xFF -and $bom[1] -eq 0xFE) { [Text.Encoding]::Unicode } else { [Text.Encoding]::UTF8 }
        $length = $fs.Length - $script:LogPos
        if ($length -le 0) { return "" }
        $null = $fs.Seek($script:LogPos, 'Begin')
        $bytes = New-Object byte[] $length
        $read = $fs.Read($bytes, 0, $length)
        $script:LogPos += $read
        return $encoding.GetString($bytes, 0, $read)
    }
    finally { $fs.Dispose() }
}

# Finds every EF Core query in a piece of log: one entry starts with the
# CommandExecuted or CommandError line, and ends at the next log entry.
function Get-Queries([string] $text) {
    $lines = $text -split "`r?`n"
    $queries = @()
    $current = $null
    foreach ($line in $lines) {
        $isNewEntry = $line -match '^(info|warn|fail|dbug|trce|crit):' -or $line -match '^\[\d\d:\d\d:\d\d '
        if ($isNewEntry) {
            if ($null -ne $current) { $queries += ,$current; $current = $null }
            if ($line -match 'RelationalEventId\.Command(Executed|Error)\[') {
                $current = [System.Collections.Generic.List[string]]::new()
            }
        }
        elseif ($null -ne $current) {
            $current.Add($line)
        }
    }
    if ($null -ne $current) { $queries += ,$current }

    $kept = @()
    foreach ($q in $queries) {
        $sql = ($q -join "`n")
        $skip = $false
        foreach ($pattern in $Ignore) { if ($sql.Contains($pattern)) { $skip = $true } }
        if (-not $skip) { $kept += $sql }
    }
    return ,$kept
}

function Measure-Call([string] $path, [string] $label) {
    $null = Read-NewLog   # skip what came before this call

    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    try {
        $response = $client.GetAsync($path).GetAwaiter().GetResult()
        $body = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
        $status = [int]$response.StatusCode
    }
    catch { $status = "ERR"; $body = "" }
    $sw.Stop()

    Start-Sleep -Milliseconds 1500   # give the API time to write its log
    $newLog = Read-NewLog
    if (-not $newLog) {
        Write-Host "    The log file did not grow. Is the API writing to $LogFile?" -ForegroundColor Yellow
    }
    $queries = Get-Queries $newLog

    # How many rows came back, when the answer is a list or a page of items.
    $rows = ""
    try {
        $json = $body | ConvertFrom-Json
        if ($json -is [array]) { $rows = $json.Count }
        elseif ($json.items) { $rows = @($json.items).Count }
        elseif ($json.Items) { $rows = @($json.Items).Count }
    } catch { }

    Write-Host ("{0,-75} {1,-6} rows {2,-4} queries {3,-3} {4,7:N0} ms" -f $path, $status, $rows, $queries.Count, $sw.Elapsed.TotalMilliseconds)
    if ($ShowSql) {
        foreach ($q in $queries) {
            $first = ($q -split "`n" | Where-Object { $_ -match 'SELECT|INSERT|UPDATE|DELETE' } | Select-Object -First 1)
            Write-Host ("      " + ($first.Trim()))
        }
    }

    return [pscustomobject]@{
        Endpoint = $path
        Label    = $label
        Status   = $status
        Rows     = $rows
        Queries  = $queries.Count
        Ms       = [math]::Round($sw.Elapsed.TotalMilliseconds, 1)
    }
}

$results = @()

Write-Host "`nLists with pages, 20 and 50:" -ForegroundColor Cyan
foreach ($template in $PagedCalls) {
    foreach ($size in 20, 50) {
        $results += Measure-Call ($template -f $size) "pageSize=$size"
    }
}

Write-Host "`nLists without pages:" -ForegroundColor Cyan
foreach ($path in $NoPageCalls) {
    if ($path -like "*PUT-ANOTHER*") {
        Write-Host "  skipped $path (put a real value in the script)" -ForegroundColor Yellow
        continue
    }
    $results += Measure-Call $path "no pages"
}

Write-Host "`nNot lists:" -ForegroundColor Cyan
foreach ($path in $SingleCalls) {
    $results += Measure-Call $path "single"
}

$client.Dispose()
$results | Export-Csv -Path $OutFile -NoTypeInformation -Encoding UTF8
Write-Host "`nSaved to $OutFile"
