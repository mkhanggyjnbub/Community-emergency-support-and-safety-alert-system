param(
    [string]$OutputDrawio = (Join-Path $PSScriptRoot "View_Map_Sequence_Diagram.corrected.drawio")
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Xml.Linq

function New-EmbeddedSvgGraphModel {
    param(
        [Parameter(Mandatory)] [string]$SvgPath,
        [Parameter(Mandatory)] [string]$PlantUmlPath,
        [Parameter(Mandatory)] [string]$IdPrefix
    )

    $svg = [System.IO.File]::ReadAllText($SvgPath, [System.Text.Encoding]::UTF8)
    $plantUml = [System.IO.File]::ReadAllText($PlantUmlPath, [System.Text.Encoding]::UTF8)
    $widthMatch = [regex]::Match($svg, 'width="(?<width>\d+)px"')
    $heightMatch = [regex]::Match($svg, 'height="(?<height>\d+)px"')
    if (-not $widthMatch.Success -or -not $heightMatch.Success) {
        throw "Could not determine SVG dimensions for $SvgPath."
    }

    $width = [int]$widthMatch.Groups['width'].Value
    $height = [int]$heightMatch.Groups['height'].Value
    $encodedSvg = [Convert]::ToBase64String([System.Text.Encoding]::UTF8.GetBytes($svg))
    $plantUmlData = @{ data = $plantUml; config = $null } | ConvertTo-Json -Compress

    $model = [System.Xml.Linq.XElement]::new([System.Xml.Linq.XName]::Get('mxGraphModel'))
    $model.SetAttributeValue('grid', '0')
    $model.SetAttributeValue('page', '0')
    $model.SetAttributeValue('gridSize', '10')
    $model.SetAttributeValue('guides', '1')
    $model.SetAttributeValue('tooltips', '1')
    $model.SetAttributeValue('connect', '1')
    $model.SetAttributeValue('arrows', '1')
    $model.SetAttributeValue('fold', '1')
    $model.SetAttributeValue('pageScale', '1')
    $model.SetAttributeValue('pageWidth', [string]($width + 40))
    $model.SetAttributeValue('pageHeight', [string]($height + 40))
    $model.SetAttributeValue('math', '0')
    $model.SetAttributeValue('shadow', '0')

    $root = [System.Xml.Linq.XElement]::new([System.Xml.Linq.XName]::Get('root'))
    $rootCell = [System.Xml.Linq.XElement]::new([System.Xml.Linq.XName]::Get('mxCell'))
    $rootCell.SetAttributeValue('id', '0')
    $root.Add($rootCell)
    $layerCell = [System.Xml.Linq.XElement]::new([System.Xml.Linq.XName]::Get('mxCell'))
    $layerCell.SetAttributeValue('id', '1')
    $layerCell.SetAttributeValue('parent', '0')
    $root.Add($layerCell)

    $imageStyle = "shape=image;html=1;verticalLabelPosition=bottom;verticalAlign=top;aspect=fixed;imageAspect=0;image=data:image/svg+xml;base64,$encodedSvg;"
    $geometry = [System.Xml.Linq.XElement]::new([System.Xml.Linq.XName]::Get('mxGeometry'))
    $geometry.SetAttributeValue('x', '20')
    $geometry.SetAttributeValue('y', '20')
    $geometry.SetAttributeValue('width', [string]$width)
    $geometry.SetAttributeValue('height', [string]$height)
    $geometry.SetAttributeValue('as', 'geometry')

    $cell = [System.Xml.Linq.XElement]::new([System.Xml.Linq.XName]::Get('mxCell'))
    $cell.SetAttributeValue('id', "$IdPrefix-image")
    $cell.SetAttributeValue('parent', '1')
    $cell.SetAttributeValue('style', $imageStyle)
    $cell.SetAttributeValue('vertex', '1')
    $cell.Add($geometry)

    $source = [System.Xml.Linq.XElement]::new([System.Xml.Linq.XName]::Get('UserObject'))
    $source.SetAttributeValue('id', "$IdPrefix-source")
    $source.SetAttributeValue('label', '')
    $source.SetAttributeValue('plantUmlData', $plantUmlData)
    $source.Add($cell)
    $root.Add($source)
    $model.Add($root)
    return $model
}

function Set-DiagramContent {
    param(
        [Parameter(Mandatory)] [System.Xml.Linq.XDocument]$Document,
        [Parameter(Mandatory)] [string]$PageName,
        [Parameter(Mandatory)] [string]$SvgPath,
        [Parameter(Mandatory)] [string]$PlantUmlPath,
        [Parameter(Mandatory)] [string]$IdPrefix,
        [switch]$Create
    )

    $diagram = $Document.Root.Elements('diagram') | Where-Object {
        $_.Attribute('name').Value -eq $PageName
    } | Select-Object -First 1

    if ($null -eq $diagram) {
        if (-not $Create) { throw "Diagram page '$PageName' was not found." }
        $diagram = [System.Xml.Linq.XElement]::new([System.Xml.Linq.XName]::Get('diagram'))
        $diagram.SetAttributeValue('id', "$IdPrefix-page")
        $diagram.SetAttributeValue('name', $PageName)
        $Document.Root.Add($diagram)
    } else {
        $diagram.RemoveNodes()
    }

    $diagram.Add((New-EmbeddedSvgGraphModel -SvgPath $SvgPath -PlantUmlPath $PlantUmlPath -IdPrefix $IdPrefix))
}

$outputDirectory = Split-Path -Parent $OutputDrawio
[System.IO.Directory]::CreateDirectory($outputDirectory) | Out-Null

$root = [System.Xml.Linq.XElement]::new([System.Xml.Linq.XName]::Get('mxfile'))
$root.SetAttributeValue('host', 'Electron')
$root.SetAttributeValue('pages', '9')
$root.SetAttributeValue('modified', [DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ss.fffZ'))
$root.SetAttributeValue('agent', 'Codex Map sequence diagram builder')
$document = [System.Xml.Linq.XDocument]::new($root)

$pages = @(
    @{ Name = 'ViewMap'; Source = '01-ViewMap.puml'; Svg = 'View_Map_Sequence_Diagram.svg'; Id = 'view-map' },
    @{ Name = 'SearchLocation'; Source = '02-SearchLocation.puml'; Svg = 'Search_Location_Sequence_Diagram.svg'; Id = 'search-location' },
    @{ Name = 'ViewLocation'; Source = '03-ViewLocation.puml'; Svg = 'View_Location_Sequence_Diagram.svg'; Id = 'view-location' },
    @{ Name = 'View Checkpoints'; Source = '04-View-Checkpoints.puml'; Svg = 'View_Checkpoints_Sequence_Diagram.svg'; Id = 'view-checkpoints' },
    @{ Name = 'View Checkpoint Detail'; Source = '05-View-Checkpoint-Detail.puml'; Svg = 'View_Checkpoint_Detail_Sequence_Diagram.svg'; Id = 'view-checkpoint-detail' },
    @{ Name = 'Create Checkpoint'; Source = '06-Create-Checkpoint.puml'; Svg = 'Create_Checkpoint_Sequence_Diagram.svg'; Id = 'create-checkpoint' },
    @{ Name = 'Update Checkpoint'; Source = '07-Update-Checkpoint.puml'; Svg = 'Update_Checkpoint_Sequence_Diagram.svg'; Id = 'update-checkpoint' },
    @{ Name = 'Delete Checkpoint'; Source = '08-Delete-Checkpoint.puml'; Svg = 'Delete_Checkpoint_Sequence_Diagram.svg'; Id = 'delete-checkpoint' },
    @{ Name = 'Approve Checkpoint'; Source = '09-Approve-Checkpoint.puml'; Svg = 'Approve_Checkpoint_Sequence_Diagram.svg'; Id = 'approve-checkpoint' }
)

foreach ($page in $pages) {
    Set-DiagramContent -Document $document -PageName $page.Name `
        -SvgPath (Join-Path $PSScriptRoot $page.Svg) `
        -PlantUmlPath (Join-Path $PSScriptRoot $page.Source) `
        -IdPrefix $page.Id -Create
}

$settings = [System.Xml.XmlWriterSettings]::new()
$settings.Indent = $true
$settings.Encoding = [System.Text.UTF8Encoding]::new($false)
$writer = [System.Xml.XmlWriter]::Create($OutputDrawio, $settings)
try {
    $document.Save($writer)
} finally {
    $writer.Dispose()
}

Write-Output $OutputDrawio
