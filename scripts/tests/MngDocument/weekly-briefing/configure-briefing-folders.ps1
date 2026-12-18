# Haftalik Brifing klasor agacini ofis gruplarina gore kilitler.
# Calistirma: pwsh .\scripts\tests\MngDocument\weekly-briefing\configure-briefing-folders.ps1

$ErrorActionPreference = "Stop"
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$BaseUrl = "http://192.168.1.249:5040"
$TokenFile = Join-Path $env:TEMP "operationcore_dg_token.txt"
$RootId = "ec79702c-591e-4b5f-aaa3-03855906cf5e"
$TechFolderId = "6cb4c14b-a5b4-4f93-bb62-7d8d8d97345b"
$ProductionFolderId = "9780988f-848b-4654-bfbf-9024819290b5"
$TemplatesFolderId = "2ce4b1c0-ccac-46c3-bfa4-6f14fec29094"
$ReadPermissions = @("view", "download")

$getToken = Join-Path $PSScriptRoot "..\..\MngDataGateway\auth\get-token.ps1"
& $getToken `
    -KeeperBaseUrl $BaseUrl `
    -KeeperPath "/keeper/api/auth/token" `
    -DomainName "abt" `
    -Username "abt_admin" `
    -Password "Admin123!" `
    -TokenFile $TokenFile | Out-Null

$script:Token = (Get-Content $TokenFile -Raw).Trim()
if (-not $script:Token) { throw "Token alinamadi." }

function ConvertTo-ApiJson([object]$Body) {
    return ConvertTo-Json -InputObject $Body -Depth 8 -Compress
}

function Invoke-Api {
    param([string]$Method = "GET", [string]$Uri, [object]$Body = $null)
    $params = @{
        Uri        = $Uri
        Method     = $Method
        Headers    = @{ Authorization = "Bearer $script:Token" }
        TimeoutSec = 120
    }
    if ($null -ne $Body) {
        $params.ContentType = "application/json; charset=utf-8"
        $params.Body = ConvertTo-ApiJson $Body
    }
    try {
        return Invoke-RestMethod @params
    }
    catch {
        $detail = $_.Exception.Message
        if ($_.ErrorDetails.Message) { $detail = $_.ErrorDetails.Message }
        throw "$Method $Uri -> $detail"
    }
}

function Get-Items([object]$Payload) {
    if ($null -eq $Payload) { return @() }
    foreach ($name in @("items", "Items", "data", "Data")) {
        $value = $Payload.$name
        if ($null -ne $value) { return @($value) }
    }
    return @()
}

function Get-RowId([object]$Row) {
    foreach ($name in @("id", "Id", "__dataId", "dataId")) {
        $value = [string]$Row.$name
        if ($value) { return $value }
    }
    return ""
}

function Find-Group([string]$ExactName) {
    $encoded = [uri]::EscapeDataString($ExactName)
    $res = Invoke-Api -Uri "$BaseUrl/keeper/api/group?searchTerm=$encoded&page=1&pageSize=50&isActive=true"
    $match = @($res.Groups) | Where-Object { $_.Name -eq $ExactName } | Select-Object -First 1
    if (-not $match) { throw "Grup bulunamadi: $ExactName" }
    return $match
}

function Get-Children([string]$ParentId) {
    return @(Get-Items (Invoke-Api -Uri "$BaseUrl/documents/api/v1/resources/children?parentId=$ParentId&limit=100"))
}

function Ensure-Folder([string]$ParentId, [string]$Name) {
    $existing = Get-Children $ParentId | Where-Object { $_.type -eq "folder" -and $_.name -eq $Name } | Select-Object -First 1
    if ($existing) { return (Get-RowId $existing) }
    $created = Invoke-Api -Method POST -Uri "$BaseUrl/documents/api/v1/resources/folder" -Body @{
        parentId = $ParentId
        name     = $Name
    }
    $id = Get-RowId $created
    if (-not $id) { throw "Klasor olusmadi: $Name" }
    Write-Host "Klasor acildi: $Name"
    return $id
}

function Lock-Folder([string]$FolderId, [string]$Label, [array]$Groups) {
    Invoke-Api -Method POST -Uri "$BaseUrl/documents/api/v1/resources/$FolderId/permissions/break-inheritance" | Out-Null
    $payloadGroups = @()
    foreach ($g in $Groups) {
        $payloadGroups += @{
            groupId     = [string]$g.GroupId
            groupName   = [string]$g.Name
            permissions = $ReadPermissions
        }
    }
    $saved = Invoke-Api -Method PUT -Uri "$BaseUrl/documents/api/v1/resources/$FolderId/permissions" -Body @{
        groups = $payloadGroups
    }
    $names = @($saved.groups | ForEach-Object { $_.groupName }) -join ", "
    if (-not $names) { $names = "(yalniz yonetici)" }
    Write-Output ("Kilit: {0} -> {1}" -f $Label, $names)
}

$tech = Find-Group "Teknoloji Ofisi"
$yonetim = Find-Group "Yonetim"
Write-Output ("Grup: Teknoloji Ofisi, uye={0}" -f $tech.MemberCount)
Write-Output ("Grup: Yonetim, uye={0}" -f $yonetim.MemberCount)

$movedParent = (Get-Children $RootId | Where-Object { (Get-RowId $_) -eq $ProductionFolderId } | Select-Object -First 1)
if ($movedParent) {
    Invoke-Api -Method PUT -Uri "$BaseUrl/documents/api/v1/resources/$ProductionFolderId/move" -Body @{
        newParentId = $TechFolderId
    } | Out-Null
    Write-Output "Haftalik uretim, Teknoloji Ofisi altina tasindi."
}
else {
    Write-Output "Haftalik uretim zaten Teknoloji Ofisi altinda."
}

$designId = Ensure-Folder $RootId "Tasarım Ofisi"
$pmoId = Ensure-Folder $RootId "Proje Yönetim Ofisi"
$mgmtId = Ensure-Folder $RootId "Yönetim"

# Ofis klasorleri kok acikken kirilir; boylece kok izinlerini kopyalamazlar.
Lock-Folder $TechFolderId "Teknoloji Ofisi" @($tech)
Lock-Folder $TemplatesFolderId "Şablonlar" @($yonetim)
Lock-Folder $designId "Tasarım Ofisi" @()
Lock-Folder $pmoId "Proje Yönetim Ofisi" @()
Lock-Folder $mgmtId "Yönetim" @($yonetim)
Lock-Folder $RootId "Haftalık Brifing" @($tech, $yonetim)

Write-Output "=== AGAC ==="
foreach ($row in (Get-Children $RootId | Where-Object { $_.type -eq "folder" })) {
    $id = Get-RowId $row
    $perm = Invoke-Api -Uri "$BaseUrl/documents/api/v1/resources/$id/permissions"
    $who = @($perm.groups | ForEach-Object { $_.groupName }) -join ", "
    if (-not $who) { $who = "(yalniz yonetici)" }
    Write-Output ("{0} | kirik={1} | {2}" -f $row.name, $perm.inheritanceBroken, $who)
}
$prodPerm = Invoke-Api -Uri "$BaseUrl/documents/api/v1/resources/$ProductionFolderId/permissions"
Write-Output ("Haftalık üretim miras anchor={0}" -f $prodPerm.effectiveAnchorId)
