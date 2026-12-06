$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    docker info --format '{{.ServerVersion}}' | Out-Null
    if ($LASTEXITCODE) { throw 'Open Docker Desktop and wait for its Linux engine to start, then rerun this script.' }

    $previewVariables = @('POSTGRES_USER', 'POSTGRES_PASSWORD', 'STORE_CONNECTION_STRING',
        'STORE_ORDER_TOKEN_KEY', 'STORE_CASH_ON_DELIVERY', 'STORE_WEB_PORT')
    foreach ($variable in $previewVariables) {
        if (Test-Path -LiteralPath "Env:$variable") {
            throw "Unset $variable in this shell so the preview can use its own settings."
        }
    }

    $previewEnv = Join-Path $PSScriptRoot '.env.preview'
    if (-not (Test-Path -LiteralPath $previewEnv)) {
        $dbPassword = [guid]::NewGuid().ToString('N')
        $tokenBytes = New-Object byte[] 32
        $random = [Security.Cryptography.RandomNumberGenerator]::Create()
        try { $random.GetBytes($tokenBytes) } finally { $random.Dispose() }
        $token = [Convert]::ToBase64String($tokenBytes)
        Set-Content -LiteralPath $previewEnv -Encoding ascii -Value @(
            'POSTGRES_USER=preview'
            "POSTGRES_PASSWORD=$dbPassword"
            "STORE_CONNECTION_STRING='Host=db;Database=covaplast;Username=preview;Password=$dbPassword;GSS Encryption Mode=Disable'"
            "STORE_ORDER_TOKEN_KEY=$token"
            'STORE_CASH_ON_DELIVERY=true'
            'STORE_WEB_PORT=18080'
        )
    }

    $compose = @('compose', '--env-file', $previewEnv, '-p', 'cova-local-preview', '-f', 'compose.yaml', '-f', 'compose.preview.yaml')
    function Invoke-PreviewCompose {
        docker @compose @args
        if ($LASTEXITCODE) { throw 'Docker Compose could not start the preview. See the error above.' }
    }

    Invoke-PreviewCompose build web
    Invoke-PreviewCompose up -d --wait db
    Invoke-PreviewCompose run --rm --no-deps web --migrate
    Invoke-PreviewCompose run --rm --no-deps web --seed-preview
    Invoke-PreviewCompose up -d --no-deps web
    $binding = docker @compose port web 8080
    if ($LASTEXITCODE -or $binding -notmatch ':(\d+)$') { throw 'Could not find the preview port.' }
    $url = "http://localhost:$($Matches[1])/"
    curl.exe --retry 8 --retry-all-errors --retry-delay 1 -fsS -o NUL $url
    if ($LASTEXITCODE) { throw "The storefront did not respond at $url." }
    Write-Host "Preview ready at $url"
} finally {
    Pop-Location
}
