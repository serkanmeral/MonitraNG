# Haftalik uretim sunumunu Belge Tasarimcisi kaydina baglar.
# Kaynak dosya Sabonlar klasorundedir. Cikti hafta klasorune yazilir.
# Yeni sunum uretmez.
#
#   .\scripts\tests\MngDocument\weekly-briefing\register-template.ps1

param(
    [string]$BaseUrl = "http://192.168.1.249:5040",
    [string]$TokenFile = "$env:TEMP\operationcore_dg_token.txt",
    [string]$SourceId = "bcde60a0-8656-4bbc-a6a3-f42afba1c337"
)

$ErrorActionPreference = "Stop"
$script:Token = (Get-Content $TokenFile -Raw).Trim()
if (-not $script:Token) { throw "Token yok." }

function Invoke-Api {
    param([string]$Method = "GET", [string]$Path, [object]$Body = $null)
    $params = @{
        Uri        = "$BaseUrl$Path"
        Method     = $Method
        Headers    = @{ Authorization = "Bearer $script:Token" }
        TimeoutSec = 180
    }
    if ($null -ne $Body) {
        $params.ContentType = "application/json; charset=utf-8"
        $params.Body = [System.Text.Encoding]::UTF8.GetBytes(($Body | ConvertTo-Json -Depth 8 -Compress))
    }
    return Invoke-RestMethod @params
}

function Get-Id([object]$Node) {
    foreach ($name in @("id", "Id", "__dataId", "dataId")) {
        $value = [string]$Node.$name
        if ($value) { return $value }
    }
    return ""
}

function Collect-Categories([object[]]$Nodes, [System.Collections.Generic.List[object]]$Acc) {
    foreach ($node in @($Nodes)) {
        if ($null -eq $node) { continue }
        $Acc.Add([pscustomobject]@{ id = (Get-Id $node); name = [string]$node.name })
        if ($node.children) { Collect-Categories @($node.children) $Acc }
    }
}

$tree = @(Invoke-Api -Path "/documents/api/v1/template-categories/tree")
$cats = [System.Collections.Generic.List[object]]::new()
Collect-Categories $tree $cats
$category = $cats | Where-Object { $_.name -eq "Haftalık üretim" } | Select-Object -First 1
if (-not $category) {
    $createdCategory = Invoke-Api -Method POST -Path "/documents/api/v1/template-categories" -Body @{
        name        = "Haftalık üretim"
        description = "Haftalık üretim sunumu. Çıktı, hafta klasörüne yazılır."
    }
    $category = [pscustomobject]@{ id = (Get-Id $createdCategory); name = "Haftalık üretim" }
    Write-Host "Kategori açıldı: $($category.id)" -ForegroundColor Green
} else {
    Write-Host "Kategori duruyor: $($category.id)" -ForegroundColor Green
}

$list = Invoke-Api -Path "/documents/api/v1/templates"
$existing = @($list.items) | Where-Object { [string]$_.sourceResourceId -eq $SourceId } | Select-Object -First 1
if ($existing) {
    $templateId = Get-Id $existing
    Write-Host "Şablon duruyor: $templateId" -ForegroundColor Green
} else {
    $created = Invoke-Api -Method POST -Path "/documents/api/v1/templates/from-source" -Body @{
        name             = "Haftalık üretim"
        description      = "Haftalık üretim sunumu. Çıktı, Haftalık Brifing / Haftalık üretim / hafta klasörüne yazılır."
        sourceResourceId = $SourceId
    }
    $templateId = Get-Id $created
    Write-Host "Şablon açıldı: $templateId" -ForegroundColor Green
}

Invoke-Api -Method PUT -Path "/data/api/v1/data/dm_document_templates/$templateId" -Body @{
    categoryId = $category.id
    code       = "HAFTALIK-URETIM"
    name       = "Haftalık üretim"
} | Out-Null

$parameters = @(
    @{ key = "weekLabel"; label = "Hafta"; kind = "scalar"; dataType = "text"; valueSourceMode = "manual" },
    @{ key = "rangeLabel"; label = "Aralık"; kind = "scalar"; dataType = "text"; valueSourceMode = "manual" },
    @{ key = "closedCount"; label = "Kapanan iş"; kind = "scalar"; dataType = "text"; valueSourceMode = "manual" },
    @{ key = "points"; label = "İş puanı"; kind = "scalar"; dataType = "text"; valueSourceMode = "manual" },
    @{ key = "unpointedCount"; label = "Puansız kapanan"; kind = "scalar"; dataType = "text"; valueSourceMode = "manual" },
    @{ key = "closerCount"; label = "Kapatan kişi"; kind = "scalar"; dataType = "text"; valueSourceMode = "manual" },
    @{ key = "rejectedCount"; label = "Reddedilen"; kind = "scalar"; dataType = "text"; valueSourceMode = "manual" },
    @{ key = "openCount"; label = "Açık iş"; kind = "scalar"; dataType = "text"; valueSourceMode = "manual" },
    @{ key = "closedDelta"; label = "Kapanan farkı"; kind = "scalar"; dataType = "text"; valueSourceMode = "manual" },
    @{ key = "pointsDelta"; label = "Puan farkı"; kind = "scalar"; dataType = "text"; valueSourceMode = "manual" },
    @{ key = "openPoints"; label = "Açık puan"; kind = "scalar"; dataType = "text"; valueSourceMode = "manual" },
    @{ key = "yazilimPoints"; label = "Yazılım puanı"; kind = "scalar"; dataType = "text"; valueSourceMode = "manual" },
    @{ key = "tasarimPoints"; label = "Tasarım puanı"; kind = "scalar"; dataType = "text"; valueSourceMode = "manual" },
    @{ key = "totalPoints"; label = "Toplam"; kind = "scalar"; dataType = "text"; valueSourceMode = "manual" },
    @{ key = "personName"; label = "Kişi"; kind = "scalar"; dataType = "text"; valueSourceMode = "manual" },
    @{ key = "workspaceName"; label = "Çalışma alanı"; kind = "scalar"; dataType = "text"; valueSourceMode = "manual" }
)

Invoke-Api -Method PUT -Path "/documents/api/v1/templates/$templateId/parameters" -Body @{ parameters = $parameters } | Out-Null
$detail = Invoke-Api -Path "/documents/api/v1/templates/$templateId"
if ([string]$detail.status -ne "published") {
    $detail = Invoke-Api -Method POST -Path "/documents/api/v1/templates/$templateId/publish"
}

Write-Host "Kod: $($detail.code)" -ForegroundColor Cyan
Write-Host "Durum: $($detail.status)"
Write-Host "Kategori: $($detail.categoryId)"
Write-Host "Kaynak: $($detail.sourceResourceId)"
Write-Host "Parametre: $(@($detail.parameters).Count)"
Write-Host "Tasarımcı: /apps/document-intelligence/designer/$templateId/parameters"
