using System;
using System.ComponentModel;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Reflection;
namespace WcyTea {
[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class ByteTweak {
    [DisplayName("1. 重复 XOR 掩码 (Hex)"),Description("可留空。加密按 XOR → 加法 → 循环左移 → 字内倒序 → 全部倒序处理；解密自动逆序。每字节掩码两位 Hex，最多 4096 字节。")]
    public string XorHex {get;set;}
    [DisplayName("2. 每字节加法"),Description("-255..255，模 256；解密自动减去该数。")]
    public int Add {get;set;}
    [DisplayName("3. 字节循环左移"),Description("0..7 位，解密自动循环右移。")]
    public int Rotate {get;set;}
    [DisplayName("4. 字内字节倒序"),Description("0 禁用，或 2/4/8 字节一组倒序。数据长度必须整除分组。")]
    public int SwapBytes {get;set;}
    [DisplayName("5. 全部字节倒序")]
    public bool Reverse {get;set;}
    public ByteTweak(){XorHex="";}
    public void Validate(){if(Add< -255||Add>255||Rotate<0||Rotate>7||(SwapBytes!=0&&SwapBytes!=2&&SwapBytes!=4&&SwapBytes!=8))throw new ArgumentException("字节变换参数无效：Add -255..255、Rotate 0..7、SwapBytes 0/2/4/8。");if(Codec.Parse(XorHex??"",0,false).Length>4096)throw new ArgumentException("XOR 掩码最多 4096 字节。");}
    public byte[] Apply(byte[] input,bool inverse){Validate();byte[] a=(byte[])input.Clone(),mask=Codec.Parse(XorHex??"",0,false);if(SwapBytes>0&&a.Length%SwapBytes!=0)throw new ArgumentException("字内倒序需要长度为 "+SwapBytes+" 的倍数。");if(inverse){if(Reverse)Array.Reverse(a);Swap(a);for(int i=0;i<a.Length;i++){int n=a[i];if(Rotate>0)n=(n>>Rotate)|(n<<(8-Rotate));n=(n-Add)&255;if(mask.Length>0)n^=mask[i%mask.Length];a[i]=(byte)n;}}else{for(int i=0;i<a.Length;i++){int n=a[i];if(mask.Length>0)n^=mask[i%mask.Length];n=(n+Add)&255;if(Rotate>0)n=(n<<Rotate)|(n>>(8-Rotate));a[i]=(byte)n;}Swap(a);if(Reverse)Array.Reverse(a);}return a;}
    void Swap(byte[] a){if(SwapBytes>0)for(int i=0;i<a.Length;i+=SwapBytes)Array.Reverse(a,i,SwapBytes);}
}
[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class TeaTweak {
    [DisplayName("TEA/XTEA 左移位数"),Description("标准 4。范围 0..31。")]
    public int Left {get;set;}
    [DisplayName("TEA/XTEA 右移位数"),Description("标准 5。范围 0..31。")]
    public int Right {get;set;}
    [DisplayName("初始 sum"),Description("加密开始时的 sum。支持 0x/0b/0o/十进制/int32 负数；解密自动从 initial + Delta*循环数 开始。")]
    public string InitialSum {get;set;}
    [DisplayName("Key 字索引排列"),Description("四个 0..3 的排列，标准 0,1,2,3。转换 Key 后、按 Key 序装入 uint32，再按此排列取字。")]
    public string KeyOrder {get;set;}
    [DisplayName("输出字顺序反转"),Description("TEA/XTEA 交换每组两个 uint32；XXTEA 反转整段 uint32 顺序。CBC 在此修改后的分组密码外层连接。")]
    public bool ReverseWords {get;set;}
    [DisplayName("更新使用 XOR"),Description("把核心 v += mix / v -= mix 改为 v ^= mix。sum 的加减保持不变；三种 TEA 均支持。")]
    public bool XorUpdate {get;set;}
    [DisplayName("XTEA Key 索引移位"),Description("仅 XTEA，标准 sum >> 11，范围 0..31。")]
    public int IndexShift {get;set;}
    [DisplayName("XXTEA z 右移"),Description("MX 第一个 z>>5，标准 5。")]
    public int ZRight {get;set;}
    [DisplayName("XXTEA y 左移"),Description("MX 第一个 y<<2，标准 2。")]
    public int YLeft {get;set;}
    [DisplayName("XXTEA y 右移"),Description("MX 第二个 y>>3，标准 3。")]
    public int YRight {get;set;}
    [DisplayName("XXTEA z 左移"),Description("MX 第二个 z<<4，标准 4。")]
    public int ZLeft {get;set;}
    [DisplayName("XXTEA e 取值移位"),Description("标准 (sum >> 2) & 3，范围 0..31。")]
    public int EShift {get;set;}
    public TeaTweak(){Left=4;Right=5;InitialSum="0x00000000";KeyOrder="0,1,2,3";IndexShift=11;ZRight=5;YLeft=2;YRight=3;ZLeft=4;EShift=2;}
    public int[] Order(){string[] s=(KeyOrder??"").Split(',');if(s.Length!=4)throw new ArgumentException("KeyOrder 必须是四个索引的排列，例如 0,1,2,3。");int[] a=new int[4];bool[] used=new bool[4];for(int i=0;i<4;i++){int n;if(!Int32.TryParse(s[i].Trim(),out n)||n<0||n>3||used[n])throw new ArgumentException("KeyOrder 必须恰好包含 0、1、2、3，不能重复。");used[n]=true;a[i]=n;}return a;}
    public void Validate(){foreach(int n in new[]{Left,Right,IndexShift,ZRight,YLeft,YRight,ZLeft,EShift})if(n<0||n>31)throw new ArgumentException("TEA 魔改的各移位数必须在 0..31。");Codec.Number(InitialSum??"");Order();}
}
[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class Rc4Tweak {
    [DisplayName("自定义初始 S 表 (Hex)"),Description("留空为 00..FF；否则必须是 256 个字节，00..FF 各出现一次。")]
    public string SBoxHex {get;set;}
    [DisplayName("初始 S 表倒序")]
    public bool ReverseS {get;set;}
    [DisplayName("KSA 扫描次数"),Description("1..32。多次扫描时 i 从 0 重启，j 延续；标准 1。")]
    public int KsaRounds {get;set;}
    [DisplayName("KSA 初始 j")]
    public int KsaJ {get;set;}
    [DisplayName("KSA 每步额外加数")]
    public int KsaAdd {get;set;}
    [DisplayName("KSA Key 索引偏移"),Description("0..255；访问 key[(i+offset)%key.Length]。")]
    public int KeyOffset {get;set;}
    [DisplayName("KSA Key 索引步长"),Description("0..255；访问 key[(i*stride+offset)%key.Length]；标准 1。")]
    public int KeyStride {get;set;}
    [DisplayName("PRGA 输出索引偏移"),Description("取 S[(S[i]+S[j]+offset)&255]；标准 0。")]
    public int OutputOffset {get;set;}
    [DisplayName("PRGA 初始 i")]
    public int InitialI {get;set;}
    [DisplayName("PRGA 初始 j")]
    public int InitialJ {get;set;}
    [DisplayName("PRGA i 每步增量"),Description("0..255；标准 1。")]
    public int Step {get;set;}
    [DisplayName("PRGA j 每步额外加数")]
    public int PrgaAdd {get;set;}
    [DisplayName("先交换 S 再输出"),Description("标准 true；false 为先取 S[(S[i]+S[j])&255] 再交换。")]
    public bool SwapBeforeOutput {get;set;}
    [DisplayName("额外 Drop-N"),Description("0..10000000。与主页面 Drop-N 相加后，丢弃相应数量的密钥流字节。")]
    public int ExtraDrop {get;set;}
    public Rc4Tweak(){SBoxHex="";KsaRounds=1;KeyStride=1;Step=1;SwapBeforeOutput=true;}
    public void Validate(){if(KsaRounds<1||KsaRounds>32||ExtraDrop<0||ExtraDrop>10000000)throw new ArgumentException("RC4 KSA 次数 1..32，额外 Drop-N 0..10000000。");foreach(int n in new[]{KsaJ,KsaAdd,KeyOffset,KeyStride,OutputOffset,InitialI,InitialJ,Step,PrgaAdd})if(n<0||n>255)throw new ArgumentException("RC4 状态/增量/偏移必须在 0..255。");if(!String.IsNullOrWhiteSpace(SBoxHex))MagicConfig.Permutation(SBoxHex,"RC4 初始 S 表");}
}
[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class AesTweak {
    [DisplayName("AES 轮数"),Description("0 为按 Key 长度自动 10/12/14 轮；可指定 1..32。扩展 Key 字数始终按该轮数生成。")]
    public int Rounds {get;set;}
    [DisplayName("自定义 S-box (Hex)"),Description("留空使用标准 AES S-box。否则 256 字节且 00..FF 各出现一次；逆 S-box 自动推导。")]
    public string SBoxHex {get;set;}
    [DisplayName("Key 扩展使用自定义 S-box"),Description("true：数据轮和 Key 扩展均使用填写的 S-box；false：Key 扩展仍用标准 S-box。")]
    public bool CustomKeySBox {get;set;}
    [DisplayName("ShiftRows 行移位"),Description("标准 0,1,2,3。四行分别循环左移 0..3 格；状态按 AES 列优先排列。解密自动逆移。")]
    public string RowShifts {get;set;}
    [DisplayName("省略所有 MixColumns"),Description("true 时所有轮均跳过列混淆，包括末轮。")]
    public bool NoMixColumns {get;set;}
    [DisplayName("末轮也做 MixColumns"),Description("标准 false；true 时末轮也混淆。若省略所有 MixColumns 为 true，则此设置无效。")]
    public bool FinalMix {get;set;}
    [DisplayName("Rcon 初始字节"),Description("0..255；标准 1，后续仍在 AES GF(2^8) 中逐次乘 2。")]
    public int RconStart {get;set;}
    [DisplayName("CTR 计数器偏移"),Description("0..15，计数区从 IV 的此字节开始，仅 CTR 有效。")]
    public int CounterOffset {get;set;}
    [DisplayName("CTR 计数器长度"),Description("1..16 且 offset+length<=16；标准 offset=0,length=16。")]
    public int CounterBytes {get;set;}
    [DisplayName("CTR 计数器小端递增"),Description("标准 false（大端）；true 时在指定计数区按小端递增。")]
    public bool CounterLittleEndian {get;set;}
    public AesTweak(){SBoxHex="";CustomKeySBox=true;RowShifts="0,1,2,3";RconStart=1;CounterBytes=16;}
    public int[] Shifts(){string[] s=(RowShifts??"").Split(',');if(s.Length!=4)throw new ArgumentException("ShiftRows 必须有四个行移位数，例如 0,1,2,3。");int[] a=new int[4];for(int i=0;i<4;i++)if(!Int32.TryParse(s[i].Trim(),out a[i])||a[i]<0||a[i]>3)throw new ArgumentException("ShiftRows 每行移位必须是 0..3。");return a;}
    public void Validate(){if(Rounds<0||Rounds>32||RconStart<0||RconStart>255||CounterOffset<0||CounterOffset>15||CounterBytes<1||CounterOffset+CounterBytes>16)throw new ArgumentException("AES 魔改参数无效：轮数 0..32，Rcon 0..255，计数区需位于 IV 的 16 字节内。");Shifts();if(!String.IsNullOrWhiteSpace(SBoxHex))MagicConfig.Permutation(SBoxHex,"AES S-box");}
}
public sealed class MagicConfig {
    public ByteTweak Plain {get;set;}
    public ByteTweak Cipher {get;set;}
    public ByteTweak Key {get;set;}
    public TeaTweak Tea {get;set;}
    public Rc4Tweak Rc4 {get;set;}
    public AesTweak Aes {get;set;}
    public MagicConfig(){Plain=new ByteTweak();Cipher=new ByteTweak();Key=new ByteTweak();Tea=new TeaTweak();Rc4=new Rc4Tweak();Aes=new AesTweak();}
    public void Validate(string algorithm){if(Plain==null||Cipher==null||Key==null||Tea==null||Rc4==null||Aes==null)throw new ArgumentException("魔改配置缺少参数对象。");Plain.Validate();Cipher.Validate();Key.Validate();if(Catalog.IsTea(algorithm))Tea.Validate();else if(algorithm=="RC4")Rc4.Validate();else if(algorithm=="AES")Aes.Validate();else throw new ArgumentException("配置算法不受支持。");}
    public static byte[] Permutation(string hex,string name){byte[] a=Codec.Parse(hex??"",0,false);if(a.Length!=256)throw new ArgumentException(name+" 必须正好 256 字节（512 个 Hex 字符）。");bool[] used=new bool[256];foreach(byte b in a){if(used[b])throw new ArgumentException(name+" 包含重复字节 "+b.ToString("X2")+"，无法构成置换表。");used[b]=true;}return a;}
    static JavaScriptSerializer Serializer(){return new JavaScriptSerializer{MaxJsonLength=262144,RecursionLimit=16};}
    public MagicConfig Clone(){var s=Serializer();return s.Deserialize<MagicConfig>(s.Serialize(this));}
    public static string Export(string algorithm,MagicConfig config){config.Validate(algorithm);return Serializer().Serialize(new MagicProfile{Algorithm=algorithm,Config=config});}
    public static MagicConfig Import(string json,string algorithm){if(json.Length>262144)throw new ArgumentException("魔改 JSON 最大 256 KiB。");var serializer=Serializer();object raw=serializer.DeserializeObject(json);CheckFields(raw,typeof(MagicProfile),"profile");var root=(Dictionary<string,object>)raw;if(!root.ContainsKey("Version")||!root.ContainsKey("Algorithm")||!root.ContainsKey("Config"))throw new ArgumentException("配置必须包含 Version、Algorithm、Config 三个顶层字段。");var p=serializer.Deserialize<MagicProfile>(json);if(p==null||p.Version!=1||p.Algorithm!=algorithm||p.Config==null)throw new ArgumentException("配置版本/算法不匹配；请选择 "+algorithm+" 的 Version=1 配置。");p.Config.Validate(algorithm);return p.Config;}
    internal static void CheckFields(object raw,Type type,string path){var fields=raw as Dictionary<string,object>;if(fields==null)throw new ArgumentException(path+" 必须是 JSON 对象。");foreach(var item in fields){PropertyInfo prop=type.GetProperty(item.Key);string field=path+"."+item.Key;if(prop==null)throw new ArgumentException("未知配置字段："+field);Type p=prop.PropertyType;if(p==typeof(int)){if(!(item.Value is int)&&!(item.Value is long))throw new ArgumentException(field+" 必须是 JSON 整数，不能是小数或字符串。");long n=Convert.ToInt64(item.Value);if(n<Int32.MinValue||n>Int32.MaxValue)throw new ArgumentException(field+" 超出 int32 范围。");}else if(p==typeof(bool)){if(!(item.Value is bool))throw new ArgumentException(field+" 必须是 JSON true 或 false。");}else if(p==typeof(string)){if(item.Value!=null&&!(item.Value is string))throw new ArgumentException(field+" 必须是字符串。");}else CheckFields(item.Value,p,field);}}
    public static string[] Presets(string algorithm){return Catalog.IsTea(algorithm)?new[]{"标准参数起点","位移修改","初始 sum + Key 排列","XOR 更新 + 输出字交换","密文 XOR + 倒序","Key XOR + 倒序"}:algorithm=="RC4"?new[]{"标准参数起点","初始 S 表倒序","双轮 KSA + j 偏移","Drop-768","PRGA 步长与加数","密文 XOR + 倒序","Key XOR + 倒序"}:new[]{"标准参数起点","S-box 输出异或 0x63","8 轮 AES","ShiftRows 修改","省略 MixColumns","CTR 小端 32 位计数区","密文 XOR + 倒序","Key XOR + 倒序"};}
    public static MagicConfig Preset(string algorithm,string name){var c=new MagicConfig();if(name=="位移修改"){c.Tea.Left=3;c.Tea.Right=7;c.Tea.ZRight=6;c.Tea.YLeft=3;c.Tea.YRight=4;c.Tea.ZLeft=5;}else if(name=="初始 sum + Key 排列"){c.Tea.InitialSum="0x12345678";c.Tea.KeyOrder="2,3,0,1";}else if(name=="XOR 更新 + 输出字交换"){c.Tea.XorUpdate=true;c.Tea.ReverseWords=true;}else if(name=="初始 S 表倒序")c.Rc4.ReverseS=true;else if(name=="双轮 KSA + j 偏移"){c.Rc4.KsaRounds=2;c.Rc4.KsaJ=7;}else if(name=="Drop-768")c.Rc4.ExtraDrop=768;else if(name=="PRGA 步长与加数"){c.Rc4.Step=3;c.Rc4.PrgaAdd=7;}else if(name=="S-box 输出异或 0x63"){byte[] a=(byte[])CustomAes.StandardSBox.Clone();for(int i=0;i<256;i++)a[i]^=0x63;c.Aes.SBoxHex=Codec.Format(a,9,false);}else if(name=="8 轮 AES")c.Aes.Rounds=8;else if(name=="ShiftRows 修改")c.Aes.RowShifts="0,2,1,3";else if(name=="省略 MixColumns")c.Aes.NoMixColumns=true;else if(name=="CTR 小端 32 位计数区"){c.Aes.CounterOffset=12;c.Aes.CounterBytes=4;c.Aes.CounterLittleEndian=true;}else if(name=="密文 XOR + 倒序"){c.Cipher.XorHex="AA55";c.Cipher.Reverse=true;}else if(name=="Key XOR + 倒序"){c.Key.XorHex="5A";c.Key.Reverse=true;}return c;}
}
public sealed class MagicProfile {public int Version {get;set;}public string Algorithm {get;set;}public MagicConfig Config {get;set;}public MagicProfile(){Version=1;}}
}
