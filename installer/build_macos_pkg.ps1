param(
    [string]$Output = "final/macOS/CircleSetup-macos-x64.pkg",
    [string]$Binary = ""
)

function BeBytes([UInt64]$Value, [int]$Count) {
    $raw = [BitConverter]::GetBytes($Value)
    [Array]::Reverse($raw)
    return $raw[($raw.Length - $Count)..($raw.Length - 1)]
}

function GzipBytes([byte[]]$Bytes) {
    $ms = [IO.MemoryStream]::new()
    $gz = [IO.Compression.GZipStream]::new($ms, [IO.Compression.CompressionLevel]::Optimal, $true)
    $gz.Write($Bytes, 0, $Bytes.Length)
    $gz.Dispose()
    return $ms.ToArray()
}

function HexBytes([string]$Hex) {
    $result = New-Object byte[] ($Hex.Length / 2)
    for($i = 0; $i -lt $result.Length; $i++) { $result[$i] = [Convert]::ToByte($Hex.Substring($i * 2, 2), 16) }
    return $result
}

function ZlibBytes([byte[]]$Bytes) {
    $raw = [IO.MemoryStream]::new()
    $deflate = [IO.Compression.DeflateStream]::new($raw, [IO.Compression.CompressionLevel]::Optimal, $true)
    $deflate.Write($Bytes, 0, $Bytes.Length)
    $deflate.Dispose()
    $a = 1
    $b = 0
    foreach($byte in $Bytes) { $a = ($a + $byte) % 65521; $b = ($b + $a) % 65521 }
    $checksum = ([UInt64]$b * 65536) + [UInt64]$a
    return [byte[]](([byte]0x78, [byte]0x9C) + ( $raw.ToArray() ) + (BeBytes ([UInt64]$checksum) 4))
}

function CpioBytes([string]$Name, [byte[]]$Data) {
    $ms = [IO.MemoryStream]::new()
    $nameBytes = [Text.Encoding]::UTF8.GetBytes($Name + [char]0)
    $fields = @('070701','00000001','000081ED','00000000','00000000','00000001','00000000',('{0:X8}' -f $Data.Length),'00000000','00000000','00000000','00000000',('{0:X8}' -f $nameBytes.Length),'00000000')
    $header = [Text.Encoding]::ASCII.GetBytes(($fields -join ''))
    $ms.Write($header, 0, $header.Length)
    $ms.Write($nameBytes, 0, $nameBytes.Length)
    while(($ms.Length % 4) -ne 0){$ms.WriteByte(0)}
    $ms.Write($Data, 0, $Data.Length)
    while(($ms.Length % 4) -ne 0){$ms.WriteByte(0)}
    $trail = CpioTrailerBytes
    $ms.Write($trail, 0, $trail.Length)
    return $ms.ToArray()
}

function CpioTrailerBytes {
    $nameBytes = [Text.Encoding]::ASCII.GetBytes("TRAILER!!!`0")
    $fields = @('070701','00000000','00000000','00000000','00000000','00000001','00000000','00000000','00000000','00000000','00000000','00000000',('{0:X8}' -f $nameBytes.Length),'00000000')
    $ms = [IO.MemoryStream]::new()
    $header = [Text.Encoding]::ASCII.GetBytes(($fields -join ''))
    $ms.Write($header, 0, $header.Length)
    $ms.Write($nameBytes, 0, $nameBytes.Length)
    while(($ms.Length % 4) -ne 0){$ms.WriteByte(0)}
    return $ms.ToArray()
}

$payloadData = if($Binary) { [IO.File]::ReadAllBytes($Binary) } else { $hex = ((Get-Content 'machine/macos-circle-x64-bootstrap.hex') -join '') -replace '\s',''; HexBytes $hex }
$payload = GzipBytes (CpioBytes 'Applications/CircleSetup' $payloadData)
$distribution = [Text.Encoding]::UTF8.GetBytes('<?xml version="1.0" encoding="utf-8"?><installer-script minSpecVersion="1"><title>Circle</title><options customize="never" require-scripts="false"/><domains enable_anywhere="false" enable_currentUserHome="true" enable_localSystem="false"/><choices-outline><line choice="default"/></choices-outline><choice id="default" visible="false" title="Circle"><pkg-ref id="com.rui2b.circle"/></choice><pkg-ref id="com.rui2b.circle" version="0.1.0" onConclusion="none">#Payload</pkg-ref></installer-script>')

$distOffset = [UInt64]0
$payloadOffset = [UInt64]$distribution.Length
for($i=0;$i -lt 5;$i++) {
    $toc = "<?xml version=`"1.0`" encoding=`"UTF-8`"?><xar><toc><file id=`"1`" name=`"Distribution`" type=`"file`"><data><offset>$distOffset</offset><size>$($distribution.Length)</size><length>$($distribution.Length)</length><encoding style=`"application/octet-stream`"/></data></file><file id=`"2`" name=`"Payload`" type=`"file`"><data><offset>$payloadOffset</offset><size>$($payload.Length)</size><length>$($payload.Length)</length><encoding style=`"application/x-gzip`"/></data></file></toc></xar>"
    $tocRaw = [Text.Encoding]::UTF8.GetBytes($toc)
    $tocCompressed = ZlibBytes $tocRaw
    $payloadOffset = [UInt64]$distribution.Length
}

$out = [IO.File]::Create($Output)
try {
    $out.Write([Text.Encoding]::ASCII.GetBytes('xar!'),0,4)
    $out.Write((BeBytes 28 2),0,2)
    $out.Write((BeBytes 1 2),0,2)
    $out.Write((BeBytes ([UInt64]$tocCompressed.Length) 8),0,8)
    $out.Write((BeBytes ([UInt64]$tocRaw.Length) 8),0,8)
    $out.Write((BeBytes 0 4),0,4)
    $out.Write($tocCompressed,0,$tocCompressed.Length)
    $out.Write($distribution,0,$distribution.Length)
    $out.Write($payload,0,$payload.Length)
} finally { $out.Dispose() }
