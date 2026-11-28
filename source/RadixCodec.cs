using System;
using System.Text;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Globalization;
namespace WcyTea {
public static class RadixCodec {
    public static ulong Unsigned(string text,int radix) {
        string s=text.Trim();
        string prefix=radix==2?"0b":radix==8?"0o":radix==16?"0x":"0d";
        if(s.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))s=s.Substring(2);
        if(s.Length==0)throw new FormatException("进制数值为空。");
        ulong value=0;
        foreach(char c in s) {int n=c>='0'&&c<='9'?c-'0':c>='a'&&c<='f'?c-'a'+10:c>='A'&&c<='F'?c-'A'+10:-1;if(n<0||n>=radix)throw new FormatException("字符 '"+c+"' 不属于 "+radix+" 进制。");if(value>(UInt64.MaxValue-(uint)n)/(uint)radix)throw new FormatException("数值超过 uint64。");value=value*(uint)radix+(uint)n;}
        return value;
    }
    static string Digits(ulong n,int radix,int width) {const string alphabet="0123456789ABCDEF";var b=new StringBuilder();do{b.Append(alphabet[(int)(n%(uint)radix)]);n/=(uint)radix;}while(n>0);while(b.Length<width)b.Append('0');char[] chars=b.ToString().ToCharArray();Array.Reverse(chars);return new string(chars);}
    static int Width(int f){return f<=13?1:f<=15?4:f<=17?2:8;}
    static int Radix(int f){return f==11||f==14?2:f==12||f==15?8:f==16||f==18?16:10;}
    public static byte[] Parse(string text,int f,bool be) {
        int width=Width(f),radix=Radix(f);var bytes=new List<byte>();
        string clean=Regex.Replace(text,@"[\[\]{}]"," ").Trim();if(clean.Length==0)return bytes.ToArray();
        string[] tokens=Regex.Split(clean,@"[\s,;:]+");
        foreach(string item in tokens) {
            if(item.Length==0)continue;
            string t=item;
            if(width==1 && (radix==2||radix==8)) {
                string prefix=radix==2?"0b":"0o";string digits=t.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)?t.Substring(2):t;
                int group=radix==2?8:3;
                if(digits.Length>group) {if(digits.Length%group!=0)throw new FormatException("连续 "+radix+" 进制字节需每 "+group+" 位一组，或用空格分隔字节。");for(int i=0;i<digits.Length;i+=group){ulong part=Unsigned(digits.Substring(i,group),radix);if(part>255)throw new FormatException("字节超过 255。");bytes.Add((byte)part);}continue;}
            }
            ulong n;
            if(width==8&&radix==10&&t.StartsWith("-")){long signed=Int64.Parse(t,CultureInfo.InvariantCulture);n=unchecked((ulong)signed);}
            else n=Unsigned(t,radix);
            if(width<8 && n>(((ulong)1<<(width*8))-1))throw new FormatException("数值不在 "+(width*8)+" 位范围内。");
            for(int i=0;i<width;i++)bytes.Add((byte)(n>>(be?(width-1-i)*8:i*8)));
        }
        return bytes.ToArray();
    }
    public static string Format(byte[] bytes,int f,bool be) {
        int width=Width(f),radix=Radix(f);if(bytes.Length%width!=0)throw new FormatException("此整数数组输出要求字节长度为 "+width+" 的倍数，请选 Hex。");
        var s=new StringBuilder();if(width>1||radix==10)s.Append('[');
        for(int p=0;p<bytes.Length;p+=width) {
            if(p>0)s.Append(width>1||radix==10?", ":" ");ulong n=0;for(int i=0;i<width;i++)n|=(ulong)bytes[p+i]<<(be?(width-1-i)*8:i*8);
            int digits=radix==2?width*8:radix==8?(width*8+2)/3:radix==16?width*2:0;
            s.Append(radix==2?"0b":radix==8?"0o":radix==16?"0x":"").Append(Digits(n,radix,digits));
        }
        if(width>1||radix==10)s.Append(']');return s.ToString();
    }
}
}
