using System;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Globalization;

namespace WcyTea {
public sealed class Options {
    public string Algorithm = "TEA", Mode = "ECB", Padding = "None";
    public bool Encrypt, BigEndian, KeyBigEndian, IncludeLength, PreserveZeroPadding;
    public int Rounds = 32;
    public uint Delta = 0x9E3779B9;
    public byte[] Key, IV;
    public TeaTweak Tweak;
}
public static class Codec {
    public static readonly string[] Formats = { "Hex 十六进制", "Base64", "UTF-8 文本", "GB18030 文本", "Latin-1 文本", "转义字节 \\xNN", "字节数组 (0..255)", "UInt32 Hex 数组", "UInt32 Dec 数组", "Hex 连续小写", "Hex 连续大写", "二进制字节 (0b)", "八进制字节 (0o)", "十进制字节 (0d)", "UInt32 二进制数组", "UInt32 八进制数组", "UInt16 Hex 数组", "UInt16 Dec 数组", "UInt64 Hex 数组", "UInt64 Dec 数组" };
    public static uint Number(string s) {
        s = s.Trim();
        if(s.StartsWith("0b",StringComparison.OrdinalIgnoreCase)||s.StartsWith("0o",StringComparison.OrdinalIgnoreCase)||s.StartsWith("0d",StringComparison.OrdinalIgnoreCase)) { ulong radixNumber=RadixCodec.Unsigned(s,s[1]=='b'||s[1]=='B'?2:s[1]=='o'||s[1]=='O'?8:10);if(radixNumber>UInt32.MaxValue)throw new FormatException("数值超过 uint32。");return (uint)radixNumber; }
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) return UInt32.Parse(s.Substring(2), NumberStyles.AllowHexSpecifier);
        long n = Int64.Parse(s, CultureInfo.InvariantCulture);
        if (n < Int32.MinValue || n > UInt32.MaxValue) throw new FormatException("数值必须在 int32 / uint32 范围内。");
        return unchecked((uint)n);
    }
    public static uint Read(byte[] b, int p, bool be) {
        return be ? ((uint)b[p] << 24 | (uint)b[p+1] << 16 | (uint)b[p+2] << 8 | b[p+3]) :
            ((uint)b[p+3] << 24 | (uint)b[p+2] << 16 | (uint)b[p+1] << 8 | b[p]);
    }
    public static void Write(byte[] b, int p, uint n, bool be) {
        for (int i=0;i<4;i++) b[p+i] = (byte)(n >> (be ? (3-i)*8 : i*8));
    }
    static Encoding TextEncoding(int f) {
        if (f == 2) return new UTF8Encoding(false, true);
        return Encoding.GetEncoding(f == 3 ? 54936 : 28591, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
    }
    public static byte[] Parse(string text, int f, bool be) {
        if(f<0||f>=Formats.Length)throw new FormatException("未知输入格式。");
        if(f>=11)return RadixCodec.Parse(text,f,be);
        if (f == 0 || f == 9 || f == 10) {
            // Separate byte tokens before removing prefixes: 0x1,0x2 means 01 02.
            string cleanHex = Regex.Replace(text, @"[\[\]{}]", " ").Trim();
            if(cleanHex.Length==0)return new byte[0];
            if(cleanHex.StartsWith("-",StringComparison.Ordinal) || Regex.IsMatch(cleanHex,@"(^|[\s,:;])-[0-9a-fA-F]"))
                throw new FormatException("Hex 字节不能为负数。");
            bool separated=Regex.IsMatch(cleanHex,@"[\s,:;\-]");
            string[] parts=separated?Regex.Split(cleanHex,@"[\s,:;\-]+",RegexOptions.None):new[]{cleanHex};
            var parsed=new List<byte>();
            foreach(string part in parts){
                if(part.Length==0)continue;
                bool prefix=part.StartsWith("0x",StringComparison.OrdinalIgnoreCase);
                string h=prefix?part.Substring(2):part;
                if(!Regex.IsMatch(h,@"\A[0-9a-fA-F]+\z"))throw new FormatException("Hex 包含无效字符或空的 0x 前缀。");
                if(separated){
                    if(h.Length==1)parsed.Add(Convert.ToByte(h,16));
                    else {
                        if(h.Length%2!=0)throw new FormatException("Hex 分组需为一位短字节或偶数位完整字节。");
                        for(int n=0;n<h.Length;n+=2)parsed.Add(Convert.ToByte(h.Substring(n,2),16));
                    }
                }else{
                    if(h.Length%2!=0)throw new FormatException("连续 Hex 必须每字节两位；单个短字节请写成 07。");
                    for(int n=0;n<h.Length;n+=2)parsed.Add(Convert.ToByte(h.Substring(n,2),16));
                }
            }
            return parsed.ToArray();
        }
        if (f == 1) return Convert.FromBase64String(text);
        if (f >= 2 && f <= 4) return TextEncoding(f).GetBytes(text);
        if (f == 5) {
            List<byte> a = new List<byte>();
            for (int i=0;i<text.Length;i++) {
                char c=text[i];
                if (c == '\\') {
                    if (++i == text.Length) throw new FormatException("不完整的字节转义。");
                    c=text[i];
                    if (c == 'x') { if(i+2 >= text.Length) throw new FormatException("\\x 后需两位 Hex。"); a.Add(Convert.ToByte(text.Substring(i+1,2),16)); i+=2; }
                    else if(c=='n') a.Add(10); else if(c=='r') a.Add(13); else if(c=='t') a.Add(9); else if(c=='0') a.Add(0);
                    else if(c=='\\' || c=='\'' || c=='"') a.Add((byte)c);
                    else throw new FormatException("支持 \\xNN、\\n、\\r、\\t、\\0、\\\\、转义引号。");
                } else { if(c>255) throw new FormatException("转义字节格式仅接受 Latin-1 字符或 \\xNN。"); a.Add((byte)c); }
            }
            return a.ToArray();
        }
        string clean = Regex.Replace(text, @"[\[\]{}]", " ").Trim();
        if (clean.Length == 0) return new byte[0];
        string[] tokens = Regex.Split(clean, @"[\s,;]+");
        List<byte> bytes = new List<byte>();
        foreach (string token in tokens) {
            if(token.Length==0) continue;
            uint n = f==7 && !token.StartsWith("0x",StringComparison.OrdinalIgnoreCase) ? UInt32.Parse(token, NumberStyles.AllowHexSpecifier) : Number(token);
            if(f==6) { if(n>255) throw new FormatException("字节数组的元素必须在 0..255 之间。"); bytes.Add((byte)n); }
            else { byte[] b=new byte[4]; Write(b,0,n,be); bytes.AddRange(b); }
        }
        return bytes.ToArray();
    }
    public static string Format(byte[] a, int f, bool be) {
        if(f<0||f>=Formats.Length)throw new FormatException("未知输出格式。");
        if(f>=11)return RadixCodec.Format(a,f,be);
        if(f==9 || f==10) { string h=BitConverter.ToString(a).Replace("-", ""); return f==9?h.ToLowerInvariant():h; }
        if(f==0) return BitConverter.ToString(a).Replace("-", " ");
        if(f==1) return Convert.ToBase64String(a);
        if(f>=2 && f<=4) return TextEncoding(f).GetString(a);
        StringBuilder s = new StringBuilder();
        if(f==5) { foreach(byte b in a) s.Append("\\x").Append(b.ToString("X2")); return s.ToString(); }
        if(f==6) { s.Append("["); for(int i=0;i<a.Length;i++) { if(i>0)s.Append(", "); s.Append(a[i]); } return s.Append("]").ToString(); }
        if(a.Length%4!=0) throw new FormatException("UInt32 输出需要字节长度为 4 的倍数；请改选 Hex 或转义字节。");
        s.Append("[");
        for(int i=0;i<a.Length;i+=4) { if(i>0)s.Append(", "); uint n=Read(a,i,be); s.Append(f==7 ? "0x"+n.ToString("X8") : n.ToString(CultureInfo.InvariantCulture)); }
        return s.Append("]").ToString();
    }
}
public static class Engine {
    public static byte[] Run(byte[] input, Options o) {
        TeaTweak tweak=o.Tweak??new TeaTweak();if(o.Tweak!=null)tweak.Validate();uint initialSum=Codec.Number(tweak.InitialSum);
        if(o.Key==null || o.Key.Length!=16) throw new ArgumentException("Key 必须正好 16 字节（128 位 / 4 个 UInt32）；不会自动截断或补零。");
        if(input.Length>4*1024*1024) throw new ArgumentException("单次最多处理 4 MiB 数据。");
        bool xx=o.Algorithm=="XXTEA";
        if(o.Algorithm!="TEA" && o.Algorithm!="XTEA" && !xx) throw new ArgumentException("未知算法。");
        if(o.Rounds<0 || o.Rounds>1000000 || (!xx && o.Rounds==0)) throw new ArgumentException("TEA/XTEA 循环数为 1..1000000；XXTEA 的 0 表示自动。");
        if(xx && o.Mode!="ECB") throw new ArgumentException("XXTEA 对整段数据运算，不使用 CBC。");
        if(o.Mode!="ECB" && o.Mode!="CBC") throw new ArgumentException("未知模式。");
        if(o.Padding!="None" && o.Padding!="PKCS7" && o.Padding!="Zero") throw new ArgumentException("未知填充方式。");
        if(xx && o.IncludeLength && o.Padding!="None") throw new ArgumentException("XXTEA 尾附长度格式自带对齐，请将填充设为 None。");
        if(!xx && o.Mode=="CBC" && (o.IV==null || o.IV.Length!=8)) throw new ArgumentException("CBC 的 IV 必须正好 8 字节。");
        if(input.Length==0) throw new ArgumentException("请输入数据。空消息不在本工具的处理范围内。");
        byte[] a=(byte[])input.Clone();
        int block=xx?4:8;
        if(o.Encrypt) {
            if(xx && o.IncludeLength) {
                int length=a.Length; Array.Resize(ref a, ((length+3)/4)*4+4); Codec.Write(a,a.Length-4,(uint)length,o.BigEndian);
            } else a=Pad(a,block,o.Padding);
        }
        if(a.Length%block!=0 || (xx && a.Length<8)) throw new ArgumentException(xx ? "XXTEA 数据至少 8 字节，且必须按 4 字节对齐。" : "TEA/XTEA 数据长度必须是 8 的倍数；加密时可启用填充。");
        int rounds=o.Rounds==0 ? 6+52/(a.Length/4) : o.Rounds;
        if((long)rounds*(a.Length/(xx?4:8))>100000000) throw new ArgumentException("数据量与轮数乘积过大，请减小其中一项（上限 1 亿次循环单元）。");
        uint[] key=new uint[4]; for(int i=0;i<4;i++) key[i]=Codec.Read(o.Key,i*4,o.KeyBigEndian);
        if(o.Tweak!=null){int[] order=tweak.Order();uint[] mapped=new uint[4];for(int i=0;i<4;i++)mapped[i]=key[order[i]];key=mapped;}
        if(xx) Whole(a,key,o,rounds,tweak,initialSum);
        else {
            byte[] chain=o.Mode=="CBC"?(byte[])o.IV.Clone():new byte[8];
            for(int p=0;p<a.Length;p+=8) {
                if((p&4095)==0)Computation.Check();
                byte[] saved=new byte[8];
                if(o.Mode=="CBC") {
                    if(o.Encrypt) for(int j=0;j<8;j++) a[p+j]^=chain[j];
                    else Buffer.BlockCopy(a,p,saved,0,8);
                }
                Block(a,p,key,o,tweak,initialSum);
                if(o.Mode=="CBC") {
                    if(o.Encrypt) Buffer.BlockCopy(a,p,chain,0,8);
                    else { for(int j=0;j<8;j++) a[p+j]^=chain[j]; chain=saved; }
                }
            }
        }
        if(!o.Encrypt) {
            if(xx && o.IncludeLength) {
                uint len=Codec.Read(a,a.Length-4,o.BigEndian); int cap=a.Length-4;
                if(len==0 || len>cap || len<cap-3) throw new ArgumentException("XXTEA 长度字段无效：请检查 Key、字节序、Delta、轮数和封装格式。");
                for(int i=(int)len;i<cap;i++) if(a[i]!=0) throw new ArgumentException("XXTEA 长度字段后的对齐字节非零，参数可能不匹配。");
                Array.Resize(ref a,(int)len);
            } else if(!(o.Padding=="Zero"&&o.PreserveZeroPadding))a=Unpad(a,block,o.Padding);
        }
        return a;
    }
    static byte[] Pad(byte[] a,int block,string padding) {
        int count=(block-a.Length%block)%block;
        if(padding=="None") return a;
        if(padding=="PKCS7" && count==0) count=block;
        int old=a.Length; Array.Resize(ref a,old+count);
        if(padding=="PKCS7") for(int i=old;i<a.Length;i++) a[i]=(byte)count;
        return a;
    }
    static byte[] Unpad(byte[] a,int block,string padding) {
        int len=a.Length;
        if(padding=="PKCS7") {
            int count=a[len-1];
            if(count<1 || count>block || count>len) throw new ArgumentException("PKCS#7 填充校验失败，请检查参数，或选择 None 查看原始结果。");
            for(int i=len-count;i<len;i++) if(a[i]!=count) throw new ArgumentException("PKCS#7 填充校验失败。");
            len-=count;
        } else if(padding=="Zero") while(len>0 && a[len-1]==0) len--;
        Array.Resize(ref a,len); return a;
    }
    static uint Update(uint value,uint mix,bool encrypt,bool xor){unchecked{return xor?value^mix:encrypt?value+mix:value-mix;}}
    static void Block(byte[] b,int p,uint[] k,Options o,TeaTweak t,uint initialSum) {
        unchecked {
            uint x=Codec.Read(b,p,o.BigEndian), y=Codec.Read(b,p+4,o.BigEndian);
            if(!o.Encrypt&&t.ReverseWords){uint tmp=x;x=y;y=tmp;}
            uint sum=o.Encrypt?initialSum:initialSum+o.Delta*(uint)o.Rounds;
            for(int i=0;i<o.Rounds;i++) {
                if((i&1023)==0)Computation.Check();
                if(o.Algorithm=="TEA") {
                    if(o.Encrypt) {sum+=o.Delta;x=Update(x,((y<<t.Left)+k[0])^(y+sum)^((y>>t.Right)+k[1]),true,t.XorUpdate);y=Update(y,((x<<t.Left)+k[2])^(x+sum)^((x>>t.Right)+k[3]),true,t.XorUpdate);}
                    else {y=Update(y,((x<<t.Left)+k[2])^(x+sum)^((x>>t.Right)+k[3]),false,t.XorUpdate);x=Update(x,((y<<t.Left)+k[0])^(y+sum)^((y>>t.Right)+k[1]),false,t.XorUpdate);sum-=o.Delta;}
                } else {
                    if(o.Encrypt){x=Update(x,(((y<<t.Left)^(y>>t.Right))+y)^(sum+k[sum&3]),true,t.XorUpdate);sum+=o.Delta;y=Update(y,(((x<<t.Left)^(x>>t.Right))+x)^(sum+k[(sum>>t.IndexShift)&3]),true,t.XorUpdate);}
                    else{y=Update(y,(((x<<t.Left)^(x>>t.Right))+x)^(sum+k[(sum>>t.IndexShift)&3]),false,t.XorUpdate);sum-=o.Delta;x=Update(x,(((y<<t.Left)^(y>>t.Right))+y)^(sum+k[sum&3]),false,t.XorUpdate);}
                }
            }
            if(o.Encrypt&&t.ReverseWords){uint tmp=x;x=y;y=tmp;}
            Codec.Write(b,p,x,o.BigEndian); Codec.Write(b,p+4,y,o.BigEndian);
        }
    }
    static uint Mix(uint z,uint y,uint sum,uint[] k,int p,uint e,TeaTweak t) {
        unchecked { return (((z>>t.ZRight)^(y<<t.YLeft))+((y>>t.YRight)^(z<<t.ZLeft))) ^ ((sum^y)+(k[((uint)p&3)^e]^z)); }
    }
    static void Whole(byte[] b,uint[] k,Options o,int rounds,TeaTweak t,uint initialSum) {
        unchecked {
            int n=b.Length/4; uint[] v=new uint[n]; for(int i=0;i<n;i++) v[i]=Codec.Read(b,i*4,o.BigEndian);
            if(!o.Encrypt&&t.ReverseWords)Array.Reverse(v);
            uint sum=o.Encrypt?initialSum:initialSum+o.Delta*(uint)rounds;
            uint z=v[n-1], y=v[0];
            for(int r=0;r<rounds;r++) {
                Computation.Check();
                if(o.Encrypt) {
                    sum+=o.Delta; uint e=(sum>>t.EShift)&3;
                    for(int p=0;p<n-1;p++) { if((p&4095)==0)Computation.Check(); y=v[p+1]; v[p]=Update(v[p],Mix(z,y,sum,k,p,e,t),true,t.XorUpdate); z=v[p]; }
                    y=v[0]; v[n-1]=Update(v[n-1],Mix(z,y,sum,k,n-1,e,t),true,t.XorUpdate); z=v[n-1];
                } else {
                    uint e=(sum>>t.EShift)&3;
                    for(int p=n-1;p>0;p--) { if((p&4095)==0)Computation.Check(); z=v[p-1]; v[p]=Update(v[p],Mix(z,y,sum,k,p,e,t),false,t.XorUpdate); y=v[p]; }
                    z=v[n-1]; v[0]=Update(v[0],Mix(z,y,sum,k,0,e,t),false,t.XorUpdate); y=v[0]; sum-=o.Delta;
                }
            }
            if(o.Encrypt&&t.ReverseWords)Array.Reverse(v);
            for(int i=0;i<n;i++) Codec.Write(b,i*4,v[i],o.BigEndian);
        }
    }
}
}
