$ErrorActionPreference = 'Stop'
$sha = (Get-Content -LiteralPath "$PSScriptRoot/smoke-engine.version" -Raw).Trim()
if ($sha -cnotmatch '^[0-9a-f]{40}$') { throw 'Invalid engine SHA' }
$root = [IO.Path]::GetFullPath("$PSScriptRoot/../../smoke-engine")
if (Test-Path -LiteralPath $root) {
    $head = git -C $root rev-parse HEAD
    if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath "$root/src/Smoke/Smoke.csproj")) {
        throw "Expected a Smoke checkout at $root. Set SmokeEngineRoot for a custom build."
    }
    if ($head -ne $sha) { Write-Warning "Found $head, expected $sha" }
    Write-Host "Using existing checkout at $root unchanged. Check git status for local edits."
    return
}

New-Item -ItemType Directory -Path $root | Out-Null
git init --quiet $root
if ($LASTEXITCODE) { throw 'Cannot initialize checkout' }
git -C $root remote add origin https://github.com/calango-labs/smoke-engine.git
if ($LASTEXITCODE) { throw 'Cannot configure engine remote' }
git -C $root fetch --depth=1 origin $sha
if ($LASTEXITCODE) { throw "Cannot fetch $sha" }
git -C $root checkout --detach $sha
if ($LASTEXITCODE) { throw "Cannot check out $sha" }
