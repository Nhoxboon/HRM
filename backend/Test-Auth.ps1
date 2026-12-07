#Requires -Version 7.0
param(
    [string]$BaseUrl = 'http://localhost:5108',
    [string]$ApiPrefix = '/api',
    [Parameter(Mandatory)][System.Collections.IDictionary]$Passwords,
    [switch]$ReadOnly
)

$ErrorActionPreference = 'Stop'
$api = $BaseUrl.TrimEnd('/') + $ApiPrefix

function Invoke-Hrm {
    param([string]$Method, [string]$Path, [int]$Status = 200, [string]$Token, [hashtable]$Body)
    $arguments = @{ Uri = "$api$Path"; Method = $Method; SkipHttpErrorCheck = $true; TimeoutSec = 20 }
    if ($Token) { $arguments.Headers = @{ Authorization = "Bearer $Token" } }
    if ($null -ne $Body) {
        $arguments.ContentType = 'application/json; charset=utf-8'
        $arguments.Body = ConvertTo-Json -InputObject $Body -Depth 8 -Compress
    }
    $response = Invoke-WebRequest @arguments
    if ($response.StatusCode -ne $Status) {
        throw "$Method ${Path}: expected $Status, got $($response.StatusCode)."
    }
    if ($response.Content) {
        $result = ConvertFrom-Json -InputObject $response.Content -NoEnumerate
        if ($Status -ge 400 -and -not ($result.error -or $result.message)) {
            throw "$Method ${Path}: expected an error message."
        }
        return ,$result
    }
}

function Login-Hrm([string]$Username, [string]$Password) {
    Invoke-Hrm POST '/auth/login' -Body @{ username = $Username; password = $Password }
}

$null = Invoke-Hrm POST '/auth/login' 401 -Body @{ username = 'demo-admin'; password = 'invalid-test-password' }
$null = Invoke-Hrm GET '/auth/me' 401
$null = Invoke-Hrm GET '/departments/all' 401
$expected = [ordered]@{
    'demo-admin' = 'ROLE_ADMIN'; 'demo-manager' = 'ROLE_MANAGER'
    'demo-hr' = 'ROLE_HR'; 'demo-employee' = 'ROLE_USER'
}
$logins = @{}
foreach ($entry in $expected.GetEnumerator()) {
    $login = Login-Hrm $entry.Key $Passwords[$entry.Key]
    $me = Invoke-Hrm GET '/auth/me' -Token $login.token
    if (-not $login.token -or $login.type -ne 'Bearer' -or $me.token -or $me.id -ne $login.id -or
        $me.username -ne $entry.Key -or $me.roles -notcontains $entry.Value) {
        throw "Unexpected login or profile response for $($entry.Key)."
    }
    $logins[$entry.Key] = $login
}

$admin = $logins['demo-admin'].token
$manager = $logins['demo-manager'].token
$hr = $logins['demo-hr'].token
$employee = $logins['demo-employee'].token
$emailLogin = Login-Hrm $logins['demo-admin'].email $Passwords['demo-admin']
if ($emailLogin.id -ne $logins['demo-admin'].id) { throw 'The React email login did not return the same user.' }
$parts = $employee.Split('.')
$replacement = if ($parts[2][0] -eq 'A') { 'B' } else { 'A' }
$parts[2] = $replacement + $parts[2].Substring(1)
$null = Invoke-Hrm GET '/auth/me' 401 -Token ($parts -join '.')
$null = Invoke-Hrm GET '/departments/all' -Token $employee
$null = Invoke-Hrm POST '/departments' 403 -Token $employee -Body @{ name = 'Unauthorized' }
$null = Invoke-Hrm DELETE "/departments/$([Guid]::Empty)" 403 -Token $hr
$null = Invoke-Hrm GET '/users' -Token $manager
$null = Invoke-Hrm GET '/users/all' -Token $hr
$null = Invoke-Hrm GET '/users' 403 -Token $employee
$null = Invoke-Hrm POST '/users' 403 -Token $manager -Body @{}
$null = Invoke-Hrm POST '/user-roles' 403 -Token $hr -Body @{}
$roles = Invoke-Hrm GET '/roles/all' -Token $employee
$employeeRole = ($roles | Where-Object Name -eq 'ROLE_USER').id
$hrRole = ($roles | Where-Object Name -eq 'ROLE_HR').id
if (-not ($employeeRole -and $hrRole)) { throw 'Expected the seeded roles.' }

if ($ReadOnly) {
    'PASS: four Supabase logins, profile JWT, invalid signature and role policies.'
    return
}

$suffix = [Guid]::NewGuid().ToString('N')
$username = "test-$suffix"
$password = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(16))
$newPassword = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(16))
$user = $null
$role = $null
$department = $null
try {
    $user = Invoke-Hrm POST '/users' 201 -Token $admin -Body @{
        username = $username; email = "$username@example.invalid"
        password = $password; confirmPassword = $password; roles = @(@{ id = $employeeRole })
    }
    if ($user.PSObject.Properties.Name -contains 'passwordHash' -or $user.PSObject.Properties.Name -contains 'password') {
        throw 'The user response contained password fields.'
    }
    $page = Invoke-Hrm POST '/users/search' -Token $admin -Body @{ keyword = $username; roleId = $employeeRole }
    if ($page.totalElements -ne 1 -or $page.content[0].id -ne $user.id) { throw 'Unexpected user search result.' }
    $updated = Invoke-Hrm PUT "/users/$($user.id)" -Token $admin -Body @{
        username = $username; email = "updated-$username@example.invalid"
    }
    if ($updated.roles[0].id -ne $employeeRole) { throw 'Omitted roles must be kept on update.' }
    $null = Invoke-Hrm POST '/users' 400 -Token $admin -Body @{
        username = $username.ToUpperInvariant(); email = "other-$username@example.invalid"; password = $password
    }
    $role = Invoke-Hrm POST '/roles' 201 -Token $manager -Body @{ name = "TEST-$suffix" }
    $null = Invoke-Hrm PUT "/roles/$($role.id)" -Token $manager -Body @{ name = $role.name; description = 'Updated' }
    $systemRoleId = ($roles | Where-Object Name -eq 'ROLE_ADMIN').id
    $null = Invoke-Hrm DELETE "/roles/$systemRoleId" 400 -Token $manager
    $null = Invoke-Hrm DELETE "/users/$($logins['demo-admin'].id)" 400 -Token $admin

    $login = Login-Hrm $username $password
    $grant = Invoke-Hrm POST '/user-roles' 201 -Token $admin -Body @{ userId = $user.id; roleId = $hrRole }
    $assignments = Invoke-Hrm POST '/user-roles/search' -Token $manager -Body @{ userId = $user.id; roleId = $hrRole }
    if ($assignments.content[0].user.username -ne $username -or $assignments.content[0].role.name -ne 'ROLE_HR') {
        throw 'Role assignment did not match the React contract.'
    }
    $department = Invoke-Hrm POST '/departments' 201 -Token $login.token -Body @{ name = "Test $suffix" }
    $null = Invoke-Hrm DELETE "/user-roles/$($grant.id)" 204 -Token $admin
    $null = Invoke-Hrm POST '/departments' 403 -Token $login.token -Body @{ name = 'Revoked' }
    $regrant = Invoke-Hrm POST '/user-roles' 201 -Token $admin -Body @{ userId = $user.id; roleId = $hrRole }
    if ($regrant.id -ne $grant.id) { throw 'Regrant must restore the existing assignment.' }
    $null = Invoke-Hrm DELETE "/user-roles/$($regrant.id)" 204 -Token $admin

    $null = Invoke-Hrm POST '/users/update-password' -Token $login.token -Body @{
        id = $logins['demo-admin'].id; password = $newPassword; confirmPassword = $newPassword
    }
    $null = Invoke-Hrm GET '/auth/me' 401 -Token $login.token
    $null = Invoke-Hrm POST '/auth/login' 401 -Body @{ username = $username; password = $password }
    $newLogin = Login-Hrm $username $newPassword
    $null = Invoke-Hrm GET '/auth/me' -Token $admin
    $null = Invoke-Hrm DELETE "/users/$($user.id)" 204 -Token $admin
    $null = Invoke-Hrm GET '/auth/me' 401 -Token $newLogin.token
    'PASS: login, JWT, role matrix, user and role CRUD, role revocation and password change.'
}
finally {
    if ($department) { $null = Invoke-Hrm DELETE "/departments/$($department.id)" -Token $admin }
    if ($user) { $null = Invoke-Hrm DELETE "/users/$($user.id)" 204 -Token $admin }
    if ($role) { $null = Invoke-Hrm DELETE "/roles/$($role.id)" 204 -Token $admin }
}
