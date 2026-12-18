# Haftalik yonetim brifingi — Teknoloji Ofisi.
# Sablonu ve bu haftanin sunumunu uretir, DI klasorune yukler.
# Posta gondermez.
#
# Repo kokunden:
#   .\scripts\tests\MngDocument\weekly-briefing\publish-weekly-briefing.ps1

param(
    [string]$BaseUrl = "http://192.168.1.249:5040",
    [string]$DomainName = "abt",
    [string]$Username = "abt_admin",
    [string]$Password = "Admin123!",
    [string]$TokenFile = "$env:TEMP\operationcore_dg_token.txt",
    [switch]$SkipUpload
)

$ErrorActionPreference = "Stop"
$scriptDir = $PSScriptRoot
$repoRoot = (Resolve-Path (Join-Path $scriptDir "../../../..")).Path
$runnerProj = Join-Path $scriptDir "runner/WeeklyBriefingPptxRunner.csproj"
$outDir = Join-Path $scriptDir "output"
New-Item -ItemType Directory -Path $outDir -Force | Out-Null

$seeds = @(
    @{ team = "yazilim"; prefix = "HEY" },
    @{ team = "yazilim"; prefix = "CIT" },
    @{ team = "yazilim"; prefix = "TDH" },
    @{ team = "yazilim"; prefix = "TTE" },
    @{ team = "yazilim"; prefix = "CAY" },
    @{ team = "yazilim"; prefix = "PWP" },
    @{ team = "yazilim"; prefix = "PTTERP" },
    @{ team = "yazilim"; prefix = "TAKP" },
    @{ team = "yazilim"; prefix = "TYEM" },
    @{ team = "yazilim"; prefix = "TTRN" },
    @{ team = "yazilim"; prefix = "SUAS" },
    @{ team = "yazilim"; prefix = "TEDAS" }
)

function Get-AbtToken {
    $getToken = Join-Path $repoRoot "scripts/tests/MngDataGateway/auth/get-token.ps1"
    & $getToken `
        -KeeperBaseUrl $BaseUrl `
        -KeeperPath "/keeper/api/auth/token" `
        -DomainName $DomainName `
        -Username $Username `
        -Password $Password `
        -TokenFile $TokenFile | Out-Null
    $token = (Get-Content $TokenFile -Raw).Trim()
    if (-not $token) { throw "Token alinamadi." }
    return $token
}

function Invoke-Api {
    param([string]$Method = "GET", [string]$Uri, [object]$Body = $null)
    $params = @{
        Uri         = $Uri
        Method      = $Method
        Headers     = @{ Authorization = "Bearer $script:Token" }
        TimeoutSec  = 180
    }
    if ($null -ne $Body) {
        $params.ContentType = "application/json; charset=utf-8"
        $params.Body = ($Body | ConvertTo-Json -Depth 8 -Compress)
    }
    return Invoke-RestMethod @params
}

function Get-Rows([object]$Payload) {
    if ($null -eq $Payload) { return @() }
    if ($Payload -is [System.Array]) { return @($Payload) }
    foreach ($name in @("items", "data", "Items", "Data")) {
        $value = $Payload.$name
        if ($null -ne $value) { return @($value) }
    }
    return @($Payload)
}

function Get-Id([object]$Row) {
    foreach ($name in @("__dataId", "dataId", "id", "Id")) {
        $value = [string]$Row.$name
        if ($value) { return $value }
    }
    return ""
}

$script:Token = Get-AbtToken
Write-Host "Token alindi." -ForegroundColor Green

$workspacePayload = Invoke-Api -Uri "$BaseUrl/operations/api/v1/workspaces"
$workspaces = @(Get-Rows $workspacePayload)
$picked = @()
$missing = @()
foreach ($seed in $seeds) {
    $hit = $workspaces | Where-Object { [string]$_.workItemKeyPrefix -eq $seed.prefix } | Select-Object -First 1
    if (-not $hit) {
        $missing += $seed.prefix
        continue
    }
    $picked += [pscustomobject]@{
        id     = Get-Id $hit
        name   = [string]$hit.name
        team   = $seed.team
        prefix = $seed.prefix
    }
}
if ($picked.Count -eq 0) { throw "Haftalik uretim alanlari bulunamadi." }
if ($missing.Count -gt 0) { Write-Host ("Bulunamayan onek: " + ($missing -join ", ")) -ForegroundColor Yellow }

$zone = [TimeZoneInfo]::FindSystemTimeZoneById("Turkey Standard Time")
$nowLocal = [TimeZoneInfo]::ConvertTime([DateTimeOffset]::UtcNow, $zone)
$monday = $nowLocal.Date.AddDays(-(([int]$nowLocal.DayOfWeek + 6) % 7))
$fromLocal = [DateTime]::SpecifyKind($monday, [DateTimeKind]::Unspecified)
$toLocal = [DateTime]::SpecifyKind($nowLocal.DateTime, [DateTimeKind]::Unspecified)
$fromUtc = [TimeZoneInfo]::ConvertTimeToUtc($fromLocal, $zone)
$toUtc = [TimeZoneInfo]::ConvertTimeToUtc($toLocal, $zone)
$tr = [cultureinfo]::GetCultureInfo("tr-TR")
function Format-WeekLabel([datetime]$WeekMonday) {
    $weekFriday = $WeekMonday.AddDays(4)
    if ($WeekMonday.Month -eq $weekFriday.Month -and $WeekMonday.Year -eq $weekFriday.Year) {
        return "{0}–{1}" -f $WeekMonday.Day, $weekFriday.ToString("d MMMM yyyy", $tr)
    }
    return "{0} – {1}" -f $WeekMonday.ToString("d MMMM", $tr), $weekFriday.ToString("d MMMM yyyy", $tr)
}
$weekLabel = Format-WeekLabel $monday
$previousMonday = $monday.AddDays(-7)
$previousWeekLabel = Format-WeekLabel $previousMonday
$previousFromLocal = [DateTime]::SpecifyKind($previousMonday, [DateTimeKind]::Unspecified)
$previousToLocal = [DateTime]::SpecifyKind($previousMonday.AddDays(4).AddHours(17).AddMinutes(30), [DateTimeKind]::Unspecified)
$previousFrom = [TimeZoneInfo]::ConvertTimeToUtc($previousFromLocal, $zone)
$previousTo = [TimeZoneInfo]::ConvertTimeToUtc($previousToLocal, $zone)
$rangeLabel = "{0} – {1}" -f $fromLocal.ToString("d MMMM HH:mm", $tr), $toLocal.ToString("d MMMM HH:mm", $tr)
$previousRangeLabel = "{0} – {1}" -f $previousFromLocal.ToString("d MMMM HH:mm", $tr), $previousToLocal.ToString("d MMMM HH:mm", $tr)
$nextMonday = $monday.AddDays(7)
$nextWeekLabel = Format-WeekLabel $nextMonday

$ids = @($picked | ForEach-Object { $_.id } | Where-Object { $_ })
Write-Host ("Alanlar ({0}): {1}" -f $ids.Count, (($picked | ForEach-Object { $_.name }) -join ", "))

$query = "from=$([uri]::EscapeDataString($fromUtc.ToString('o')))&to=$([uri]::EscapeDataString($toUtc.ToString('o')))&workspaceIds=$([uri]::EscapeDataString(($ids -join ',')))"
$report = Invoke-Api -Uri "$BaseUrl/operations/api/v1/reports/delivery?$query"

$previousQuery = "from=$([uri]::EscapeDataString($previousFrom.ToString('o')))&to=$([uri]::EscapeDataString($previousTo.ToString('o')))&workspaceIds=$([uri]::EscapeDataString(($ids -join ',')))"
$previous = Invoke-Api -Uri "$BaseUrl/operations/api/v1/reports/delivery?$previousQuery"

function Person-Key([object]$Row) {
    $id = [string]$Row.personId
    if ($id) { return $id }
    $name = [string]$Row.name
    if ($name) { return "name:" + $name }
    return "unknown"
}

function Closer-Key([object]$Row) {
    $id = [string]$Row.closerId
    if ($id) { return $id }
    $name = [string]$Row.closerName
    if ($name) { return "name:" + $name }
    return "unknown"
}

$currentPeople = @{}
foreach ($row in @($report.people)) { $currentPeople[(Person-Key $row)] = $row }
$previousPeople = @{}
foreach ($row in @($previous.people)) { $previousPeople[(Person-Key $row)] = $row }
$people = [System.Collections.Generic.List[object]]::new()
$seenPeople = @{}
foreach ($key in ($currentPeople.Keys + $previousPeople.Keys)) {
    if ($seenPeople.ContainsKey($key)) { continue }
    $seenPeople[$key] = $true
    $now = $currentPeople[$key]
    $was = $previousPeople[$key]
    $people.Add([ordered]@{
        key                 = $key
        name                = $(if ($now) { [string]$now.name } else { [string]$was.name })
        closedCount         = $(if ($now) { [int]$now.closedCount } else { 0 })
        points              = $(if ($now) { [double]$now.points } else { 0 })
        previousClosedCount = $(if ($was) { [int]$was.closedCount } else { 0 })
        previousPoints      = $(if ($was) { [double]$was.points } else { 0 })
    })
}

$currentAreas = @{}
foreach ($row in @($report.workspaces)) { $currentAreas[[string]$row.workspaceId] = $row }
$previousAreas = @{}
foreach ($row in @($previous.workspaces)) { $previousAreas[[string]$row.workspaceId] = $row }
$areas = [System.Collections.Generic.List[object]]::new()
$quiet = 0
foreach ($row in $picked) {
    $now = $currentAreas[$row.id]
    $was = $previousAreas[$row.id]
    $closedNow = if ($now) { [int]$now.closedCount } else { 0 }
    $pointsNow = if ($now) { [double]$now.points } else { 0 }
    $closedWas = if ($was) { [int]$was.closedCount } else { 0 }
    $pointsWas = if ($was) { [double]$was.points } else { 0 }
    if ($closedNow -eq 0 -and $pointsNow -eq 0 -and $closedWas -eq 0 -and $pointsWas -eq 0) {
        $quiet++
        continue
    }
    $areas.Add([ordered]@{
        name                 = $(if ($now -and [string]$now.name) { [string]$now.name } else { [string]$row.name })
        closedCount          = $closedNow
        points               = $pointsNow
        previousClosedCount  = $closedWas
        previousPoints       = $pointsWas
        openCount            = $(if ($now) { [int]$now.openCount } else { 0 })
    })
}

$names = @{}
foreach ($row in $picked) { $names[$row.id] = [string]$row.name }
$items = [System.Collections.Generic.List[object]]::new()
foreach ($row in @($report.items)) {
    if ($row.rejected) { continue }
    $item = [ordered]@{
        code           = [string]$row.key
        title          = [string]$row.title
        workspaceName  = $(if ($names.ContainsKey([string]$row.workspaceId)) { $names[[string]$row.workspaceId] } else { "" })
        closerKey      = (Closer-Key $row)
        closerName     = $(if ([string]$row.closerName) { [string]$row.closerName } else { "Kapatan bilinmiyor" })
    }
    if ($null -ne $row.points) { $item.points = [double]$row.points }
    $items.Add($item)
}

function Get-DgList([string]$Dataset, [string]$Filter) {
    $skip = 0
    $all = [System.Collections.Generic.List[object]]::new()
    while ($skip -le 4000) {
        $uri = "$BaseUrl/data/api/v1/data/${Dataset}?limit=1000&skip=$skip&expand=false"
        if ($Filter) { $uri += "&filter=$([uri]::EscapeDataString($Filter))" }
        $rows = @(Get-Rows (Invoke-Api -Uri $uri))
        foreach ($row in $rows) { if ($null -ne $row) { $all.Add($row) } }
        if ($rows.Count -lt 1000) { break }
        $skip += 1000
    }
    return ,$all
}

function Get-RefIds([object]$Value) {
    if ($null -eq $Value) { return @() }
    if ($Value -is [string]) {
        $text = [string]$Value
        if ($text) { return @($text) }
        return @()
    }
    $isList = $Value -is [System.Array] -or $Value -is [System.Collections.IList]
    if ($isList -and $Value -isnot [string]) {
        $ids = @()
        foreach ($item in $Value) { $ids += @(Get-RefIds $item) }
        return @($ids | Where-Object { $_ })
    }
    $ids = @()
    foreach ($name in @("__dataId", "dataId", "id", "userId", "personId")) {
        $text = [string]$Value.$name
        if ($text) { $ids += $text }
    }
    return @($ids | Select-Object -Unique)
}

function Get-FieldNumber([object]$Value) {
    if ($null -eq $Value -or [string]$Value -eq "") { return $null }
    $number = 0.0
    if ([double]::TryParse([string]$Value, [Globalization.NumberStyles]::Any, [cultureinfo]::InvariantCulture, [ref]$number)) {
        return $number
    }
    return $null
}

$stateRows = Get-DgList -Dataset "op_states" -Filter ""
$progressStates = @{}
foreach ($state in @($stateRows)) {
    if ([string]$state.category -ne "in_progress") { continue }
    $id = Get-Id $state
    if ($id) { $progressStates[$id] = [string]$state.name }
}
function Format-InFilter([string]$Field, [string[]]$Values) {
    $quoted = ($Values | Sort-Object | ForEach-Object { '"' + ($_ -replace '\\', '\\\\' -replace '"', '\"') + '"' }) -join ","
    return "${Field}:in:[$quoted]"
}
$stateFilter = Format-InFilter "stateId" @($progressStates.Keys)
$workspaceFilter = Format-InFilter "workspaceId" @($ids)
$openRows = [System.Collections.Generic.List[object]]::new()
if ($progressStates.Count -gt 0) {
    $openRows = Get-DgList -Dataset "op_work_items" -Filter "$workspaceFilter,$stateFilter"
}
$assigneeIds = [System.Collections.Generic.List[string]]::new()
foreach ($row in $openRows) {
    if ([string]$row.closedAt) { continue }
    foreach ($ref in @(Get-RefIds $row.assignee)) {
        if ($ref -and -not $assigneeIds.Contains($ref)) { $assigneeIds.Add($ref) }
    }
}
$alias = @{}
$displayName = @{}
if ($assigneeIds.Count -gt 0) {
    $quotedIds = @($assigneeIds | ForEach-Object { '"' + ($_ -replace '\\', '\\' -replace '"', '\"') + '"' }) -join ","
    $lookupJson = '{"ids":[' + $quotedIds + ']}'
    $lookup = Invoke-RestMethod -Method POST -Uri "$BaseUrl/keeper/api/user/by-ids" -Headers @{ Authorization = "Bearer $script:Token" } -ContentType "application/json; charset=utf-8" -Body $lookupJson -TimeoutSec 180
    foreach ($user in @($lookup.users)) {
        $canonical = [string]$user.userId
        if (-not $canonical) { continue }
        $alias[$canonical] = $canonical
        $sub = [string]$user.keycloakUserId
        if ($sub) { $alias[$sub] = $canonical }
        $displayName[$canonical] = ("$($user.firstName) $($user.lastName)").Trim()
    }
}
function Canonical-Person([string]$Key) {
    if ($Key -and $script:alias.ContainsKey($Key)) { return [string]$script:alias[$Key] }
    return $Key
}
$carrying = [System.Collections.Generic.List[object]]::new()
$carryCount = @{}
foreach ($row in $openRows) {
    if ([string]$row.closedAt) { continue }
    $stateId = ""
    foreach ($ref in @(Get-RefIds $row.stateId)) { if ($progressStates.ContainsKey($ref)) { $stateId = $ref; break } }
    if (-not $stateId) {
        $rawState = [string]$row.stateId
        if ($progressStates.ContainsKey($rawState)) { $stateId = $rawState }
    }
    if (-not $stateId) { continue }
    $workspaceId = ""
    foreach ($ref in @(Get-RefIds $row.workspaceId)) { if ($names.ContainsKey($ref)) { $workspaceId = $ref; break } }
    if (-not $workspaceId) { $workspaceId = [string]$row.workspaceId }
    $assignee = @(Get-RefIds $row.assignee) | Where-Object { $_ } | Select-Object -First 1
    $key = if ($assignee) { Canonical-Person $assignee } else { "unassigned" }
    $who = if ($key -eq "unassigned") { "Atanmamış" } elseif ($displayName.ContainsKey($key) -and $displayName[$key]) { $displayName[$key] } else { "Atanan bilinmiyor" }
    $item = [ordered]@{
        code          = [string]$row.key
        title         = [string]$row.title
        workspaceName = $(if ($names.ContainsKey($workspaceId)) { $names[$workspaceId] } else { "" })
        stateName     = [string]$progressStates[$stateId]
        closerKey     = $key
        closerName    = $who
    }
    $points = Get-FieldNumber $row.storyPoints
    if ($null -ne $points) { $item.points = [double]$points }
    $carrying.Add($item)
    if ($key -ne "unassigned") {
        if (-not $carryCount.ContainsKey($key)) { $carryCount[$key] = 0 }
        $carryCount[$key]++
    }
}
foreach ($person in $people) {
    $count = 0
    foreach ($candidate in @([string]$person.key, (Canonical-Person ([string]$person.key)))) {
        if ($candidate -and $carryCount.ContainsKey($candidate)) { $count = [int]$carryCount[$candidate] }
    }
    $person.inProgressCount = $count
}
$known = @{}
foreach ($person in $people) {
    $known[[string]$person.key] = $true
    $known[(Canonical-Person ([string]$person.key))] = $true
}
foreach ($key in @($carryCount.Keys)) {
    if ($known.ContainsKey($key)) { continue }
    $sample = $carrying | Where-Object { [string]$_.closerKey -eq $key } | Select-Object -First 1
    $people.Add([ordered]@{
        key                 = $key
        name                = [string]$sample.closerName
        closedCount         = 0
        points              = 0
        previousClosedCount = 0
        previousPoints      = 0
        inProgressCount     = [int]$carryCount[$key]
    })
    $known[$key] = $true
}

function Convert-CardDate([object]$Raw) {
    if ($null -eq $Raw) { return $null }
    if ($Raw -is [datetime]) {
        $dto = if ($Raw.Kind -eq [DateTimeKind]::Utc) {
            [DateTimeOffset]::new($Raw, [TimeSpan]::Zero)
        } else {
            [DateTimeOffset]::new($Raw)
        }
        return [TimeZoneInfo]::ConvertTime($dto, $zone).Date
    }
    if ($Raw -is [DateTimeOffset]) {
        return [TimeZoneInfo]::ConvertTime($Raw, $zone).Date
    }
    $text = [string]$Raw
    if (-not $text) { return $null }
    try {
        $parsed = [DateTimeOffset]::Parse($text, [cultureinfo]::InvariantCulture, [Globalization.DateTimeStyles]::RoundtripKind)
    } catch {
        return $null
    }
    return [TimeZoneInfo]::ConvertTime($parsed, $zone).Date
}

function Find-WeekHit([datetime]$Source, [datetime]$WeekMonday) {
    for ($i = 0; $i -lt 5; $i++) {
        $day = $WeekMonday.AddDays($i)
        if ($Source.Month -eq $day.Month -and $Source.Day -eq $day.Day) { return $day }
    }
    return $null
}

$groupPayload = Invoke-Api -Uri "$BaseUrl/keeper/api/group?searchTerm=$([uri]::EscapeDataString('Teknoloji Ofisi'))&pageSize=20"
$officeGroup = @($groupPayload.groups) | Where-Object { [string]$_.name -eq "Teknoloji Ofisi" } | Select-Object -First 1
if (-not $officeGroup) { throw "Teknoloji Ofisi grubu bulunamadi." }
$officeUsers = Invoke-Api -Uri "$BaseUrl/keeper/api/user?groupId=$([uri]::EscapeDataString([string]$officeGroup.groupId))&pageSize=100&isActive=true"
$memberById = @{}
foreach ($user in @($officeUsers.users)) {
    $id = [string]$user.userId
    $sub = [string]$user.keycloakUserId
    if ($id) { $memberById[$id] = $user }
    if ($sub) { $memberById[$sub] = $user }
}
$personelPayload = Invoke-Api -Uri "$BaseUrl/data/api/v1/data/izin_personel?limit=500&expand=false"
$birthdays = [System.Collections.Generic.List[object]]::new()
$anniversaries = [System.Collections.Generic.List[object]]::new()
foreach ($card in @(Get-Rows $personelPayload)) {
    $status = [string]$card.durum
    if ($status -and $status -ne "calisiyor") { continue }
    if ([string]$card.cikisTarihi) { continue }
    $member = $null
    foreach ($ref in @(Get-RefIds $card.keeperKisiId)) {
        if ($memberById.ContainsKey($ref)) {
            $member = $memberById[$ref]
            break
        }
    }
    if (-not $member) { continue }
    $name = ("$($card.ad) $($card.soyad)").Trim()
    if (-not $name) { $name = ("$($member.firstName) $($member.lastName)").Trim() }
    if (-not $name) { continue }
    $birth = Convert-CardDate $card.dogumTarihi
    if ($birth) {
        $hit = Find-WeekHit $birth $nextMonday
        if ($hit) {
            $birthdays.Add([pscustomobject]@{
                name     = $name
                when     = $hit.ToString("d MMMM", $tr)
                whenSort = $hit.ToString("MMdd")
                note     = ""
            })
        }
    }
    $hired = Convert-CardDate $card.iseGiris
    if ($hired) {
        $hit = Find-WeekHit $hired $nextMonday
        if ($hit) {
            $years = $hit.Year - $hired.Year
            if ($years -ge 1) {
                $anniversaries.Add([pscustomobject]@{
                    name     = $name
                    when     = $hit.ToString("d MMMM", $tr)
                    whenSort = $hit.ToString("MMdd")
                    note     = "$years. yıl"
                })
            }
        }
    }
}
function Sort-Celebrations([System.Collections.Generic.List[object]]$Rows) {
    $sorted = [System.Collections.Generic.List[object]]::new()
    foreach ($row in ($Rows | Sort-Object whenSort, name)) {
        $sorted.Add([ordered]@{
            name = [string]$row.name
            when = [string]$row.when
            note = [string]$row.note
        })
    }
    return ,$sorted
}
$birthdays = Sort-Celebrations $birthdays
$anniversaries = Sort-Celebrations $anniversaries

$summary = $report.summary
$model = [ordered]@{
    weekLabel           = $weekLabel
    rangeLabel          = $rangeLabel
    previousWeekLabel   = $previousWeekLabel
    nextWeekLabel       = $nextWeekLabel
    closedCount         = [int]$summary.closedCount
    points              = [double]$summary.points
    unpointedCount      = [int]$summary.unpointedCount
    closerCount         = [int]$summary.closerCount
    rejectedCount       = [int]$summary.rejectedCount
    openCount           = [int]$summary.openCount
    openPoints          = [double]$summary.openPoints
    previousClosedCount = [double]$previous.summary.closedCount
    previousPoints      = [double]$previous.summary.points
    quietAreaCount      = [int]$quiet
    people              = $people
    areas               = $areas
    items               = $items
    carrying            = $carrying
    birthdays           = $birthdays
    anniversaries       = $anniversaries
}
$modelPath = Join-Path $outDir "model.json"
$templatePath = Join-Path $outDir "Haftalik-Brifing-Sablon-Teknoloji.pptx"
$filledPath = Join-Path $outDir "Haftalik-Brifing-Teknoloji.pptx"
$jsonOptions = [System.Text.Json.JsonSerializerOptions]::new()
$jsonOptions.Encoder = [System.Text.Encodings.Web.JavaScriptEncoder]::UnsafeRelaxedJsonEscaping
$json = [System.Text.Json.JsonSerializer]::Serialize($model, $jsonOptions)
[System.IO.File]::WriteAllText($modelPath, $json, [System.Text.UTF8Encoding]::new($false))

Write-Host "Sunum uretiliyor..." -ForegroundColor Cyan
dotnet run --project $runnerProj -c Release -- template $templatePath
if ($LASTEXITCODE -ne 0) { throw "Sablon uretilemedi." }
dotnet run --project $runnerProj -c Release -- fill $modelPath $filledPath
if ($LASTEXITCODE -ne 0) { throw "Sunum uretilemedi." }

if ($SkipUpload) {
    Write-Host "Yukleme atlandi." -ForegroundColor Yellow
    Write-Host "Hafta: $weekLabel"
    Write-Host "Aralik: $rangeLabel"
    Write-Host "Onceki hafta: $previousWeekLabel"
    Write-Host "Onceki aralik: $previousRangeLabel"
    Write-Host "Kapanan: $($summary.closedCount)  Puan: $($summary.points)  Onceki puan: $($previous.summary.points)"
    return
}

$uretimId = "9780988f-848b-4654-bfbf-9024819290b5"
$sablonId = "2ce4b1c0-ccac-46c3-bfa4-6f14fec29094"
$weekNodes = @(Get-Rows (Invoke-Api -Uri "$BaseUrl/documents/api/v1/resources/tree/children?parentId=$uretimId"))
$week = $weekNodes | Where-Object { [string]$_.name -eq $weekLabel } | Select-Object -First 1
if (-not $week) { throw "Hafta klasoru bulunamadi: $weekLabel" }
$weekId = Get-Id $week

function Remove-NamedFiles([string]$ParentId, [string]$Name) {
    $page = Invoke-Api -Uri "$BaseUrl/documents/api/v1/resources/children?parentId=$ParentId&limit=100"
    foreach ($row in @(Get-Rows $page)) {
        if ([string]$row.name -ne $Name) { continue }
        $id = Get-Id $row
        if (-not $id) { continue }
        Invoke-WebRequest -Method DELETE -Uri "$BaseUrl/documents/api/v1/resources/${id}?force=true" -Headers @{ Authorization = "Bearer $script:Token" } -TimeoutSec 120 | Out-Null
        Write-Host "Silindi: $Name" -ForegroundColor DarkGray
    }
}

function Publish-Pptx([string]$Path, [string]$Name, [string]$DocumentNo, [string]$Parent) {
    $bytes = [IO.File]::ReadAllBytes($Path)
    $body = @{
        parentId         = $Parent
        name             = $Name
        originalFileName = [IO.Path]::GetFileName($Path)
        description      = "Haftalik uretim sunumu"
        mimeType         = "application/vnd.openxmlformats-officedocument.presentationml.presentation"
        extension        = ".pptx"
        size             = $bytes.LongLength
        content          = [Convert]::ToBase64String($bytes)
        origin           = "native"
        documentNo       = $DocumentNo
    }
    $created = Invoke-Api -Method POST -Uri "$BaseUrl/documents/api/v1/resources/file" -Body $body
    $id = Get-Id $created
    Write-Host "Yuklendi: $Name  id=$id" -ForegroundColor Green
    return $id
}

$stamp = $monday.ToString("yyyyMMdd")
$templateName = "Şablon — Haftalık üretim"
$deckName = "Haftalık üretim $weekLabel"
Remove-NamedFiles -ParentId $sablonId -Name $templateName
Remove-NamedFiles -ParentId $weekId -Name $deckName
$templateId = Publish-Pptx -Path $templatePath -Name $templateName -DocumentNo "HBR-URETIM-SABLON" -Parent $sablonId
$reportId = Publish-Pptx -Path $filledPath -Name $deckName -DocumentNo "HBR-URETIM-$stamp" -Parent $weekId
Invoke-Api -Method PUT -Uri "$BaseUrl/data/api/v1/data/dm_document_templates/041b8695-c447-4d3f-af4a-63bfd29d540e" -Body @{
    sourceResourceId = $templateId
} | Out-Null

Write-Host ""
Write-Host "Hafta: $weekLabel" -ForegroundColor Cyan
Write-Host "Aralik: $rangeLabel"
Write-Host "Onceki hafta: $previousWeekLabel"
Write-Host "Onceki aralik: $previousRangeLabel"
Write-Host "Kapanan: $($summary.closedCount)  Puan: $($summary.points)  Puansiz: $($summary.unpointedCount)  Acik: $($summary.openCount)  Onceki puan: $($previous.summary.points)"
Write-Host "Gelecek hafta: $nextWeekLabel  Dogum: $($birthdays.Count)  Yil donumu: $($anniversaries.Count)"
Write-Host "Suruyor: $($carrying.Count)  Okunan: $($openRows.Count)  Durum: $($progressStates.Count)"
Write-Host "Sablon: /apps/document-intelligence/r/$templateId"
Write-Host "Sunum:  /apps/document-intelligence/r/$reportId"
