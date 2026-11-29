using System;
using System.IO;
using System.Drawing;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading.Tasks;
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
    Button run,copy,save,transfer;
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
        tools.Controls.Add(ButtonFor("标准示例",delegate{LoadExample();},false));tools.Controls.Add(ButtonFor("魔改往返示例",delegate{LoadExample(true);},false));tools.Controls.Add(ButtonFor("导入原始文件",delegate{ImportFile();},false));tools.Controls.Add(ButtonFor("清空数据",delegate{input.Clear();ClearResult();SetStatus("已清空当前页面的数据。",false);},false));root.Controls.Add(tools,0,4);
        commands=new FlowLayoutPanel {Dock=DockStyle.Fill,WrapContents=false,Padding=new Padding(0,7,0,0)};
        run=ButtonFor("生成结果  Ctrl+Enter",async delegate{await Compute();},true);
        copy=ButtonFor("复制结果",delegate{try{if(result==null)return;if(output.Text.Length==0)throw new Exception("当前结果没有可复制文本；请切换 Hex 或保存原始字节。");Clipboard.SetText(output.Text);SetStatus("已复制当前显示结果。",false);}catch(Exception e){Fail(e,"复制结果");}},false);
        save=ButtonFor("保存结果",delegate{SaveResult();},false);
        transfer=ButtonFor("结果 → 输入",delegate{Transfer();},false);
        commands.Controls.AddRange(new Control[]{run,copy,save,transfer,ButtonFor("使用教程 F1",delegate{OpenHelp();},false)});root.Controls.Add(commands,0,5);
        status=new Label {Dock=DockStyle.Fill,AutoEllipsis=true,Padding=new Padding(0,5,0,0)};root.Controls.Add(status,0,6);
        family.SelectedIndexChanged+=delegate {if(changing)return;changing=true;algorithm.Items.Clear();algorithm.Items.AddRange(Catalog.Algorithms[family.SelectedIndex]);algorithm.SelectedIndex=0;changing=false;SwitchPage();};
        algorithm.SelectedIndexChanged+=delegate {if(!changing)SwitchPage();};
        outputFormat.SelectedIndexChanged+=delegate {if(!changing && result!=null)DisplayResult();};
        KeyPreview=true;KeyDown+=async delegate(object s,KeyEventArgs e){if(e.Control&&e.KeyCode==Keys.Enter&&!busy){e.SuppressKeyPress=true;await Compute();}else if(e.KeyCode==Keys.F1){e.SuppressKeyPress=true;OpenHelp();}};
        FormClosing+=delegate(object s,FormClosingEventArgs e){if(busy){e.Cancel=true;SetStatus("计算尚未结束，请等待完成后关闭。",true);}};
        Load+=delegate {Rectangle area=Screen.FromControl(this).WorkingArea;MinimumSize=new Size(Math.Min(1000,area.Width),Math.Min(720,area.Height));if(Width>area.Width||Height>area.Height){Size=new Size(Math.Min(Width,area.Width),Math.Min(Height,area.Height));Location=new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);}};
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
        if(!pages.TryGetValue(name,out page)){page=new AlgorithmPage(name);page.RulesChanged+=delegate{if(!busy)ApplyRules();};pages.Add(name,page);}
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
        copy.Enabled=save.Enabled=transfer.Enabled=result!=null;
    }
    async Task Compute() {
        if(busy)return;ClearResult();LastProblem=null;busy=true;
        family.Enabled=algorithm.Enabled=pageHost.Enabled=tools.Enabled=commands.Enabled=false;input.ReadOnly=true;inputFormat.Enabled=outputFormat.Enabled=false;SetStatus("正在计算…",false);
        try {
            Job j=page.MakeJob(input.Text,inputFormat.SelectedIndex);var watch=Stopwatch.StartNew();
            Outcome answer=await Task.Run(delegate{return CryptoEngine.Run(j);});watch.Stop();
            result=answer.Bytes;resultBig=j.BigEndian;resultInfo.Text=String.Format("{0:N0} 字节  /  {1} ms  /  {2}",result.Length,watch.ElapsedMilliseconds,j.Algorithm);
            SetStatus("完成："+title.Text+"。请核对结果是否符合预期。",false);DisplayResult();

        }catch(Exception e){Fail(e,"运算");}
        finally {busy=false;family.Enabled=algorithm.Enabled=pageHost.Enabled=tools.Enabled=commands.Enabled=true;input.ReadOnly=false;ApplyRules();}
    }
    void DisplayResult(){if(result==null)return;try{output.Text=Codec.Format(result,outputFormat.SelectedIndex,resultBig);if(LastProblem!=null&&LastProblem.Title.Contains("结果显示")){LastProblem=null;SetStatus("已切换显示格式，原始结果完整保留。",false);}}catch(Exception e){output.Clear();Fail(e,"结果显示");}}
    void ClearResult(){result=null;output.Clear();resultInfo.Text="尚无结果";if(copy!=null)copy.Enabled=save.Enabled=transfer.Enabled=false;}
    void SetStatus(string message,bool error){status.Text=message;status.ForeColor=error?Color.FromArgb(174,53,53):Teal;tip.SetToolTip(status,message);}
    void Fail(Exception e,string stage){Report(ErrorGuide.Explain(page==null?"decode":page.Algorithm,e,stage));}
    void Report(ErrorInfo info){LastProblem=info;SetStatus(info.Title+"："+info.Detail,true);if(ShowErrors)using(var dialog=new ErrorDialog(info))dialog.ShowDialog(this);}
    void LoadExample(bool magic=false){if(busy)return;ClearResult();changing=true;input.Text=magic?page.MagicExample():page.Example();inputFormat.SelectedIndex=page.SavedInputFormat;outputFormat.SelectedIndex=page.SavedOutputFormat;changing=false;ApplyRules();SetStatus(magic?"已载入魔改明文与配置。先加密，再点“结果 → 输入”验证解密。":"已载入标准示例，点击生成结果。",false);}
    void Transfer(){if(result==null)return;byte[] bytes=(byte[])result.Clone();bool be=resultBig;page.Operation.SelectedIndex=1-page.Operation.SelectedIndex;changing=true;inputFormat.SelectedIndex=0;input.Text=Codec.Format(bytes,0,be);page.Endian.SelectedIndex=be?1:0;changing=false;ApplyRules();SetStatus("已转为 Hex 输入并切换操作，魔改配置保持一致。",false);}
    void ImportFile(){if(busy)return;using(var d=new OpenFileDialog {Title="导入文件原始字节",Filter="所有文件|*.*"})if(d.ShowDialog()==DialogResult.OK)try{var info=new FileInfo(d.FileName);if(info.Length>CryptoEngine.MaxBytes)throw new ArgumentException("文件超过 4 MiB。");byte[] bytes=File.ReadAllBytes(d.FileName);if(!inputFormat.Enabled){input.Text=CryptoEngine.Utf8.GetString(bytes);}else{inputFormat.SelectedIndex=0;input.Text=Codec.Format(bytes,0,false);}ClearResult();SetStatus("已导入 "+info.Name+"。",false);}catch(Exception e){Fail(e,"导入文件");}}
    void SaveResult(){if(result==null)return;using(var d=new SaveFileDialog {Title="保存结果",Filter="原始字节|*.bin|当前显示文本（UTF-8）|*.txt",FileName="result.bin"})if(d.ShowDialog()==DialogResult.OK)try{if(d.FilterIndex==1)File.WriteAllBytes(d.FileName,result);else{if(output.Text.Length==0&&result.Length!=0)throw new Exception("当前结果无法显示，请先改为 Hex。");File.WriteAllText(d.FileName,output.Text,new UTF8Encoding(false));}SetStatus("已保存结果。",false);}catch(Exception e){Fail(e,"保存结果");}}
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
            log.AppendLine("PASS UI restricted catalog, magic editors, invalid S-box/Key, raw-result preservation and format recovery");log.AppendLine("ALL UI PASS");File.WriteAllText(report,log.ToString(),new UTF8Encoding(false));
        }catch(Exception e){File.WriteAllText(report,log+"FAIL "+e,new UTF8Encoding(false));Environment.ExitCode=1;}
        Close();
    }
}
}
