using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Drawing;
using System.Windows.Forms;
using System.Windows.Media.Imaging;
using System.Xml;
using System.Diagnostics;
using System.Reflection;
[assembly: AssemblyTitle("FM Face Converter")]
[assembly: AssemblyDescription("Batch avatar conversion and XML mapping")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyFileVersion("1.3.0.0")]

namespace FMFaceConverter {
    sealed class Entry {
        public string Path, UID, Relative;
        public string OutputName { get { return "face_" + UID + ".png"; } }
    }
    sealed class Plan {
        public List<Entry> Items = new List<Entry>();
        public List<string> Conflicts = new List<string>();
        public int ConflictCount, Ignored;
    }
    static class Engine {
        static readonly Regex Pattern = new Regex(@"^(?:face_)?(r-)?([0-9]+)\.(webp|png|jpe?g|bmp)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        public static string UID(string filename) {
            var m=Pattern.Match(filename);
            if (!m.Success) return null;
            var digits=m.Groups[2].Value.TrimStart('0');
            return (m.Groups[1].Success?"r-":"") + (digits.Length==0?"0":digits);
        }
        public static int CompareUID(string a,string b) {
            bool ar=a.StartsWith("r-"),br=b.StartsWith("r-");
            if(ar!=br) return ar?1:-1;
            var an=ar?a.Substring(2):a; var bn=br?b.Substring(2):b;
            int c=an.Length.CompareTo(bn.Length);
            return c!=0?c:String.CompareOrdinal(an,bn);
        }
        public static Plan Scan(string root,bool recursive) {
            var p=new Plan();
            var map=new Dictionary<string,List<Entry>>(StringComparer.Ordinal);
            var pending=new Stack<string>(); pending.Push(root);
            while(pending.Count>0) {
                var path=pending.Pop();
                foreach(var f in Directory.EnumerateFiles(path)) {
                    var uid=UID(System.IO.Path.GetFileName(f));
                    if(uid==null){p.Ignored++;continue;}
                    var item=new Entry{Path=f,UID=uid,Relative=f.Substring(root.TrimEnd(System.IO.Path.DirectorySeparatorChar).Length).TrimStart(System.IO.Path.DirectorySeparatorChar)};
                    List<Entry> list;
                    if(!map.TryGetValue(uid,out list))map[uid]=list=new List<Entry>();
                    list.Add(item);
                }
                if(recursive)foreach(var d in Directory.EnumerateDirectories(path))
                    if((File.GetAttributes(d)&FileAttributes.ReparsePoint)==0)pending.Push(d);
            }
            foreach(var g in map) {
                if(g.Value.Count==1)p.Items.Add(g.Value[0]);else{
                    p.ConflictCount+=g.Value.Count;
                    if(p.Conflicts.Count<100)p.Conflicts.Add(L.T("conflict",g.Key,String.Join(", ",g.Value.Select(e=>e.Relative))));
                }
            }
            p.Items.Sort((a,b)=>CompareUID(a.UID,b.UID));
            return p;
        }
        public static string Normalize(string p){return System.IO.Path.GetFullPath(p).TrimEnd(System.IO.Path.DirectorySeparatorChar,System.IO.Path.AltDirectorySeparatorChar)+System.IO.Path.DirectorySeparatorChar;}
        public static void CheckOutput(string source,string dest) {
            var a=Normalize(source);var b=Normalize(dest);
            if(b.StartsWith(a,StringComparison.OrdinalIgnoreCase))throw new IOException(L.T("outputInside"));
            if(!Directory.Exists(dest))throw new IOException(L.T("outputMissing"));
            if(Directory.EnumerateFileSystemEntries(dest).Any())throw new IOException(L.T("outputNotEmpty"));
        }
        static void AtomicWrite(string path,Action<Stream> write) {
            var temp=path+".partial-"+Guid.NewGuid().ToString("N");
            try {
                using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))write(file);
                File.Move(temp,path);
            } finally { if(File.Exists(temp))try{File.Delete(temp);}catch{} }
        }
        public static void ConvertPng(string from,string to) {
            using(var f=File.OpenRead(from)) {
                var decoder=BitmapDecoder.Create(f,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                if(decoder.Frames.Count==0)throw new IOException(L.T("noFrame"));
                var encoder=new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(decoder.Frames[0]));
                AtomicWrite(to,stream=>encoder.Save(stream));
            }
        }
        public static void WriteXml(string dir,List<string> uids) {
            var sorted=uids.OrderBy(x=>x,Comparer<string>.Create(CompareUID));
            var settings=new XmlWriterSettings{Encoding=new UTF8Encoding(false),Indent=true,IndentChars="  ",OmitXmlDeclaration=true,NewLineChars="\n"};
            AtomicWrite(System.IO.Path.Combine(dir,"config.xml"),stream=>{
                using(var x=XmlWriter.Create(stream,settings)){
                    x.WriteStartElement("record");
                    x.WriteStartElement("boolean");x.WriteAttributeString("id","preload");x.WriteAttributeString("value","false");x.WriteEndElement();
                    x.WriteStartElement("boolean");x.WriteAttributeString("id","amap");x.WriteAttributeString("value","false");x.WriteEndElement();
                    x.WriteStartElement("list");x.WriteAttributeString("id","maps");
                    foreach(var uid in sorted){x.WriteStartElement("record");x.WriteAttributeString("from","face_"+uid);x.WriteAttributeString("to","graphics/pictures/person/"+uid+"/portrait");x.WriteEndElement();}
                    x.WriteEndElement();x.WriteEndElement();
                }
            });
        }
        public static int SelfTest(string root) {
            Directory.CreateDirectory(root);
            var source=System.IO.Path.Combine(root,"in");var dest=System.IO.Path.Combine(root,"out");Directory.CreateDirectory(source);Directory.CreateDirectory(dest);
            var bytes=System.Convert.FromBase64String("UklGRiIAAABXRUJQVlA4IBYAAAAwAQCdASoBAAEADsD+JaQAA3AAAAAA");
            foreach(var n in new[]{"2002049853.webp","r-2002718839.webp","2002718839.webp","r-2568.webp","face_r-2568.webp","2568.webp"}) File.WriteAllBytes(System.IO.Path.Combine(source,n),bytes);
            var plan=Scan(source,false);
            if(plan.Items.Count!=4||plan.ConflictCount!=2)throw new Exception("scan conflict test failed");
            CheckOutput(source,dest);
            foreach(var entry in plan.Items)ConvertPng(entry.Path,System.IO.Path.Combine(dest,entry.OutputName));
            WriteXml(dest,plan.Items.Select(e=>e.UID).ToList());
            var png=File.ReadAllBytes(System.IO.Path.Combine(dest,"face_r-2002718839.png"));
            if(!png.Take(8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}))throw new Exception("PNG signature failed");
            using(var stream=File.OpenRead(System.IO.Path.Combine(dest,"face_r-2002718839.png"))){
                var frame=BitmapDecoder.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames[0];
                if(frame.PixelWidth!=1||frame.PixelHeight!=1)throw new Exception("PNG size not preserved");
            }
            var xml=new XmlDocument();xml.Load(System.IO.Path.Combine(dest,"config.xml"));
            if(xml.SelectSingleNode("/record/list/record[@from='face_r-2002718839' and @to='graphics/pictures/person/r-2002718839/portrait']")==null) throw new Exception("XML r-prefix failed");
            if(xml.SelectSingleNode("/record/list/record[@from='face_2002718839']")==null)throw new Exception("ordinary UID missing");
            if(!File.ReadAllBytes(System.IO.Path.Combine(source,"r-2002718839.webp")).SequenceEqual(bytes))throw new Exception("source changed");
            try{CheckOutput(source,dest);throw new Exception("expected nonempty rejection");}catch(IOException){}
            File.WriteAllText(System.IO.Path.Combine(root,"PASS.txt"),"PASS: WebP decode, PNG encode, dimensions, r-prefix mapping, ordinary and regen distinct, duplicate skip, XML parse, input retained, no overwrite.");
            return 0;
        }
    }
    static class L {
        public static readonly string[] Codes={"zh-CN","en-US","ja-JP","ko-KR"};
        public static readonly string[] Names={"简体中文","English","日本語","한국어"};
        public static int Current=0;
        static readonly Dictionary<string,string[]> Texts = new Dictionary<string,string[]>();
        static L(){
            string table=@"app|FM 头像批量转换工具|FM Face Converter|FM 顔写真一括変換ツール|FM 얼굴 사진 일괄 변환 도구
title|FM 头像批量转换|FM Face Converter|FM 顔写真一括変換|FM 얼굴 사진 일괄 변환
subtitle|将头像转换为 face_UID.png，保留 r- 前缀，并生成 config.xml|Convert to face_UID.png, keep r- prefixes and generate config.xml|face_UID.png に変換し、r- を維持して config.xml を生成|face_UID.png로 변환하고 r- 접두사를 유지하며 config.xml 생성
source|头像来源|Source folder|画像フォルダー|원본 폴더
destination|输出目录|Output folder|出力フォルダー|출력 폴더
browse|浏览…|Browse…|参照…|찾아보기…
notselected|尚未选择|Not selected|未選択|선택되지 않음
emptyfolder|选择独立的空文件夹|Choose a separate empty folder|別の空フォルダーを選択|별도의 빈 폴더 선택
recursive|扫描子文件夹|Include subfolders|サブフォルダーも検索|하위 폴더 포함
scan|扫描并预览|Scan / Preview|検索・プレビュー|검색 및 미리보기
convert|开始转换|Convert|変換開始|변환 시작
stop|停止|Stop|停止|중지
open|打开输出|Open output|出力先を開く|출력 폴더 열기
stats|可转换 {0:N0} · 冲突跳过 {1:N0} · 忽略 {2:N0}|Ready {0:N0} · Conflicts {1:N0} · Ignored {2:N0}|変換可能 {0:N0} · 重複 {1:N0} · 除外 {2:N0}|변환 가능 {0:N0} · 충돌 {1:N0} · 제외 {2:N0}
original|原文件|Original file|元ファイル|원본 파일
output|输出名|Output filename|出力ファイル名|출력 파일명
uid|游戏 UID|Game UID|ゲーム UID|게임 UID
waiting|等待选择目录。|Choose a source and an output folder.|フォルダーを選択してください。|원본 및 출력 폴더를 선택하세요.
footer|原图不覆盖 · 保留原尺寸 · 同 UID 冲突跳过 · 仅成功项写入 XML|Originals preserved · Original dimensions · Duplicate UIDs skipped · XML lists successful files|元画像を保持 · 元のサイズを維持 · 重複 UID を除外 · 成功分のみ XML に記録|원본 보존 · 원래 크기 유지 · 중복 UID 제외 · 성공 항목만 XML에 기록
chooseSource|请选择包含头像的目录|Choose the folder containing face images|顔写真のフォルダーを選択してください|얼굴 사진이 있는 폴더를 선택하세요
chooseDest|请选择或新建空的输出目录|Choose or create an empty output folder|空の出力フォルダーを選択または作成してください|빈 출력 폴더를 선택하거나 새로 만드세요
rescan|请扫描来源目录。|Scan the source folder.|画像フォルダーを検索してください。|원본 폴더를 검색하세요.
scanning|正在扫描…|Scanning…|検索中…|검색 중…
scanDone|扫描完成。预览显示前 {0:N0} 项。|Scan finished. Preview shows the first {0:N0} items.|検索完了。先頭 {0:N0} 件を表示しています。|검색 완료. 처음 {0:N0}개 항목을 표시합니다.
scanFail|扫描失败：{0}|Scan failed: {0}|検索失敗：{0}|검색 실패: {0}
checkOutput|输出目录检查|Check output folder|出力フォルダーの確認|출력 폴더 확인
outputInside|输出目录不能与来源相同，也不能位于来源目录内。|The output folder must be separate from and outside the source folder.|出力先を元フォルダーと同じ場所やその配下に指定できません。|출력 폴더는 원본 폴더와 같거나 그 하위에 있을 수 없습니다.
outputMissing|输出目录不存在。|The output folder does not exist.|出力フォルダーが存在しません。|출력 폴더가 존재하지 않습니다.
outputNotEmpty|输出目录不为空。请选择新的空文件夹，防止覆盖已有文件。|The output folder is not empty. Choose an empty folder to avoid overwriting existing files.|出力フォルダーが空ではありません。上書きを避けるため空のフォルダーを選択してください。|출력 폴더가 비어 있지 않습니다. 기존 파일을 덮어쓰지 않도록 빈 폴더를 선택하세요.
noFrame|图片没有可解码的帧。|The image has no decodable frames.|画像にデコード可能なフレームがありません。|이미지에 디코딩 가능한 프레임이 없습니다.
conflict|UID 冲突 {0}：{1}|UID conflict {0}: {1}|UID の重複 {0}：{1}|UID 충돌 {0}: {1}
converting|正在转换…|Converting…|変換中…|변환 중…
stopping|正在完成当前图片，随后停止…|Finishing the current image before stopping…|現在の画像を処理してから停止します…|현재 이미지를 처리한 후 중지합니다…
processing|已处理 {0:N0}/{1:N0}，成功 {2:N0}，失败 {3:N0}|Processed {0:N0}/{1:N0} · Succeeded {2:N0} · Failed {3:N0}|処理済み {0:N0}/{1:N0} · 成功 {2:N0} · 失敗 {3:N0}|처리 {0:N0}/{1:N0} · 성공 {2:N0} · 실패 {3:N0}
done|转换完成。|Conversion finished.|変換完了。|변환 완료.
stopped|已停止。|Stopped.|停止しました。|중지되었습니다.
result|{0} 成功 {1:N0}，失败 {2:N0}，未处理 {3:N0}。|{0} Succeeded {1:N0} · Failed {2:N0} · Remaining {3:N0}.|{0} 成功 {1:N0} · 失敗 {2:N0} · 未処理 {3:N0}。|{0} 성공 {1:N0} · 실패 {2:N0} · 미처리 {3:N0}.
xmlDone|已生成 config.xml（{0:N0} 条记录）。|Created config.xml ({0:N0} mappings).|config.xml を生成しました（{0:N0} 件）。|config.xml을 생성했습니다({0:N0}개 매핑).
xmlNone|没有成功转换的头像，未生成 XML。|No successful conversions; XML was not created.|変換に成功した画像がないため、XML は生成されませんでした。|변환에 성공한 사진이 없어 XML을 생성하지 않았습니다.
moreErrors|其余错误未显示。|Additional errors are not shown.|その他のエラーは表示していません。|나머지 오류는 표시되지 않습니다.
processStopped|处理停止：{0}|Processing stopped: {0}|処理が停止しました：{0}|처리 중단: {0}
checkXml|已输出 {0:N0} 张；请检查 XML 是否成功生成。|Saved {0:N0} images; check whether XML was generated.|{0:N0} 件出力済みです。XML が生成されたか確認してください。|{0:N0}개 이미지를 저장했습니다. XML이 생성되었는지 확인하세요.
busyClose|任务正在运行，请先停止并等待当前操作结束。|A task is running. Stop it and wait for the current operation to finish.|処理中です。停止して現在の操作が終わるまでお待ちください。|작업 진행 중입니다. 중지한 후 현재 작업이 끝날 때까지 기다리세요.
prefsFail|语言设置无法保存，下次启动时会重新询问。|The language setting could not be saved. You will be asked again next time.|言語設定を保存できませんでした。次回起動時に再度選択します。|언어 설정을 저장하지 못했습니다. 다음 실행 시 다시 선택해야 합니다.
language|语言|Language|言語|언어
latestRelease|最新发布|Latest release|最新版|최신 릴리스
baiduMirror|百度网盘|Baidu mirror|Baidu ミラー|바이두 미러
checkNow|检查更新|Check update|更新を確認|업데이트 확인
checkIdle|当前版本 v{0} · 等待检查|Current v{0} · Waiting to check|現在 v{0} · 確認待ち|현재 v{0} · 확인 대기
checkingVersion|当前 v{0} · 正在检查 GitHub…|Current v{0} · Checking GitHub…|現在 v{0} · GitHub を確認中…|현재 v{0} · GitHub 확인 중…
upToDate|当前 v{0} · 最新 v{1} · 已是最新版|Current v{0} · Latest v{1} · Up to date|現在 v{0} · 最新 v{1} · 最新版です|현재 v{0} · 최신 v{1} · 최신 버전입니다
newVersion|当前 v{0} · 最新 v{1} · 有新版本，请访问最新发布|Current v{0} · Latest v{1} · Update available; open latest release|現在 v{0} · 最新 v{1} · 更新があります。最新版を開いてください|현재 v{0} · 최신 v{1} · 새 버전이 있습니다. 최신 릴리스를 여세요
ahead|当前 v{0} · GitHub 最新 v{1} · 当前版本较新|Current v{0} · GitHub latest v{1} · Local version is newer|現在 v{0} · GitHub 最新 v{1} · ローカル版が新しいです|현재 v{0} · GitHub 최신 v{1} · 현재 버전이 더 최신입니다
checkUnavailable|当前 v{0} · GitHub 无法连接或核对；请通过百度网盘手动比较文件版本|Current v{0} · GitHub check unavailable; compare versioned files on Baidu mirror|現在 v{0} · GitHub を確認できません。Baidu ミラーでファイルのバージョンを確認してください|현재 v{0} · GitHub 확인 불가. 바이두 미러의 파일 버전을 확인하세요
openLinkFail|无法打开网页，请手动访问：{0}|Could not open the page. Visit: {0}|ページを開けません。次の URL にアクセスしてください：{0}|페이지를 열 수 없습니다. 다음 URL로 이동하세요: {0}";
            foreach(var line in table.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
                var cells=line.Split('|');if(cells.Length!=5||cells.Skip(1).Any(String.IsNullOrWhiteSpace))throw new Exception("Invalid translation: "+cells[0]);
                Texts.Add(cells[0],cells.Skip(1).ToArray());
            }
        }
        public static string T(string key,params object[] args){
            var template=Texts[key][Current];
            return args.Length==0?template:String.Format(System.Globalization.CultureInfo.GetCultureInfo(Codes[Current]),template,args);
        }
        public static int Find(string code){return Array.FindIndex(Codes,c=>String.Equals(c,code,StringComparison.OrdinalIgnoreCase));}
        public static string SettingsPath {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FMFaceConverter","language.txt");}}
        public static int Load(string path){try{return Find(File.ReadAllText(path).Trim());}catch{return -1;}}
        public static bool Save(string path,int language){try{Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,Codes[language],new UTF8Encoding(false));return true;}catch{return false;}}
        public static void ValidateAll(){
            foreach(var key in Texts.Keys)foreach(var v in Texts[key]){
                if(String.IsNullOrWhiteSpace(v))throw new Exception("Missing translation: "+key);
                String.Format(v, 1,2,3,4);
            }
        }
    }
    sealed class LanguageDialog:Form {
        public int SelectedLanguage=-1;
        public LanguageDialog(){
            Text="Select language / 选择语言 / 言語選択 / 언어 선택";
            Font=new Font("Segoe UI",11F);StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedDialog;MinimizeBox=false;MaximizeBox=false;ClientSize=new Size(460,300);BackColor=Color.FromArgb(244,247,249);
            var panel=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(22),RowCount=6,ColumnCount=1};
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute,43));panel.RowStyles.Add(new RowStyle(SizeType.Absolute,33));
            for(int i=0;i<4;i++)panel.RowStyles.Add(new RowStyle(SizeType.Percent,25));
            panel.Controls.Add(new Label{Text="FM Face Converter",Font=new Font("Segoe UI",18F,FontStyle.Bold),Dock=DockStyle.Fill},0,0);
            panel.Controls.Add(new Label{Text="选择语言 · Select language · 言語選択 · 언어 선택",Dock=DockStyle.Fill,Font=new Font("Segoe UI",10F)},0,1);
            for(int i=0;i<L.Names.Length;i++){
                int n=i;
                var b=new Button{Text=L.Names[i],Dock=DockStyle.Fill,BackColor=Color.White,FlatStyle=FlatStyle.Flat,Margin=new Padding(0,3,0,3),Font=new Font("Segoe UI",11F,FontStyle.Bold)};
                b.FlatAppearance.BorderColor=Color.FromArgb(203,213,221);
                b.Click+=(s,e)=>{SelectedLanguage=n;DialogResult=DialogResult.OK;Close();};
                panel.Controls.Add(b,0,i+2);
            }
            Controls.Add(panel);
        }
    }
    static class UpdateChecker {
        public const string Current="1.3.0";
        public const string Project="https://github.com/MiZuki7021/FM-Face-Converter";
        public const string Latest=Project+"/releases/latest";
        public const string Mirror="https://pan.baidu.com/s/52H46U1Zw3IW8xSKaE3LG0Q";
        const string Api="https://api.github.com/repos/MiZuki7021/FM-Face-Converter/releases/latest";
        [System.Runtime.Serialization.DataContract]
        private sealed class Release { [System.Runtime.Serialization.DataMember(Name="tag_name")] public string Tag {get;set;} }
        public static Version ParseTag(string tag) {
            if(String.IsNullOrEmpty(tag)||!Regex.IsMatch(tag,@"^v?[0-9]+\.[0-9]+\.[0-9]+$")) throw new FormatException("Invalid release version.");
            Version v;if(!Version.TryParse(tag.TrimStart('v'),out v))throw new FormatException("Invalid release version.");return v;
        }
        public static string Compare(string remote) {int c=ParseTag(Current).CompareTo(ParseTag(remote));return c<0?"newVersion":c>0?"ahead":"upToDate";}
        public static string FetchLatest() {
            // The only automatic network request is the public GitHub release metadata. No image or UID is sent.
            System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
            var r=(System.Net.HttpWebRequest)System.Net.WebRequest.Create(Api);r.Method="GET";r.UserAgent="FM-Face-Converter/"+Current;r.Accept="application/vnd.github+json";r.Timeout=7000;r.ReadWriteTimeout=7000;
            using(var response=r.GetResponse())using(var stream=response.GetResponseStream()){
                var release=(Release)new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(Release)).ReadObject(stream);
                return ParseTag(release.Tag).ToString(3);
            }
        }
        public static void SelfTest(){
            if(Compare("v1.3.0")!="upToDate"||Compare("v1.10.0")!="newVersion"||Compare("v1.2.9")!="ahead")throw new Exception("Version comparison failed");
            try{ParseTag("not-a-version");throw new Exception("Version parse accepted invalid tag");}catch(FormatException){}
        }
    }

    class MainForm:Form {
        TextBox src=new TextBox(),dst=new TextBox(),log=new TextBox();
        Button pickSrc=new Button(),pickDst=new Button(),scan=new Button(),start=new Button(),cancel=new Button(),open=new Button();
        CheckBox recursive=new CheckBox(); ComboBox language=new ComboBox();
        DataGridView preview=new DataGridView();
        Label stats=new Label(),status=new Label(),title=new Label(),subtitle=new Label(),sourceLabel=new Label(),destLabel=new Label(),footer=new Label();
        LinkLabel githubLink=new LinkLabel(),latestLink=new LinkLabel(),mirrorLink=new LinkLabel(),checkLink=new LinkLabel();
        Label updateStatus=new Label();
        bool checking=false; string checkState="checkIdle",remoteVersion="";
        ProgressBar progress=new ProgressBar();
        string source,dest; Plan plan;bool busy;CancellationTokenSource cts;
        readonly string prefs;
        readonly Color green=Color.FromArgb(22,104,83), ink=Color.FromArgb(28,45,57), muted=Color.FromArgb(84,102,118);
        public MainForm(string settingsPath) {
            prefs=settingsPath;StartPosition=FormStartPosition.CenterScreen;Size=new Size(990,740);MinimumSize=new Size(910,680);
            Font=new Font("Segoe UI",10F);BackColor=Color.FromArgb(244,247,249);ForeColor=ink;AutoScaleMode=AutoScaleMode.Font;
            var main=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=10,Padding=new Padding(18),BackColor=BackColor};
            main.RowStyles.Add(new RowStyle(SizeType.Absolute,90));main.RowStyles.Add(new RowStyle(SizeType.Absolute,91));main.RowStyles.Add(new RowStyle(SizeType.Absolute,44));main.RowStyles.Add(new RowStyle(SizeType.Absolute,32));main.RowStyles.Add(new RowStyle(SizeType.Percent,60));main.RowStyles.Add(new RowStyle(SizeType.Absolute,52));main.RowStyles.Add(new RowStyle(SizeType.Percent,40));main.RowStyles.Add(new RowStyle(SizeType.Absolute,42));main.RowStyles.Add(new RowStyle(SizeType.Absolute,33));main.RowStyles.Add(new RowStyle(SizeType.Absolute,34));
            Controls.Add(main);
            var header=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2};header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,160));header.RowStyles.Add(new RowStyle(SizeType.Absolute,44));header.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            title.Font=new Font(Font.FontFamily,20F,FontStyle.Bold);title.Dock=DockStyle.Fill;title.TextAlign=ContentAlignment.MiddleLeft;
            subtitle.Dock=DockStyle.Fill;subtitle.ForeColor=muted;subtitle.TextAlign=ContentAlignment.MiddleLeft;
            language.DropDownStyle=ComboBoxStyle.DropDownList;language.Items.AddRange(L.Names);language.SelectedIndex=L.Current;language.Dock=DockStyle.Top;language.Margin=new Padding(4,6,1,0);
            header.Controls.Add(title,0,0);header.Controls.Add(language,1,0);header.Controls.Add(subtitle,0,1);header.SetColumnSpan(subtitle,2);main.Controls.Add(header,0,0);
            var paths=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=2,BackColor=Color.White,Padding=new Padding(8)};
            paths.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,126));paths.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));paths.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,116));paths.RowStyles.Add(new RowStyle(SizeType.Percent,50));paths.RowStyles.Add(new RowStyle(SizeType.Percent,50));
            src.ReadOnly=dst.ReadOnly=true;src.Dock=dst.Dock=DockStyle.Fill;src.Margin=dst.Margin=new Padding(3,5,4,3);
            StyleButton(pickSrc,false);StyleButton(pickDst,false);pickSrc.Dock=pickDst.Dock=DockStyle.Fill;
            sourceLabel.Dock=destLabel.Dock=DockStyle.Fill;sourceLabel.TextAlign=destLabel.TextAlign=ContentAlignment.MiddleLeft;
            paths.Controls.Add(sourceLabel,0,0);paths.Controls.Add(src,1,0);paths.Controls.Add(pickSrc,2,0);
            paths.Controls.Add(destLabel,0,1);paths.Controls.Add(dst,1,1);paths.Controls.Add(pickDst,2,1);main.Controls.Add(paths,0,1);
            var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.LeftToRight,WrapContents=false,Padding=new Padding(0,4,0,0)};
            recursive.AutoSize=true;recursive.Margin=new Padding(1,8,16,3);
            StyleButton(scan,false);StyleButton(start,true);StyleButton(cancel,false);StyleButton(open,false);
            actions.Controls.AddRange(new Control[]{recursive,scan,start,cancel,open});main.Controls.Add(actions,0,2);
            stats.Dock=DockStyle.Fill;stats.TextAlign=ContentAlignment.MiddleLeft;stats.Font=new Font(Font.FontFamily,10F,FontStyle.Bold);main.Controls.Add(stats,0,3);
            preview.Dock=DockStyle.Fill;preview.BackgroundColor=Color.White;preview.BorderStyle=BorderStyle.FixedSingle;preview.RowHeadersVisible=false;preview.AllowUserToAddRows=false;preview.AllowUserToDeleteRows=false;preview.ReadOnly=true;preview.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;preview.SelectionMode=DataGridViewSelectionMode.FullRowSelect;preview.MultiSelect=false;preview.ColumnHeadersHeight=32;preview.RowTemplate.Height=29;preview.Columns.Add("from","");preview.Columns.Add("to","");preview.Columns.Add("uid","");preview.Columns[0].FillWeight=43;preview.Columns[1].FillWeight=36;preview.Columns[2].FillWeight=21;main.Controls.Add(preview,0,4);
            var bar=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=1};bar.RowStyles.Add(new RowStyle(SizeType.Absolute,29));bar.RowStyles.Add(new RowStyle(SizeType.Percent,100));status.Dock=DockStyle.Fill;status.TextAlign=ContentAlignment.MiddleLeft;progress.Dock=DockStyle.Fill;bar.Controls.Add(status,0,0);bar.Controls.Add(progress,0,1);main.Controls.Add(bar,0,5);
            log.Dock=DockStyle.Fill;log.Multiline=true;log.ReadOnly=true;log.ScrollBars=ScrollBars.Both;log.WordWrap=false;log.BackColor=Color.White;main.Controls.Add(log,0,6);
            footer.Dock=DockStyle.Fill;footer.TextAlign=ContentAlignment.MiddleLeft;footer.ForeColor=muted;main.Controls.Add(footer,0,7);
            var links=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.LeftToRight,WrapContents=true,Padding=new Padding(0,1,0,0)};
            githubLink.Text="GitHub: github.com/MiZuki7021/FM-Face-Converter";
            foreach(var link in new[]{githubLink,latestLink,mirrorLink,checkLink}){link.AutoSize=true;link.Margin=new Padding(0,3,12,2);link.LinkColor=green;link.ActiveLinkColor=green;links.Controls.Add(link);}
            main.Controls.Add(links,0,8);updateStatus.Dock=DockStyle.Fill;updateStatus.ForeColor=muted;updateStatus.TextAlign=ContentAlignment.MiddleLeft;main.Controls.Add(updateStatus,0,9);
            githubLink.LinkClicked+=(s,e)=>OpenUrl(UpdateChecker.Project);latestLink.LinkClicked+=(s,e)=>OpenUrl(UpdateChecker.Latest);mirrorLink.LinkClicked+=(s,e)=>OpenUrl(UpdateChecker.Mirror);checkLink.LinkClicked+=async(s,e)=>await CheckUpdatesAsync();
            Shown+=async(s,e)=>await CheckUpdatesAsync();
            pickSrc.Click+=(s,e)=>Choose(true);pickDst.Click+=(s,e)=>Choose(false);recursive.CheckedChanged+=(s,e)=>ClearPlan();scan.Click+=async(s,e)=>await ScanAsync();start.Click+=async(s,e)=>await ConvertAsync();cancel.Click+=(s,e)=>{if(cts!=null){cts.Cancel();cancel.Enabled=false;status.Text=L.T("stopping");}};
            open.Click+=(s,e)=>{if(Directory.Exists(dest))Process.Start("explorer.exe","\""+dest+"\"");};
            FormClosing+=(s,e)=>{if(busy){e.Cancel=true;MessageBox.Show(L.T("busyClose"),L.T("app"),MessageBoxButtons.OK,MessageBoxIcon.Information);}};
            language.SelectedIndexChanged+=(s,e)=>{if(language.SelectedIndex<0)return;L.Current=language.SelectedIndex;ApplyLanguage();ClearPlan();if(!L.Save(prefs,L.Current))MessageBox.Show(L.T("prefsFail"),L.T("app"));};
            ApplyLanguage();ClearPlan();
        }
        void ApplyLanguage(){
            Text=L.T("app");title.Text=L.T("title");subtitle.Text=L.T("subtitle");sourceLabel.Text=L.T("source");destLabel.Text=L.T("destination");
            language.AccessibleName=L.T("language");pickSrc.Text=pickDst.Text=L.T("browse");
            src.Text=source??L.T("notselected");dst.Text=dest??L.T("emptyfolder");recursive.Text=L.T("recursive");scan.Text=L.T("scan");start.Text=L.T("convert");cancel.Text=L.T("stop");open.Text=L.T("open");
            preview.Columns[0].HeaderText=L.T("original");preview.Columns[1].HeaderText=L.T("output");preview.Columns[2].HeaderText=L.T("uid");footer.Text=L.T("footer");latestLink.Text=L.T("latestRelease");mirrorLink.Text=L.T("baiduMirror");checkLink.Text=L.T("checkNow");RenderUpdateStatus();
        }
        void OpenUrl(string url){try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch{MessageBox.Show(L.T("openLinkFail",url),L.T("app"),MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
        void RenderUpdateStatus(){updateStatus.Text=L.T(checkState,UpdateChecker.Current,remoteVersion);}
        async Task CheckUpdatesAsync(){
            if(checking)return;checking=true;checkState="checkingVersion";RenderUpdateStatus();
            try{var remote=await Task.Run(()=>UpdateChecker.FetchLatest());if(IsDisposed||Disposing)return;remoteVersion=remote;checkState=UpdateChecker.Compare(remote);}
            catch{if(IsDisposed||Disposing)return;remoteVersion="";checkState="checkUnavailable";}
            finally{checking=false;if(!IsDisposed&&!Disposing)RenderUpdateStatus();}
        }

        void StyleButton(Button b,bool primary){b.AutoSize=false;b.Size=new Size(128,32);b.Margin=new Padding(3,2,3,2);b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderColor=Color.FromArgb(203,213,221);b.BackColor=primary?green:Color.White;b.ForeColor=primary?Color.White:ink;b.Cursor=Cursors.Hand;}
        void Choose(bool isSource){using(var dlg=new FolderBrowserDialog{Description=L.T(isSource?"chooseSource":"chooseDest"),ShowNewFolderButton=!isSource}){if(dlg.ShowDialog(this)==DialogResult.OK){if(isSource){source=dlg.SelectedPath;src.Text=source;ClearPlan();}else{dest=dlg.SelectedPath;dst.Text=dest;}RefreshControls();}}}
        void ClearPlan(){plan=null;preview.Rows.Clear();stats.Text=L.T("stats",0,0,0);log.Clear();progress.Value=0;status.Text=L.T(String.IsNullOrEmpty(source)?"waiting":"rescan");RefreshControls();}
        void RefreshControls(){pickSrc.Enabled=pickDst.Enabled=recursive.Enabled=language.Enabled=!busy;scan.Enabled=!busy&&Directory.Exists(source);start.Enabled=!busy&&plan!=null&&plan.Items.Count>0&&Directory.Exists(dest);cancel.Enabled=cts!=null&&!cts.IsCancellationRequested;open.Enabled=!busy&&Directory.Exists(dest);}
        async Task ScanAsync(){
            busy=true;plan=null;RefreshControls();status.Text=L.T("scanning");preview.Rows.Clear();log.Clear();
            try{var root=source;var recurse=recursive.Checked;plan=await Task.Run(()=>Engine.Scan(root,recurse));foreach(var e in plan.Items.Take(150))preview.Rows.Add(e.Relative,e.OutputName,e.UID);stats.Text=L.T("stats",plan.Items.Count,plan.ConflictCount,plan.Ignored);status.Text=L.T("scanDone",Math.Min(150,plan.Items.Count));log.Text=String.Join(Environment.NewLine,plan.Conflicts);}
            catch(Exception ex){status.Text=L.T("scanFail",ex.Message);}
            finally{busy=false;RefreshControls();}
        }
        async Task ConvertAsync(){
            try{Engine.CheckOutput(source,dest);}catch(Exception e){MessageBox.Show(e.Message,L.T("checkOutput"),MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
            busy=true;cts=new CancellationTokenSource();RefreshControls();var token=cts.Token;var current=plan;var output=dest;
            // Change the language only between jobs, not while background work uses localized messages.
            progress.Minimum=0;progress.Maximum=Math.Max(1,current.Items.Count);progress.Value=0;status.Text=L.T("converting");log.Text=String.Join(Environment.NewLine,current.Conflicts);
            int processed=0,failed=0;var ok=new List<string>();var errors=new List<string>();
            try {
                await Task.Run(()=>{
                    foreach(var item in current.Items){
                        if(token.IsCancellationRequested)break;
                        try{Engine.ConvertPng(item.Path,System.IO.Path.Combine(output,item.OutputName));ok.Add(item.UID);}
                        catch(Exception ex){failed++;if(errors.Count<200)errors.Add(item.Relative+": "+ex.Message);}
                        processed++;
                        if(processed%25==0||processed==1||processed==current.Items.Count){
                            int p=processed,n=ok.Count,f=failed;
                            BeginInvoke((Action)(()=>{progress.Value=p;status.Text=L.T("processing",p,current.Items.Count,n,f);}));
                        }
                    }
                    if(ok.Count>0)Engine.WriteXml(output,ok);
                });
                progress.Value=processed;status.Text=L.T("result",L.T(token.IsCancellationRequested?"stopped":"done"),ok.Count,failed,current.Items.Count-processed);
                if(ok.Count>0)log.AppendText(Environment.NewLine+L.T("xmlDone",ok.Count));else log.AppendText(Environment.NewLine+L.T("xmlNone"));
                if(failed>0)log.AppendText(Environment.NewLine+String.Join(Environment.NewLine,errors)+(failed>errors.Count?Environment.NewLine+L.T("moreErrors"):""));
            }catch(Exception e){status.Text=L.T("processStopped",e.Message);log.AppendText(Environment.NewLine+L.T("checkXml",ok.Count));}
            finally{cts.Dispose();cts=null;busy=false;RefreshControls();}
        }
        internal void TestSwitchLanguage(int i){language.SelectedIndex=i;if(Text!=L.T("app")||scan.Text!=L.T("scan"))throw new Exception("UI language switch failed");}
    }
    static class Program {
        [STAThread]static int Main(string[] args){
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            if(args.Length==2&&args[0]=="--self-test"){try{
                Directory.CreateDirectory(args[1]);string prefs=Path.Combine(args[1],"isolated-settings","language.txt");
                L.ValidateAll();UpdateChecker.SelfTest();
                if(L.Load(prefs)!=-1)throw new Exception("Expected first-launch language prompt");
                using(var dialog=new LanguageDialog()){dialog.CreateControl();if(dialog.SelectedLanguage!=-1)throw new Exception("Language selected before explicit choice");}
                for(int i=0;i<L.Codes.Length;i++){
                    if(!L.Save(prefs,i)||L.Load(prefs)!=i)throw new Exception("Language preference round-trip failed: "+L.Codes[i]);
                    L.Current=i;using(var form=new MainForm(prefs)){form.CreateControl();form.TestSwitchLanguage((i+1)%L.Codes.Length);if(L.Load(prefs)!=(i+1)%L.Codes.Length)throw new Exception("Live change not saved");}
                }
                L.Current=0;int result=Engine.SelfTest(args[1]);File.AppendAllText(Path.Combine(args[1],"PASS.txt"),Environment.NewLine+"PASS: four complete translations, first-launch dialog constructed, preference persistence, four language UI constructions, live changes and version comparison.");return result;
            }catch(Exception e){try{File.WriteAllText(Path.Combine(args[1],"FAIL.txt"),e.ToString());}catch{}return 1;}}
            string settings=L.SettingsPath;int chosen=L.Load(settings);
            if(chosen<0){using(var dialog=new LanguageDialog()){if(dialog.ShowDialog()!=DialogResult.OK||dialog.SelectedLanguage<0)return 0;chosen=dialog.SelectedLanguage;}
                L.Current=chosen;if(!L.Save(settings,chosen))MessageBox.Show(L.T("prefsFail"),L.T("app"),MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }else L.Current=chosen;
            Application.Run(new MainForm(settings));return 0;
        }
    }
}
