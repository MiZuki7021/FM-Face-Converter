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
[assembly: AssemblyVersion("1.1.0.0")]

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
                    if(p.Conflicts.Count<100)p.Conflicts.Add("UID 冲突 "+g.Key+"："+String.Join("、",g.Value.Select(e=>e.Relative)));
                }
            }
            p.Items.Sort((a,b)=>CompareUID(a.UID,b.UID));
            return p;
        }
        public static string Normalize(string p){return System.IO.Path.GetFullPath(p).TrimEnd(System.IO.Path.DirectorySeparatorChar,System.IO.Path.AltDirectorySeparatorChar)+System.IO.Path.DirectorySeparatorChar;}
        public static void CheckOutput(string source,string dest) {
            var a=Normalize(source);var b=Normalize(dest);
            if(b.StartsWith(a,StringComparison.OrdinalIgnoreCase))throw new IOException("输出目录不能与来源相同，也不能位于来源目录内。");
            if(!Directory.Exists(dest))throw new IOException("输出目录不存在。");
            if(Directory.EnumerateFileSystemEntries(dest).Any())throw new IOException("输出目录不为空。请选择新的空文件夹，防止覆盖已有文件。");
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
                if(decoder.Frames.Count==0)throw new IOException("图片没有可解码的帧");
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
    class MainForm:Form {
        TextBox src=new TextBox(),dst=new TextBox(),log=new TextBox();
        Button pickSrc=new Button(),pickDst=new Button(),scan=new Button(),start=new Button(),cancel=new Button(),open=new Button();
        CheckBox recursive=new CheckBox();
        DataGridView preview=new DataGridView();
        Label stats=new Label(),status=new Label();
        ProgressBar progress=new ProgressBar();
        string source,dest; Plan plan;bool busy;CancellationTokenSource cts;
        readonly Color green=Color.FromArgb(22,104,83), ink=Color.FromArgb(28,45,57), muted=Color.FromArgb(84,102,118);
        public MainForm() {
            Text="FM 头像批量转换工具";StartPosition=FormStartPosition.CenterScreen;Size=new Size(920,720);MinimumSize=new Size(780,660);
            Font=new Font("Microsoft YaHei UI",10F);BackColor=Color.FromArgb(244,247,249);ForeColor=ink;
            var main=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=8,Padding=new Padding(18),BackColor=BackColor};
            main.RowStyles.Add(new RowStyle(SizeType.Absolute,64));main.RowStyles.Add(new RowStyle(SizeType.Absolute,91));main.RowStyles.Add(new RowStyle(SizeType.Absolute,44));main.RowStyles.Add(new RowStyle(SizeType.Absolute,32));main.RowStyles.Add(new RowStyle(SizeType.Percent,60));main.RowStyles.Add(new RowStyle(SizeType.Absolute,52));main.RowStyles.Add(new RowStyle(SizeType.Percent,40));main.RowStyles.Add(new RowStyle(SizeType.Absolute,38));
            Controls.Add(main);
            var title=new Label{Text="FM 头像批量转换",Font=new Font(Font.FontFamily,20F,FontStyle.Bold),AutoSize=true,Location=new Point(0,0)};
            var sub=new Label{Text="将头像转换为 face_UID.png，保留 r- 前缀，并生成 config.xml",ForeColor=muted,AutoSize=true,Location=new Point(2,38)};
            var header=new Panel{Dock=DockStyle.Fill};header.Controls.Add(title);header.Controls.Add(sub);main.Controls.Add(header,0,0);
            var paths=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=2,BackColor=Color.White,Padding=new Padding(8)};
            paths.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,100));paths.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));paths.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,112));paths.RowStyles.Add(new RowStyle(SizeType.Percent,50));paths.RowStyles.Add(new RowStyle(SizeType.Percent,50));
            src.ReadOnly=dst.ReadOnly=true;src.Dock=dst.Dock=DockStyle.Fill;src.Margin=dst.Margin=new Padding(3,5,4,3);
            src.Text="尚未选择";dst.Text="选择独立的空文件夹";
            StyleButton(pickSrc,"浏览…",false);StyleButton(pickDst,"浏览…",false);pickSrc.Dock=pickDst.Dock=DockStyle.Fill;
            paths.Controls.Add(new Label{Text="头像来源",TextAlign=ContentAlignment.MiddleLeft,Dock=DockStyle.Fill},0,0);
            paths.Controls.Add(src,1,0);paths.Controls.Add(pickSrc,2,0);
            paths.Controls.Add(new Label{Text="输出目录",TextAlign=ContentAlignment.MiddleLeft,Dock=DockStyle.Fill},0,1);
            paths.Controls.Add(dst,1,1);paths.Controls.Add(pickDst,2,1);main.Controls.Add(paths,0,1);
            var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.LeftToRight,WrapContents=false,Padding=new Padding(0,4,0,0)};
            recursive.Text="扫描子文件夹";recursive.AutoSize=true;recursive.Margin=new Padding(1,8,16,3);
            StyleButton(scan,"扫描并预览",false);StyleButton(start,"开始转换",true);StyleButton(cancel,"停止",false);StyleButton(open,"打开输出",false);
            actions.Controls.AddRange(new Control[]{recursive,scan,start,cancel,open});main.Controls.Add(actions,0,2);
            stats.Text="可转换 0    |    冲突跳过 0    |    忽略 0";stats.Dock=DockStyle.Fill;stats.TextAlign=ContentAlignment.MiddleLeft;stats.Font=new Font(Font.FontFamily,10F,FontStyle.Bold);main.Controls.Add(stats,0,3);
            preview.Dock=DockStyle.Fill;preview.BackgroundColor=Color.White;preview.BorderStyle=BorderStyle.FixedSingle;preview.RowHeadersVisible=false;preview.AllowUserToAddRows=false;preview.AllowUserToDeleteRows=false;preview.ReadOnly=true;preview.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;preview.SelectionMode=DataGridViewSelectionMode.FullRowSelect;preview.MultiSelect=false;preview.ColumnHeadersHeight=32;preview.RowTemplate.Height=29;preview.Columns.Add("from","原文件");preview.Columns.Add("to","输出名");preview.Columns.Add("uid","游戏 UID");preview.Columns[0].FillWeight=43;preview.Columns[1].FillWeight=36;preview.Columns[2].FillWeight=21;main.Controls.Add(preview,0,4);
            var bar=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=1};bar.RowStyles.Add(new RowStyle(SizeType.Absolute,29));bar.RowStyles.Add(new RowStyle(SizeType.Percent,100));status.Dock=DockStyle.Fill;status.TextAlign=ContentAlignment.MiddleLeft;status.Text="等待选择目录。";progress.Dock=DockStyle.Fill;bar.Controls.Add(status,0,0);bar.Controls.Add(progress,0,1);main.Controls.Add(bar,0,5);
            log.Dock=DockStyle.Fill;log.Multiline=true;log.ReadOnly=true;log.ScrollBars=ScrollBars.Both;log.WordWrap=false;log.BackColor=Color.White;main.Controls.Add(log,0,6);
            var footer=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,ForeColor=muted,Text="原图不覆盖 · 保留原尺寸 · 同 UID 冲突先跳过 · 仅将成功转换的头像写入 XML"};main.Controls.Add(footer,0,7);
            pickSrc.Click+=(s,e)=>Choose(true);pickDst.Click+=(s,e)=>Choose(false);recursive.CheckedChanged+=(s,e)=>ClearPlan();scan.Click+=async(s,e)=>await ScanAsync();start.Click+=async(s,e)=>await ConvertAsync();cancel.Click+=(s,e)=>{if(cts!=null){cts.Cancel();cancel.Enabled=false;status.Text="正在完成当前图片，随后停止…";}};
            open.Click+=(s,e)=>{if(Directory.Exists(dest))Process.Start("explorer.exe","\""+dest+"\"");};
            FormClosing+=(s,e)=>{if(busy){e.Cancel=true;MessageBox.Show("任务正在运行，请先停止并等待当前操作结束。","FM 头像转换",MessageBoxButtons.OK,MessageBoxIcon.Information);}};
            RefreshControls();
        }
        void StyleButton(Button b,string text,bool primary){b.Text=text;b.AutoSize=false;b.Size=new Size(108,32);b.Margin=new Padding(3,2,3,2);b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderColor=Color.FromArgb(203,213,221);b.BackColor=primary?green:Color.White;b.ForeColor=primary?Color.White:ink;b.Cursor=Cursors.Hand;}
        void Choose(bool isSource){using(var dlg=new FolderBrowserDialog{Description=isSource?"请选择包含头像的目录":"请选择或新建空的输出目录",ShowNewFolderButton=!isSource}){if(dlg.ShowDialog(this)==DialogResult.OK){if(isSource){source=dlg.SelectedPath;src.Text=source;ClearPlan();}else{dest=dlg.SelectedPath;dst.Text=dest;}RefreshControls();}}}
        void ClearPlan(){plan=null;preview.Rows.Clear();stats.Text="可转换 0    |    冲突跳过 0    |    忽略 0";log.Clear();progress.Value=0;status.Text="请扫描来源目录。";RefreshControls();}
        void RefreshControls(){pickSrc.Enabled=pickDst.Enabled=recursive.Enabled=!busy;scan.Enabled=!busy&&Directory.Exists(source);start.Enabled=!busy&&plan!=null&&plan.Items.Count>0&&Directory.Exists(dest);cancel.Enabled=cts!=null&&!cts.IsCancellationRequested;open.Enabled=!busy&&Directory.Exists(dest);}
        async Task ScanAsync(){
            busy=true;plan=null;RefreshControls();status.Text="正在扫描…";preview.Rows.Clear();log.Clear();
            try{var root=source;var recurse=recursive.Checked;plan=await Task.Run(()=>Engine.Scan(root,recurse));foreach(var e in plan.Items.Take(150))preview.Rows.Add(e.Relative,e.OutputName,e.UID);stats.Text=String.Format("可转换 {0:N0}    |    冲突跳过 {1:N0}    |    忽略 {2:N0}",plan.Items.Count,plan.ConflictCount,plan.Ignored);status.Text="扫描完成。预览显示前 "+Math.Min(150,plan.Items.Count)+" 项。";log.Text=String.Join(Environment.NewLine,plan.Conflicts);}
            catch(Exception ex){status.Text="扫描失败："+ex.Message;}
            finally{busy=false;RefreshControls();}
        }
        async Task ConvertAsync(){
            try{Engine.CheckOutput(source,dest);}catch(Exception e){MessageBox.Show(e.Message,"输出目录检查",MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
            busy=true;cts=new CancellationTokenSource();RefreshControls();var token=cts.Token;var current=plan;var output=dest;
            progress.Minimum=0;progress.Maximum=Math.Max(1,current.Items.Count);progress.Value=0;status.Text="正在转换…";log.Text=String.Join(Environment.NewLine,current.Conflicts);
            int processed=0,failed=0;var ok=new List<string>();var errors=new List<string>();
            try {
                await Task.Run(()=>{
                    foreach(var item in current.Items){
                        if(token.IsCancellationRequested)break;
                        try{Engine.ConvertPng(item.Path,System.IO.Path.Combine(output,item.OutputName));ok.Add(item.UID);}
                        catch(Exception ex){failed++;if(errors.Count<200)errors.Add(item.Relative+"："+ex.Message);}
                        processed++;
                        if(processed%25==0||processed==1||processed==current.Items.Count){
                            int p=processed,n=ok.Count,f=failed;
                            BeginInvoke((Action)(()=>{progress.Value=p;status.Text=String.Format("已处理 {0:N0}/{1:N0}，成功 {2:N0}，失败 {3:N0}",p,current.Items.Count,n,f);}));
                        }
                    }
                    if(ok.Count>0)Engine.WriteXml(output,ok);
                });
                progress.Value=processed;status.Text=String.Format("{0} 成功 {1:N0}，失败 {2:N0}，未处理 {3:N0}。",token.IsCancellationRequested?"已停止。":"转换完成。",ok.Count,failed,current.Items.Count-processed);
                if(ok.Count>0)log.AppendText(Environment.NewLine+"已生成 config.xml（"+ok.Count.ToString("N0")+" 条记录）。");else log.AppendText(Environment.NewLine+"没有成功转换的头像，未生成 XML。");
                if(failed>0)log.AppendText(Environment.NewLine+String.Join(Environment.NewLine,errors)+(failed>errors.Count?Environment.NewLine+"其余错误未显示。":""));
            }catch(Exception e){status.Text="处理停止："+e.Message;log.AppendText(Environment.NewLine+"已输出 "+ok.Count+" 张；请检查 XML 是否成功生成。");}
            finally{cts.Dispose();cts=null;busy=false;RefreshControls();}
        }
    }
    static class Program {
        [STAThread]static int Main(string[] args){
            if(args.Length==2&&args[0]=="--self-test"){try{Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);using(var form=new MainForm()){form.CreateControl();}return Engine.SelfTest(args[1]);}catch(Exception e){try{File.WriteAllText(Path.Combine(args[1],"FAIL.txt"),e.ToString());}catch{}return 1;}}
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());return 0;
        }
    }
}

