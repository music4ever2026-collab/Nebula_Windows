$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$resourceRoot = Join-Path $repoRoot 'src/Nebula.Windows/Strings'
$sourceRoot = Join-Path $repoRoot 'src/Nebula.Windows'
$locales = @('de-DE', 'en-US', 'ar', 'fr', 'tr', 'am', 'ru', 'ce', 'fa', 'lv')
$baselineLocale = 'de-DE'
$errors = [System.Collections.Generic.List[string]]::new()
$resourceMaps = @{}
foreach ($locale in $locales) {
    $path = Join-Path (Join-Path $resourceRoot $locale) 'Resources.resw'
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { $errors.Add("[$locale] Missing resource file: $path"); continue }
    try { $document = [System.Xml.XmlDocument]::new(); $document.Load($path) }
    catch { $errors.Add("[$locale] Invalid XML in Resources.resw: $($_.Exception.Message)"); continue }
    $map = @{}
    foreach ($entry in $document.SelectNodes('/root/data')) {
        $key = $entry.GetAttribute('name')
        if ([string]::IsNullOrWhiteSpace($key)) { $errors.Add("[$locale] Resource entry without a name."); continue }
        if ($map.ContainsKey($key)) { $errors.Add("[$locale] Duplicate resource key: $key"); continue }
        $valueNode = $entry.SelectSingleNode('value')
        if ($null -eq $valueNode -or [string]::IsNullOrWhiteSpace($valueNode.InnerText)) { $errors.Add("[$locale] Empty or missing value: $key") }
        $map[$key] = if ($null -eq $valueNode) { '' } else { $valueNode.InnerText }
    }
    $resourceMaps[$locale] = $map
}
if (-not $resourceMaps.ContainsKey($baselineLocale)) { $errors.Add("Baseline locale $baselineLocale could not be loaded.") }
else {
    $baselineKeys = @($resourceMaps[$baselineLocale].Keys | Sort-Object)
    foreach ($locale in $resourceMaps.Keys) {
        if ($locale -eq $baselineLocale) { continue }
        $localeKeys = @($resourceMaps[$locale].Keys | Sort-Object)
        foreach ($key in @($baselineKeys | Where-Object { $_ -notin $localeKeys })) { $errors.Add("[$locale] Missing key compared with German baseline: $key") }
        foreach ($key in @($localeKeys | Where-Object { $_ -notin $baselineKeys })) { $errors.Add("[$locale] Extra key compared with German baseline: $key") }
    }

    $xamlFiles = @(Get-ChildItem -LiteralPath $sourceRoot -Filter '*.xaml' -File -Recurse)
    if ($xamlFiles.Count -eq 0) { $errors.Add("No XAML files found under: $sourceRoot") }
    $xamlNamespace = 'http://schemas.microsoft.com/winfx/2006/xaml'
    $visibleProperties = @('Text', 'Content', 'Header', 'PlaceholderText', 'Title', 'ToolTip')
    $checkedUidCount = 0
    $checkedLiteralCount = 0
    foreach ($xamlFile in $xamlFiles) {
        try { $xamlDocument = [System.Xml.XmlDocument]::new(); $xamlDocument.Load($xamlFile.FullName) }
        catch { $errors.Add("[XAML] Invalid XML in '$($xamlFile.FullName)': $($_.Exception.Message)"); continue }
        foreach ($element in $xamlDocument.SelectNodes('//*')) {
            $uid = $element.GetAttribute('Uid', $xamlNamespace)
            $elementName = $element.LocalName
            $requiredProperties = @()
            switch ($elementName) {
                'TextBlock' { $requiredProperties = @('Text') }
                'NavigationViewItem' { $requiredProperties = @('Content') }
                'ComboBoxItem' { $requiredProperties = @('Content') }
                default {
                    foreach ($attribute in $element.Attributes) {
                        if ($attribute.LocalName -in $visibleProperties -and -not [string]::IsNullOrWhiteSpace($attribute.Value) -and -not $attribute.Value.Trim().StartsWith('{')) { $requiredProperties += $attribute.LocalName }
                    }
                }
            }
            $requiredProperties = @($requiredProperties | Sort-Object -Unique)
            if ($uid) {
                $checkedUidCount++
                foreach ($property in $requiredProperties) {
                    $key = "$uid.$property"
                    if (-not $resourceMaps[$baselineLocale].ContainsKey($key)) { $errors.Add("[XAML] '$($xamlFile.Name)' '$elementName' x:Uid '$uid' requires '$key' in $baselineLocale.") }
                }
            }
            foreach ($attribute in $element.Attributes) {
                if ($attribute.LocalName -notin $visibleProperties) { continue }
                $value = $attribute.Value.Trim()
                if ([string]::IsNullOrWhiteSpace($value) -or $value.StartsWith('{')) { continue }
                if ($elementName -eq 'Window' -and $attribute.LocalName -eq 'Title' -and $value -eq 'Rocky Media Center') { continue }
                $checkedLiteralCount++
                if (-not $uid) { $errors.Add("[XAML] Hardcoded visible text '$value' on '$elementName' in '$($xamlFile.Name)' has no x:Uid.") }
                else {
                    $key = "$uid.$($attribute.LocalName)"
                    if (-not $resourceMaps[$baselineLocale].ContainsKey($key)) { $errors.Add("[XAML] Visible property '$($attribute.LocalName)' on '$elementName' requires '$key' in $baselineLocale.") }
                }
            }
            foreach ($textNode in $element.ChildNodes | Where-Object { $_.NodeType -eq [System.Xml.XmlNodeType]::Text }) {
                $literalText = $textNode.Value.Trim()
                if ([string]::IsNullOrWhiteSpace($literalText) -or $literalText.StartsWith('{')) { continue }
                $checkedLiteralCount++
                if (-not $uid) { $errors.Add("[XAML] Hardcoded element text '$literalText' in '$($xamlFile.Name)' under '$elementName' has no x:Uid.") }
                elseif ($elementName -eq 'TextBlock' -and -not $resourceMaps[$baselineLocale].ContainsKey("$uid.Text")) { $errors.Add("[XAML] Inner text in '$elementName' requires '$uid.Text' in $baselineLocale.") }
            }
        }
    }

    # Check C# resource lookups and common literal assignments to visible UI properties.
    $csFiles = @(Get-ChildItem -LiteralPath $sourceRoot -Filter '*.cs' -File -Recurse | Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' })
    $checkedResourceLookups = 0
    $checkedCodeLiterals = 0
    foreach ($csFile in $csFiles) {
        $code = Get-Content -LiteralPath $csFile.FullName -Raw
        foreach ($match in [regex]::Matches($code, '\.GetString\(\s*"([^"]+)"\s*\)')) {
            $key = $match.Groups[1].Value
            $checkedResourceLookups++
            if (-not $resourceMaps[$baselineLocale].ContainsKey($key)) { $errors.Add("[C#] ResourceLoader key '$key' in '$($csFile.Name)' is missing from $baselineLocale.") }
        }
        foreach ($match in [regex]::Matches($code, '\.(Text|Content|Header|PlaceholderText|Title|ToolTip)\s*=\s*"([^"]+)"')) {
            $property = $match.Groups[1].Value
            $literal = $match.Groups[2].Value
            $checkedCodeLiterals++
            $errors.Add("[C#] Hardcoded visible UI value '$literal' assigned to '.$property' in '$($csFile.Name)'; use a localized resource.")
        }
        # Also catch common object-initializer forms such as new TextBlock { Text = "..." }.
        foreach ($match in [regex]::Matches($code, '(?m)(?:\{|,)\s*(Text|Content|Header|PlaceholderText|Title|ToolTip)\s*=\s*"([^"]+)"')) {
            $property = $match.Groups[1].Value
            $literal = $match.Groups[2].Value
            $checkedCodeLiterals++
            $errors.Add("[C#] Hardcoded visible UI value '$literal' in a '$property' object-initializer assignment in '$($csFile.Name)'; use a localized resource.")
        }
        # Validate literal keys returned by the page-title switch consumed by GetString(resourceKey).
        if ($code -match '(?s)resourceKey\s*=\s*page\s+switch\s*\{(.*?)\};') {
            $switchBody = $Matches[1]
            foreach ($keyMatch in [regex]::Matches($switchBody, '=>\s*"([^"]+)"')) {
                $key = $keyMatch.Groups[1].Value
                $checkedResourceLookups++
                if (-not $resourceMaps[$baselineLocale].ContainsKey($key)) { $errors.Add("[C#] Page resource key '$key' in '$($csFile.Name)' is missing from $baselineLocale.") }
            }
        }
    }
    Write-Host "Checked $($xamlFiles.Count) XAML file(s), $checkedUidCount x:Uid elements, $checkedLiteralCount XAML literals, $csFiles.Count C# file(s), $checkedResourceLookups resource lookups and $checkedCodeLiterals literal UI assignments."
}
if ($errors.Count -gt 0) {
    $details = $errors -join [Environment]::NewLine
    Write-Error ("Localization validation failed with {0} issue(s): {1}" -f $errors.Count, $details)
    exit 1
}
$totalKeys = $resourceMaps[$baselineLocale].Count
Write-Host "Localization validation passed."
Write-Host "Locales: $($locales -join ', ')"
Write-Host "Resource keys per locale: $totalKeys (baseline: $baselineLocale)"
Write-Host "Checks: XML validity, required locale files, duplicate keys, non-empty values, key parity, XAML localization mappings, C# ResourceLoader keys, page-switch keys and common hardcoded UI assignments including object initializers."
