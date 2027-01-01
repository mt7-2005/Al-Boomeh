# load-test.ps1
# Day 9, Part 1: sends 20 GET requests to one endpoint at the same time,
# for each of the five slowest endpoints, and prints how long they took.
#
# Run it from PowerShell, with the API running:
#   .\load-test.ps1 -Token "token from Swagger"
# or
#   $pw = Read-Host -AsSecureString "Password"
#   .\load-test.ps1 -LoginPassword $pw

param(
    # Give a token from Swagger, or an email and password.
    [string] $Token = "",
    [string] $LoginEmail = "admin@al-boomeh.com",
    [System.Security.SecureString] $LoginPassword = $null,
    [string] $BaseUrl     = "https://localhost:7027",
    [int]    $Concurrency = 20,
    [string] $OutFile     = "load-test.csv",
    # The five slowest endpoints from the single-request table.
    [string[]] $Endpoints = @(
        "/api/Customers/13190/orders?pageNumber=1&pageSize=20",
        "/api/Stores/29/orders?pageNumber=1&pageSize=20",
        "/api/Products/by-category?categoryId=11&pageNumber=1&pageSize=20",
        "/api/Orders?pageNumber=1&pageSize=20",
        "/api/Products/top?storeId=29"
    )
)

# Windows PowerShell allows only 2 connections to one server by default.
# Without this line, the 20 requests would go 2 at a time, not all at once.
[System.Net.ServicePointManager]::DefaultConnectionLimit = 1000

Add-Type -ReferencedAssemblies System.Net.Http -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;

public class OneResult
{
    public double Ms;
    public string Status;
}

public static class LoadTester
{
    static async Task<OneResult> SendOne(HttpClient client, string path)
    {
        var sw = Stopwatch.StartNew();
        var result = new OneResult();
        try
        {
            var response = await client.GetAsync(path).ConfigureAwait(false);
            await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            result.Status = ((int)response.StatusCode).ToString();
        }
        catch (Exception)
        {
            result.Status = "ERR";
        }
        sw.Stop();
        result.Ms = sw.Elapsed.TotalMilliseconds;
        return result;
    }

    // Starts all the requests first, then waits for all of them.
    public static OneResult[] Burst(HttpClient client, string path, int count)
    {
        var tasks = new List<Task<OneResult>>();
        for (int i = 0; i < count; i++)
        {
            tasks.Add(SendOne(client, path));
        }
        return Task.WhenAll(tasks).GetAwaiter().GetResult();
    }
}
"@

$handler = [System.Net.Http.HttpClientHandler]::new()
$handler.AllowAutoRedirect = $false
$client = [System.Net.Http.HttpClient]::new($handler)
$client.BaseAddress = [Uri]$BaseUrl
$client.Timeout = [TimeSpan]::FromSeconds(180)

# The whole test takes a few minutes, less than the 15 minutes of a token.
if ($Token) {
    $token = $Token
}
elseif ($LoginPassword) {
    $plain = [Runtime.InteropServices.Marshal]::PtrToStringBSTR(
        [Runtime.InteropServices.Marshal]::SecureStringToBSTR($LoginPassword))
    $json = @{ Email = $LoginEmail; Password = $plain } | ConvertTo-Json
    $plain = $null
    $content = [System.Net.Http.StringContent]::new($json, [Text.Encoding]::UTF8, "application/json")
    $login = $client.PostAsync("/api/Auth/login", $content).GetAwaiter().GetResult()
    if (-not $login.IsSuccessStatusCode) {
        throw "Login failed: $([int]$login.StatusCode). Check the password, or pass -Token from Swagger."
    }
    $token = ($login.Content.ReadAsStringAsync().GetAwaiter().GetResult() | ConvertFrom-Json).accessToken
}
else {
    throw "Give -Token, or -LoginPassword."
}
$client.DefaultRequestHeaders.Authorization =
    [System.Net.Http.Headers.AuthenticationHeaderValue]::new("Bearer", $token)
Write-Host "Token ready."

function Get-Median([double[]] $values) {
    $sorted = $values | Sort-Object
    $n = $sorted.Count
    if ($n % 2 -eq 1) { return $sorted[[int][math]::Floor($n / 2)] }
    return ($sorted[$n / 2 - 1] + $sorted[$n / 2]) / 2
}

$rows = @()
$i = 0
foreach ($path in $Endpoints) {
    $i++
    Write-Host ("[{0}/{1}] {2}: {3} requests at the same time" -f $i, $Endpoints.Count, $path, $Concurrency)

    $wall = [System.Diagnostics.Stopwatch]::StartNew()
    $results = [LoadTester]::Burst($client, $path, $Concurrency)
    $wall.Stop()

    $times = [double[]]($results | ForEach-Object { $_.Ms })
    $statusCounts = ($results | Group-Object Status | ForEach-Object { "{0} x{1}" -f $_.Name, $_.Count }) -join ", "

    $row = [pscustomobject]@{
        Endpoint    = $path
        Requests    = $Concurrency
        MedianMs    = [math]::Round((Get-Median $times), 1)
        MinMs       = [math]::Round(($times | Measure-Object -Minimum).Minimum, 1)
        MaxMs       = [math]::Round(($times | Measure-Object -Maximum).Maximum, 1)
        AllDoneMs   = [math]::Round($wall.Elapsed.TotalMilliseconds, 1)
        Status      = $statusCounts
    }
    $rows += $row
    Write-Host ("    median {0:N0} ms, slowest {1:N0} ms, all done in {2:N0} ms, {3}" -f `
        $row.MedianMs, $row.MaxMs, $row.AllDoneMs, $row.Status)
}

$client.Dispose()

$rows | Format-Table -AutoSize
$rows | Export-Csv -Path $OutFile -NoTypeInformation -Encoding UTF8
Write-Host "Saved to $OutFile"
