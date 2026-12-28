$ErrorActionPreference = 'Stop'

# UTF-8 girdi/cikti (Turkce karakterler ve Windows dosya yollari icin)
[Console]::InputEncoding = [System.Text.UTF8Encoding]::new($false)
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)

function Write-Decision {
    param(
        [Parameter(Mandatory = $true)][string]$Decision,
        [string]$Reason
    )
    if ($Reason) {
        $result = @{ decision = $Decision; reason = $Reason }
    } else {
        $result = @{ decision = $Decision }
    }
    [Console]::Out.Write(($result | ConvertTo-Json -Compress))
    exit 0
}

function Test-EnvFilePath {
    param([string]$Value)
    if ([string]::IsNullOrWhiteSpace($Value)) { return $false }

    $normalized = $Value.Trim().Trim('"').Trim("'")
    $fileName = [System.IO.Path]::GetFileName($normalized)

    if ($fileName -match '^(?i)\.env\.example$') { return $false }
    if ($fileName -match '^(?i)\.env($|\.)') { return $true }
    if ($normalized -match '(?i)(^|[\\/])\.env($|[\\/\.])') {
        if ($normalized -match '(?i)(^|[\\/])\.env\.example$') { return $false }
        return $true
    }
    return $false
}

function Test-EnvCommandText {
    param([string]$Value)
    if ([string]::IsNullOrWhiteSpace($Value)) { return $false }

    # Yalnizca tek basina .env.example referanslarina izin ver
    $cleaned = [regex]::Replace($Value, '(?i)(?<![A-Za-z0-9_])\.env\.example(?![A-Za-z0-9_.-])', '')
    return ($cleaned -match '(?i)(^|[^A-Za-z0-9_])\.env([^A-Za-z0-9_]|$)')
}

try {
    $raw = [Console]::In.ReadToEnd()
    if ([string]::IsNullOrWhiteSpace($raw)) {
        Write-Decision -Decision 'allow'
    }

    $payload = $raw | ConvertFrom-Json
    $toolName = [string]$payload.toolCall.name
    $argsObj = $payload.toolCall.args

    if ($null -eq $argsObj) {
        Write-Decision -Decision 'allow'
    }

    $denyReason = 'Proje kurali: .env ve gizli deger dosyalari okunamaz veya degistirilemez (.env.example serbest).'

    if ($toolName -eq 'run_command') {
        foreach ($propName in @('CommandLine', 'Command')) {
            $prop = $argsObj.PSObject.Properties[$propName]
            if ($null -ne $prop -and (Test-EnvCommandText ([string]$prop.Value))) {
                Write-Decision -Decision 'deny' -Reason $denyReason
            }
        }
        Write-Decision -Decision 'allow'
    }

    if ($toolName -in @('read_file', 'edit_file', 'write_file', 'view_file', 'replace_file_content', 'multi_replace_file_content')) {
        foreach ($propName in @('Path', 'AbsolutePath', 'TargetFile')) {
            $prop = $argsObj.PSObject.Properties[$propName]
            if ($null -ne $prop -and (Test-EnvFilePath ([string]$prop.Value))) {
                Write-Decision -Decision 'deny' -Reason $denyReason
            }
        }
        Write-Decision -Decision 'allow'
    }

    if ($toolName -eq 'grep_search') {
        $searchPathProp = $argsObj.PSObject.Properties['SearchPath']
        if ($null -ne $searchPathProp -and (Test-EnvFilePath ([string]$searchPathProp.Value))) {
            Write-Decision -Decision 'deny' -Reason $denyReason
        }
        $includesProp = $argsObj.PSObject.Properties['Includes']
        if ($null -ne $includesProp -and $null -ne $includesProp.Value) {
            foreach ($item in $includesProp.Value) {
                if (Test-EnvCommandText ([string]$item)) {
                    Write-Decision -Decision 'deny' -Reason $denyReason
                }
            }
        }
        Write-Decision -Decision 'allow'
    }

    Write-Decision -Decision 'allow'
} catch {
    # Beklenmedik JSON/girdi hatasinda bile .env dosyasina yanlislikla izin vermemek icin deny don
    $safeReason = 'Guvenlik kancasi calisirken hata olustu; islem guvenlik amaciyla durduruldu.'
    [Console]::Out.Write((@{ decision = 'deny'; reason = $safeReason } | ConvertTo-Json -Compress))
    exit 0
}
