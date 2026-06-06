# Build script for DesktopFrance project
Write-Host "正在清理之前的构建..." -ForegroundColor Green
dotnet clean -c Release

Write-Host ""
Write-Host "正在还原NuGet包..." -ForegroundColor Green
dotnet restore

Write-Host ""
Write-Host "正在构建Release版本..." -ForegroundColor Green
dotnet build -c Release --no-restore

Write-Host ""
Write-Host "正在发布应用程序..." -ForegroundColor Green
dotnet publish -c Release --self-contained true -r win-x64

Write-Host ""
Write-Host "正在复制生成的文件到Installer目录..." -ForegroundColor Green

$sourceDir = "DesktopFrance\bin\Release\net8.0-windows\win-x64\publish"
$targetDir = "Installer"

if (Test-Path $sourceDir) {
    if (!(Test-Path $targetDir)) {
        New-Item -ItemType Directory -Path $targetDir | Out-Null
    }
    
    # 复制整个发布目录的内容，确保Assets等资源文件也被包含
    Copy-Item "$sourceDir\*" $targetDir -Recurse -Force
    
    Write-Host ""
    Write-Host "已成功将生成的文件复制到 $targetDir" -ForegroundColor Yellow
} else {
    Write-Host ""
    Write-Host "错误：找不到生成的发布目录 $sourceDir" -ForegroundColor Red
}

Write-Host ""
Write-Host "构建完成！发布的文件位于 DesktopFrance\bin\Release\net8.0-windows\win-x64\publish 文件夹中。" -ForegroundColor Yellow
$exit = Read-Host "按 Enter 键退出"