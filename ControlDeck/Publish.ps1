# Publish the committed source on this PC. GitHub builds and verifies the Windows release.
$ErrorActionPreference='Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    if((git branch --show-current) -ne 'main'){throw 'Publish from the main branch.'}
    git diff --quiet HEAD
    if($LASTEXITCODE -ne 0){throw 'Commit the tracked source changes you want to publish first.'}
    git fetch --tags origin main
    if($LASTEXITCODE -ne 0){throw 'Could not fetch the current main branch and release tags.'}
    git rebase FETCH_HEAD
    if($LASTEXITCODE -ne 0){throw 'Resolve the rebase against the remote changes before publishing.'}
    python (Join-Path $PSScriptRoot 'source_guard.py')
    if($LASTEXITCODE -ne 0){throw 'The source audit failed.'}
    $last=git tag --list 'v*' --sort=-v:refname --merged HEAD | Where-Object {$_ -match '^v\d+\.\d+\.\d+$'} | Select-Object -First 1
    $version=if($last){[version]$last.Substring(1)}else{[version]'0.0.0'}
    if($last -and (git rev-list -1 $last) -eq (git rev-parse HEAD)){Write-Output "This commit is already tagged $last.";return}
    $tag='v{0}.{1}.{2}' -f $version.Major,$version.Minor,($version.Build+1)
    git push --atomic origin 'HEAD:refs/heads/main' "HEAD:refs/tags/$tag"
    if($LASTEXITCODE -ne 0){throw 'Publication was rejected. Fetch and retry if another PC published first.'}
    git fetch origin tag $tag
    if($LASTEXITCODE -ne 0){throw "Published $tag. Refresh the local tag with git fetch --tags origin."}
    Write-Output "Submitted $tag. GitHub publishes the download after the Windows checks pass."
} finally {Pop-Location}
