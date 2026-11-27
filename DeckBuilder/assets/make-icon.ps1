<#
.SYNOPSIS
    用官方「Weiß Schwarz」鸢尾花徽标生成程序图标（多尺寸 .ico）。

.DESCRIPTION
    ws-emblem.png 是官方媒体包里那张 180×180 的白色底 / 黑色徽标（en.ws-tcg.com 的
    apple-touch-icon）。图标不再直接缩放这张小图，而是先把「黑色像素的覆盖率」转成
    alpha，再按 4 倍超采样重画到 1024px，因此 256 / 128 这些大尺寸边缘依旧干净，
    不会出现把小图放大后的糊边。

    配色只有一个版本，而且底板跟原来一样：圆角方形深蓝渐变 + 一圈淡蓝白光晕 + 细蓝描边。
    改动的只有正中的鸢尾花徽标（魂点）——中轴左边全白、右边全黑，跟「Weiß Schwarz」
    自己 logo 那条一刀两断的线一致，黑白两半压在蓝底上都还看得清轮廓。

    默认只写 WeissDeckBuilder.ico，也就是 build.ps1 要用、发布包里唯一的图标；
    -Master / -Preview 只是本地看效果用的临时图，不必提交。

.PARAMETER Emblem
    徽标源图。默认用同目录下的 ws-emblem.png。

.PARAMETER OutIco
    输出的 ico 路径。默认覆盖同目录下的 WeissDeckBuilder.ico。

.PARAMETER Master
    额外写一张 1024×1024 的母版 icon-1024.png。

.PARAMETER Preview
    额外写一张深浅桌面上的各尺寸对照图 icon-preview.png。

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File DeckBuilder\assets\make-icon.ps1

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File DeckBuilder\assets\make-icon.ps1 -Preview
#>
[CmdletBinding()]
param(
    [string]$Emblem = '',
    [string]$OutIco = '',
    [switch]$Master,
    [switch]$Preview
)

$ErrorActionPreference = 'Stop'

# 双击 / -File 调用时 $PSScriptRoot 指向 assets 目录；从别处 dot-source 时兜底。
$here = $PSScriptRoot
if (-not $here) {
    $here = Split-Path -Parent $MyInvocation.MyCommand.Path
}
if (-not $Emblem) { $Emblem = Join-Path $here 'ws-emblem.png' }
if (-not $OutIco) { $OutIco = Join-Path $here 'WeissDeckBuilder.ico' }

Add-Type -AssemblyName System.Drawing
if (-not ('WsIcon.Maker' -as [type])) {
    Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition (Get-Content -LiteralPath (Join-Path $here 'icon-maker.cs') -Raw)
}

if (-not (Test-Path -LiteralPath $Emblem)) {
    throw "找不到徽标源图：$Emblem"
}

[WsIcon.Maker]::WriteIco($Emblem, $OutIco)
Write-Host ('图标   : ' + $OutIco + '  ' + (Get-Item -LiteralPath $OutIco).Length + ' bytes')

if ($Master) {
    $masterPath = Join-Path $here 'icon-1024.png'
    [WsIcon.Maker]::WriteMaster($Emblem, $masterPath)
    Write-Host ('母版   : ' + $masterPath)
}
if ($Preview) {
    $previewPath = Join-Path $here 'icon-preview.png'
    [WsIcon.Maker]::WritePreview($Emblem, $previewPath)
    Write-Host ('对比图 : ' + $previewPath)
}
