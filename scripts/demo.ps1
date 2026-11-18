$ErrorActionPreference = 'Stop'
$uri = 'http://127.0.0.1:5080/impact'

$mixed = Invoke-RestMethod -Method Post -Uri $uri `
    -ContentType 'application/json' `
    -Body '{"changedFiles":["src/Payments/PaymentClient.cs","docs/notes.md"]}'

$gateway = @($mixed.impacts | Where-Object { $_.service -ceq 'Gateway' })
$otherFiles = @($mixed.impacts | Where-Object {
    $_.file -cne 'src/Payments/PaymentClient.cs'
})

if ($mixed.impacts.Count -ne 3 -or
    $otherFiles.Count -ne 0 -or
    $gateway.Count -ne 1 -or
    ($gateway[0].dependencyPath -join ' -> ') -cne 'Gateway -> Orders -> Payments' -or
    $gateway[0].test -cne 'GatewayRoutesTests' -or
    $mixed.unmatchedFiles.Count -ne 1 -or
    $mixed.unmatchedFiles[0] -cne 'docs/notes.md') {
    throw 'Mixed request did not return the expected impacts and unmatched file.'
}

$unknown = Invoke-RestMethod -Method Post -Uri $uri `
    -ContentType 'application/json' `
    -Body '{"changedFiles":["docs/notes.md"]}'

if ($unknown.impacts.Count -ne 0 -or
    $unknown.unmatchedFiles.Count -ne 1 -or
    $unknown.unmatchedFiles[0] -cne 'docs/notes.md') {
    throw 'Unknown-only request did not return the expected result.'
}

$mixed.impacts |
    Select-Object service, hops, test, @{
        Name = 'dependencyPath'
        Expression = { $_.dependencyPath -join ' -> ' }
    } |
    Format-Table -AutoSize

Write-Host "Unmatched file: $($mixed.unmatchedFiles[0])"
Write-Host 'PASS: mixed and unknown-only requests.'