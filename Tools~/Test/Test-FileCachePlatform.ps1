#Requires -Version 7.4
param([string]$AssemblyPath = (Join-Path $PSScriptRoot '../Common/Common/bin/Release/AIO.Common.dll'))
$ErrorActionPreference = 'Stop'
Add-Type -LiteralPath (Resolve-Path -LiteralPath $AssemblyPath).Path

function Wait-ForCache([scriptblock]$Condition, [string]$Step) {
    $timer = [Diagnostics.Stopwatch]::StartNew()
    while (-not (& $Condition)) {
        if ($timer.Elapsed.TotalSeconds -ge 8) { throw "Timed out waiting for $Step" }
        Start-Sleep -Milliseconds 20
    }
}

function Has-Content([string]$Key, [string]$Expected) {
    $entry = $cache.Get($Key)
    return $entry.Item1 -and [Text.Encoding]::UTF8.GetString($entry.Item2) -ceq $Expected
}

# Inspect the descriptor held by this FileStream while the stream remains open.
function Get-DescriptorPath([IO.FileStream]$Stream) {
    $fd = $Stream.SafeFileHandle.DangerousGetHandle().ToInt32()
    if ($IsLinux) {
        return [IO.File]::ResolveLinkTarget("/proc/self/fd/$fd", $false).FullName
    }
    $fields = & /usr/sbin/lsof -a -p $PID -d $fd -Fn
    $names = @($fields | Where-Object { $_.StartsWith('n/') })
    if ($LASTEXITCODE -ne 0 -or $names.Count -ne 1) { throw "Cannot resolve open file descriptor $fd" }
    return $names[0].Substring(1)
}

$root = [IO.Directory]::CreateTempSubdirectory('aio-cache-').FullName
$node = Join-Path $root 'item'
$moved = Join-Path $root 'moved'
$child = Join-Path $node 'part'
$alias = Join-Path $root 'alias'
$cache = $null
try {
    if ($IsLinux -or $IsMacOS) {
        & python3 (Join-Path $PSScriptRoot 'Test-OpenedFilePath.py')
        if ($LASTEXITCODE -ne 0) { throw 'Native file descriptor path probe failed' }
    }
    [IO.File]::WriteAllText($node, 'old')
    $stream = [IO.File]::Open($node, 'Open', 'Read', [IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete)
    try {
        if ($IsLinux -or $IsMacOS) { $original = Get-DescriptorPath $stream }
        [IO.File]::Move($node, $moved)
        [IO.File]::WriteAllText($node, 'new')
        if ($IsLinux -or $IsMacOS) {
            $second = [IO.File]::OpenRead($node)
            try {
                $expected = Join-Path ([IO.Path]::GetDirectoryName($original)) 'moved'
                if ((Get-DescriptorPath $stream) -cne $expected -or (Get-DescriptorPath $second) -cne $original) {
                    throw 'Renamed and replacement FileStream descriptors did not resolve independently'
                }
            } finally { $second.Dispose() }
        }
        if ($stream.ReadByte() -ne [byte][char]'o') { throw 'Opened handle changed after path replacement' }
    } finally { $stream.Dispose() }

    $cache = [AIO.FileCache]::new()
    if (-not $cache.InsertPath($root) -or -not (Has-Content '/item' 'new') -or -not (Has-Content '/moved' 'old')) {
        throw 'Initial cache did not distinguish the two files'
    }
    [IO.File]::Delete($node)
    [void][IO.Directory]::CreateDirectory($node)
    $locked = [IO.File]::Open($child, 'CreateNew', 'Write', 'None')
    try {
        $locked.WriteByte([byte][char]'x')
        $locked.Flush()
        if (-not $cache.InsertPath($root)) { throw 'Locked-file rescan failed' }
        Wait-ForCache { -not $cache.Get('/item').Item1 } 'directory replacement'
        if ($cache.Get('/item/part').Item1) { throw 'Locked content was published' }
    } finally { $locked.Dispose() }
    Wait-ForCache { Has-Content '/item/part' 'x' } 'content after unlock'

    if ($IsWindows) {
        New-Item -ItemType Junction -Path $alias -Target $node | Out-Null
    } else {
        [void][IO.Directory]::CreateSymbolicLink($alias, $node)
    }
    if (-not $cache.InsertPath($root)) { throw 'Rescan failed' }
    if ($cache.Get('/alias/part').Item1 -or -not (Has-Content '/item/part' 'x')) {
        throw 'Rescan did not preserve the direct file and exclude the directory alias'
    }
    Write-Output "Passed file cache checks on $([Runtime.InteropServices.RuntimeInformation]::OSDescription)"
} finally {
    if ($null -ne $cache) { $cache.Dispose() }
    if ([IO.Directory]::Exists($alias)) { [IO.Directory]::Delete($alias) }
    if ([IO.Directory]::Exists($node)) {
        [IO.File]::Delete($child)
        [IO.Directory]::Delete($node)
    } else { [IO.File]::Delete($node) }
    [IO.File]::Delete($moved)
    [IO.Directory]::Delete($root)
}
