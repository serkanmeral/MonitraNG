# Copies AbtAppServer MongoDB (mng_abt), the abt domain row, the mng-abt
# MinIO bucket and the abt Keycloak users onto this PC's Docker Desktop.
# Office AD is not reachable from home, so copied users become local Keycloak
# accounts. Office data is not modified.
#
# Run from the office LAN:
#   .\scripts\ankarabt\sync-office-to-local.ps1

$ErrorActionPreference = 'Stop'

$OfficeHost = '192.168.1.249'
$MongoUser = 'admin'
$MongoPassword = 'admin123'
$MinioUser = 'admin'
$MinioPassword = 'admin123'
$KeycloakAdmin = 'admin'
$KeycloakAdminPassword = 'admin123'
# Local Keycloak only. Office AD passwords are not changed.
$HomePassword = 'Admin123!'

$OfficeMongoUri = "mongodb://${MongoUser}:${MongoPassword}@${OfficeHost}:27017/?authSource=admin"
$LocalMongoUri = "mongodb://${MongoUser}:${MongoPassword}@127.0.0.1:27017/?authSource=admin"
$OfficeKc = "http://${OfficeHost}:8080/keycloak"
$LocalKc = 'http://127.0.0.1:8080'

function Convert-KcList($value) {
    $list = New-Object System.Collections.Generic.List[object]
    foreach ($item in @($value)) {
        $nested = $item -is [System.Array]
        if ($nested) {
            foreach ($inner in $item) { if ($null -ne $inner) { $list.Add($inner) } }
        }
        elseif ($null -ne $item) {
            $list.Add($item)
        }
    }
    return ,$list.ToArray()
}

function Get-KcToken([string]$Base) {
    $body = @{
        client_id  = 'admin-cli'
        username   = $KeycloakAdmin
        password   = $KeycloakAdminPassword
        grant_type = 'password'
    }
    $token = Invoke-RestMethod -Method Post -Uri "$Base/realms/master/protocol/openid-connect/token" -ContentType 'application/x-www-form-urlencoded' -Body $body
    return $token.access_token
}

function Invoke-Kc([string]$Base, [string]$Token, [string]$Method, [string]$Path, $Body = $null) {
    $params = @{
        Method  = $Method
        Uri     = "$Base/admin/realms/$Path"
        Headers = @{ Authorization = "Bearer $Token" }
    }
    if ($null -ne $Body) {
        $params.ContentType = 'application/json; charset=utf-8'
        $params.Body = [System.Text.Encoding]::UTF8.GetBytes(($Body | ConvertTo-Json -Depth 8 -Compress))
    }
    $params.UseBasicParsing = $true
    try {
        $response = Invoke-WebRequest @params
    }
    catch {
        throw "$Method $Path :: $($_.Exception.Message)"
    }
    if ([string]::IsNullOrWhiteSpace($response.Content)) { return $null }
    return $response.Content | ConvertFrom-Json
}

Write-Host '1/4 Mongo mng_abt'
docker exec mongo mongodump --quiet --uri="$OfficeMongoUri" --db=mng_abt --archive=/tmp/mng_abt.archive --gzip
if ($LASTEXITCODE -ne 0) { throw 'mongodump failed' }
docker exec mongo mongorestore --quiet --uri="$LocalMongoUri" --archive=/tmp/mng_abt.archive --gzip --drop --nsInclude='mng_abt.*'
if ($LASTEXITCODE -ne 0) { throw 'mongorestore failed' }

$domainJs = Join-Path $env:TEMP 'abt-domain-copy.js'
@"
const office = connect('$OfficeMongoUri');
const doc = office.getSiblingDB('mngkeeper').domains.findOne({ name: 'abt' });
if (!doc) { print('abt domain missing'); quit(2); }
const local = connect('$LocalMongoUri');
const keeper = local.getSiblingDB('mngkeeper');
const result = keeper.domains.replaceOne({ name: 'abt' }, doc, { upsert: true });
print('domain matched=' + result.matchedCount + ' upserted=' + result.upsertedCount);
print('domains ' + keeper.domains.distinct('name').join(','));
"@ | Set-Content -Path $domainJs -Encoding ascii
docker cp $domainJs mongo:/tmp/abt-domain-copy.js
docker exec mongo mongosh --quiet --file /tmp/abt-domain-copy.js
if ($LASTEXITCODE -ne 0) { throw 'domain copy failed' }
Remove-Item $domainJs

Write-Host '2/4 MinIO mng-abt'
docker exec minio mc alias set office "http://${OfficeHost}:9090" $MinioUser $MinioPassword | Out-Null
docker exec minio mc alias set local http://127.0.0.1:9000 $MinioUser $MinioPassword | Out-Null
docker exec minio mc mirror --overwrite --remove office/mng-abt local/mng-abt
if ($LASTEXITCODE -ne 0) { throw 'minio mirror failed' }

Write-Host '3/4 Keycloak abt users'
$officeToken = Get-KcToken $OfficeKc
$localToken = Get-KcToken $LocalKc
$officeUsers = Convert-KcList (Invoke-Kc $OfficeKc $officeToken GET 'abt/users?max=500&briefRepresentation=false')
$localUsers = Convert-KcList (Invoke-Kc $LocalKc $localToken GET 'abt/users?max=500')
$keep = @{}
foreach ($user in $officeUsers) { $keep[$user.username] = $true }

foreach ($localUser in $localUsers) {
    if (-not $keep.ContainsKey($localUser.username)) {
        Invoke-Kc $LocalKc $localToken DELETE "abt/users/$($localUser.id)" | Out-Null
        Write-Host "  removed $($localUser.username)"
    }
}

$localUsers = Convert-KcList (Invoke-Kc $LocalKc $localToken GET 'abt/users?max=500')
$localByName = @{}
foreach ($localUser in $localUsers) { $localByName[$localUser.username] = $localUser }

$localGroups = Convert-KcList (Invoke-Kc $LocalKc $localToken GET 'abt/groups')
$groupByName = @{}
foreach ($group in $localGroups) { $groupByName[$group.name] = $group.id }

$copiedAttrs = @('department', 'title', 'domain', 'isAdmin', 'gender')
foreach ($user in $officeUsers) {
    $attributes = @{}
    if ($user.attributes) {
        foreach ($name in $copiedAttrs) {
            $value = $user.attributes.$name
            if ($value) { $attributes[$name] = @($value) }
        }
    }
    $profile = @{
        username  = $user.username
        enabled   = $true
        firstName = $user.firstName
        lastName  = $user.lastName
        email     = $user.email
        attributes = $attributes
    }
    $existing = $localByName[$user.username]
    if ($existing -and $existing.id -ne $user.id) {
        Invoke-Kc $LocalKc $localToken DELETE "abt/users/$($existing.id)" | Out-Null
        $existing = $null
    }
    if (-not $existing) {
        $profile.id = $user.id
        $profile.emailVerified = $true
        $profile.credentials = @(@{ type = 'password'; value = $HomePassword; temporary = $false })
        Invoke-Kc $LocalKc $localToken POST 'abt/users' $profile | Out-Null
    }
    else {
        Invoke-Kc $LocalKc $localToken PUT "abt/users/$($user.id)" $profile | Out-Null
        Invoke-Kc $LocalKc $localToken PUT "abt/users/$($user.id)/reset-password" @{ type = 'password'; value = $HomePassword; temporary = $false } | Out-Null
    }

    $officeGroups = Convert-KcList (Invoke-Kc $OfficeKc $officeToken GET "abt/users/$($user.id)/groups")
    foreach ($group in $officeGroups) {
        if (-not $groupByName.ContainsKey($group.name)) {
            Invoke-Kc $LocalKc $localToken POST 'abt/groups' @{ name = $group.name } | Out-Null
            $created = Convert-KcList (Invoke-Kc $LocalKc $localToken GET 'abt/groups') | Where-Object { $_.name -eq $group.name } | Select-Object -First 1
            $groupByName[$group.name] = $created.id
        }
        Invoke-Kc $LocalKc $localToken PUT "abt/users/$($user.id)/groups/$($groupByName[$group.name])" | Out-Null
    }
    Write-Host "  $($user.username)"
}

Write-Host '4/5 Restart data services'
docker restart mngkeeper mngdatagateway mngdocument mngoperations mngscheduler | Out-Null

Write-Host '5/5 Local license'
# Office license files are encrypted with the office master key. This Keeper cannot
# decrypt them, and every data read is then denied. Issue a local real license.
$ready = $false
for ($i = 0; $i -lt 30; $i++) {
    docker inspect --format '{{.State.Health.Status}}' mngkeeper 2>$null | Out-Null
    $health = docker inspect --format '{{.State.Health.Status}}' mngkeeper 2>$null
    if ($health -eq 'healthy') { $ready = $true; break }
    Start-Sleep -Seconds 2
}
if (-not $ready) { throw 'mngkeeper did not become healthy' }
$adminLogin = Invoke-RestMethod -Method Post -Uri 'https://localhost:5040/keeper/api/auth/token' -ContentType 'application/json' -SkipCertificateCheck -Body (@{
    username = 'abt_admin'
    password = $HomePassword
    domain = 'abt'
} | ConvertTo-Json -Compress)
$licenseBody = @{
    expiresAt = '2027-10-01T00:00:00Z'
    expirationBehavior = @{
        blockTokenGeneration = $false
        blockCrudOperations = $false
        blockGetOperations = $false
        allowReadOnly = $true
    }
    licenseFeatures = @{
        maxUsers = 100
        maxDomains = 1
        maxStorageGB = 10
        enableAdvancedFeatures = $true
        supportLevel = 'local'
        countActiveUsersOnly = $true
    }
} | ConvertTo-Json -Depth 5
Invoke-RestMethod -Method Post -Uri 'https://localhost:5040/keeper/api/license/abt/create-real' -ContentType 'application/json' -SkipCertificateCheck -Headers @{ Authorization = "Bearer $($adminLogin.accessToken)" } -Body $licenseBody | Out-Null
Write-Host '  local license issued'

$check = docker exec mongo mongosh "$LocalMongoUri" --quiet --eval "const a=db.getSiblingDB('mng_abt'); print('personel '+a.izin_personel.countDocuments()); print('domains '+db.getSiblingDB('mngkeeper').domains.distinct('name').join(','));"
Write-Host $check
Write-Host 'Done. Home login uses the local password from the runbook. Office was not changed.'
