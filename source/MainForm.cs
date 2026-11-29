using System;
using System.IO;
using System.Drawing;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Threading;
using Timer = System.Windows.Forms.Timer;
using System.Windows.Forms;

namespace WcyTea {
public sealed class MainForm : Form {
    readonly Color Navy=Color.FromArgb(20,34,54),Teal=Color.FromArgb(0,126,133),Ink=Color.FromArgb(31,48,66);
    readonly Dictionary<string,AlgorithmPage> pages=new Dictionary<string,AlgorithmPage>();
    readonly ToolTip tip=new ToolTip {AutoPopDelay=20000};
    TableLayoutPanel root;
    Panel pageHost;
    ComboBox family,algorithm,inputFormat,outputFormat;
    TextBox input,output;
    Label title,subtitle,status,resultInfo,inputInfo;
    GroupBox inputGroup;
    FlowLayoutPanel commands,tools;
    Button run,copy,save,transfer,cancel;
    CancellationTokenSource cancellation;
    bool stale;
    AlgorithmPage page;
    byte[] result;
    bool busy,changing,resultBig;
    public bool ShowErrors=true;
    public ErrorInfo LastProblem;
    public MainForm() {
        Text="decode";Font=new Font("Microsoft YaHei UI",9F);BackColor=Color.FromArgb(242,246,249);ForeColor=Ink;
        ClientSize=new Size(1160,900);MinimumSize=new Size(1000,720);StartPosition=FormStartPosition.CenterScreen;AutoScaleMode=AutoScaleMode.Dpi;
        try{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}
        root=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=7,Padding=new Padding(18,0,18,8)};
        foreach(int h in new[]{80,48,255})root.RowStyles.Add(new RowStyle(SizeType.Absolute,h));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        foreach(int h in new[]{50,56,32})root.RowStyles.Add(new RowStyle(SizeType.Absolute,h));Controls.Add(root);
        var head=new TableLayoutPanel {Dock=DockStyle.Fill,BackColor=Navy,ColumnCount=1,RowCount=2,Padding=new Padding(22,3,10,3),Margin=new Padding(0,0,0,8)};
        head.RowStyles.Add(new RowStyle(SizeType.Percent,60));head.RowStyles.Add(new RowStyle(SizeType.Percent,40));
        title=new Label {Dock=DockStyle.Fill,Font=new Font("Microsoft YaHei UI",17,FontStyle.Bold),ForeColor=Color.White,TextAlign=ContentAlignment.MiddleLeft};
        subtitle=new Label {Dock=DockStyle.Fill,Font=new Font("Microsoft YaHei UI",8.5F),ForeColor=Color.FromArgb(175,206,219),Text="DECODE   /   本地处理 · TEA 系列 · RC4 · AES · 多进制输入 · 标准 / 魔改模式",TextAlign=ContentAlignment.MiddleLeft};
        head.Controls.Add(title,0,0);head.Controls.Add(subtitle,0,1);root.Controls.Add(head,0,0);
        var nav=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=5,Margin=new Padding(0)};
        nav.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,64));nav.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,260));nav.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,64));nav.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,260));nav.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        family=AlgorithmPage.Choice(Catalog.Families);algorithm=AlgorithmPage.Choice(Catalog.Algorithms[0]);nav.Controls.Add(LabelFor("分类"),0,0);nav.Controls.Add(family,1,0);nav.Controls.Add(LabelFor("算法"),2,0);nav.Controls.Add(algorithm,3,0);
        nav.Controls.Add(new Label {Text="切换算法即可更换界面",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleRight,ForeColor=Teal},4,0);root.Controls.Add(nav,0,1);
        pageHost=new Panel {Dock=DockStyle.Fill,Margin=new Padding(0,0,0,5)};root.Controls.Add(pageHost,0,2);
        inputFormat=AlgorithmPage.Choice(Codec.Formats);outputFormat=AlgorithmPage.Choice(Codec.Formats);input=BigBox(false);output=BigBox(true);
        var data=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0)};data.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));data.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        data.Controls.Add(DataPane(true),0,0);data.Controls.Add(DataPane(false),1,0);root.Controls.Add(data,0,3);
        tools=new FlowLayoutPanel {Dock=DockStyle.Fill,WrapContents=false,Padding=new Padding(0,5,0,0)};
        var taskMenu=new ContextMenuStrip();
        taskMenu.Items.Add("参数预览（显示 Key）",null,delegate{PreviewTask();});
        taskMenu.Items.Add("保存完整任务 JSON（含 Key）",null,delegate{SaveTask(false);});
        taskMenu.Items.Add("载入完整任务 JSON",null,delegate{LoadTask();});
        taskMenu.Items.Add("导出 Python 调用复现脚本（含 Key）",null,delegate{SaveTask(true);});
        var taskButton=ButtonFor("任务 / 参数",delegate{},false);taskButton.Click+=delegate{taskMenu.Show(taskButton,0,taskButton.Height);};tools.Controls.Add(taskButton);
        tools.Controls.Add(ButtonFor("标准示例",delegate{LoadExample();},false));tools.Controls.Add(ButtonFor("魔改往返示例",delegate{LoadExample(true);},false));tools.Controls.Add(ButtonFor("导入原始文件",delegate{ImportFile();},false));tools.Controls.Add(ButtonFor("清空数据",delegate{input.Clear();ClearResult();SetStatus("已清空当前页面的数据。",false);},false));root.Controls.Add(tools,0,4);
        commands=new FlowLayoutPanel {Dock=DockStyle.Fill,WrapContents=false,Padding=new Padding(0,7,0,0)};
        run=ButtonFor("生成结果  Ctrl+Enter",async delegate{await Compute();},true);
        copy=ButtonFor("复制结果",delegate{try{if(result==null)return;if(output.Text.Length==0)throw new Exception("当前结果没有可复制文本；请切换 Hex 或保存原始字节。");Clipboard.SetText(output.Text);SetStatus("已复制当前显示结果。",false);}catch(Exception e){Fail(e,"复制结果");}},false);
        save=ButtonFor("保存结果",delegate{SaveResult();},false);
        transfer=ButtonFor("结果 → 输入",delegate{Transfer();},false);
        cancel=ButtonFor("取消计算",delegate{if(cancellation!=null){cancellation.Cancel();cancel.Enabled=false;SetStatus("正在取消计算…",false);}},false);cancel.Enabled=false;
        commands.Controls.AddRange(new Control[]{run,cancel,copy,save,transfer,ButtonFor("使用教程 F1",delegate{OpenHelp();},false)});root.Controls.Add(commands,0,5);
        status=new Label {Dock=DockStyle.Fill,AutoEllipsis=true,Padding=new Padding(0,5,0,0)};root.Controls.Add(status,0,6);
        family.SelectedIndexChanged+=delegate {if(changing)return;changing=true;algorithm.Items.Clear();algorithm.Items.AddRange(Catalog.Algorithms[family.SelectedIndex]);algorithm.SelectedIndex=0;changing=false;SwitchPage();};
        algorithm.SelectedIndexChanged+=delegate {if(!changing)SwitchPage();};
        outputFormat.SelectedIndexChanged+=delegate {if(!changing && result!=null)DisplayResult();};
        KeyPreview=true;KeyDown+=async delegate(object s,KeyEventArgs e){if(e.Control&&e.KeyCode==Keys.Enter&&!busy){e.SuppressKeyPress=true;await Compute();}else if(e.KeyCode==Keys.F1){e.SuppressKeyPress=true;OpenHelp();}};
        FormClosing+=delegate(object s,FormClosingEventArgs e){if(busy){e.Cancel=true;if(cancellation!=null)cancellation.Cancel();SetStatus("已请求取消，计算结束后可关闭窗口。",false);}};
        Load+=delegate {Rectangle area=Screen.FromControl(this).WorkingArea;MinimumSize=new Size(Math.Min(1000,area.Width),Math.Min(720,area.Height));if(Width>area.Width||Height>area.Height){Size=new Size(Math.Min(Width,area.Width),Math.Min(Height,area.Height));Location=new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);}};
        input.TextChanged+=delegate{MarkStale();};inputFormat.SelectedIndexChanged+=delegate{MarkStale();};
        SwitchPage();
    }
    Label LabelFor(string text){return new Label {Text=text,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};}
    TextBox BigBox(bool readOnly){return new TextBox {Multiline=true,ReadOnly=readOnly,ScrollBars=ScrollBars.Both,WordWrap=false,Dock=DockStyle.Fill,Font=new Font("Consolas",11),MaxLength=64*1024*1024,BackColor=readOnly?Color.FromArgb(234,242,245):Color.White};}
    Control DataPane(bool left) {
        var g=new GroupBox {Text=left?"输入":"结果",Dock=DockStyle.Fill,Padding=new Padding(10,6,10,8)};
        var t=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=3};t.RowStyles.Add(new RowStyle(SizeType.Absolute,36));t.RowStyles.Add(new RowStyle(SizeType.Percent,100));t.RowStyles.Add(new RowStyle(SizeType.Absolute,28));
        t.Controls.Add(left?inputFormat:outputFormat,0,0);t.Controls.Add(left?input:output,0,1);
        var info=new Label {Dock=DockStyle.Fill,AutoEllipsis=true,ForeColor=Color.FromArgb(90,110,126),Padding=new Padding(0,2,0,0)};t.Controls.Add(info,0,2);
        if(left){inputGroup=g;inputInfo=info;}else resultInfo=info;g.Controls.Add(t);return g;
    }
    Button ButtonFor(string text,EventHandler click,bool primary){var b=new Button {Text=text,AutoSize=true,Padding=new Padding(12,3,12,3),Margin=new Padding(0,0,8,0),FlatStyle=FlatStyle.Flat,BackColor=primary?Teal:Color.White,ForeColor=primary?Color.White:Ink,Cursor=Cursors.Hand};b.FlatAppearance.BorderColor=primary?Teal:Color.FromArgb(200,212,220);b.Click+=click;return b;}
    void SwitchPage() {
        if(page!=null){page.SavedInput=input.Text;page.SavedInputFormat=inputFormat.SelectedIndex;page.SavedOutputFormat=outputFormat.SelectedIndex;}
        ClearResult();string name=algorithm.Text;
        if(!pages.TryGetValue(name,out page)){page=new AlgorithmPage(name);page.RulesChanged+=delegate{if(!busy){ApplyRules();MarkStale();}};WatchEdits(page);pages.Add(name,page);}
        pageHost.Controls.Clear();pageHost.Controls.Add(page);root.RowStyles[2].Height=page.PageHeight;
        changing=true;input.Text=page.SavedInput;inputFormat.SelectedIndex=page.SavedInputFormat;outputFormat.SelectedIndex=page.SavedOutputFormat;changing=false;
        ApplyRules();SetStatus("已切换至 "+name+"，填写参数或载入该算法示例。",false);
    }
    void ApplyRules() {
        if(page==null)return;
        string action=page.Operation.SelectedIndex==1?"加密":"解密";
        title.Text=page.Algorithm+" "+action+(page.MagicChoice.SelectedIndex==1?" · 魔改":"");Text="decode  |  "+title.Text;
        inputFormat.Enabled=outputFormat.Enabled=!busy;
        inputGroup.Text=page.Operation.SelectedIndex==1?"输入明文":"输入密文";
        inputInfo.Text="支持二/八/十/十六进制字节与整数数组；文本保留空格和换行。";
        copy.Enabled=save.Enabled=transfer.Enabled=result!=null&&!stale&&!busy;
    }
    async Task Compute() {
        if(busy)return;ClearResult();LastProblem=null;busy=true;cancellation=new CancellationTokenSource();cancel.Enabled=true;
        family.Enabled=algorithm.Enabled=pageHost.Enabled=tools.Enabled=false;run.Enabled=false;input.ReadOnly=true;inputFormat.Enabled=outputFormat.Enabled=false;SetStatus("正在计算…",false);
        try {
            Job j=page.MakeJob(input.Text,inputFormat.SelectedIndex);var watch=Stopwatch.StartNew();
            Outcome answer=await Task.Run(delegate{return Computation.Run(j,cancellation.Token);});watch.Stop();cancellation.Token.ThrowIfCancellationRequested();
            result=answer.Bytes;resultBig=j.BigEndian;resultInfo.Text=String.Format("{0:N0} 字节  /  {1} ms  /  {2}",result.Length,watch.ElapsedMilliseconds,j.Algorithm);
            SetStatus("完成："+title.Text+"。请核对结果是否符合预期。",false);DisplayResult();

        }catch(OperationCanceledException){ClearResult();SetStatus("计算已取消，没有生成结果。",false);}
        catch(Exception e){Fail(e,"运算");}
        finally {busy=false;cancellation.Dispose();cancellation=null;cancel.Enabled=false;run.Enabled=true;family.Enabled=algorithm.Enabled=pageHost.Enabled=tools.Enabled=commands.Enabled=true;input.ReadOnly=false;ApplyRules();}
    }
    void DisplayResult(){if(result==null)return;try{output.Text=Codec.Format(result,outputFormat.SelectedIndex,resultBig);if(!stale&&LastProblem!=null&&LastProblem.Title.Contains("结果显示")){LastProblem=null;SetStatus("已切换显示格式，原始结果完整保留。",false);}}catch(Exception e){output.Clear();Fail(e,"结果显示");}}
    void ClearResult(){stale=false;result=null;output.Clear();resultInfo.Text="尚无结果";if(copy!=null)copy.Enabled=save.Enabled=transfer.Enabled=false;}
    void SetStatus(string message,bool error){status.Text=message;status.ForeColor=error?Color.FromArgb(174,53,53):Teal;tip.SetToolTip(status,message);}
    void Fail(Exception e,string stage){Report(ErrorGuide.Explain(page==null?"decode":page.Algorithm,e,stage));}
    void Report(ErrorInfo info){LastProblem=info;SetStatus(info.Title+"："+info.Detail,true);if(ShowErrors)using(var dialog=new ErrorDialog(info))dialog.ShowDialog(this);}
    void LoadExample(bool magic=false){if(busy)return;ClearResult();changing=true;input.Text=magic?page.MagicExample():page.Example();inputFormat.SelectedIndex=page.SavedInputFormat;outputFormat.SelectedIndex=page.SavedOutputFormat;changing=false;ApplyRules();SetStatus(magic?"已载入魔改明文与配置。先加密，再点“结果 → 输入”验证解密。":"已载入标准示例，点击生成结果。",false);}
    void Transfer(){if(result==null||stale)return;byte[] bytes=(byte[])result.Clone();bool be=resultBig;page.Operation.SelectedIndex=1-page.Operation.SelectedIndex;changing=true;inputFormat.SelectedIndex=0;input.Text=Codec.Format(bytes,0,be);page.Endian.SelectedIndex=be?1:0;changing=false;ApplyRules();SetStatus("已转为 Hex 输入并切换操作，魔改配置保持一致。",false);}
    void ImportFile(){if(busy)return;using(var d=new OpenFileDialog {Title="导入文件原始字节",Filter="所有文件|*.*"})if(d.ShowDialog()==DialogResult.OK)try{var info=new FileInfo(d.FileName);if(info.Length>CryptoEngine.MaxBytes)throw new ArgumentException("文件超过 4 MiB。");byte[] bytes=File.ReadAllBytes(d.FileName);if(!inputFormat.Enabled){input.Text=CryptoEngine.Utf8.GetString(bytes);}else{inputFormat.SelectedIndex=0;input.Text=Codec.Format(bytes,0,false);}ClearResult();SetStatus("已导入 "+info.Name+"。",false);}catch(Exception e){Fail(e,"导入文件");}}
    void SaveResult(){if(result==null||stale)return;using(var d=new SaveFileDialog {Title="保存结果",Filter="原始字节|*.bin|当前显示文本（UTF-8）|*.txt",FileName="result.bin"})if(d.ShowDialog()==DialogResult.OK)try{if(d.FilterIndex==1)File.WriteAllBytes(d.FileName,result);else{if(output.Text.Length==0&&result.Length!=0)throw new Exception("当前结果无法显示，请先改为 Hex。");File.WriteAllText(d.FileName,output.Text,new UTF8Encoding(false));}SetStatus("已保存结果。",false);}catch(Exception e){Fail(e,"保存结果");}}
    void MarkStale(){if(busy||changing||result==null)return;stale=true;copy.Enabled=save.Enabled=transfer.Enabled=false;SetStatus("参数或输入已修改，当前为旧结果；请重新计算。",true);}
    void WatchEdits(Control parent){foreach(Control c in parent.Controls){if(c is TextBox)((TextBox)c).TextChanged+=delegate{MarkStale();};else if(c is ComboBox)((ComboBox)c).SelectedIndexChanged+=delegate{MarkStale();};else if(c is CheckBox)((CheckBox)c).CheckedChanged+=delegate{MarkStale();};WatchEdits(c);}}
    TaskProfile CurrentTask(){return TaskProfile.Capture(page.MakeJob(input.Text,inputFormat.SelectedIndex),outputFormat.SelectedIndex);}
    void PreviewTask(){if(busy)return;try{using(var d=new Form{Text="实际字节与有效参数（包含 Key）",Size=new Size(820,540),StartPosition=FormStartPosition.CenterParent}){d.Controls.Add(new TextBox{Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Both,WordWrap=false,Font=new Font("Consolas",11),Text=CurrentTask().Summary()});d.ShowDialog(this);}}catch(Exception e){Fail(e,"参数预览");}}
    void SaveTask(bool python){if(busy)return;try{var t=CurrentTask();using(var d=new SaveFileDialog{Title="保存完整任务（包含 Key 和输入，请勿公开敏感任务）",Filter=python?"Python 调用脚本|*.py":"完整任务 JSON|*.json",FileName=python?"replay.py":"task.json"})if(d.ShowDialog(this)==DialogResult.OK){File.WriteAllText(d.FileName,python?t.PythonReplay():t.Export(),new UTF8Encoding(false));SetStatus("已保存"+(python?" Python 调用复现脚本（需要 decode.exe）。":"完整任务（含 Key 和输入）。"),false);}}catch(Exception e){Fail(e,"保存任务");}}
    void LoadTask(){if(busy)return;using(var d=new OpenFileDialog{Filter="完整任务 JSON|*.json"})if(d.ShowDialog(this)==DialogResult.OK)try{
        if(new FileInfo(d.FileName).Length>10*1024*1024)throw new ArgumentException("任务文件最大 10 MiB。");var t=TaskProfile.Import(File.ReadAllText(d.FileName,Encoding.UTF8));
        ApplyTask(t);
    }catch(Exception e){Fail(e,"载入任务");}}
    void ApplyTask(TaskProfile t){
        t.ToJob();SelectAlgorithm(t.Algorithm);changing=true;try{
            page.Operation.SelectedIndex=t.Encrypt?1:0;page.Endian.SelectedIndex=t.DataBigEndian?1:0;page.KeyEndian.SelectedIndex=t.KeyBigEndian?1:0;
            page.KeyFormat.SelectedIndex=0;page.KeyText.Text=t.KeyHex;page.PreserveZero.Checked=t.PreserveZeroPadding;
            if(t.Algorithm!="RC4"){page.Mode.SelectedItem=t.Mode;page.PaddingChoice.SelectedItem=t.Padding;page.IVFormat.SelectedIndex=0;page.IVText.Text=t.IVHex;}
            else page.Drop.Text=t.Drop.ToString();
            if(Catalog.IsTea(t.Algorithm)){page.Delta.Text=t.Delta;page.Rounds.Text=t.Rounds.ToString();page.IncludeLength.Checked=t.IncludeLength;}
            page.Profile=t.Magic==null?new MagicConfig():t.Magic.Clone();page.MagicChoice.SelectedIndex=t.Magic==null?0:1;
            inputFormat.SelectedIndex=0;input.Text=t.InputHex;outputFormat.SelectedIndex=t.OutputFormat;page.UpdateRules();ClearResult();
        }finally{changing=false;}ApplyRules();SetStatus("已载入完整任务；请检查参数后生成结果。",false);
    }
    void OpenHelp(){try{string p=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"README.txt");if(!File.Exists(p))throw new FileNotFoundException("请完整解压压缩包，确保 README.txt 与 EXE 在同一文件夹。");Process.Start(new ProcessStartInfo(p){UseShellExecute=true});}catch(Exception e){Fail(e,"打开教程");}}
    void SelectAlgorithm(string name){for(int f=0;f<Catalog.Algorithms.Length;f++){int i=Array.IndexOf(Catalog.Algorithms[f],name);if(i>=0){family.SelectedIndex=f;algorithm.SelectedIndex=i;return;}}throw new Exception("未知 UI 算法");}
    void Snapshot(string path){using(var b=new Bitmap(Width,Height)){DrawToBitmap(b,new Rectangle(0,0,Width,Height));b.Save(path,System.Drawing.Imaging.ImageFormat.Png);}}
    public async Task SmokeTest(string report,string screenshotDirectory) {
        ShowErrors=false;var log=new StringBuilder();Directory.CreateDirectory(screenshotDirectory);
        try {
            int total=0;
            foreach(string[] names in Catalog.Algorithms)foreach(string name in names) {
                total++;SelectAlgorithm(name);LoadExample();await Compute();
                if(result==null||LastProblem!=null||!title.Text.StartsWith(name))throw new Exception(name+" standard example failed");
                if(Catalog.IsTea(name)&&Codec.Format(result,0,false)!="00 00 00 00 00 00 00 00")throw new Exception("TEA known answer UI failed");
                if(name=="RC4"&&output.Text!="Plaintext")throw new Exception("RC4 known answer UI failed");
                log.AppendLine("PASS UI "+name+" standard page, title, sample");
                foreach(string preset in MagicConfig.Presets(name)) {
                    LoadExample(true);page.Profile=MagicConfig.Preset(name,preset);
                    page.Profile=MagicConfig.Import(MagicConfig.Export(name,page.Profile),name);
                    if(name=="AES"&&preset.StartsWith("CTR"))page.Mode.SelectedIndex=2;
                    await Compute();if(result==null||LastProblem!=null)throw new Exception(name+" preset encrypt failed: "+preset+" "+(LastProblem==null?"":LastProblem.ToString()));
                    Transfer();outputFormat.SelectedIndex=2;await Compute();
                    if(result==null||LastProblem!=null||output.Text!="flag{中文_magic_wcydecode}")throw new Exception(name+" preset decrypt failed: "+preset);
                    log.AppendLine("PASS UI "+name+" preset roundtrip + JSON "+preset);
                }
                foreach(int f in new[]{11,12,13,14,15,16,17,18,19}) {
                    LoadExample(true);page.MagicChoice.SelectedIndex=0;
                    string plain="0123456789abcdef";byte[] bytes=Encoding.ASCII.GetBytes(plain);page.Endian.SelectedIndex=page.KeyEndian.SelectedIndex=1;
                    inputFormat.SelectedIndex=f;input.Text=Codec.Format(bytes,f,true);page.KeyFormat.SelectedIndex=f;page.KeyText.Text=Codec.Format(bytes,f,true);
                    if(name!="RC4"){page.IVFormat.SelectedIndex=f;page.IVText.Text=Codec.Format(new byte[name=="AES"?16:8],f,true);}
                    await Compute();if(result==null||LastProblem!=null)throw new Exception(name+" numeric format encrypt failed "+f+" "+(LastProblem==null?"":LastProblem.ToString()));
                    Transfer();outputFormat.SelectedIndex=2;await Compute();if(result==null||LastProblem!=null||output.Text!=plain)throw new Exception(name+" numeric format decrypt failed "+f);
                }
                log.AppendLine("PASS UI "+name+" 9 added radix formats with big-endian data/Key/IV");
            }
            if(total!=5||family.Items.Count!=3)throw new Exception("Algorithm removal failed");
            foreach(string name in new[]{"TEA","RC4","AES"}) {
                SelectAlgorithm(name);LoadExample(true);await Compute();Transfer();outputFormat.SelectedIndex=2;await Compute();Snapshot(Path.Combine(screenshotDirectory,name+".png"));
                bool opened=false;using(var timer=new Timer{Interval=200}){timer.Tick+=delegate{MagicDialog active=null;foreach(Form form in Application.OpenForms)if(form is MagicDialog){active=(MagicDialog)form;break;}if(active!=null){opened=true;active.Config.Cipher.Add=1;active.DialogResult=DialogResult.OK;active.Close();timer.Stop();}};timer.Start();page.ClickMagicButton();timer.Stop();}if(!opened||page.Profile.Cipher.Add!=1)throw new Exception("Main magic button/modal apply failed "+name);page.Profile.Cipher.Add=0;
                using(var d=new MagicDialog(name,page.Profile)){d.Show(this);Application.DoEvents();using(var b=new Bitmap(d.Width,d.Height)){d.DrawToBitmap(b,new Rectangle(0,0,d.Width,d.Height));b.Save(Path.Combine(screenshotDirectory,name+"-magic.png"));}d.Close();}
            }
            SelectAlgorithm("AES");LoadExample(true);page.Profile.Aes.SBoxHex=new string('0',512);await Compute();if(LastProblem==null||result!=null||copy.Enabled)throw new Exception("Bad Sbox handling failed");
            using(var d=new ErrorDialog(LastProblem)){d.Show(this);Application.DoEvents();using(var b=new Bitmap(d.Width,d.Height)){d.DrawToBitmap(b,new Rectangle(0,0,d.Width,d.Height));b.Save(Path.Combine(screenshotDirectory,"error.png"));}d.Close();}
            LoadExample();await Compute();outputFormat.SelectedIndex=2;if(LastProblem==null||result==null)throw new Exception("Binary display error preservation failed");outputFormat.SelectedIndex=0;if(LastProblem!=null)throw new Exception("Hex display recovery failed");
            page.KeyText.Text="00";await Compute();if(LastProblem==null||result!=null||save.Enabled)throw new Exception("Invalid key handling failed");
            LoadExample(true);await Compute();Transfer();outputFormat.SelectedIndex=2;await Compute();Snapshot(Path.Combine(screenshotDirectory,"AES.png"));
            log.AppendLine("PASS UI restricted catalog, magic editors, invalid S-box/Key, raw-result preservation and format recovery");
            var task=CurrentTask();byte[] expected=(byte[])result.Clone();
            ApplyTask(TaskProfile.Import(task.Export()));await Compute();
            if(result==null||BitConverter.ToString(result)!=BitConverter.ToString(expected))throw new Exception("Complete task UI restore failed");
            page.KeyText.Text="fedcba9876543210";
            if(!stale||copy.Enabled||save.Enabled||transfer.Enabled)throw new Exception("Key edit stale-result guard failed");
            page.KeyText.Text=task.KeyHex;await Compute();if(stale||result==null||!save.Enabled)throw new Exception("Recompute did not clear stale state");
            input.Text+="00";if(!stale||save.Enabled)throw new Exception("Input edit stale-result guard failed");
            SelectAlgorithm("TEA");LoadExample(true);page.MagicChoice.SelectedIndex=0;page.Rounds.Text="1000000";page.PaddingChoice.SelectedItem="None";inputFormat.SelectedIndex=0;input.Text=new string('0',1024);
            Task pending=Compute();if(!busy||!cancel.Enabled)throw new Exception("Cancel button not enabled");cancel.PerformClick();await pending;
            if(busy||result!=null||cancel.Enabled)throw new Exception("UI cancellation did not clear operation");
            log.AppendLine("PASS UI complete-task restore, stale Key/input guards, recompute recovery and cancel button");
            // Keep final screenshots aligned with the ordinary example state.
            SelectAlgorithm("AES");LoadExample(true);await Compute();Transfer();outputFormat.SelectedIndex=2;await Compute();Snapshot(Path.Combine(screenshotDirectory,"AES.png"));
            log.AppendLine("ALL UI PASS");File.WriteAllText(report,log.ToString(),new UTF8Encoding(false));
        }catch(Exception e){File.WriteAllText(report,log+"FAIL "+e,new UTF8Encoding(false));Environment.ExitCode=1;}
        Close();
    }
}
}
