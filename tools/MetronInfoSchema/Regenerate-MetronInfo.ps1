param(
    [string]$OutFile = (Join-Path $PSScriptRoot '..\..\src\Paperbunkr.Engine\MetronInfo.cs')
)

$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$schemaCommit = 'bf34c4c6f74b1ee98d2cc0e44f1b8c1bf7522292'
$schemaUrl = "https://raw.githubusercontent.com/Metron-Project/metroninfo/$schemaCommit/schema/v1.0/MetronInfo.xsd"
$schemaSha256 = '4D736ACCF6B5C65B442FC7D2034EFF25F4F06F98C57584BC92A1E805469691CF'
$generatorVersion = '2.1.1167'
$xsNs = 'http://www.w3.org/2001/XMLSchema'

$work = Join-Path ([IO.Path]::GetTempPath()) ('metroninfo-gen-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
try {
    $xsd = Join-Path $work 'MetronInfo.xsd'
    Invoke-WebRequest -Uri $schemaUrl -OutFile $xsd -UseBasicParsing
    $hash = (Get-FileHash -Path $xsd -Algorithm SHA256).Hash
    if ($hash -ne $schemaSha256) { throw "MetronInfo.xsd at $schemaCommit hashed to $hash, expected $schemaSha256" }

    $doc = New-Object System.Xml.XmlDocument
    $doc.PreserveWhitespace = $true
    $doc.Load($xsd)
    $ns = New-Object System.Xml.XmlNamespaceManager($doc.NameTable)
    $ns.AddNamespace('xs', $xsNs)

    $asserts = @($doc.SelectNodes('//xs:assert', $ns))
    if ($asserts.Count -ne 2) { throw "Expected 2 xs:assert elements, found $($asserts.Count)" }
    foreach ($node in $asserts) { [void]$node.ParentNode.RemoveChild($node) }

    foreach ($name in 'ISBN', 'UPC') {
        $element = $doc.SelectSingleNode("//xs:complexType[@name='gtinType']//xs:element[@name='$name']", $ns)
        if ($null -eq $element) { throw "gtinType/$name not found" }
        if ($element.HasAttribute('type')) { throw "gtinType/$name is already typed; review the schema change" }
        $element.SetAttribute('type', 'xs:string')
    }
    $doc.Save($xsd)

    $toolPath = Join-Path $work 'tool'
    dotnet tool install dotnet-xscgen --version $generatorVersion --tool-path $toolPath | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "dotnet-xscgen $generatorVersion install failed" }

    $genDir = Join-Path $work 'gen'
    Push-Location $work
    try {
        & (Join-Path $toolPath 'xscgen.exe') -n cYo.Projects.ComicRack.Engine -i i --tns T:MetroninfoType=MetronInfo --cc- -o $genDir .\MetronInfo.xsd
        if ($LASTEXITCODE -ne 0) { throw "xscgen failed with exit code $LASTEXITCODE" }
    }
    finally { Pop-Location }

    $generated = @(Get-ChildItem -Path $genDir -Filter *.cs)
    if ($generated.Count -ne 1) { throw "Expected one generated file, found $($generated.Count)" }

    $list = Join-Path $work 'strip-list.txt'
    Set-Content -Path $list -Value $generated[0].FullName -Encoding ascii
    dotnet run --project (Join-Path $repoRoot 'tools\CommentStrip\CommentStrip.csproj') -c Release -- $list | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "CommentStrip failed with exit code $LASTEXITCODE" }

    Copy-Item -Path $generated[0].FullName -Destination $OutFile -Force
    Write-Host "Wrote $((Resolve-Path $OutFile).Path)"
}
finally {
    Remove-Item -Recurse -Force -Path $work -ErrorAction SilentlyContinue
}
