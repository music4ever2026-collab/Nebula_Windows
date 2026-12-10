$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$resourceRoot = Join-Path $repoRoot 'src/Nebula.Windows/Strings'
$locales = @('de-DE', 'en-US', 'ar', 'fr', 'tr', 'am', 'ru', 'ce', 'fa', 'lv')
$baselineLocale = 'de-DE'
$errors = [System.Collections.Generic.List[string]]::new()
$resourceMaps = @{}

foreach ($locale in $locales) {
    $path = Join-Path (Join-Path $resourceRoot $locale) 'Resources.resw'
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        $errors.Add("[$locale] Missing resource file: $path")
        continue
    }

    try {
        $document = [System.Xml.XmlDocument]::new()
        $document.Load($path)
    }
    catch {
        $errors.Add("[$locale] Invalid XML in Resources.resw: $($_.Exception.Message)")
        continue
    }

    $map = @{}
    foreach ($entry in $document.SelectNodes('/root/data')) {
        $key = $entry.GetAttribute('name')
        if ([string]::IsNullOrWhiteSpace($key)) {
            $errors.Add("[$locale] Found a resource entry without a name.")
            continue
        }
        if ($map.ContainsKey($key)) {
            $errors.Add("[$locale] Duplicate resource key: $key")
            continue
        }

        $valueNode = $entry.SelectSingleNode('value')
        if ($null -eq $valueNode -or [string]::IsNullOrWhiteSpace($valueNode.InnerText)) {
            $errors.Add("[$locale] Empty or missing value for key: $key")
        }
        $map[$key] = if ($null -eq $valueNode) { '' } else { $valueNode.InnerText }
    }
    $resourceMaps[$locale] = $map
}

if (-not $resourceMaps.ContainsKey($baselineLocale)) {
    $errors.Add("Baseline locale '$baselineLocale' could not be loaded.")
}
else {
    $baselineKeys = @($resourceMaps[$baselineLocale].Keys | Sort-Object)
    foreach ($locale in $resourceMaps.Keys) {
        if ($locale -eq $baselineLocale) { continue }
        $localeKeys = @($resourceMaps[$locale].Keys | Sort-Object)
        $missing = @($baselineKeys | Where-Object { $_ -notin $localeKeys })
        $extra = @($localeKeys | Where-Object { $_ -notin $baselineKeys })
        foreach ($key in $missing) { $errors.Add("[$locale] Missing key from ${baselineLocale}: $key") }
        foreach ($key in $extra) { $errors.Add("[$locale] Extra key not present in ${baselineLocale}: $key") }
    }

    $xamlPath = Join-Path $repoRoot 'src/Nebula.Windows/MainWindow.xaml'
    if (-not (Test-Path -LiteralPath $xamlPath -PathType Leaf)) {
        $errors.Add("MainWindow.xaml not found: $xamlPath")
    }
    else {
        $xaml = Get-Content -LiteralPath $xamlPath -Raw
        $uids = [regex]::Matches($xaml, 'x:Uid="([^"]+)"') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
        foreach ($uid in $uids) {
            $candidates = @("$uid.Text", "$uid.Content", $uid)
            if (-not ($candidates | Where-Object { $resourceMaps[$baselineLocale].ContainsKey($_) })) {
                $errors.Add("[XAML] x:Uid '$uid' has no matching resource key in $baselineLocale (checked .Text, .Content and exact key).")
            }
        }
        Write-Host "Checked $($uids.Count) x:Uid values in MainWindow.xaml."
    }
}

if ($errors.Count -gt 0) {
    Write-Error ("Localization validation failed with {0} issue(s):`n - {1}" -f $errors.Count, ($errors -join "`n - "))
    exit 1
}

$totalKeys = $resourceMaps[$baselineLocale].Count
Write-Host "Localization validation passed."
Write-Host "Locales: $($locales -join ', ')"
Write-Host "Resource keys per locale: $totalKeys (baseline: $baselineLocale)"
Write-Host "Checks: XML validity, required locale files, duplicate keys, non-empty values, key parity and MainWindow.xaml x:Uid references."
