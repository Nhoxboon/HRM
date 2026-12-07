#Requires -Version 7.0
param([string]$BaseUrl = 'http://localhost:5108', [Parameter(Mandatory)][string]$Token, [string]$ApiPrefix = '/api')

$ErrorActionPreference = 'Stop'
$api = $BaseUrl.TrimEnd('/') + $ApiPrefix + '/departments'
$suffix = [Guid]::NewGuid().ToString('N')
$code = "TEST-$suffix"

function Invoke-DepartmentRequest {
    param([string]$Method, [string]$Path, [int]$ExpectedStatus, [hashtable]$Body)

    $arguments = @{ Uri = "$api$Path"; Method = $Method; SkipHttpErrorCheck = $true; TimeoutSec = 15
        Headers = @{ Authorization = "Bearer $Token" } }
    if ($null -ne $Body) {
        $arguments.ContentType = 'application/json; charset=utf-8'
        $arguments.Body = ConvertTo-Json -InputObject $Body -Compress
    }

    $response = Invoke-WebRequest @arguments
    if ($response.StatusCode -ne $ExpectedStatus) {
        throw "$Method ${Path}: expected HTTP $ExpectedStatus, got $($response.StatusCode). $($response.Content)"
    }

    $json = ConvertFrom-Json -InputObject $response.Content -NoEnumerate
    if ($ExpectedStatus -ge 400 -and -not $json.error) {
        throw "$Method ${Path}: expected the error field that React reads."
    }

    return ,$json
}

function Test-ConcurrentParentUpdates {
    param([string]$RootId)

    $left = Invoke-DepartmentRequest -Method POST -Path '' -ExpectedStatus 201 -Body @{ name = 'Left'; parentId = $RootId }
    $right = Invoke-DepartmentRequest -Method POST -Path '' -ExpectedStatus 201 -Body @{ name = 'Right'; parentId = $RootId }
    $client = [System.Net.Http.HttpClient]::new()
    $client.DefaultRequestHeaders.Authorization = [System.Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer', $Token)
    $client.Timeout = [TimeSpan]::FromSeconds(15)

    try {
        $leftJson = @{ name = $left.name; parentId = $right.id } | ConvertTo-Json -Compress
        $rightJson = @{ name = $right.name; parentId = $left.id } | ConvertTo-Json -Compress
        $leftRequest = $client.PutAsync("$api/$($left.id)", [System.Net.Http.StringContent]::new($leftJson, [Text.Encoding]::UTF8, 'application/json'))
        $rightRequest = $client.PutAsync("$api/$($right.id)", [System.Net.Http.StringContent]::new($rightJson, [Text.Encoding]::UTF8, 'application/json'))
        $leftResponse = $leftRequest.GetAwaiter().GetResult()
        $rightResponse = $rightRequest.GetAwaiter().GetResult()
        $statuses = @([int]$leftResponse.StatusCode, [int]$rightResponse.StatusCode) | Sort-Object
        if ($statuses[0] -ne 200 -or $statuses[1] -notin 400, 409) {
            throw "Conflicting parent updates must reject one request. Got HTTP $($statuses -join ', ')."
        }
    }
    finally {
        $client.Dispose()
    }
}

$all = Invoke-DepartmentRequest -Method GET -Path '/all' -ExpectedStatus 200
if ($all -isnot [array] -or $all.Code -notcontains 'OPS') {
    throw 'GET /all must return an array that includes the seeded Operations department.'
}

$tree = Invoke-DepartmentRequest -Method GET -Path '/tree' -ExpectedStatus 200
$operations = $tree | Where-Object Code -eq 'OPS'
if ($operations.subRows.Code -notcontains 'HR' -or $operations.subRows.Code -notcontains 'IT') {
    throw 'The seeded HR and IT departments must be children of Operations.'
}

$root = Invoke-DepartmentRequest -Method POST -Path '' -ExpectedStatus 201 -Body @{ name = 'Smoke Test'; code = $code }
$rootPath = '/' + $root.id

try {
    $child = Invoke-DepartmentRequest -Method POST -Path '' -ExpectedStatus 201 -Body @{
        name = 'Smoke Test Child'; parentId = $root.id
    }
    if ($child.code -notlike 'DEPT-*' -or $child.parentId -ne $root.id) {
        throw 'Creating a child must keep the requested parent and generate a code when omitted.'
    }

    $null = Invoke-DepartmentRequest -Method POST -Path '' -ExpectedStatus 400 -Body @{ name = 'Duplicate'; code = $code }
    $null = Invoke-DepartmentRequest -Method POST -Path '' -ExpectedStatus 400 -Body @{ name = '   ' }
    $null = Invoke-DepartmentRequest -Method POST -Path '' -ExpectedStatus 404 -Body @{
        name = 'Missing Parent'; parentId = [Guid]::NewGuid().ToString()
    }
    $null = Invoke-DepartmentRequest -Method PUT -Path $rootPath -ExpectedStatus 400 -Body @{
        name = $root.name; parentId = $child.id
    }

    $renamed = Invoke-DepartmentRequest -Method PUT -Path $rootPath -ExpectedStatus 200 -Body @{ name = 'Smoke Test Updated' }
    if ($renamed.name -ne 'Smoke Test Updated' -or $renamed.code -ne $code) {
        throw 'Updating a department without a code must keep its existing code.'
    }

    $page = Invoke-DepartmentRequest -Method POST -Path '/search' -ExpectedStatus 200 -Body @{
        pageIndex = 0; pageSize = 1; keyword = $code.ToLowerInvariant(); sortBy = 'name'; sortDirection = 'ASC'
    }
    if ($page.pageNumber -ne 0 -or $page.pageSize -ne 1 -or $page.totalElements -ne 1 -or
        $page.totalPages -ne 1 -or -not $page.first -or -not $page.last -or $page.hasNext -or
        $page.hasPrevious -or $page.content[0].subRows[0].id -ne $child.id) {
        throw 'Search must keep the React page contract and include the child in subRows.'
    }

    $byQuery = Invoke-DepartmentRequest -Method GET -Path "?code=$code" -ExpectedStatus 200
    $legacyPage = Invoke-DepartmentRequest -Method POST -Path '/paging' -ExpectedStatus 200 -Body @{ keyword = $code }
    $details = Invoke-DepartmentRequest -Method GET -Path "/$($child.id)" -ExpectedStatus 200
    if ($byQuery.content[0].id -ne $root.id -or $legacyPage.content[0].id -ne $root.id -or
        $details.parent.id -ne $root.id) {
        throw 'GET and legacy paging must find the same department, and detail must show its parent.'
    }

    Test-ConcurrentParentUpdates -RootId $root.id
    $null = Invoke-DepartmentRequest -Method DELETE -Path $rootPath -ExpectedStatus 200
    $null = Invoke-DepartmentRequest -Method DELETE -Path $rootPath -ExpectedStatus 200
    $null = Invoke-DepartmentRequest -Method GET -Path "/$($child.id)" -ExpectedStatus 404
    $voided = Invoke-DepartmentRequest -Method POST -Path '/search' -ExpectedStatus 200 -Body @{
        id = $child.id; voided = $true
    }
    if ($voided.totalElements -ne 1 -or -not $voided.content[0].voided) {
        throw 'Deleting the root must soft-delete its child without removing the row.'
    }

    'PASS: department arrays, trees, pagination, validation, CRUD, concurrent parent updates and cascading soft delete.'
}
finally {
    $null = Invoke-DepartmentRequest -Method DELETE -Path $rootPath -ExpectedStatus 200
}
