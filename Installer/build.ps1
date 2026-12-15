# MOD言語差分チェッカー (無料版) publish手順
# 実行後、Inno Setupで ModLangDiffChecker.iss をコンパイルするとインストーラーができる。
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

Push-Location $root
try {
    dotnet publish ModLangDiffChecker.vbproj -c Release -r win-x64 --self-contained false `
        -p:PublishSingleFile=false -o publish
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed" }

    # 自動検証も一緒に回す(全合格で終了コード0)
    $proc = Start-Process -FilePath ".\publish\ModLangDiffChecker.exe" `
        -ArgumentList "--selftest", "selftest-output" -Wait -PassThru
    if ($proc.ExitCode -ne 0) { throw "selftest failed" }

    Write-Host "publish完了: $root\publish"
    Write-Host "次に Inno Setup で Installer\ModLangDiffChecker.iss をコンパイルしてください。"
}
finally {
    Pop-Location
}
