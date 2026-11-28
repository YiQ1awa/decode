using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
namespace WcyTea {
public sealed class MagicDialog : Form {
    readonly string algorithm;readonly TabControl tabs;readonly ComboBox presets;
    public MagicConfig Config {get;private set;}
    public MagicDialog(string name,MagicConfig current){algorithm=name;Config=current.Clone();Text=name+" 魔改参数 — 填写加密时使用的规则";Font=new Font("Microsoft YaHei UI",9F);ClientSize=new Size(980,740);MinimumSize=new Size(800,620);StartPosition=FormStartPosition.CenterParent;BackColor=Color.FromArgb(244,248,251);
        var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(16)};root.RowStyles.Add(new RowStyle(SizeType.Absolute,48));root.RowStyles.Add(new RowStyle(SizeType.Absolute,60));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,60));Controls.Add(root);
        var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};presets=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=305};presets.Items.Add("选择预设（覆盖当前参数）");presets.Items.AddRange(MagicConfig.Presets(name));presets.SelectedIndex=0;bar.Controls.Add(presets);bar.Controls.Add(ButtonFor("应用预设",delegate{if(presets.SelectedIndex>0){Config=MagicConfig.Preset(algorithm,presets.Text);Rebind();}}));if(name=="AES"||name=="RC4")bar.Controls.Add(ButtonFor("编辑 S 表 / S-box",delegate{EditTable();}));root.Controls.Add(bar,0,0);
        root.Controls.Add(new Label{Text="加密：明文变换 → 填充/算法内核 → 密文变换。解密自动反向。\nKey 变换在装入算法前执行；下方参数均描述加密端规则，不用手动填写逆操作。",Dock=DockStyle.Fill,ForeColor=Color.FromArgb(0,118,128)},0,1);
        tabs=new TabControl{Dock=DockStyle.Fill};root.Controls.Add(tabs,0,2);
        var footer=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(0,12,0,0)};footer.Controls.Add(ButtonFor("应用并返回",delegate{try{Config.Validate(algorithm);DialogResult=DialogResult.OK;Close();}catch(Exception e){Fail(e);}}));var cancel=ButtonFor("取消",delegate{DialogResult=DialogResult.Cancel;Close();});footer.Controls.Add(cancel);footer.Controls.Add(ButtonFor("导出 JSON",delegate{Export();}));footer.Controls.Add(ButtonFor("导入 JSON",delegate{Import();}));root.Controls.Add(footer,0,3);CancelButton=cancel;Rebind();
        Load+=delegate{Rectangle area=Screen.FromControl(this).WorkingArea;if(Height>area.Height){MinimumSize=new Size(Math.Min(800,area.Width),Math.Min(620,area.Height));Height=area.Height;Top=area.Top;}};
    }
    Button ButtonFor(string title,EventHandler action){var b=new Button{Text=title,AutoSize=true,Padding=new Padding(9,3,9,3),Margin=new Padding(4,0,4,0)};b.Click+=action;return b;}
    void Rebind(){string selected=tabs.SelectedTab==null?null:tabs.SelectedTab.Text;tabs.TabPages.Clear();AddTab(algorithm+" 内核",Catalog.IsTea(algorithm)?(object)Config.Tea:algorithm=="RC4"?(object)Config.Rc4:Config.Aes);AddTab("Key 变换",Config.Key);AddTab("明文前处理",Config.Plain);AddTab("密文后处理",Config.Cipher);foreach(TabPage p in tabs.TabPages)if(p.Text==selected)tabs.SelectedTab=p;}
    void AddTab(string title,object value){var tab=new TabPage(title);var grid=new PropertyGrid{Dock=DockStyle.Fill,SelectedObject=value,ToolbarVisible=false,PropertySort=PropertySort.NoSort,HelpVisible=true,BackColor=Color.White,Font=new Font("Microsoft YaHei UI",9F)};tab.Controls.Add(grid);tabs.TabPages.Add(tab);}
    void Fail(Exception error){using(var d=new ErrorDialog(ErrorGuide.Explain(algorithm,error,"魔改参数")))d.ShowDialog(this);}
    void Export(){try{string json=MagicConfig.Export(algorithm,Config);using(var d=new SaveFileDialog{Filter="魔改配置 JSON|*.json",FileName=algorithm+"-magic.json"})if(d.ShowDialog(this)==DialogResult.OK)File.WriteAllText(d.FileName,json,new UTF8Encoding(false));}catch(Exception e){Fail(e);}}
    void Import(){using(var d=new OpenFileDialog{Filter="魔改配置 JSON|*.json"})if(d.ShowDialog(this)==DialogResult.OK)try{if(new FileInfo(d.FileName).Length>262144)throw new ArgumentException("配置文件最大 256 KiB。");Config=MagicConfig.Import(File.ReadAllText(d.FileName,Encoding.UTF8),algorithm);Rebind();}catch(Exception e){Fail(e);}}
    void EditTable(){using(var dialog=new SBoxDialog(algorithm,algorithm=="AES"?Config.Aes.SBoxHex:Config.Rc4.SBoxHex))if(dialog.ShowDialog(this)==DialogResult.OK){if(algorithm=="AES")Config.Aes.SBoxHex=dialog.Hex;else Config.Rc4.SBoxHex=dialog.Hex;Rebind();}}
}
public sealed class SBoxDialog : Form {
    public string Hex {get;private set;}
    public SBoxDialog(string algorithm,string current){Text=algorithm+" 置换表编辑器";Font=new Font("Microsoft YaHei UI",9F);ClientSize=new Size(820,560);MinimumSize=new Size(720,480);StartPosition=FormStartPosition.CenterParent;
        var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(16)};root.RowStyles.Add(new RowStyle(SizeType.Absolute,62));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,70));Controls.Add(root);root.Controls.Add(new Label{Text="按索引 00..FF 顺序填写 256 个 Hex 字节，00..FF 每个值恰好出现一次。\nAES 填正向 S-box，逆表自动计算；RC4 填 KSA 前的初始 S 表。留空恢复标准表。",Dock=DockStyle.Fill},0,0);
        var text=new TextBox{Multiline=true,ScrollBars=ScrollBars.Both,WordWrap=false,Dock=DockStyle.Fill,Font=new Font("Consolas",11),Text=current??""};root.Controls.Add(text,0,1);
        var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(0,10,0,0)};
        foreach(string name in new[]{"标准表","逆序表","应用","取消"}){var b=new Button{Text=name,AutoSize=true,Padding=new Padding(12,3,12,3)};string caption=name;b.Click+=delegate{if(caption=="取消"){DialogResult=DialogResult.Cancel;Close();}else if(caption=="应用"){try{if(!String.IsNullOrWhiteSpace(text.Text))MagicConfig.Permutation(text.Text,algorithm+" S 表");Hex=text.Text;DialogResult=DialogResult.OK;Close();}catch(Exception e){using(var d=new ErrorDialog(ErrorGuide.Explain(algorithm,e,"S 表编辑")))d.ShowDialog(this);}}else{byte[] a=algorithm=="AES"?(byte[])CustomAes.StandardSBox.Clone():new byte[256];if(algorithm!="AES")for(int i=0;i<256;i++)a[i]=(byte)i;if(caption=="逆序表")Array.Reverse(a);var lines=new StringBuilder();for(int i=0;i<256;i+=16)lines.AppendLine(BitConverter.ToString(a,i,16).Replace('-',' '));text.Text=lines.ToString();}};buttons.Controls.Add(b);}root.Controls.Add(buttons,0,2);
    }
}
}
