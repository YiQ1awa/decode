using System;
using System.Drawing;
using System.Security.Cryptography;
using System.Text;
using System.IO;
using System.Windows.Forms;

namespace WcyTea {
public sealed class ToolProblem : Exception {
    public string[] Suggestions;
    public ToolProblem(string message,string[] suggestions):base(message){Suggestions=suggestions;}
}
public sealed class ErrorInfo {
    public string Title,Detail;
    public string[] Suggestions;
    public override string ToString(){return Title+Environment.NewLine+Detail+Environment.NewLine+Environment.NewLine+"建议修改："+Environment.NewLine+"• "+String.Join(Environment.NewLine+"• ",Suggestions);}
}
public static class ErrorGuide {
    public static ErrorInfo Explain(string algorithm,Exception error,string stage) {
        string message=error.Message;string[] advice;var specific=error as ToolProblem;
        if(specific!=null)advice=specific.Suggestions;
        else if(stage=="结果显示")advice=new[]{"把输出改为 Hex、二进制字节或转义字节查看完整数据。","UTF-8/GB18030 只用于对应文本；整数数组输出要求长度满足 2/4/8 字节对齐。","原始结果已保留；若预期应为文本，请复核 Key、模式、IV 和魔改配置。"};
        else if(error is IOException||error is UnauthorizedAccessException)advice=new[]{"检查路径是否存在、目录是否可写、文件是否被占用。","打开教程需要 README.txt 与 EXE 位于同一目录。"};
        else if(stage.Contains("魔改")||stage.Contains("S 表")||message.Contains("S-box")||message.Contains("S 表")||message.Contains("配置")||message.Contains("KeyOrder")||message.Contains("ShiftRows")||message.Contains("魔改")||message.Contains("XOR")||message.Contains("倒序"))advice=new[]{"魔改配置要填写加密端的原规则；解密会自动执行逆运算。","S 表必须是 256 字节的置换，00..FF 各出现一次；AES 填正向 S-box。","核对位移、初始 sum、轮数、Key 排列和变换先后顺序；可从预设起步。","配置 JSON 必须匹配当前算法；字内倒序要求处理数据按 2/4/8 字节对齐。"};
        else if(message.Contains("Key"))advice=new[]{algorithm=="AES"?"AES Key 需正好 16/24/32 字节（Hex 为 32/48/64 个字符）。":algorithm=="RC4"?"RC4 Key 需 1..256 字节。":"TEA/XTEA/XXTEA Key 需正好 16 字节。","确认 Key 格式与编码；工具不会自动补零、截断或哈希 Key。"};
        else if(message.Contains("IV")||message.Contains("计数"))advice=new[]{"AES IV/计数器需 16 字节，TEA/XTEA CBC IV 需 8 字节。","CTR 魔改还需核对计数区偏移、长度、大小端；不会自动提取密文中的 IV。"};
        else if(message.Contains("填充")||message.Contains("长度字段"))advice=new[]{"核对 Key、IV、CBC/ECB 模式，以及 None/PKCS7/Zero 填充。","使用魔改时核对 S-box、轮数、初始 sum 和密文后处理。","XXTEA 还要确认 Raw / 尾附长度封装、数据序和 Key 序。"};
        else if(message.Contains("Drop"))advice=new[]{"Drop-N 是丢弃的密钥流字节数；主页面与魔改额外 Drop-N 相加后上限 10000000。","标准 RC4 常用 0；魔改丢弃字节数必须与目标一致。"};
        else if(message.Contains("倍数")||message.Contains("对齐"))advice=new[]{"TEA/XTEA 为 8 字节分组，AES ECB/CBC 为 16 字节，XXTEA 至少 8 字节并按 4 字节对齐。","加密可启用 PKCS7；解密不要给缺失密文随意补零。"};
        else advice=new[]{"检查输入、Key、IV 的格式；二进制用 0b，八进制用 0o，Hex 每字节两位。","字节进制输入不要超过 255；UInt16/32/64 数组按选定数据序/Key 序装成字节。","先运行标准示例，再逐项检查魔改参数；工具只支持明确列出的变体。"};
        return new ErrorInfo{Title=algorithm+" · "+stage+"未完成",Detail=message,Suggestions=advice};
    }
}

public sealed class ErrorDialog : Form {
    public ErrorDialog(ErrorInfo info) {
        Text="decode — 错误详情与修改建议";Font=new Font("Microsoft YaHei UI",9F);StartPosition=FormStartPosition.CenterParent;ClientSize=new Size(720,480);MinimumSize=new Size(620,440);MaximizeBox=false;MinimizeBox=false;BackColor=Color.FromArgb(248,249,251);
        Icon=SystemIcons.Warning;
        var root=new TableLayoutPanel {Dock=DockStyle.Fill,Padding=new Padding(20),ColumnCount=1,RowCount=5};
        root.RowStyles.Add(new RowStyle(SizeType.Absolute,44));root.RowStyles.Add(new RowStyle(SizeType.Absolute,90));root.RowStyles.Add(new RowStyle(SizeType.Absolute,32));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,64));Controls.Add(root);
        root.Controls.Add(new Label {Text=info.Title,Dock=DockStyle.Fill,ForeColor=Color.FromArgb(174,53,53),Font=new Font("Microsoft YaHei UI",12,FontStyle.Bold)},0,0);
        root.Controls.Add(ReadBox(info.Detail),0,1);root.Controls.Add(new Label {Text="建议检查和修改",Dock=DockStyle.Fill,Padding=new Padding(0,8,0,0),ForeColor=Color.FromArgb(0,118,128)},0,2);
        root.Controls.Add(ReadBox("• "+String.Join(Environment.NewLine+Environment.NewLine+"• ",info.Suggestions)),0,3);
        var buttons=new FlowLayoutPanel {Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(0,8,0,0)};
        var back=new Button {Text="返回修改",AutoSize=true,DialogResult=DialogResult.OK,Padding=new Padding(8,3,8,3)};
        var copy=new Button {Text="复制错误信息",AutoSize=true,Padding=new Padding(8,3,8,3)};copy.Click+=delegate {try{Clipboard.SetText(info.ToString());}catch{copy.Text="复制失败，请手动选取";}};
        buttons.Controls.Add(back);buttons.Controls.Add(copy);root.Controls.Add(buttons,0,4);AcceptButton=CancelButton=back;Shown+=delegate{back.Focus();};
    }
    TextBox ReadBox(string text){return new TextBox {Text=text,ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,BackColor=BackColor,TabStop=false};}
}
}
