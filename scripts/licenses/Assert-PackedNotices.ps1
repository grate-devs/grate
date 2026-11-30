param(
    [Parameter(Mandatory)] [string]$PackagePath,
    [Parameter(Mandatory)] [string]$PackItemsJson
)

$ErrorActionPreference = 'Stop'
$items = (ConvertFrom-Json -InputObject $PackItemsJson -AsHashtable).Items.None
$noticeName = 'THIRD-PARTY-NOTICES.txt'
$source = @($items | Where-Object {
    $_.Pack -eq 'true' -and [string]$_['PackagePath'] -ceq '' -and (Split-Path -Leaf $_.FullPath) -ceq $noticeName
})
if ($source.Count -ne 1) {
    throw "$PackagePath pack must select exactly one root notice source. Found $($source.Count)."
}
$expectedHash = (Get-FileHash -LiteralPath $source[0].FullPath -Algorithm SHA256).Hash

$archive = [IO.Compression.ZipFile]::OpenRead($PackagePath)
try {
    $entries = @($archive.Entries | Where-Object FullName -CEQ $noticeName)
    if ($entries.Count -ne 1) {
        throw "$PackagePath must contain exactly one root notice. Found $($entries.Count)."
    }

    $stream = $entries[0].Open()
    try {
        $actualHash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream))
    }
    finally {
        $stream.Dispose()
    }
    if ($actualHash -cne $expectedHash) {
        throw "$PackagePath packaged different notices from its own restore."
    }
}
finally {
    $archive.Dispose()
}
