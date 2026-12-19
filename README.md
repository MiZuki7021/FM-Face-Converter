# FM Face Converter

FM 头像批量转换及 XML 生成工具 · Face image conversion and XML mapping for Football Manager

简体中文 · English · 日本語 · 한국어

**[Download v1.3.0 (Windows EXE)](https://github.com/MiZuki7021/FM-Face-Converter/releases/latest)** · [Release history](https://github.com/MiZuki7021/FM-Face-Converter/releases)

A lightweight, offline Windows desktop utility that batch-converts WebP, PNG, JPEG and BMP face images to real PNG files, renames them to face_UID.png, retains regen r- prefixes and generates config.xml. No Python or browser required.

## Download and updates / 下载与更新

- [Windows EXE v1.3.0](https://github.com/MiZuki7021/FM-Face-Converter/releases/download/v1.3.0/FM_Face_Converter_v1.3.0.exe)
- [Offline HTML v1.3.0](https://github.com/MiZuki7021/FM-Face-Converter/releases/download/v1.3.0/FM_Face_Converter_v1.3.0.html)
- [Baidu mirror / 百度网盘备用地址](https://pan.baidu.com/s/52H46U1Zw3IW8xSKaE3LG0Q)

Both editions check GitHub's public latest release metadata at startup and compare numeric versions, with a manual check button. This is the only automatic network request; image files and UIDs are never sent. If GitHub is unavailable, use the Baidu mirror and compare the version in the filename manually (there is no verified version manifest for the mirror). Updates are not automatically downloaded or installed.

两个版本均在启动时自动核对 GitHub 最新版本，亦可手动检查。国内无法访问 GitHub 时可使用百度网盘备用链接，但网盘需要作者手动同步文件，程序无法独立核实其最新版本。文件名均包含版本号，旧版下载链接保留。

## Browser edition / 网页版 / ブラウザー版 / 웹 버전

**[Download multilingual HTML](https://github.com/MiZuki7021/FM-Face-Converter/releases/download/v1.3.0/FM_Face_Converter_v1.3.0.html)** — no installation; open the downloaded file in desktop Chrome or Edge. All images are processed locally. Choose a language in the top-right menu. Browser folder permissions and supported codecs depend on your browser.

下载后在桌面版 Chrome 或 Edge 中打开，通过右上角切换语言，图片不上传。浏览器将请求本地文件夹读取和写入权限。

ダウンロードした HTML を Chrome または Edge で開き、右上のメニューで言語を切り替えます。画像はローカルで処理されます。

다운로드한 HTML 파일을 데스크톱 Chrome 또는 Edge에서 열고 오른쪽 위에서 언어를 선택하세요. 이미지는 로컬에서 처리됩니다.

## 简体中文

第一次启动时选择语言，之后软件会自动记忆，也可以在界面右上角切换。选择头像来源文件夹与独立的空输出目录，扫描并预览，再点击开始转换。支持扫描子文件夹，保留原始图片尺寸和文件；同一 UID 的重复文件会被跳过，XML 仅包含成功转换的头像。

## English

Select a language when launching for the first time. The application remembers your choice; use the menu in the upper-right corner to switch languages. Choose a source folder and a separate empty output folder, scan and preview, then convert. Subfolder scanning is optional. Original files and dimensions are preserved; duplicate UIDs are skipped. Only successfully converted images are included in the XML.

## 日本語

初回起動時に言語を選択してください。選択した言語は保存され、右上のメニューから変更できます。元画像のフォルダーと別の空の出力フォルダーを指定し、検索・プレビューを行ってから「変換開始」をクリックします。サブフォルダーの検索にも対応しています。元の画像とサイズは保持され、UID が重複する画像は除外されます。XML には変換に成功した画像のみが記録されます。

## 한국어

처음 실행할 때 언어를 선택하세요. 선택한 언어는 저장되며 오른쪽 위 메뉴에서 변경할 수 있습니다. 원본 폴더와 별도의 빈 출력 폴더를 선택하고 검색 및 미리보기 후 변환을 시작하세요. 하위 폴더도 검색할 수 있습니다. 원본 파일과 이미지 크기는 보존되고, 중복 UID는 제외됩니다. XML에는 변환에 성공한 사진만 기록됩니다.

## Naming / 命名 / ファイル名 / 파일명

| Input | Output | Game UID |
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

## Requirements

Windows 10/11 and .NET Framework 4.x with suitable system image codecs. WebP decoding depends on Windows codec availability. The executable is unsigned.

Language preferences are saved to %LOCALAPPDATA%\FMFaceConverter\language.txt. Windows-provided dialogs and system error text can still follow the system language.

## Build

```powershell
.\build.ps1
```

The script invokes the Windows .NET Framework C# compiler. No third-party runtime libraries are bundled.

## Self-test

```powershell
$test = Join-Path $env:TEMP ("FMFaceConverter-test-" + [guid]::NewGuid())
New-Item -ItemType Directory $test | Out-Null
$p = Start-Process .\FM_Face_Converter_v1.3.0.exe -ArgumentList '--self-test',"`"$test`"" -Wait -PassThru
Get-Content (Join-Path $test 'PASS.txt')
```

Covers all four localizations, language preference persistence, UI initialization and live language switching, WebP-to-PNG conversion, UID mapping, XML parsing and original file protection.

This is an independent community utility, not affiliated with Football Manager, Sports Interactive or SEGA. No game assets are included.
