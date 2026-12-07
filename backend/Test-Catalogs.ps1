#Requires -Version 7.0
param(
    [string]$BaseUrl = 'http://localhost:9000',
    [string]$ApiPrefix = '/api/v1/hr',
    [Parameter(Mandatory)][System.Collections.IDictionary]$Passwords,
    [switch]$ReadOnly
)

$ErrorActionPreference = 'Stop'
$api = $BaseUrl.TrimEnd('/') + $ApiPrefix

function Invoke-CatalogRequest {
    param([string]$Method, [string]$Path, [int]$Status = 200, [string]$Token, [hashtable]$Body)
    $arguments = @{ Uri = "$api$Path"; Method = $Method; SkipHttpErrorCheck = $true; TimeoutSec = 20 }
    if ($Token) { $arguments.Headers = @{ Authorization = "Bearer $Token" } }
    if ($null -ne $Body) {
        $arguments.ContentType = 'application/json; charset=utf-8'
        $arguments.Body = ConvertTo-Json -InputObject $Body -Depth 6 -Compress
    }
    $response = Invoke-WebRequest @arguments
    if ($response.StatusCode -ne $Status) {
        throw "$Method ${Path}: expected $Status, got $($response.StatusCode)."
    }
    $json = ConvertFrom-Json -InputObject $response.Content -NoEnumerate
    if ($Status -ge 400 -and -not $json.error) { throw "$Method ${Path}: expected a frontend-readable error." }
    return ,$json
}

function Get-CatalogToken([string]$Username) {
    (Invoke-CatalogRequest POST '/auth/login' -Body @{
        username = $Username; password = $Passwords[$Username]
    }).token
}

$admin = Get-CatalogToken 'demo-admin'
$hr = Get-CatalogToken 'demo-hr'
$manager = Get-CatalogToken 'demo-manager'
$employee = Get-CatalogToken 'demo-employee'
$publicPositions = Invoke-CatalogRequest GET '/positions/all'
if (-not $publicPositions.Count -or ($publicPositions[0].PSObject.Properties.Name -join ',') -ne 'id,name') {
    throw 'Anonymous position options must contain only id and name.'
}
$null = Invoke-CatalogRequest POST '/positions/search' 401 -Body @{ pageIndex = 0; pageSize = 10 }
$null = Invoke-CatalogRequest GET '/system-configs/all' 403 -Token $manager
$null = Invoke-CatalogRequest GET '/system-configs/key/DEMO_SYSTEM_NAME' 403 -Token $employee
$null = Invoke-CatalogRequest POST '/positions' 403 -Token $employee -Body @{ name = 'Forbidden' }
$positions = Invoke-CatalogRequest GET '/positions/all' -Token $employee
$seed = $positions | Where-Object Code -eq 'POS-DEV'
if ($seed.department.code -ne 'IT' -or -not $seed.isMain) {
    throw 'The seed position must be a primary position linked to the IT department.'
}
$itId = $seed.departmentId
$page = Invoke-CatalogRequest GET "/positions?departmentId=$itId&isMain=true&pageSize=1" -Token $employee
if ($page.pageNumber -ne 0 -or $page.content[0].departmentId -ne $itId -or -not $page.content[0].isMain) {
    throw 'Position paging must filter by department and isMain.'
}
$cfg = Invoke-CatalogRequest GET '/system-configs/key/DEMO_SYSTEM_NAME' -Token $admin
if ($cfg.configValue -ne 'HRM-AI') { throw 'Expected the demo system name.' }

if ($ReadOnly) {
    'PASS: Gateway exposes both catalogs with the expected seed data and JWT policies.'
    return
}

$suffix = [Guid]::NewGuid().ToString('N')
$key = "TEST_CONFIG_$suffix"
$position = $null
$config = $null
try {
    $position = Invoke-CatalogRequest POST '/positions' 201 -Token $hr -Body @{
        name = "Position $suffix"; departmentId = $itId; description = 'Position description'; isMain = $true
    }
    if ($position.code -notlike 'POS-*' -or $position.description -ne 'Position description' -or
        $position.department.id -ne $itId) { throw 'Position create must generate a code and keep the detail fields.' }
    $null = Invoke-CatalogRequest POST '/positions' 400 -Token $hr -Body @{ name = 'Duplicate'; code = $position.code }
    $null = Invoke-CatalogRequest POST '/positions' 404 -Token $hr -Body @{ name = 'Unknown department'; departmentId = [Guid]::NewGuid() }
    $null = Invoke-CatalogRequest POST '/positions' 404 -Token $hr -Body @{ name = 'Unknown staff'; staffId = [Guid]::NewGuid() }
    $null = Invoke-CatalogRequest DELETE "/positions/$($position.id)" 403 -Token $hr
    $hrPosition = $positions | Where-Object Code -eq 'POS-HR'
    $moved = Invoke-CatalogRequest PUT "/positions/$($position.id)" -Token $hr -Body @{
        name = "Moved $suffix"; department = @{ id = $hrPosition.departmentId }; isMain = $false
    }
    if ($moved.departmentId -ne $hrPosition.departmentId -or $moved.code -ne $position.code -or $moved.isMain) {
        throw 'Position update must move the department and preserve its code.'
    }
    $department = Invoke-CatalogRequest GET "/departments/$($moved.departmentId)" -Token $manager
    $byDepartment = Invoke-CatalogRequest GET "/positions/department/$($moved.departmentId)" -Token $manager
    if ($department.positions.id -notcontains $position.id -or $byDepartment.id -notcontains $position.id) {
        throw 'The relationship must appear from both directions.'
    }
    $null = Invoke-CatalogRequest DELETE "/positions/$($position.id)" -Token $manager
    $null = Invoke-CatalogRequest GET "/positions/$($position.id)" 404 -Token $manager
    $voided = Invoke-CatalogRequest POST '/positions/paging' -Token $manager -Body @{ id = $position.id; voided = $true }
    if ($voided.totalElements -ne 1 -or -not $voided.content[0].voided) { throw 'Expected a soft-deleted position.' }
    $department = Invoke-CatalogRequest GET "/departments/$($moved.departmentId)" -Token $manager
    if ($department.positions.id -contains $position.id) { throw 'Soft-deleted positions must not appear in departments.' }

    $config = Invoke-CatalogRequest POST '/system-configs' 201 -Token $admin -Body @{
        name = "Config $suffix"; configKey = $key; configValue = "value-$suffix"; configType = 3; numberOfZero = 0
    }
    if ($config.code -notlike 'CFG-*' -or $config.numberOfZero -ne 0) { throw 'Config create must retain zero and generate a code.' }
    $null = Invoke-CatalogRequest POST '/system-configs' 400 -Token $admin -Body @{ name = 'Duplicate'; configKey = $key }
    $null = Invoke-CatalogRequest POST '/system-configs' 400 -Token $admin -Body @{ name = 'Missing key' }
    $found = Invoke-CatalogRequest POST '/system-configs/search' -Token $admin -Body @{
        keyword = "value-$suffix"; configType = 3; sortBy = 'configKey'; sortDirection = 'ASC'
    }
    if ($found.totalElements -ne 1 -or $found.content[0].id -ne $config.id) { throw 'Wrong config search results.' }
    $newKey = "${key}_RENAMED"
    $edited = Invoke-CatalogRequest PUT "/system-configs/$($config.id)" -Token $admin -Body @{
        name = 'Updated config'; configKey = $newKey; configValue = 'updated'
    }
    if ($edited.configKey -ne $newKey -or $edited.code -ne $config.code) { throw 'Config update must preserve the code.' }
    $null = Invoke-CatalogRequest GET "/system-configs/key/$key" 404 -Token $admin
    $byKey = Invoke-CatalogRequest GET "/system-configs/key/$newKey" -Token $admin
    if ($byKey.configValue -ne 'updated') { throw 'Lookup must read the updated value.' }
    $null = Invoke-CatalogRequest DELETE "/system-configs/$($config.id)" -Token $admin
    $null = Invoke-CatalogRequest GET "/system-configs/key/$newKey" 404 -Token $admin
    $voidedConfig = Invoke-CatalogRequest POST '/system-configs/search' -Token $admin -Body @{ id = $config.id; voided = $true }
    if ($voidedConfig.totalElements -ne 1 -or -not $voidedConfig.content[0].voided) {
        throw 'Expected a soft-deleted config.'
    }
    'PASS: Gateway catalog CRUD, pagination, permissions, constraints and soft delete.'
} finally {
    if ($position) { $null = Invoke-CatalogRequest DELETE "/positions/$($position.id)" -Token $admin }
    if ($config) { $null = Invoke-CatalogRequest DELETE "/system-configs/$($config.id)" -Token $admin }
}
