# FM Face Converter

**FM 头像批量转换及 XML 生成工具（Windows）**

将 Football Manager 自定义头像转换为实际 PNG 图像，统一文件命名并生成对应的 config.xml。无需 Python 或浏览器。中文 Windows 桌面界面。

A lightweight Windows utility for Football Manager that batch-converts face images to PNG, automatically renames files, preserves regen UID prefixes (`r-`), and generates `config.xml` mappings. The desktop UI is in Chinese; no installation or Python is required.

## 下载 / Download

当前版本：**v1.1.0**。从 [GitHub Releases](https://github.com/MiZuki7021/FM-Face-Converter/releases) 下载 `FM_Face_Converter.exe` 后双击运行。

[Download the Windows executable](https://github.com/MiZuki7021/FM-Face-Converter/releases/latest) · [Release history](https://github.com/MiZuki7021/FM-Face-Converter/releases)

系统要求：Windows 10/11，.NET Framework 4.x，系统需提供对应的图像解码器（WebP 支持取决于 Windows 图像编解码器）。无需安装程序。EXE 未进行商业代码签名。

## 使用方法 / Usage

1. 选择原头像文件夹。
2. 选择独立、空的输出文件夹。
3. 点击“扫描并预览”，检查 UID 和冲突。
4. 点击“开始转换”。转换结果和 config.xml 将写入输出目录。

支持 WebP、PNG、JPEG、BMP；保留原图尺寸与原始文件。若多个来源文件具有同一 UID，则跳过冲突项，避免错误覆盖。取消任务后，XML 仅包含已成功处理的头像。

| 原始名称 | 输出名称 | 游戏 UID |
|---|---|---|
| 2568.webp | face_2568.png | 2568 |
| 2002049853.webp | face_2002049853.png | 2002049853 |
| r-2002718839.webp | face_r-2002718839.png | r-2002718839 |

```xml
<record>
  <boolean id="preload" value="false" />
  <boolean id="amap" value="false" />
  <list id="maps">
    <record from="face_2568" to="graphics/pictures/person/2568/portrait" />
    <record from="face_r-2002718839" to="graphics/pictures/person/r-2002718839/portrait" />
  </list>
</record>
```

普通 UID 与带 r- 前缀的 UID 独立识别。

## 构建 / Build

源码：`FMFaceConverter.cs`。在 Windows PowerShell 中运行：

```powershell
.\build.ps1
```

脚本调用系统 .NET Framework 编译器生成 Windows EXE，无需依赖第三方库。构建后运行以下自检（使用新的临时目录）：

```powershell
$test = Join-Path $env:TEMP ("FMFaceConverter-test-" + [guid]::NewGuid())
New-Item -ItemType Directory $test | Out-Null
$p = Start-Process .\FM_Face_Converter.exe -ArgumentList '--self-test',"`"$test`"" -Wait -PassThru
Get-Content (Join-Path $test 'PASS.txt')
```

自检覆盖 WebP 转真实 PNG、像素尺寸、UID 前缀、重复处理、XML 解析和原文件保护。

本项目是独立的社区实用工具，与 Football Manager、Sports Interactive 或 SEGA 无官方关联。不包含游戏头像、第三方素材或数据库。
