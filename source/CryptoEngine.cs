using System;
using System.Text;
using System.Security.Cryptography;
namespace WcyTea {
public sealed class Job {
    public string Algorithm,Mode="CBC",Padding="PKCS7",Text="";
    public int InputFormat,Drop;
    public bool Encode,BigEndian,PreserveZeroPadding;
    public byte[] Key,IV;
    public Options Tea;
    public MagicConfig Magic;
    public Rc4Tweak Rc4;
    public AesTweak Aes;
    public Job Copy(){return new Job{Algorithm=Algorithm,Mode=Mode,Padding=Padding,Text=Text,InputFormat=InputFormat,Drop=Drop,Encode=Encode,BigEndian=BigEndian,PreserveZeroPadding=PreserveZeroPadding,Key=Key,IV=IV,Magic=Magic,Rc4=Rc4,Aes=Aes,Tea=Tea==null?null:new Options{Algorithm=Tea.Algorithm,Mode=Tea.Mode,Padding=Tea.Padding,Encrypt=Tea.Encrypt,BigEndian=Tea.BigEndian,KeyBigEndian=Tea.KeyBigEndian,IncludeLength=Tea.IncludeLength,PreserveZeroPadding=Tea.PreserveZeroPadding,Rounds=Tea.Rounds,Delta=Tea.Delta,Key=Tea.Key,IV=Tea.IV,Tweak=Tea.Tweak}};}
}
public sealed class Outcome {public byte[] Bytes;}
public static class Catalog {
    public static readonly string[] Families={"TEA 系列","RC4","AES"};
    public static readonly string[][] Algorithms={new[]{"TEA","XTEA","XXTEA"},new[]{"RC4"},new[]{"AES"}};
    public static bool IsTea(string a){return a=="TEA"||a=="XTEA"||a=="XXTEA";}
}
public static class CryptoEngine {
    public const int MaxBytes=4*1024*1024;
    public static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
    public static Outcome Run(Job j){Computation.Check();if(j.Text==null||j.Text.Length>64*1024*1024)throw new ArgumentException("输入文本最多 64 Mi 字符。");byte[] input=Codec.Parse(j.Text,j.InputFormat,j.BigEndian);if(input.Length>MaxBytes)throw new ArgumentException("单次数据最多 4 MiB。");byte[] output;if(j.Magic==null)output=Core(input,j);else{MagicConfig m=j.Magic;m.Validate(j.Algorithm);Job work=j.Copy();if(Catalog.IsTea(j.Algorithm)){work.Tea.Key=m.Key.Apply(work.Tea.Key,false);work.Tea.Tweak=m.Tea;}else if(j.Algorithm=="RC4"){work.Key=m.Key.Apply(work.Key,false);work.Rc4=m.Rc4;}else{if(input.Length>1024*1024)throw new ArgumentException("软件 AES 魔改单次最多 1 MiB，请缩短数据。");work.Key=m.Key.Apply(work.Key,false);work.Aes=m.Aes;}byte[] body=j.Encode?m.Plain.Apply(input,false):m.Cipher.Apply(input,true);output=Core(body,work);output=j.Encode?m.Cipher.Apply(output,false):m.Plain.Apply(output,true);}return new Outcome{Bytes=output};}
    static byte[] Core(byte[] input,Job j){if(Catalog.IsTea(j.Algorithm))return Engine.Run(input,j.Tea);if(j.Algorithm=="RC4")return RC4(input,j.Key,j.Drop,j.Rc4);if(j.Algorithm=="AES")return Block(input,j);throw new ArgumentException("仅支持 TEA/XTEA/XXTEA、RC4 和 AES。");}
    public static byte[] RC4(byte[] input,byte[] key,int drop,Rc4Tweak settings=null) {
        if(key==null||key.Length<1||key.Length>256)
            throw new ArgumentException("RC4 Key 必须为 1..256 字节。");
        var t=settings??new Rc4Tweak();
        t.Validate();
        long total=(long)drop+t.ExtraDrop;
        if(drop<0||total>10000000)
            throw new ArgumentException("RC4 主 Drop-N 加额外 Drop-N 必须在 0..10000000。");

        byte[] s;
        if(String.IsNullOrWhiteSpace(t.SBoxHex)) {
            s=new byte[256];
            for(int n=0;n<256;n++)s[n]=(byte)n;
        } else s=MagicConfig.Permutation(t.SBoxHex,"RC4 初始 S 表");
        if(t.ReverseS)Array.Reverse(s);

        // KSA: keep the key-index affine transform separate from state indexing.
        int k=t.KsaJ;
        for(int r=0;r<t.KsaRounds;r++) {
            Computation.Check();
            for(int n=0;n<256;n++) {
                int keyIndex=(n*t.KeyStride+t.KeyOffset)%key.Length;
                k=(k+s[n]+key[keyIndex]+t.KsaAdd)&255;
                Swap(s,n,k);
            }
        }

        // PRGA advances during Drop-N too; discarded bytes do not touch input.
        int a=t.InitialI,b=t.InitialJ;
        byte[] result=new byte[input.Length];
        for(int n=-(int)total;n<input.Length;n++) {
            if((n&4095)==0)Computation.Check();
            a=(a+t.Step)&255;
            b=(b+s[a]+t.PrgaAdd)&255;
            if(t.SwapBeforeOutput)Swap(s,a,b);
            byte stream=s[(s[a]+s[b]+t.OutputOffset)&255];
            if(!t.SwapBeforeOutput)Swap(s,a,b);
            if(n>=0)result[n]=(byte)(input[n]^stream);
        }
        return result;
    }
    static void Swap(byte[] s,int a,int b){byte tmp=s[a];s[a]=s[b];s[b]=tmp;}
    static byte[] Pad(byte[] a,string padding,bool encrypt){if(padding!="None"&&padding!="PKCS7"&&padding!="Zero")throw new ArgumentException("未知填充方式。");int len=a.Length;if(encrypt){int count=(16-len%16)%16;if(padding=="None")return a;if(padding=="PKCS7"&&count==0)count=16;Array.Resize(ref a,len+count);if(padding=="PKCS7")for(int i=len;i<a.Length;i++)a[i]=(byte)count;}else{if(padding=="Zero")while(len>0&&a[len-1]==0)len--;else if(padding=="PKCS7"){if(len==0)throw new CryptographicException("PKCS7 密文为空。");int count=a[len-1];if(count<1||count>16||count>len)throw new CryptographicException("PKCS7 填充校验失败。");for(int i=len-count;i<len;i++)if(a[i]!=count)throw new CryptographicException("PKCS7 填充校验失败。");len-=count;}Array.Resize(ref a,len);}return a;}
    public static byte[] Block(byte[] input,Job j){if(j.Key==null||(j.Key.Length!=16&&j.Key.Length!=24&&j.Key.Length!=32))throw new ArgumentException("AES Key 必须为 16/24/32 字节。");bool stream=j.Mode=="CTR"||j.Mode=="CFB8"||j.Mode=="CFB128"||j.Mode=="OFB";if(j.Mode!="CBC"&&j.Mode!="ECB"&&!stream)throw new ArgumentException("不支持的 AES 模式。");if(j.Mode!="ECB"&&(j.IV==null||j.IV.Length!=16))throw new ArgumentException("AES IV/初始计数器必须为 16 字节。");if(stream&&j.Padding!="None")throw new ArgumentException("CTR/CFB/OFB 必须选择 None 填充。");using(var aes=new AesPrimitive(j.Key,j.Aes)){if(stream)return Stream(input,j,aes);byte[] a=(byte[])input.Clone();if(j.Encode)a=Pad(a,j.Padding,true);if(a.Length%16!=0)throw new ArgumentException("AES ECB/CBC 数据长度必须是 16 的倍数。");byte[] chain=j.Mode=="CBC"?(byte[])j.IV.Clone():new byte[16],saved=new byte[16];for(int p=0;p<a.Length;p+=16){if((p&4095)==0)Computation.Check();if(j.Encode){if(j.Mode=="CBC")for(int i=0;i<16;i++)a[p+i]^=chain[i];aes.Encrypt(a,p,a,p);if(j.Mode=="CBC")Buffer.BlockCopy(a,p,chain,0,16);}else{Buffer.BlockCopy(a,p,saved,0,16);aes.Decrypt(a,p,a,p);if(j.Mode=="CBC"){for(int i=0;i<16;i++)a[p+i]^=chain[i];Buffer.BlockCopy(saved,0,chain,0,16);}}}return j.Encode||(j.Padding=="Zero"&&j.PreserveZeroPadding)?a:Pad(a,j.Padding,false);}}
    static byte[] Stream(byte[] data,Job j,AesPrimitive aes){byte[] state=(byte[])j.IV.Clone(),mask=new byte[16],output=new byte[data.Length];var t=j.Aes??new AesTweak();int segment=j.Mode=="CFB8"?1:16;for(int p=0;p<data.Length;p+=segment){if((p&4095)==0)Computation.Check();aes.Encrypt(state,0,mask,0);int n=Math.Min(segment,data.Length-p);for(int i=0;i<n;i++)output[p+i]=(byte)(data[p+i]^mask[i]);if(j.Mode=="CTR"){bool overflow=true;for(int x=0;x<t.CounterBytes;x++){int at=t.CounterOffset+(t.CounterLittleEndian?x:t.CounterBytes-1-x);state[at]=unchecked((byte)(state[at]+1));if(state[at]!=0){overflow=false;break;}}if(overflow&&p+n<data.Length)throw new ArgumentException("CTR 指定计数区溢出；请更换 IV 或计数区设置。");}else if(j.Mode=="OFB")Buffer.BlockCopy(mask,0,state,0,16);else{Buffer.BlockCopy(state,n,state,0,16-n);Buffer.BlockCopy(j.Encode?output:data,p,state,16-n,n);}}return output;}
}
}
