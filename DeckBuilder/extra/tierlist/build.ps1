param(
    [string]$GameRoot = ''
)

# 用主程序同一套 Roslyn 与引用程序集编译插件，产出 TierListPlugin.dll。
# 插件引用的是 dist\WeissDeckBuilder.exe；运行时 ExtraLoader 用 LoadFrom 加载，
# 引用会绑到主程序里已经加载的那份 IExtraPlugin，所以不需要额外的 SDK dll。
$ErrorActionPreference = 'Stop'
$pluginRoot = $PSScriptRoot
$deckRoot = Split-Path -Parent (Split-Path -Parent $pluginRoot)
if (-not $GameRoot) {
    $GameRoot = Split-Path -Parent $deckRoot
}

$csc = Join-Path $GameRoot '_tools\roslyn\tasks\net472\csc.exe'
$refRoot = Join-Path $GameRoot '_tools\refasm\build\.NETFramework\v4.7.2'
$exe = Join-Path $deckRoot 'dist\WeissDeckBuilder.exe'
$out = Join-Path $pluginRoot 'TierListPlugin.dll'

foreach ($path in @($csc, $exe)) {
    if (-not (Test-Path -LiteralPath $path)) {
        throw "缺少文件：$path（先跑一次 DeckBuilder\build.ps1）"
    }
}

$references = @(
    (Join-Path $refRoot 'mscorlib.dll'),
    (Join-Path $refRoot 'System.dll'),
    (Join-Path $refRoot 'System.Core.dll'),
    (Join-Path $refRoot 'System.Drawing.dll'),
    (Join-Path $refRoot 'System.Windows.Forms.dll'),
    $exe
)
foreach ($reference in $references) {
    if (-not (Test-Path -LiteralPath $reference)) {
        throw "缺少引用：$reference"
    }
}

# 有些系统（杀软 / 加载器）在插件被加载时会在同目录留下
# {GUID}_TierListPlugin.dll 这样的隐藏副本，它们不是插件本身
# （plugin.txt 只认 TierListPlugin.dll），每次编译前顺手清掉。
Get-ChildItem -LiteralPath $pluginRoot -Filter '*_TierListPlugin.dll' -File -Force -ErrorAction SilentlyContinue |
    ForEach-Object { Remove-Item -LiteralPath $_.FullName -Force -ErrorAction SilentlyContinue }

$common = @('/nologo', '/langversion:7.3', '/utf8output', '/optimize+', '/debug-')
foreach ($reference in $references) {
    $common += '/reference:"' + $reference + '"'
}

$sources = @(Get-ChildItem -LiteralPath $pluginRoot -Filter '*.cs' -File |
    Sort-Object Name |
    ForEach-Object { $_.FullName })

& $csc @common '/target:library' "/out:$out" @sources
if ($LASTEXITCODE -ne 0) {
    throw "插件编译失败，退出码 $LASTEXITCODE"
}

Write-Host "已生成 $out"
