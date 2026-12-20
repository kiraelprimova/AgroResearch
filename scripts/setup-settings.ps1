param([string]$Email, [string]$FullName, [SecureString]$Password)
$ErrorActionPreference = 'Stop'
if (-not $env:APPDATA) { throw 'Не найдена папка настроек Windows APPDATA.' }
$settingsDirectory = Join-Path $env:APPDATA 'AgroResearch'
$settingsFile = Join-Path $settingsDirectory 'settings.env'

function New-RandomSecret {
    $bytes = New-Object byte[] 32
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
    return [Convert]::ToBase64String($bytes)
}

if (Test-Path -LiteralPath $settingsFile) {
    $lines = [IO.File]::ReadAllLines($settingsFile)
    if ($lines -match '^ADMIN_EMAIL=') {
        Write-Host 'Настройки администратора уже существуют. Изменения не внесены.'
        return
    }
    $lines = @($lines | Where-Object { $_ -notmatch '^(DEMO_|ADMIN_|JWT_KEY=)' })
} else {
    $lines = @(
        'MYSQL_DATABASE=agroresearch'
        'MYSQL_USER=agro'
        "MYSQL_PASSWORD=$(New-RandomSecret)"
        "MYSQL_ROOT_PASSWORD=$(New-RandomSecret)"
        'ESRI_API_KEY='
    )
}
if (-not $Email) { $Email = Read-Host 'Электронная почта администратора' }
if (-not $FullName) { $FullName = Read-Host 'ФИО администратора' }
if (-not $Password) { $Password = Read-Host 'Пароль администратора (от 8 символов)' -AsSecureString }
$Email = $Email.Trim().ToLowerInvariant()
$FullName = $FullName.Trim()
if ($Email -notmatch '^[^@\s]+@[^@\s]+$' -or $Email.Length -gt 254) { throw 'Проверьте почту.' }
if (-not $FullName -or $FullName.Length -gt 150) { throw 'Проверьте ФИО.' }
$plain = [System.Net.NetworkCredential]::new('', $Password).Password
if ($plain.Length -lt 8 -or [string]::IsNullOrWhiteSpace($plain)) { throw 'Пароль должен содержать не менее 8 символов.' }
if (($Email + $FullName + $plain) -match "['\r\n\\]") { throw 'В настройках недопустимы апостроф, обратная косая черта и перенос строки.' }

$lines += @(
    "JWT_KEY=$(New-RandomSecret)"
    "ADMIN_EMAIL='$Email'"
    "ADMIN_FULLNAME='$FullName'"
    "ADMIN_PASSWORD='$plain'"
)
New-Item -ItemType Directory -Path $settingsDirectory -Force | Out-Null
[IO.File]::WriteAllLines($settingsFile, $lines, (New-Object System.Text.UTF8Encoding($false)))
Write-Host 'Настройки сохранены. Выполните docker compose up --build -d.'
