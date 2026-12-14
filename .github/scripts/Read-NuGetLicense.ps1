# Input is a single NuGet manifest on stdin. Never resolve a DTD or external resource.
$ErrorActionPreference = 'Stop'
$settings = [System.Xml.XmlReaderSettings]::new()
$settings.DtdProcessing = [System.Xml.DtdProcessing]::Prohibit
$settings.XmlResolver = $null
$settings.MaxCharactersInDocument = 1MB

$reader = [System.Xml.XmlReader]::Create([Console]::OpenStandardInput(), $settings)
try {
    $document = [System.Xml.Linq.XDocument]::Load($reader)
    $ns = $document.Root.Name.Namespace
    $sections = @($document.Root.Elements($ns + 'metadata'))
    if ($document.Root.Name.LocalName -cne 'package' -or $sections.Count -ne 1) {
        throw 'Invalid package metadata'
    }
    $metadata = $sections[0]
    $licenses = @($metadata.Elements($ns + 'license'))
    if ($licenses.Count -eq 1 -and !$licenses[0].HasElements -and $licenses[0].Attribute('type').Value -ceq 'expression') {
        $licenses[0].Value
    }
}
finally {
    $reader.Dispose()
}
