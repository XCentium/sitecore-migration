param(
  [string]$Url = '',         # Public URL (NDJSON)
  [string]$Path = $null,        # Local path (NDJSON)
  [switch]$DryRun = $false,     # Preview only
  [string]$Database = "master", # Target DB
  [string]$SourceDownloadHost = $null,
  [string]$SourceDatabase = $null,
  [switch]$ForceBlobUpdate = $false,
  [bool]$SilentEdits = $true,
  [switch]$VerboseOutput = $true
)

if ($null -ne $SourceDownloadHost) {
  $SourceDownloadHost = ([string]$SourceDownloadHost).Trim().TrimEnd('/')
  $uri = $null
  if (-not [Uri]::TryCreate($SourceDownloadHost, [UriKind]::Absolute, [ref]$uri)) {
    throw "Source download host must be an absolute URL."
  }
}

if ($null -ne $SourceDatabase) {
  $SourceDatabase = ([string]$SourceDatabase).Trim()
}

$RESET_SENTINEL = '[[Reset]]'
$XDT_SENTINEL = '[[XDT]]'

# ----- Optional: paste NDJSON if not using -Url or -Path -----
$EMBEDDED_JSON = @'
'@
# -------------------------------------------------------------

# Quiet noisy defaults & enable verbose when requested
$ErrorActionPreference = 'Continue'
$ProgressPreference    = 'SilentlyContinue'
$InformationPreference = 'Continue'
$VerbosePreference     = if ($VerboseOutput) { 'Continue' } else { 'SilentlyContinue' }

# --- XDT: load once ---
$script:XdtReady = $false
try {
  # prefer by name (if in /bin)
  try { [void][Reflection.Assembly]::Load('Microsoft.Web.XmlTransform'); $script:XdtReady = $true }
  catch {
    # fall back to your known path
    [void][Reflection.Assembly]::LoadFrom('C:\Microsoft.Web.Xdt\lib\net40\Microsoft.Web.XmlTransform.dll')
    $script:XdtReady = $true
  }
  Write-Verbose "XDT assembly loaded."
}
catch {
  Write-Warning "XDT not available: $($_.Exception.Message)"
}

# --- Init Sitecore API (no SPE cmdlets required) ---
$db = [Sitecore.Configuration.Factory]::GetDatabase($Database)
if (-not $db) { throw "Database '$Database' not found." }

$sec  = New-Object Sitecore.SecurityModel.SecurityDisabler
$bulk = New-Object Sitecore.Data.BulkUpdateContext

Write-Host  "▶ Migration run starting" -ForegroundColor Cyan
Write-Host  "   DB: $Database  | DryRun: $([bool]$DryRun)" -ForegroundColor DarkCyan
if     ($Url)  { Write-Host "   Source: URL  ($Url)"  -ForegroundColor DarkCyan }
elseif ($Path) { Write-Host "   Source: Path ($Path)" -ForegroundColor DarkCyan }
else           { Write-Host "   Source: Embedded JSON" -ForegroundColor DarkCyan }

# -------------------- JSON readers (PS 5.1-safe) --------------------
function Read-Commands {
  param([string]$Url,[string]$Path,[string]$Embedded)

  if ($Url) {
    $tmp = [System.IO.Path]::GetTempFileName()
    try {
      Write-Verbose "Downloading $Url ..."
      $resp = Invoke-WebRequest -UseBasicParsing -Uri $Url -OutFile $tmp -PassThru
      Write-Verbose ("Downloaded {0:N0} bytes (content-type: {1})" -f (Get-Item $tmp).Length, $resp.ContentType)
      return Read-NDJsonFile -Path $tmp
    }
    finally {
      if (Test-Path $tmp) { Remove-Item $tmp -Force }
    }
  }
  elseif ($Path) {
    return Read-NDJsonFile -Path $Path
  }
  else {
    $text = if ($null -ne $Embedded) { $Embedded } else { '' }
    if (-not $text.Trim()) { throw "Provide -Url, -Path, or paste NDJSON into `$EMBEDDED_JSON." }
    return Read-NDJsonEmbedded -Text $text
  }
}

function Read-NDJsonFile { param([string]$Path)
  $reader = New-Object System.IO.StreamReader($Path, [System.Text.Encoding]::UTF8, $true)
  try {
    $lineNo = 0
    while (-not $reader.EndOfStream) {
      $line = $reader.ReadLine(); $lineNo++
      if ($null -eq $line) { continue }
      $l = $line.Trim()
      if ($lineNo -eq 1) { $l = ($l -replace '^\uFEFF','') }
      if (-not $l) { continue }
      try { $obj = $l | ConvertFrom-Json; $obj }
      catch { Write-Warning ("Bad NDJSON line {0}: {1}" -f $lineNo, $_.Exception.Message) }
    }
  } finally { $reader.Dispose() }
}

function Read-NDJsonEmbedded { param([string]$Text)
  $sr = New-Object System.IO.StringReader($Text)
  try {
    $lineNo = 0
    while ($true) {
      $line = $sr.ReadLine(); if ($null -eq $line) { break }
      $lineNo++
      $l = $line.Trim()
      if ($lineNo -eq 1) { $l = ($l -replace '^\uFEFF','') }
      if (-not $l) { continue }
      try { $obj = $l | ConvertFrom-Json; $obj }
      catch { Write-Warning ("Bad embedded NDJSON line {0}: {1}" -f $lineNo, $_.Exception.Message) }
    }
  } finally { $sr.Dispose() }
}

# -------------------- resolvers (API) --------------------
function Get-ItemById([string]$id) {
  try { return $db.GetItem([Sitecore.Data.ID]::Parse($id)) } catch { return $null }
}
function Get-ItemByPath([string]$path) {
  try { return $db.GetItem($path) } catch { return $null }
}
function Resolve-TemplateItem([string]$templSpec) {
  if ([Sitecore.Data.ID]::IsID($templSpec)) { return $db.GetItem([Sitecore.Data.ID]::Parse($templSpec)) }
  return Get-ItemByPath $templSpec
}
function Resolve-Item([string]$spec) {
  if ([string]::IsNullOrWhiteSpace($spec)) { return $null }

  # Case 1: plain GUID -> resolve by ID
  if ([Sitecore.Data.ID]::IsID($spec)) {
    return Get-ItemById $spec
  }

  # Case 2: "{GUID}/rest/of/path" anchor token -> expand to anchor path + tail
  # - Matches e.g. "{10907006-E718-41BF-9AD8-44DC9E1BD64D}/Data/Summary Prospectus"
  # - Group 1 = GUID, Group 2 = the remainder (may be empty or start with '/')
  if ($spec -match '^\s*\{([0-9A-Fa-f\-]{36})\}(.*)$') {
    $idStr = $Matches[1]
    $tail  = $Matches[2]  # includes leading '/' if present

    $anchor = Get-ItemById $idStr
    if (-not $anchor) {
      Write-Warning "Anchor ID '$idStr' not found for '$spec'."
      return $null
    }

    if ([string]::IsNullOrEmpty($tail)) {
      # Just "{GUID}" with no tail: return the anchor item itself
      return $anchor
    }

    $basePath = $anchor.Paths.FullPath.TrimEnd('/')
    # $tail already includes leading '/' if author wrote it; normalize to have one
    if (-not $tail.StartsWith('/')) { $tail = '/' + $tail }
    $fullPath = $basePath + $tail

    return Get-ItemByPath $fullPath
  }

  # Case 3: otherwise treat as absolute Sitecore path
  return Get-ItemByPath $spec
}

# -------------------- item ops (API only) --------------------
function Resolve-UniqueName($parent, [string]$desired, $selfId) {
  if ($null -eq $desired) { $desired = "" }
  $base = $desired.Trim(); if (-not $base) { $base = "item" }
  $name = $base; $n = 2
  while ($true) {
    $conflict = $parent.GetChildren() | Where-Object { $_.Name -ieq $name -and $_.ID -ne $selfId }
    if (-not $conflict) { break }
    $name = "$base-$n"; $n++
  }
  return $name
}

function Get-SortedItemVersions($languageItem) {
  if (-not $languageItem) { return @() }
  try {
    return @($languageItem.Versions.GetVersions() | Sort-Object { [int]$_.Version.Number })
  } catch {
    Write-Verbose "Could not enumerate versions for '$($languageItem.Paths.FullPath)' ($($languageItem.Language)): $($_.Exception.Message)"
    return @()
  }
}

function Ensure-LanguageVersion($item, [string]$langName){
  $lang = [Sitecore.Globalization.Language]::Parse($langName)
  $li = $db.GetItem($item.ID, $lang)
  $versions = @(Get-SortedItemVersions $li)
  if ($versions.Count -gt 0) { return $versions[-1] }
  if ($DryRun) { Write-Verbose "Would ensure version 1 in '$langName'"; return $null }

  $switch = New-Object Sitecore.Globalization.LanguageSwitcher $lang
  try {
    $li2 = $db.GetItem($item.ID)
    if (-not $li2) {
      Write-Warning "Could not resolve '$($item.Paths.FullPath)' in '$langName' to create an initial version."
      return $null
    }
    $created = $li2.Versions.AddVersion()
    Write-Verbose "Created initial version in '$langName'"
    return $created
  } finally { $switch.Dispose() }
}

function New-VersionCleanupState {
  return @{
    PaddedVersions = @{}
    ExplicitTargets = @{}
  }
}

function Add-VersionLedgerEntry([hashtable]$ledger, [string]$languageName, [int]$versionNumber, [bool]$keepPaddedVersions = $false) {
  if (-not $ledger -or [string]::IsNullOrWhiteSpace($languageName) -or $versionNumber -le 0) {
    return
  }

  $languageKey = $languageName.Trim()
  if (-not $ledger.ContainsKey($languageKey) -or -not $ledger[$languageKey]) {
    $ledger[$languageKey] = @{}
  }

  $versions = $ledger[$languageKey]
  if (-not $versions.ContainsKey($versionNumber)) {
    $versions[$versionNumber] = [bool]$keepPaddedVersions
  }
  elseif ($keepPaddedVersions) {
    $versions[$versionNumber] = $true
  }
}

function Remove-PaddedVersionsForInstruction($item, [hashtable]$state) {
  if (-not $item -or -not $state) {
    return
  }

  $paddedVersions = $state.PaddedVersions
  $explicitTargets = $state.ExplicitTargets
  if (-not $paddedVersions -or $paddedVersions.Count -lt 1) {
    return
  }

  foreach ($languageName in @($paddedVersions.Keys)) {
    $versions = $paddedVersions[$languageName]
    if (-not $versions -or $versions.Count -lt 1) {
      continue
    }

    $language = [Sitecore.Globalization.Language]::Parse([string]$languageName)
    $explicit = $null
    if ($explicitTargets -and $explicitTargets.ContainsKey($languageName)) {
      $explicit = $explicitTargets[$languageName]
    }

    foreach ($versionNumber in @($versions.Keys | Sort-Object -Descending)) {
      if ([bool]$versions[$versionNumber]) {
        continue
      }

      if ($explicit -and $explicit.ContainsKey($versionNumber)) {
        continue
      }

      $versionItem = $db.GetItem($item.ID, $language, [Sitecore.Data.Version]::Parse([string]$versionNumber))
      if (-not $versionItem) {
        continue
      }

      if ($DryRun) {
        Write-Verbose "Would delete padded version $versionNumber for $($versionItem.Paths.FullPath) ($($language.Name))"
        continue
      }

      try {
        $versionItem.Versions.RemoveVersion()
        Write-Verbose "Deleted padded version $versionNumber for $($versionItem.Paths.FullPath) ($($language.Name))"
      } catch {
        Write-Warning "Failed to delete padded version $versionNumber for $($versionItem.Paths.FullPath) ($($language.Name)): $($_.Exception.Message)"
      }
    }
  }
}

function Ensure-NumberedVersion($item, [string]$langName, [int]$targetVersion, [bool]$exactMatchOnly = $false, [bool]$keepPaddedVersions = $false, [hashtable]$state = $null){
  if ($targetVersion -le 0) { $targetVersion = 1 }

  $lang = [Sitecore.Globalization.Language]::Parse($langName)
  $current = $db.GetItem($item.ID, $lang)
  $currentVersions = @(Get-SortedItemVersions $current)

  if ($DryRun) {
    $targetItem = $db.GetItem($item.ID, $lang, [Sitecore.Data.Version]::Parse($targetVersion))
    $matchingTarget = @(Get-SortedItemVersions $targetItem | Where-Object { [int]$_.Version.Number -eq $targetVersion } | Select-Object -First 1)
    if ($matchingTarget.Count -gt 0) {
      return $matchingTarget[0]
    }

    if ($exactMatchOnly) {
      Write-Warning "Exact target version $targetVersion not found for '$($item.Paths.FullPath)' in '$langName'; skipping."
      return $null
    }

    $currentVersion = if ($currentVersions.Count -gt 0) { [int]$currentVersions[-1].Version.Number } else { 0 }
    if ($currentVersion -gt $targetVersion) {
      Write-Warning "Target version $targetVersion is below the current latest version $currentVersion for '$($item.Paths.FullPath)' in '$langName'; skipping."
      return $null
    }

    Write-Verbose "Would ensure version $targetVersion in '$langName'; skipping field comparison because the target version does not exist in dry-run."
    return $null
  }

  if ($currentVersions.Count -lt 1) {
    if ($exactMatchOnly) {
      Write-Warning "Exact target version $targetVersion not found for '$($item.Paths.FullPath)' in '$langName'; skipping."
      return $null
    }

    $switch = New-Object Sitecore.Globalization.LanguageSwitcher $lang
    try {
      $base = $db.GetItem($item.ID)
      if (-not $base) {
        Write-Warning "Could not resolve '$($item.Paths.FullPath)' in '$langName' to create an initial version."
        return $null
      }
      $base = $base.Versions.AddVersion()
      if ($state) { Add-VersionLedgerEntry $state.PaddedVersions $langName ([int]$base.Version.Number) $keepPaddedVersions }
      $current = $db.GetItem($item.ID, $lang)
    } finally { $switch.Dispose() }
    $currentVersions = @(Get-SortedItemVersions $current)
  }

  $existingTarget = $db.GetItem($item.ID, $lang, [Sitecore.Data.Version]::Parse($targetVersion))
  $matchingExistingTarget = @(Get-SortedItemVersions $existingTarget | Where-Object { [int]$_.Version.Number -eq $targetVersion } | Select-Object -First 1)
  if ($matchingExistingTarget.Count -gt 0) {
    return $matchingExistingTarget[0]
  }

  if ($exactMatchOnly) {
    Write-Warning "Exact target version $targetVersion not found for '$($item.Paths.FullPath)' in '$langName'; skipping."
    return $null
  }

  if ($currentVersions.Count -lt 1) {
    return $null
  }

  $current = $currentVersions[-1]
  if ($current.Version.Number -gt $targetVersion) {
    Write-Warning "Target version $targetVersion is below the current latest version $($current.Version.Number) for '$($item.Paths.FullPath)' in '$langName'; skipping."
    return $null
  }

  while ($current.Version.Number -lt $targetVersion) {
    $switch = New-Object Sitecore.Globalization.LanguageSwitcher $lang
    try {
      $current = $current.Versions.AddVersion()
      if ($state) { Add-VersionLedgerEntry $state.PaddedVersions $langName ([int]$current.Version.Number) $keepPaddedVersions }
    } finally { $switch.Dispose() }
    Write-Verbose "Added version -> now $($current.Version.Number) in '$($lang.Name)'"
  }

  return $db.GetItem($item.ID, $lang, [Sitecore.Data.Version]::Parse($targetVersion))
}

function Resolve-FirstVersion($item, [string]$langName){
  if ([string]::IsNullOrWhiteSpace($langName)) { return $null }

  $lang = [Sitecore.Globalization.Language]::Parse($langName)
  $current = $db.GetItem($item.ID, $lang)
  $versions = @(Get-SortedItemVersions $current)
  if ($versions.Count -gt 0) {
    return $versions[0]
  }

  if ($DryRun) {
    Write-Verbose "Would create initial version in '$langName'; skipping field comparison because the target version does not exist in dry-run."
    return $null
  }

  $switch = New-Object Sitecore.Globalization.LanguageSwitcher $lang
  try {
    $base = $db.GetItem($item.ID)
    if (-not $base) {
      Write-Warning "Could not resolve '$($item.Paths.FullPath)' in '$langName' to create an initial version."
      return $null
    }
    $created = $base.Versions.AddVersion()
    Write-Verbose "Created initial version in '$langName'"
    return $created
  } finally { $switch.Dispose() }
}

function Remove-AllVersions($baseItem){
  foreach ($l in $baseItem.Languages) {
    $li = $db.GetItem($baseItem.ID, $l)
    if (-not $li) { continue }
    $count = $li.Versions.Count
    if ($DryRun) {
      Write-Verbose "DRYRUN Would remove $count version(s) in '$($l.Name)'"
      continue
    }
    foreach ($v in $li.Versions.GetVersions()) {
      $v.Versions.RemoveVersion()
    }
    Write-Verbose "Removed $count version(s) in '$($l.Name)'"
  }
}

function Get-MD5HexFromBytes([byte[]]$bytes) {
  $md5 = [System.Security.Cryptography.MD5]::Create()
  try { ($md5.ComputeHash($bytes) | ForEach-Object { $_.ToString("x2") }) -join "" }
  finally { $md5.Dispose() }
}

function Get-FieldBlobMD5($field) {
  try {
    $s = $field.GetBlobStream()
    if (-not $s) { return $null }
    try {
      $md5 = [System.Security.Cryptography.MD5]::Create()
      try { ($md5.ComputeHash($s) | ForEach-Object { $_.ToString("x2") }) -join "" }
      finally { $md5.Dispose() }
    } finally { $s.Dispose() }
  } catch { return $null }
}

function Get-Md5FromUrl([string]$url) {
  if (-not $url) { return $null }
  if ($url -match '(?i)[?&]md5=([0-9a-f]{32})') { return $Matches[1].ToLowerInvariant() }
  return $null
}

function Resolve-SourceBlobUrl([string]$value, [string]$sourceLanguage = $null, [string]$sourceVersion = $null) {
  if ([string]::IsNullOrWhiteSpace($value)) { return $null }
  $downloadHost = [string]$SourceDownloadHost
  if ([string]::IsNullOrWhiteSpace($downloadHost)) {
    throw "Source download host is not configured."
  }
  if ([string]::IsNullOrWhiteSpace([string]$SourceDatabase)) {
    throw "Source database is not configured."
  }

  $baseUri = [Uri]::new($downloadHost, [UriKind]::Absolute)
  $blobUri = [Uri]::new($value, [UriKind]::RelativeOrAbsolute)
  if ($blobUri.IsAbsoluteUri) {
    throw "Blob URL '$value' must be relative."
  }

  $relativeValue = [string]$blobUri.OriginalString
  $queryIndex = $relativeValue.IndexOf('?')
  $query = $null
  if ($queryIndex -ge 0) {
    $query = $relativeValue.Substring($queryIndex + 1)
    $relativeValue = $relativeValue.Substring(0, $queryIndex)
  }

  $relativeValue = $relativeValue.TrimStart('/')
  $basePath = [string]$baseUri.AbsolutePath
  if ([string]::IsNullOrWhiteSpace($basePath)) { $basePath = '/' }
  $combinedPath = if ($basePath.EndsWith('/')) { $basePath + $relativeValue } else { $basePath.TrimEnd('/') + '/' + $relativeValue }

  $md5 = $null
  if (-not [string]::IsNullOrWhiteSpace($query)) {
    foreach ($pair in $query.Split('&')) {
      if ($pair -match '^(?i)md5=([0-9a-f]{32})$') {
        $md5 = $Matches[1].ToLowerInvariant()
        break
      }
    }
  }

  $builder = New-Object System.UriBuilder($baseUri.Scheme, $baseUri.Host, $baseUri.Port)
  $builder.Path = $combinedPath
  $parts = New-Object System.Collections.Generic.List[string]
  $parts.Add("db=$([Uri]::EscapeDataString([string]$SourceDatabase))")

  if (-not [string]::IsNullOrWhiteSpace($sourceLanguage)) {
    $parts.Add("sc_lang=$([Uri]::EscapeDataString($sourceLanguage))")
  }

  if (-not [string]::IsNullOrWhiteSpace($sourceVersion)) {
    $parts.Add("vs=$([Uri]::EscapeDataString($sourceVersion))")
  }

  if (-not [string]::IsNullOrWhiteSpace($md5)) {
    $parts.Add("md5=$md5")
  }

  $generatedQuery = if ($parts.Count -gt 0) { ($parts -join '&') } else { '' }
  $builder.Query = $generatedQuery
  return $builder.Uri.AbsoluteUri
}

function Resolve-LatestVersion($item, [string]$langName){
  if ([string]::IsNullOrWhiteSpace($langName)) { return $null }

  $lang = [Sitecore.Globalization.Language]::Parse($langName)
  $current = $db.GetItem($item.ID, $lang)
  if (-not $current) { return $null }

  $versions = @(Get-SortedItemVersions $current)

  if ($versions.Count -gt 0) {
    return $versions[-1]
  }

  if ($DryRun) {
    Write-Verbose "Would create initial version in '$langName'; skipping field comparison because the target version does not exist in dry-run."
    return $null
  }

    return Ensure-LanguageVersion $item $langName
}

function Resolve-PublishedVersion($item, [string]$langName){
  if ([string]::IsNullOrWhiteSpace($langName)) { return $null }
  if ($DryRun) { Write-Verbose "Would resolve published version in '$langName'" ; return $db.GetItem($item.ID, [Sitecore.Globalization.Language]::Parse($langName)) }

  $lang = [Sitecore.Globalization.Language]::Parse($langName)
  $current = $db.GetItem($item.ID, $lang)
  if (-not $current) { return $null }

  try {
    $validVersion = $current.Publishing.GetValidVersion([DateTime]::UtcNow, $true)
    if ($validVersion) {
      return $validVersion
    }
  } catch {
    Write-Verbose "GetValidVersion(DateTime,bool) failed for '$($current.Paths.FullPath)' in '$lang': $($_.Exception.Message)"
  }
  Write-Warning "No published version found for '$($current.Paths.FullPath)' in '$lang'; skipping."
  return $null
}

function Resolve-TargetVersion($item, [string]$languageName, [string]$versionSelector, [bool]$exactMatchOnly = $false, [bool]$keepPaddedVersions = $false, [hashtable]$state = $null) {
  if ([string]::IsNullOrWhiteSpace($versionSelector)) { return $null }

  if ($versionSelector -ieq 'First') {
    return Resolve-FirstVersion $item $languageName
  }

  if ($versionSelector -ieq 'Latest') {
    return Resolve-LatestVersion $item $languageName
  }

  if ($versionSelector -ieq 'Published') {
    return Resolve-PublishedVersion $item $languageName
  }

  $parsedVersion = 0
  if (-not [int]::TryParse($versionSelector, [ref]$parsedVersion)) {
    Write-Warning "Unsupported target version selector '$versionSelector' on $($item.Paths.FullPath); skipping."
    return $null
  }

  $resolved = Ensure-NumberedVersion $item $languageName $parsedVersion $exactMatchOnly $keepPaddedVersions $state
  if ($resolved) {
    if ($state) { Add-VersionLedgerEntry $state.ExplicitTargets $languageName $parsedVersion $true }
  }

  return $resolved
}

function Download-Bytes([string]$url) {
  if (-not $url) { return $null }
  [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
  $tmp = [IO.Path]::GetTempFileName()
  try {
    Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $tmp | Out-Null
    [IO.File]::ReadAllBytes($tmp)
  } finally { if (Test-Path $tmp) { Remove-Item $tmp -Force } }
}

function Attach-MediaBytes($item, [byte[]]$bytes) {
  if (-not $bytes) { return $false }
  if ($DryRun) {
    Write-Host ("DRYRUN attach blob: {0} bytes" -f $bytes.Length) -ForegroundColor Green
    return $true
  }

  $ms = New-Object IO.MemoryStream (,$bytes)
  try {
    $mediaItem = New-Object Sitecore.Data.Items.MediaItem($item)
    $media     = [Sitecore.Resources.Media.MediaManager]::GetMedia($mediaItem)
    $media.SetStream($ms, "")
    Write-Verbose ("Blob updated ({0} bytes) for {1}" -f $bytes.Length, $item.Paths.FullPath)
    return $true
  }
  finally { $ms.Dispose() }
}

function Apply-XdtTransform([string]$baseXml, [string]$xdtXml) {
  $doc = New-Object Microsoft.Web.XmlTransform.XmlTransformableDocument
  $doc.PreserveWhitespace = $true
  $doc.LoadXml($baseXml)
  $xform = New-Object Microsoft.Web.XmlTransform.XmlTransformation($xdtXml, $false, $null)
  if (-not $xform.Apply($doc)) { throw "XDT Apply returned false." }
  return $doc.OuterXml
}

# -------------------- field writer (short-circuiting) --------------------
# Returns: integer count of fields actually changed (or would change in DryRun)
function Get-FieldMapScopeLabel([ValidateSet('Shared','Unversioned','Versioned')][string]$Scope, [string]$TargetLanguage = $null, [string]$TargetVersion = $null, [string]$SourceLanguage = $null, [string]$SourceVersion = $null) {
  if ($Scope -eq 'Shared') { return 'Shared' }
  if ($Scope -eq 'Unversioned') { return ("Unversioned lang={0}" -f $TargetLanguage) }

  $sourceText = ''
  if (-not [string]::IsNullOrWhiteSpace($SourceLanguage) -or -not [string]::IsNullOrWhiteSpace($SourceVersion)) {
    $sourceText = (" source={0}/{1}" -f $SourceLanguage, $SourceVersion)
  }
  return ("Versioned lang={0} target={1}{2}" -f $TargetLanguage, $TargetVersion, $sourceText)
}

function Apply-FieldMap($item, $map, [ValidateSet('Shared','Unversioned','Versioned')][string]$Scope = 'Shared', [string]$SourceLanguage = $null, [string]$SourceVersion = $null){
  if (-not $map) { return 0 }
  if (-not $item) {
    Write-Warning ("Apply-FieldMap: target item was not resolved for scope={0}, sourceLang={1}, sourceVer={2}; skipping map." -f $Scope, $SourceLanguage, $SourceVersion)
    return 0
  }
  if (-not $item.Fields) {
    Write-Warning ("Apply-FieldMap: target item '{0}' has no field collection for scope={1}, lang={2}, ver={3}; skipping map." -f $item.Paths.FullPath, $Scope, $item.Language, $item.Version)
    return 0
  }

  # Use a hashtable; keeps it simple and correct
  $toSet   = @{}
  $toReset = New-Object System.Collections.Generic.List[string]
  $changed = 0

  if ($Scope -eq 'Versioned') {
    $srcLangProp = $map.PSObject.Properties['__SrcLang']
    if ($srcLangProp -and -not [string]::IsNullOrWhiteSpace([string]$srcLangProp.Value)) {
      $SourceLanguage = [string]$srcLangProp.Value
    }

    $srcVerProp = $map.PSObject.Properties['__SrcVer']
    if ($srcVerProp -and -not [string]::IsNullOrWhiteSpace([string]$srcVerProp.Value)) {
      $SourceVersion = [string]$srcVerProp.Value
    }
  }

  $targetLanguage = if ($item -and $item.Language) { [string]$item.Language } else { $SourceLanguage }
  $targetVersion = if ($item -and $item.Version) { [string]$item.Version } else { $SourceVersion }
  $scopeLabel = Get-FieldMapScopeLabel $Scope $targetLanguage $targetVersion $SourceLanguage $SourceVersion

  foreach ($p in $map.PSObject.Properties) {
    $name = [string]$p.Name
    $val  = $p.Value
    if ($name -ieq '__SrcLang' -or $name -ieq '__SrcVer' -or $name -ieq '__TargetExactMatchOnly' -or $name -ieq '__KeepPaddedVersions') { continue }
    $fld  = $item.Fields[$name]
    if (-not $fld) { Write-Warning "[$($item.Paths.FullPath)] missing field '$name' (skipping)"; continue }

    # -------- Layout XDT sentinel --------
    $writingShared = ($fld.ID -eq [Sitecore.FieldIDs]::LayoutField)
    $writingFinal  = ($fld.ID -eq [Sitecore.FieldIDs]::FinalLayoutField)

    if (($writingShared -or $writingFinal) -and ($val -is [string]) -and $val.StartsWith($XDT_SENTINEL)) {
      $scope = if ($writingFinal) { 'Final' } else { 'Shared' }
      $xdt   = $val.Substring($XDT_SENTINEL.Length)

      $base = [string]$fld.Value
      if (-not $base) { $base = '<r/>' }  # layout root is <r>

      if ($DryRun) {
        try { [void](Apply-XdtTransform $base $xdt); Write-Host ("DRYRUN XDT[{0}]: would apply to {1} (lang={2}, ver={3})" -f $scope, $name, $item.Language, $item.Version) -ForegroundColor Green }
        catch { Write-Warning "XDT DryRun failed for '$name' $($_.Exception.Message)" }
      } else {
        try {
          $out = Apply-XdtTransform $base $xdt
          [void]$item.Editing.BeginEdit()
          $editSucceeded = $false
          try {
            $fld.Value = $out
            $editSucceeded = $true
          } finally {
            if ($editSucceeded) {
              [void]$item.Editing.EndEdit($false, $SilentEdits)
            } else {
              [void]$item.Editing.CancelEdit()
            }
          }
          $changed++
          Write-Verbose ("FieldMap[{0}]: XDT {1} applied to '{2}'." -f $scopeLabel, $scope, $name)
        } catch { Write-Warning "XDT failed for '$name' $($_.Exception.Message)" }
      }
      continue
    }
    # -------------------------------------------------------

    # ---- BLOB SPECIAL-CASE ----
    $fldIsBlob = $false
    try { $fldIsBlob = $fld.IsBlobField } catch { $fldIsBlob = $false }

    if ($fldIsBlob) {
      if ($Scope -eq 'Unversioned') {
        Write-Warning "Blob field '$name' on $($item.Paths.FullPath) is not supported in unversioned field maps; skipping."
        continue
      }

      if ($val -is [string] -and $val -ceq $RESET_SENTINEL) {
        if ($fld.HasValue) { $toReset.Add($name) }
        continue
      }

      if ($val -is [string]) {
        $expected = if ($ForceBlobUpdate) { $null } else { Get-Md5FromUrl $val }
        if ($expected) {
          $existing = Get-FieldBlobMD5 $fld
          if ($existing -and ($expected -eq $existing)) {
            Write-Verbose ("FieldMap[{0}]: Blob unchanged for '{1}' (md5 match)." -f $scopeLabel, $name)
            continue
          }
        } elseif ($ForceBlobUpdate) {
          Write-Verbose ("FieldMap[{0}]: Blob MD5 check skipped for '{1}'; forcing blob update." -f $scopeLabel, $name)
        }

        $sourceUrl = Resolve-SourceBlobUrl $val $SourceLanguage $SourceVersion
        if (-not $sourceUrl) {
          Write-Warning "Blob field '$name' on $($item.Paths.FullPath) could not be resolved from '$val'."
          continue
        }

        if ($DryRun) {
          Write-Host "DRYRUN Blob: would download and attach '$name' from $sourceUrl" -ForegroundColor Green
          [void]$changed++
          continue
        }

        $bytes = Download-Bytes $sourceUrl
        if ($bytes) {
          if (Attach-MediaBytes $item $bytes) {
            [void]$changed++
          }
        } else {
          Write-Warning "Blob URL unreadable for $($item.Paths.FullPath): $sourceUrl"
        }
        continue
      } else {
        Write-Warning "Blob field '$name' expects a relative URL or '[[Reset]]'; got '$val'"
        continue
      }
    }

    # ---- Non-blob ----
    if ($val -is [string] -and $val -ceq $RESET_SENTINEL) {
      if ($fld.HasValue) { $toReset.Add($name) }   # sentinel-only reset
    }
    else {
      $new = [string]$val
      $cur = [string]$item[$name]
      if ($cur -ne $new) { $toSet[$name] = $new }
    }
  }

  # Short-circuit if nothing would change
  if (($toReset.Count -eq 0) -and ($toSet.Keys.Count -eq 0) -and ($changed -eq 0)) {
    Write-Verbose ("FieldMap[{0}]: no changes for {1}." -f $scopeLabel, $item.Paths.FullPath)
    return 0
  }

  if ($DryRun) {
    if ($toReset.Count -gt 0) { Write-Host ("DRYRUN FieldMap[{0}]: would reset {1}" -f $scopeLabel, ($toReset -join ', ')) -ForegroundColor Green }
    if ($toSet.Keys.Count -gt 0) { Write-Host ("DRYRUN FieldMap[{0}]: would set {1}" -f $scopeLabel, ($toSet.Keys -join ', ')) -ForegroundColor Green }
    return ($changed + $toReset.Count + $toSet.Keys.Count)
  }

  if (($toReset.Count -gt 0) -or ($toSet.Keys.Count -gt 0)) {
    [void]$item.Editing.BeginEdit()
    $editSucceeded = $false
    try {
      foreach ($n in $toReset) { [void]$item.Fields[$n].Reset() }
      foreach ($k in $toSet.Keys) { $item[$k] = $toSet[$k] }
      $editSucceeded = $true
    } finally {
      if ($editSucceeded) {
        [void]$item.Editing.EndEdit($false, $SilentEdits)
      } else {
        [void]$item.Editing.CancelEdit()
      }
    }
    $changed += $toReset.Count + $toSet.Keys.Count
  }

  Write-Verbose ("FieldMap[{0}]: changed {1} field(s), reset {2} field(s) for {3}." -f $scopeLabel, $changed, $toReset.Count, $item.Paths.FullPath)
  return $changed
}

# -------------------- instruction handlers (Action switch) --------------------
function Handle-CreateItem($cmd) {
  $existing = Resolve-Item ([string]$cmd.ItemId)
  if ($existing) { Write-Verbose "CreateItem: already exists $($existing.Paths.FullPath) — noop."; return $existing }

  # Enforce that ItemId must be a GUID for creation
  if (-not [Sitecore.Data.ID]::IsID([string]$cmd.ItemId)) {
    Write-Warning "CreateItem: ItemId must be a GUID when creating. Provided: '$($cmd.ItemId)'. Skipping."
    return $null
  }

  $parent = Resolve-Item ([string]$cmd.Parent)
  if (-not $parent) { Write-Warning "CreateItem: Parent '$($cmd.Parent)' not found."; return $null }

  $tmpl = Resolve-TemplateItem ([string]$cmd.TemplateId)
  if (-not $tmpl) { Write-Warning "CreateItem: Template '$($cmd.TemplateId)' not found."; return $null }

  if ($DryRun) { Write-Host "DRYRUN Create '$($cmd.Name)' under $($parent.Paths.FullPath) (Tpl=$($tmpl.ID), Id=$($cmd.ItemId))" -ForegroundColor Green; return $null }

  $newId = New-Object Sitecore.Data.ID ($cmd.ItemId)
  $newItem = [Sitecore.Data.Managers.ItemManager]::CreateItem([string]$cmd.Name, $parent, $tmpl.ID, $newId)
  Write-Verbose "Created item $($newItem.Paths.FullPath)"
  return $newItem
}

function Handle-ChangeTemplate($cmd) {
  $item = Resolve-Item ([string]$cmd.ItemId)
  if (-not $item) { Write-Warning "ChangeTemplate: item '$($cmd.ItemId)' not found."; return $null }
  $tmpl = Resolve-TemplateItem ([string]$cmd.TemplateId)
  if (-not $tmpl) { Write-Warning "ChangeTemplate: template '$($cmd.TemplateId)' not found."; return $item }
  if ($item.TemplateID -eq $tmpl.ID) { Write-Verbose "ChangeTemplate: already '$($tmpl.ID)' — noop."; return $item }

  if ($DryRun) { Write-Host "DRYRUN Change template on $($item.Paths.FullPath) -> $($tmpl.Paths.FullPath)" -ForegroundColor Green; return $item }
  $item.ChangeTemplate($tmpl) | Out-Null
  Write-Verbose "Template changed to $($tmpl.ID)"
  return $db.GetItem($item.ID)
}

function Handle-DeleteItem($cmd) {
  $item = Resolve-Item ([string]$cmd.ItemId)
  if (-not $item) { Write-Warning "DeleteItem: item '$($cmd.ItemId)' not found."; return $null }

  if ($DryRun) { Write-Host "DRYRUN Permanently delete '$($item.Paths.FullPath)'" -ForegroundColor Yellow; return $null }
  $path = $item.Paths.FullPath
  $item.Delete()
  Write-Verbose "Permanently deleted $path"
  return $null
}

function Handle-ResetVersions($cmd) {
  $item = Resolve-Item ([string]$cmd.ItemId)
  if (-not $item) { Write-Warning "ResetVersions: item '$($cmd.ItemId)' not found."; return $null }
  Remove-AllVersions $item
  return $item
}

function Handle-RenameItem($cmd) {
  $item = Resolve-Item ([string]$cmd.ItemId)
  if (-not $item) { Write-Warning "RenameItem: item '$($cmd.ItemId)' not found."; return $null }
  if ([string]::IsNullOrWhiteSpace($cmd.Name) -or $item.Name -ieq $cmd.Name) { Write-Verbose "RenameItem: already '$($item.Name)' — noop."; return $item }
  $unique = Resolve-UniqueName $item.Parent ([string]$cmd.Name) $item.ID
  if ($DryRun) { Write-Host "DRYRUN Rename '$($item.Name)' -> '$unique'" -ForegroundColor Green; return $item }
  [void]$item.Editing.BeginEdit()
  $editSucceeded = $false
  try {
    $item.Name = $unique
    $editSucceeded = $true
  } finally {
    if ($editSucceeded) {
      [void]$item.Editing.EndEdit($false, $SilentEdits)
    } else {
      [void]$item.Editing.CancelEdit()
    }
  }
  return $db.GetItem($item.ID)
}

function Handle-MoveItem($cmd) {
  $item = Resolve-Item ([string]$cmd.ItemId)
  if (-not $item) { Write-Warning "MoveItem: item '$($cmd.ItemId)' not found."; return $null }
  $targetParent = Resolve-Item ([string]$cmd.Parent)
  if (-not $targetParent) { Write-Warning "MoveItem: target parent '$($cmd.Parent)' not found."; return $item }
  if ($item.ParentID -eq $targetParent.ID) { Write-Verbose "MoveItem: already under '$($targetParent.Paths.FullPath)' — noop."; return $item }
  if ($DryRun) { Write-Host "DRYRUN Move $($item.Paths.FullPath) -> $($targetParent.Paths.FullPath)" -ForegroundColor Green; return $item }
  [Sitecore.Data.Managers.ItemManager]::MoveItem($item, $targetParent) | Out-Null
  return $db.GetItem($item.ID)
}

function Handle-UpdateFields($cmd) {
  $item = Resolve-Item ([string]$cmd.ItemId)
  if (-not $item) { Write-Warning "UpdateFields: item '$($cmd.ItemId)' not found."; return 0 }

  $applied = 0
  $fields = $cmd.Fields
  $state = New-VersionCleanupState

  try {
    if ($fields -and $fields.PSObject.Properties.Name -contains 'Shared' -and $fields.Shared) {
      $applied += Apply-FieldMap $item $fields.Shared 'Shared'
    }
    if ($fields -and $fields.PSObject.Properties.Name -contains 'Unversioned' -and $fields.Unversioned) {
      foreach ($lp in $fields.Unversioned.PSObject.Properties) {
        $li = Ensure-LanguageVersion $item $lp.Name
        $applied += Apply-FieldMap $li $lp.Value 'Unversioned'
      }
    }
    if ($fields -and $fields.PSObject.Properties.Name -contains 'Versioned' -and $fields.Versioned) {
      foreach ($lp in $fields.Versioned.PSObject.Properties) {
        foreach ($vp in $lp.Value.PSObject.Properties) {
          $versionName = [string]$vp.Name
          $versionMap = $vp.Value
          $exactMatchOnly = $false
          $exactProp = $versionMap.PSObject.Properties['__TargetExactMatchOnly']
          if ($exactProp -and -not [string]::IsNullOrWhiteSpace([string]$exactProp.Value)) {
            [void][bool]::TryParse(([string]$exactProp.Value).Trim(), [ref]$exactMatchOnly)
          }

          $keepPaddedVersions = $false
          $keepProp = $versionMap.PSObject.Properties['__KeepPaddedVersions']
          if ($keepProp -and -not [string]::IsNullOrWhiteSpace([string]$keepProp.Value)) {
            [void][bool]::TryParse(([string]$keepProp.Value).Trim(), [ref]$keepPaddedVersions)
          }

          $vi = Resolve-TargetVersion $item ([string]$lp.Name) $versionName $exactMatchOnly $keepPaddedVersions $state
          if (-not $vi) { continue }
          $applied += Apply-FieldMap $vi $versionMap 'Versioned' ([string]$lp.Name) $versionName
        }
      }
    }

    if ($applied -gt 0) {
      Write-Verbose ("UpdateFields: applied {0} field change(s) across shared/unversioned/versioned maps to {1}" -f $applied, $item.Paths.FullPath)
    } else {
      Write-Verbose ("UpdateFields: no field changes across shared/unversioned/versioned maps for {0}" -f $item.Paths.FullPath)
    }
    return $applied
  }
  finally {
    Remove-PaddedVersionsForInstruction $item $state
  }
}

# -------------------- dispatcher --------------------
function Dispatch-Instruction($cmd) {
  $action = [string]$cmd.Action
  switch -Exact ($action) {
    'CreateItem'     { return Handle-CreateItem     $cmd }
    'ChangeTemplate' { return Handle-ChangeTemplate $cmd }
    'DeleteItem'     { return Handle-DeleteItem     $cmd }
    'ResetVersions'  { return Handle-ResetVersions  $cmd }
    'RenameItem'     { return Handle-RenameItem     $cmd }
    'MoveItem'       { return Handle-MoveItem       $cmd }
    'UpdateFields'   { return Handle-UpdateFields   $cmd }
    default          { Write-Warning "Unknown Action '$action'"; return $null }
  }
}

# -------------------- run --------------------
$processed = 0
$failed = 0
$failures = New-Object System.Collections.Generic.List[string]
foreach ($cmd in (Read-Commands -Url $Url -Path $Path -Embedded $EMBEDDED_JSON)) {
  try {
    Dispatch-Instruction $cmd | Out-Null
    $processed++
    if (($processed % 100) -eq 0) { Write-Host "… Processed $processed items" -ForegroundColor Cyan }
  }
  catch {
    $failed++
    $action = [string]$cmd.Action
    $itemId = [string]$cmd.ItemId
    $message = $_.Exception.Message
    $detail = "Instruction failed (Action=$action, ItemId=$itemId): $message"
    $failures.Add($detail) | Out-Null
    Write-Warning $detail
    if ($_.ScriptStackTrace) {
      Write-Warning "Stack: $($_.ScriptStackTrace)"
    }
  }
}

if ($failed -gt 0) {
  Write-Warning "Completed with $failed failed instruction(s)."
  foreach ($failure in $failures) {
    Write-Warning " - $failure"
  }
}

Write-Host "✅ Done. Processed $processed instruction(s); Failed $failed instruction(s)." -ForegroundColor Cyan

# Dispose contexts
if ($bulk) { $bulk.Dispose(); $null = $bulk }
if ($sec)  { $sec.Dispose();  $null = $sec }
