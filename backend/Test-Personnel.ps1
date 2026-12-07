#Requires -Version 7.0
param(
    [string]$BaseUrl = 'http://localhost:9000',
    [Parameter(Mandatory)][System.Collections.IDictionary]$Passwords,
    [switch]$ReadOnly
)

$ErrorActionPreference = 'Stop'
$api = $BaseUrl.TrimEnd('/') + '/api/v1/hr'

function Invoke-PersonnelRequest {
    param([string]$Method, [string]$Path, [int]$Status = 200, [string]$Token, [hashtable]$Body, [string]$Upload)
    $argsForWeb = @{ Uri = "$api$Path"; Method = $Method; SkipHttpErrorCheck = $true; TimeoutSec = 25 }
    if ($Token) { $argsForWeb.Headers = @{ Authorization = "Bearer $Token" } }
    if ($Upload) { $argsForWeb.Form = @{ file = Get-Item -LiteralPath $Upload } }
    if ($null -ne $Body) {
        $argsForWeb.ContentType = 'application/json; charset=utf-8'
        $argsForWeb.Body = ConvertTo-Json -InputObject $Body -Depth 8 -Compress
    }
    $reply = Invoke-WebRequest @argsForWeb
    if ($reply.StatusCode -ne $Status) { throw "$Method ${Path}: expected $Status, got $($reply.StatusCode)." }
    if ($reply.Content) { return ,(ConvertFrom-Json -InputObject $reply.Content -NoEnumerate) }
}

function Get-PersonnelToken([string]$Username) {
    (Invoke-PersonnelRequest POST '/auth/login' -Body @{
        username = $Username; password = $Passwords[$Username]
    }).token
}

$admin = Get-PersonnelToken 'demo-admin'
$employee = Get-PersonnelToken 'demo-employee'
$own = Invoke-PersonnelRequest GET '/persons/current' -Token $employee
$other = Invoke-PersonnelRequest GET '/persons/current' -Token $admin
$list = Invoke-PersonnelRequest POST '/persons/search' -Token $employee -Body @{ pageIndex = 0; pageSize = 10 }
if ($own.displayName -ne 'Nhân viên Demo' -or $list.totalElements -ne 1 -or $list.content[0].id -ne $own.id) {
    throw 'Employee must see only their own profile.'
}
$null = Invoke-PersonnelRequest GET "/persons/$($other.id)" 404 -Token $employee
$null = Invoke-PersonnelRequest GET '/persons/all' 401
$null = Invoke-PersonnelRequest POST '/certificates' 403 -Token $employee -Body @{ name = 'Forbidden'; personId = $own.id }
$seed = Invoke-PersonnelRequest POST '/certificates/search' -Token $employee -Body @{ keyword = 'đào tạo nội bộ' }
if ($seed.content[0].code -ne 'CERT-DEMO' -or $seed.content[0].person.id -ne $own.id) {
    throw 'Expected the seeded certificate linked to the employee.'
}
if ($ReadOnly) {
    'PASS: profiles, certificates, ownership and authorization through Gateway.'
    return
}

$temp = Join-Path ([IO.Path]::GetTempPath()) ('hrm-personnel-fixture-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
$pdf = Join-Path $temp 'demo-certificate.pdf'
$svg = Join-Path $temp 'not-an-avatar.svg'
$png = Join-Path $temp 'avatar.png'
[IO.File]::WriteAllBytes($pdf, [Text.Encoding]::ASCII.GetBytes('%PDF-1.4' + [Environment]::NewLine + '%%EOF'))
[IO.File]::WriteAllText($svg, '<svg xmlns="http://www.w3.org/2000/svg"/>')
[IO.File]::WriteAllBytes($png, [Convert]::FromBase64String(
    'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aX1sAAAAASUVORK5CYII='))
$person = $null
$certificate = $null
$file = $null
try {
    $person = Invoke-PersonnelRequest POST '/persons' 201 -Token $admin -Body @{
        firstName = 'Demo'; lastName = 'Hồ sơ'; birthDate = '2000-02-15T00:00:00.000Z'; idNumber = 'DEMO-ID'
    }
    if ($person.birthDate -ne '2000-02-15' -or $person.displayName -ne 'Hồ sơ Demo') {
        throw 'Person create must preserve the calendar date and build a display name.'
    }
    $person = Invoke-PersonnelRequest PUT "/persons/$($person.id)" -Token $admin -Body @{ displayName = 'Hồ sơ thử nghiệm' }
    $personPage = Invoke-PersonnelRequest POST '/persons/search' -Token $admin -Body @{ keyword = $person.displayName }
    if ($personPage.totalElements -ne 1 -or $personPage.content[0].id -ne $person.id) { throw 'Wrong person search results.' }
    $updated = Invoke-PersonnelRequest PUT '/persons/me' -Token $employee -Body @{
        id = $person.id; displayName = 'Tên tự cập nhật'; birthDate = '2001-03-02'; idNumber = 'FORBIDDEN'
    }
    if ($updated.id -ne $own.id -or $updated.idNumber -or $updated.birthDate -ne '2001-03-02') {
        throw 'Self update must use the authenticated identity and allowed fields.'
    }

    $file = Invoke-PersonnelRequest POST '/file-descriptions' -Token $admin -Upload $pdf
    if ($file.contentType -ne 'application/pdf' -or $file.contentSize -ne (Get-Item -LiteralPath $pdf).Length) {
        throw 'Uploaded file metadata is invalid.'
    }
    $null = Invoke-PersonnelRequest GET "/file-descriptions/$($file.id)" 404 -Token $employee
    $null = Invoke-PersonnelRequest GET "/file-descriptions/$($file.id)/view" 404
    $certificate = Invoke-PersonnelRequest POST '/certificates' 201 -Token $admin -Body @{
        name = 'Chứng chỉ kiểm thử tệp'; personId = $own.id; fileId = $file.id
    }
    $null = Invoke-PersonnelRequest DELETE "/file-descriptions/$($file.id)" 409 -Token $admin
    $fetched = Invoke-PersonnelRequest GET "/certificates/$($certificate.id)" -Token $employee
    $view = Invoke-WebRequest -Uri $fetched.certificateFile.url -TimeoutSec 20
    $downloadArgs = @{ Uri = "$api/file-descriptions/$($file.id)/download"; TimeoutSec = 20
        Headers = @{ Authorization = "Bearer $employee" } }
    $download = Invoke-WebRequest @downloadArgs
    $expected = [Convert]::ToBase64String([IO.File]::ReadAllBytes($pdf))
    foreach ($reply in $view, $download) {
        if ([Convert]::ToBase64String($reply.RawContentStream.ToArray()) -ne $expected) { throw 'MinIO bytes did not match.' }
    }
    if ($download.Headers['Content-Disposition'] -notmatch 'attachment') { throw 'Download needs an attachment header.' }
    $edited = Invoke-PersonnelRequest PUT "/certificates/$($certificate.id)" -Token $admin -Body @{
        name = 'Chứng chỉ sau khi sửa'; personId = $own.id
    }
    if ($edited.certificateFile.id -ne $file.id) { throw 'Editing a certificate without fileId must keep its file.' }
    $null = Invoke-PersonnelRequest DELETE "/certificates/$($certificate.id)" 204 -Token $admin
    $null = Invoke-PersonnelRequest DELETE "/file-descriptions/$($file.id)" -Token $admin
    if ((Invoke-WebRequest -Uri $fetched.certificateFile.url -SkipHttpErrorCheck -TimeoutSec 20).StatusCode -ne 404) {
        throw 'Removed file must invalidate the previous view URL.'
    }

    $null = Invoke-PersonnelRequest POST '/persons/me/avatar' 400 -Token $employee -Upload $svg
    $avatar = Invoke-PersonnelRequest POST '/persons/me/avatar' -Token $employee -Upload $png
    if ($avatar.id -ne $own.id -or $avatar.avatar.contentType -ne 'image/png' -or
        (Invoke-WebRequest -Uri $avatar.avatar.url -TimeoutSec 20).StatusCode -ne 200) {
        throw 'Employee avatar must upload and load through the signed Gateway route.'
    }
    'PASS: personnel CRUD, ownership, MinIO upload, signed view, download, delete, and avatar.'
} finally {
    if ($certificate) { $null = Invoke-PersonnelRequest DELETE "/certificates/$($certificate.id)" 204 -Token $admin }
    if ($file) { $null = Invoke-PersonnelRequest DELETE "/file-descriptions/$($file.id)" -Token $admin }
    if ($person) { $null = Invoke-PersonnelRequest DELETE "/persons/$($person.id)" 204 -Token $admin }
    Remove-Item -LiteralPath $pdf,$png,$svg -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $temp -ErrorAction SilentlyContinue
}
