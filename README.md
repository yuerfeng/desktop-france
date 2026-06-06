# DesktopFrance (LaunchPad)

一个仿 macOS Launchpad 风格的 Windows 桌面启动器应用程序。

<img src="screen shot.png" width="800">

## 功能特点

1. 全屏启动器界面，可通过点击开始按钮或使用 Win+S 快捷键触发
2. 展示所有已安装应用的大图标（128x128），网格排列
3. 背景采用模糊渐变效果
4. 顶部中央显示搜索框，支持应用搜索功能
5. 图标下方显示应用名称，支持右键操作（固定/移除/打开位置等）
6. 支持拖拽排序和分页导航（右侧箭头 >）
7. 点击图标可直接启动对应程序
8. 采用深色渐变背景，模仿 macOS Launchpad 风格
9. 支持 Esc 键快速关闭窗口
10. 使用 WPF 技术栈和 MVVM 架构模式构建
11. 自动扫描开始菜单获取应用列表
12. 从 .lnk 快捷方式或 .exe 文件中提取图标
13. 保存用户偏好设置至本地 JSON 文件
14. 添加全局热键监听（Win + S）
15. 图标具有轻微阴影和缩放动画效果
16. 支持应用图标拖拽排序（无需编辑模式）

## 技术栈

- .NET 8
- WPF (Windows Presentation Foundation)
- MVVM 设计模式
- Newtonsoft.Json (用于配置文件序列化)

## 安装与运行

1. 确保已安装 .NET 8 SDK
2. 使用 Visual Studio 或 JetBrains Rider 打开解决方案文件
3. 构建并运行项目

## 项目结构

```
DesktopFrance/
├── Models/                 # 数据模型
├── Services/               # 业务服务层
├── ViewModels/             # 视图模型(MVVM)
├── MainWindow.xaml         # 主窗口UI
├── App.xaml                # 应用程序入口
└── README.md               # 项目说明文档
```

## 开发计划

- [x] 基础项目结构搭建
- [x] UI界面设计
- [x] 应用程序扫描功能
- [x] 图标提取功能
- [x] 全局热键实现
- [x] 搜索功能
- [x] 分页导航
- [x] 用户设置保存
- [x] 动画效果优化
- [x] 右键菜单功能
- [x] 拖拽排序功能