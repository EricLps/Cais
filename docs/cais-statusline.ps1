# Status line do Claude Code usada pela Cais: grava os limites de uso num arquivo que o widget da Cais lê.
# Recebe o JSON do Claude Code pela entrada padrão e mostra uma linha curta com os percentuais.
$ErrorActionPreference = 'Stop'
try {
    $entrada = [Console]::In.ReadToEnd()
    $dados = $entrada | ConvertFrom-Json
    $limites = $dados.rate_limits

    $saida = [ordered]@{
        atualizadoEm = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
        modelo       = if ($dados.model) { $dados.model.display_name } else { $null }
        rate_limits  = $limites
    }
    $pasta = Join-Path $env:APPDATA 'Cais'
    New-Item -ItemType Directory -Force -Path $pasta | Out-Null
    $tmp = Join-Path $pasta 'claude-limites.json.tmp'
    $final = Join-Path $pasta 'claude-limites.json'
    ($saida | ConvertTo-Json -Depth 8) | Set-Content -Path $tmp -Encoding UTF8
    Move-Item -Force -Path $tmp -Destination $final

    $partes = @()
    if ($limites.five_hour) { $partes += ('5h {0:0}%' -f $limites.five_hour.used_percentage) }
    if ($limites.seven_day) { $partes += ('7d {0:0}%' -f $limites.seven_day.used_percentage) }
    Write-Output ($partes -join ' | ')
} catch {
    # A status line nunca pode quebrar o Claude Code.
    Write-Output ''
}
